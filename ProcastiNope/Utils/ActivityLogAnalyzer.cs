using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CsvHelper;
using CsvHelper.Configuration;
using ProcastiNope.Models;

namespace ProcastiNope.Utils;

public sealed class UsageRow
{
    public DateTimeOffset Time { get; set; }
    public string ScreenshotFile { get; set; } = "";
    public string Program { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public bool Productive { get; set; }
}

public static class ActivityLogAnalyzer
{
    // Heuristic cap: at most 5 minutes credited per event gap
    private const int MaxGapSeconds = 300;

    public static UsageStats AnalyzeFromCsv(string csvPath)
    {
        if (!File.Exists(csvPath))
        {
            File.WriteAllText(csvPath, string.Empty);
        }
        using var reader = new StreamReader(csvPath);

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = false,               // no headers
            TrimOptions = TrimOptions.Trim,        // trim whitespace
            IgnoreBlankLines = true,
            BadDataFound = null,                   // ignore malformed tokens
            MissingFieldFound = null,              // don't throw when a column is missing
            DetectColumnCountChanges = false,
        };

        using var csv = new CsvReader(reader, config);

        var rows = new List<UsageRow>();

        // Read defensively: tolerate short rows, blank fields, etc.
        while (csv.Read())
        {
            // time (required) — skip row if invalid or missing
            if (!TryGet(csv, 0, out DateTimeOffset time))
                continue;

            // optional string fields
            TryGet(csv, 1, out string screenshotFile);
            TryGet(csv, 2, out string program);
            TryGet(csv, 3, out string description);
            TryGet(csv, 4, out string category);

            // productive (optional; defaults to false if missing/invalid)
            bool productive = false;
            if (TryGet(csv, 5, out string prodRaw))
                productive = ParseBool(prodRaw);

            rows.Add(new UsageRow
            {
                Time = time,
                ScreenshotFile = screenshotFile ?? string.Empty,
                Program = program ?? string.Empty,
                Description = description ?? string.Empty,
                Category = category ?? string.Empty,
                Productive = productive
            });
        }

        return Analyze(rows);
    }

    // Helpers for safe extraction/parsing
    private static bool TryGet<T>(CsvReader csv, int index, out T value)
    {
        try
        {
            // If field missing, TryGetField returns false without throwing
            if (csv.TryGetField(index, out value))
                return true;
        }
        catch { /* swallow & fall through */ }

        value = default!;
        return false;
    }

    private static bool ParseBool(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim();

        // common truthy/falsy variants
        if (bool.TryParse(s, out var b)) return b;

        switch (s.ToLowerInvariant())
        {
            case "1":
            case "y":
            case "yes":
            case "true":
            case "t":
                return true;
            case "0":
            case "n":
            case "no":
            case "false":
            case "f":
                return false;
            default:
                return false; // default for unknown tokens
        }
    }

    public static UsageStats Analyze(IEnumerable<UsageRow> rows)
    {
        var now = DateTimeOffset.UtcNow;
        var dayAgo = now - TimeSpan.FromDays(1);
        var weekAgo = now - TimeSpan.FromDays(7);

        int lifetimeTotal = 0, lifetimeProd = 0;
        int dayTotal = 0, dayProd = 0;
        int weekTotal = 0, weekProd = 0;

        // Materialize and sort by time asc; also drop any rows with default DateTimeOffset (just in case)
        var sorted = rows
            .Where(r => r.Time != default)
            .OrderBy(r => r.Time)
            .ToList();

        foreach (var r in sorted)
        {
            lifetimeTotal++;
            if (r.Productive) lifetimeProd++;

            if (r.Time >= weekAgo && r.Time <= now)
            {
                weekTotal++;
                if (r.Productive) weekProd++;
            }

            if (r.Time >= dayAgo && r.Time <= now)
            {
                dayTotal++;
                if (r.Productive) dayProd++;
            }
        }

        // ---- Heuristic time accounting for the last day ----
        var lastBefore = sorted.LastOrDefault(e => e.Time < dayAgo);
        var inWindow = sorted.Where(e => e.Time >= dayAgo && e.Time <= now).ToList();

        var working = new List<UsageRow>(capacity: (lastBefore != null ? 1 : 0) + inWindow.Count);
        if (lastBefore != null) working.Add(lastBefore);
        working.AddRange(inWindow);

        int productiveSecondsLastDay = 0;
        int unfocusedSecondsLastDay = 0;

        for (int i = 0; i < working.Count; i++)
        {
            var current = working[i];
            var nextTime = (i + 1 < working.Count) ? working[i + 1].Time : now;

            var start = current.Time < dayAgo ? dayAgo : current.Time;
            var end = nextTime > now ? now : nextTime;

            if (end <= start) continue;

            var gapSeconds = (int)(end - start).TotalSeconds;
            if (gapSeconds > MaxGapSeconds) gapSeconds = MaxGapSeconds;
            if (gapSeconds < 0) gapSeconds = 0;

            if (current.Productive)
                productiveSecondsLastDay += gapSeconds;
            else
                unfocusedSecondsLastDay += gapSeconds;
        }

        // ---- Top apps (lifetime) ----
        static string Normalize(string? s) => (s ?? "").Trim();

        var grouped = sorted
            .GroupBy(r => Normalize(r.Program), StringComparer.OrdinalIgnoreCase)
            .Where(g => !string.IsNullOrEmpty(g.Key));

        var topProductivity = grouped
            .Select(g => new { Program = g.Key, Count = g.Count(x => x.Productive) })
            .Where(x => x.Count > 0)
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Program, StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .Select(x => x.Program)
            .ToArray();

        var topTimeWasters = grouped
            .Select(g => new { Program = g.Key, Count = g.Count(x => !x.Productive) })
            .Where(x => x.Count > 0)
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Program, StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .Select(x => x.Program)
            .ToArray();

        static float Ratio(int prod, int total) =>
            total == 0 ? 0f : Math.Clamp((float)prod / total, 0f, 1f);

        return new UsageStats
        {
            LastDayFocus = Ratio(dayProd, dayTotal),
            LastWeekFocus = Ratio(weekProd, weekTotal),
            LifeTimeFocus = Ratio(lifetimeProd, lifetimeTotal),

            LastDayFocusTimeInSeconds = productiveSecondsLastDay,
            LastDayUnfocusTimeInSeconds = unfocusedSecondsLastDay,

            TopProductivity = topProductivity,
            TopTimeWasters = topTimeWasters,
        };
    }
}
