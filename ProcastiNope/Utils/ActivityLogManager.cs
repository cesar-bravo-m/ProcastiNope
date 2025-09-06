using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace ProcastiNope.Utils;

public sealed class LocalUserStorage : ILocalUserStorage
{
    public string BaseDirectory { get; }

    public LocalUserStorage()
    {
        var (company, product) = GetCompanyAndProduct();
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        BaseDirectory = Path.Combine(root, company, product);
        Directory.CreateDirectory(BaseDirectory);
    }

    public string GetPath(string relativeFileName)
    {
        if (string.IsNullOrWhiteSpace(relativeFileName))
            throw new ArgumentException("File name required.", nameof(relativeFileName));
        return Path.Combine(BaseDirectory, relativeFileName);
    }

    public async Task SaveCsvAsync(string relativeFileName, IEnumerable<string[]> rows)
    {
        if (rows is null) throw new ArgumentNullException(nameof(rows));

        string path = GetPath(relativeFileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true))
        using (var writer = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
        {
            foreach (var row in rows)
            {
                await writer.WriteLineAsync(JoinCsvRow(row ?? Array.Empty<string>())).ConfigureAwait(false);
            }
            await writer.FlushAsync().ConfigureAwait(false);
        }

        if (File.Exists(path))
        {
            try { File.Replace(tmp, path, null, ignoreMetadataErrors: true); }
            catch (PlatformNotSupportedException)
            {
                SafeDelete(path);
                File.Move(tmp, path, overwrite: true);
            }
        }
        else
        {
            File.Move(tmp, path, overwrite: true);
        }
    }

    public async Task<List<string[]>> LoadCsvAsync(string relativeFileName)
    {
        string path = GetPath(relativeFileName);
        var result = new List<string[]>();
        if (!File.Exists(path)) return result;

        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync().ConfigureAwait(false);
            if (line is null) break;
            result.Add(ParseCsvLine(line));
        }
        return result;
    }

    public async Task WriteTextAsync(string relativeFileName, string content)
    {
        string path = GetPath(relativeFileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";

        await File.WriteAllTextAsync(tmp, content ?? string.Empty, new UTF8Encoding(true)).ConfigureAwait(false);

        if (File.Exists(path))
        {
            try { File.Replace(tmp, path, null, true); }
            catch (PlatformNotSupportedException)
            {
                SafeDelete(path);
                File.Move(tmp, path, overwrite: true);
            }
        }
        else
        {
            File.Move(tmp, path, overwrite: true);
        }
    }

    public Task<string?> ReadTextAsync(string relativeFileName)
    {
        string path = GetPath(relativeFileName);
        if (!File.Exists(path)) return Task.FromResult<string?>(null);
        return File.ReadAllTextAsync(path, Encoding.UTF8)!;
    }

    private static string JoinCsvRow(IReadOnlyList<string> cells)
    {
        if (cells.Count == 0) return string.Empty;

        var sb = new StringBuilder();
        for (int i = 0; i < cells.Count; i++)
        {
            if (i > 0) sb.Append(',');

            var cell = cells[i] ?? string.Empty;
            bool needsQuotes = cell.Contains('"') || cell.Contains(',') || cell.Contains('\n') || cell.Contains('\r');
            if (needsQuotes)
            {
                sb.Append('"');
                sb.Append(cell.Replace("\"", "\"\""));
                sb.Append('"');
            }
            else
            {
                sb.Append(cell);
            }
        }
        return sb.ToString();
    }

    private static string[] ParseCsvLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    bool hasNext = (i + 1) < line.Length;
                    if (hasNext && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            else
            {
                if (c == ',')
                {
                    cells.Add(sb.ToString());
                    sb.Clear();
                }
                else if (c == '"')
                {
                    inQuotes = true;
                }
                else
                {
                    sb.Append(c);
                }
            }
        }
        cells.Add(sb.ToString());
        return cells.ToArray();
    }

    private static void SafeDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { /* ignore */ }
    }

    private static (string Company, string Product) GetCompanyAndProduct()
    {
        var asm = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        string company = asm.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company ?? "Company";
        string product = asm.GetCustomAttribute<AssemblyProductAttribute>()?.Product
                         ?? asm.GetName().Name ?? "App";

        foreach (var c in Path.GetInvalidFileNameChars())
        {
            company = company.Replace(c, '_');
            product = product.Replace(c, '_');
        }
        return (company, product);
    }
    public async Task AppendTextAsync(string relativeFileName, string content)
    {
        string path = GetPath(relativeFileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        await File.AppendAllTextAsync(path, content ?? string.Empty, Encoding.UTF8)
                  .ConfigureAwait(false);
    }
}
