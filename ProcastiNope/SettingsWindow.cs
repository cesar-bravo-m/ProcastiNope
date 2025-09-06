using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace ProcastiNope;

public partial class SettingsWindow : Form
{
    private readonly Configuration _cfg;

    // Centralized model catalog (display text, id, cost per 1M tokens in cents, avg tokens per screenshot)
    private sealed record ModelOption(string Id, string Display, int CostPerMillionCents, int AvgTokens);

    private static readonly ModelOption[] s_models =
    {
        new("meta-llama/Llama-4-Maverick-17B-128E-Instruct-FP8",
            "Llama-4 Maverick 17B (FP8)", 85, 4000),
        new("meta-llama/Llama-4-Scout-17B-16E-Instruct",
            "Llama-4 Scout 17B", 59, 4000),
        // new("google/gemma-3n-E4B-it", "Gemma 3n E4B (it)", 4, 4000),
    };

    // Frequency choices (in minutes)
    private static readonly int[] s_frequencies = { 2, 5, 10, 15, 30, 45, 60 };

    public SettingsWindow(Configuration cfg)
    {
        InitializeComponent();
        _cfg = cfg;

        // Bind models
        comboBox1.DisplayMember = nameof(ModelOption.Display);
        comboBox1.ValueMember   = nameof(ModelOption.Id);
        comboBox1.DataSource    = s_models.ToList();

        // Bind frequencies; format as "Every X minutes"
        comboBox2.DataSource = s_frequencies.ToList();
        comboBox2.Format += (_, e) =>
        {
            if (e.ListItem is int m) e.Value = $"Every {m} minutes";
        };

        // Seed UI from cfg
        textBox1.Text = _cfg.ApiKey;
        comboBox1.SelectedValue = s_models.FirstOrDefault(m => m.Id == _cfg.Model)?.Id
                                  ?? s_models[0].Id;
        comboBox2.SelectedItem  = s_frequencies.Contains(_cfg.Frequency) ? _cfg.Frequency : 10;

        // Wire handlers (single-save path)
        textBox1.TextChanged                 += (_, __) => UpdateCfgAndPersist(apiKey: textBox1.Text);
        comboBox1.SelectedValueChanged       += (_, __) => UpdateCfgAndPersist(modelId: comboBox1.SelectedValue as string);
        comboBox2.SelectedValueChanged       += (_, __) => UpdateCfgAndPersist(frequencyMinutes: (int)comboBox2.SelectedItem);

        // Initial compute
        ComputeAndShowCost();
    }

    public SettingsWindow() : this(new Configuration())
    {
        if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
            throw new InvalidOperationException("Form1 must be created by DI at runtime");
    }

    private void Form2_Load(object sender, EventArgs e) => Text = "Settings";

    private void button1_Click(object sender, EventArgs e)
    {
        SaveConfigurationToAppData(_cfg);
        Close();
    }

    private void button2_Click(object sender, EventArgs e)
    {
        // Reset to sensible defaults
        comboBox1.SelectedValue  = "meta-llama/Llama-4-Scout-17B-16E-Instruct";
        comboBox2.SelectedItem   = 10;
        // UpdateCfgAndPersist will be invoked by the change events
    }

    // ---- Helpers -------------------------------------------------------------

    private void UpdateCfgAndPersist(string? apiKey = null, string? modelId = null, int? frequencyMinutes = null)
    {
        if (apiKey is not null) _cfg.ApiKey = apiKey;
        if (modelId is not null) _cfg.Model = modelId;
        if (frequencyMinutes is not null) _cfg.Frequency = frequencyMinutes.Value;

        ComputeAndShowCost();
        SaveConfigurationToAppData(_cfg);
    }

    private void ComputeAndShowCost()
    {
        var model = s_models.FirstOrDefault(m => m.Id == _cfg.Model) ?? s_models[0];

        // screenshots/day * avgTokens * (cost per 1,000,000 tokens)
        // Use decimal to avoid integer truncation and for currency formatting.
        var screenshotsPerDay = 24 * 60 / Math.Max(_cfg.Frequency, 1);
        decimal totalCents = screenshotsPerDay
                             * model.AvgTokens
                             * model.CostPerMillionCents
                             / 1_000_000m;

        // Format as USD with 2 decimals
        label5.Text = string.Create(CultureInfo.InvariantCulture, $"${totalCents / 100m:0.00}");
    }

    private static void SaveConfigurationToAppData(Configuration cfg)
    {
        var appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ProcastiNope", "ProcastiNope");

        Directory.CreateDirectory(appDataDir);

        var appDataSettings = Path.Combine(appDataDir, "appsettings.json");
        var wrapper = new { Settings = cfg };

        var json = JsonSerializer.Serialize(wrapper,
            new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(appDataSettings, json);
    }
}
