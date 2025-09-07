using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ProcastiNope.Utils;
using System.ComponentModel;
using System.Text;
using System.Threading.Tasks.Dataflow;
using System.Diagnostics;
using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace ProcastiNope;

public partial class MainWindow : Form
{
    private readonly Configuration _cfg;
    private readonly ILocalUserStorage? _storage;
    private readonly IServiceProvider? _services;
    private System.Windows.Forms.Timer _timer;
    private NotifyIcon? _trayIcon;
    private ContextMenuStrip? _trayContextMenu;
    public MainWindow(Configuration cfg, IServiceProvider? services=null, ILocalUserStorage? storage=null)
    {
        InitializeComponent();
        this.Text = "ProcastiNope";
        
        // Set the form icon to match the tray icon
        try
        {
            this.Icon = new Icon(Path.Combine(Application.StartupPath, "Assets", "focus.ico"));
        }
        catch
        {
            // Fallback to default icon if file not found
            this.Icon = SystemIcons.Application;
        }
        
        _cfg = cfg;
        if (services != null) _services = services;
        if (storage != null) _storage = storage;
        _timer = new System.Windows.Forms.Timer();
        _timer.Interval = cfg.Frequency * 60 * 1000;
        _timer.Tick += Timer_Tick;
        _timer.Start();
        
        InitializeTrayIcon();
        SetupWindowBehavior();
    }
    private void ComputeStats()
    {
        if (_storage == null) return;
        var path = _storage.GetPath("log.csv");
        var stats = ActivityLogAnalyzer.AnalyzeFromCsv(path);
        productivityChart.UpdateStats(stats);
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_storage != null)
        {
            ComputeStats();
            UpdateProductivityGrid();
        }
        CheckApiKeyConfiguration();
    }
    private async void Timer_Tick(object? sender, EventArgs e)
    {
        await TakeScreenshot();
        UpdateProductivityGrid();
    }
    private async Task TakeScreenshot()
    {
        if (_storage == null) return;
        
        productivityChart.ShowRecalculating();
        using var bmp = ProcastiNope.Utils.ImageUtils.TakeScreenshot();
        var windowTitles = Utils.ExtractAppNames.GetWindowTitles();
        var b64 = ProcastiNope.Utils.ImageUtils.ConvertToBase64Jpg(bmp, quality: 10L);
        
        var now = DateTime.UtcNow;
        var timestamp = now.ToString("yyyyMMdd_HHmmss");
        var screenshotFileName = $"screenshot_{timestamp}.jpg";
        await SaveScreenshotFromBase64(b64, screenshotFileName);
        
        var result = await Utils.TogetherClient.AnalyzeScreenshotAsync(b64, windowTitles, _cfg.ApiKey, _cfg.Model);
        var nowIso = now.ToString("o");
        await _storage.AppendTextAsync("log.csv", $"\n{nowIso},{screenshotFileName},"+result.ToCsv());
        
        ComputeStats();
    }

    private async Task SaveScreenshotFromBase64(string base64Data, string fileName)
    {
        if (_storage == null) return;
        
        try
        {
            var base64String = base64Data.Substring(base64Data.IndexOf(',') + 1);
            var imageBytes = Convert.FromBase64String(base64String);
            
            var screenshotPath = _storage.GetPath(fileName);
            await File.WriteAllBytesAsync(screenshotPath, imageBytes);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save screenshot: {ex.Message}");
        }
    }

    private void UpdateProductivityGrid()
    {
        if (_storage == null) return;

        try
        {
            var logPath = _storage.GetPath("log.csv");
            List<UsageRow> recentEntries;
            
            if (!File.Exists(logPath) || new FileInfo(logPath).Length == 0)
            {
                recentEntries = new List<UsageRow>();
            }
            else
            {
                var rows = ActivityLogAnalyzer.AnalyzeFromCsv(logPath);
                recentEntries = GetRecentLogEntries(logPath, 30);
            }

            productivityGrid.Controls.Clear();

            for (int i = 0; i < 30; i++)
            {
                if (i < recentEntries.Count)
                {
                    var entry = recentEntries[i];
                    var box = CreateProductivityBox(entry, i);
                    productivityGrid.Controls.Add(box);
                }
                else
                {
                    var placeholderBox = CreatePlaceholderBox(i);
                    productivityGrid.Controls.Add(placeholderBox);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to update productivity grid: {ex.Message}");
        }
    }

    private List<UsageRow> GetRecentLogEntries(string csvPath, int count)
    {
        try
        {
            using var reader = new StreamReader(csvPath);
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = false,
                TrimOptions = TrimOptions.Trim,
                IgnoreBlankLines = true,
                BadDataFound = null,
                MissingFieldFound = null,
                DetectColumnCountChanges = false,
            };

            using var csv = new CsvReader(reader, config);
            var rows = new List<UsageRow>();

            while (csv.Read())
            {
                if (!csv.TryGetField(0, out DateTimeOffset time)) continue;
                
                csv.TryGetField(1, out string screenshotFile);
                csv.TryGetField(2, out string program);
                csv.TryGetField(3, out string description);
                csv.TryGetField(4, out string category);
                
                bool productive = false;
                if (csv.TryGetField(5, out string prodRaw))
                    productive = bool.TryParse(prodRaw, out var p) && p;

                rows.Add(new UsageRow
                {
                    Time = time,
                    ScreenshotFile = screenshotFile ?? "",
                    Program = program ?? "",
                    Description = description ?? "",
                    Category = category ?? "",
                    Productive = productive
                });
            }

            return rows.OrderByDescending(r => r.Time).Take(count).ToList();
        }
        catch
        {
            return new List<UsageRow>();
        }
    }

    private Button CreateProductivityBox(UsageRow entry, int index)
    {
        var box = new Button
        {
            Size = new Size(22, 22),
            Margin = new Padding(1, 1, 1, 1),
            BackColor = entry.Productive ? Color.Green : Color.Red,
            FlatStyle = FlatStyle.Flat,
            Text = "",
            Tag = entry,
            TabStop = false
        };

        box.FlatAppearance.BorderSize = 1;
        box.FlatAppearance.BorderColor = Color.DarkGray;
        
        var tooltip = new ToolTip();
        var timeStr = entry.Time.ToString("HH:mm");
        var productivityStr = entry.Productive ? "Productive" : "Not Productive";
        tooltip.SetToolTip(box, $"Screenshot #{index + 1} of 30\n{timeStr} - {productivityStr}\n{entry.Program}\n{entry.Description}\n\nClick to view screenshot");

        box.Click += ProductivityBox_Click;
        return box;
    }

    private Button CreatePlaceholderBox(int index)
    {
        var box = new Button
        {
            Size = new Size(22, 22),
            Margin = new Padding(1, 1, 1, 1),
            BackColor = Color.LightGray,
            FlatStyle = FlatStyle.Flat,
            Text = "",
            Tag = null,
            TabStop = false,
            Enabled = true
        };

        box.FlatAppearance.BorderSize = 1;
        box.FlatAppearance.BorderColor = Color.Gray;
        
        var tooltip = new ToolTip();
        tooltip.SetToolTip(box, $"Screenshot #{index + 1} - Not available\n\nThis grid shows shortcuts to your last 30 screenshots.\n");

        return box;
    }

    private void ProductivityBox_Click(object? sender, EventArgs e)
    {
        if (sender is not Button box || box.Tag is not UsageRow entry) return;
        
        ShowScreenshotDialog(entry);
    }

    private void ShowScreenshotDialog(UsageRow entry)
    {
        try
        {
            var screenshotPath = _storage?.GetPath(entry.ScreenshotFile);
            if (string.IsNullOrEmpty(screenshotPath) || !File.Exists(screenshotPath))
            {
                MessageBox.Show("Screenshot not found.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var dialog = new ScreenshotDialog(screenshotPath, entry);
            dialog.ShowDialog(this);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to show screenshot: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    public MainWindow() : this(new Configuration())
    {
        if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
        {
            throw new InvalidOperationException("Form1 must be created by DI at runtime");
        }
    }
    private async void button1_Click(object sender, EventArgs e)
    {
        await TakeScreenshot();
        UpdateProductivityGrid();
    }
    private void button3_Click(object sender, EventArgs e)
    {
        if (_services == null) return;
        var f2 = _services.GetRequiredService<SettingsWindow>();
        f2.DataCleared += OnDataCleared;
        f2.ShowDialog();
        f2.DataCleared -= OnDataCleared;
        _timer.Interval = _cfg.Frequency * 60 * 1000;
    }
    private void button2_Click(object sender, EventArgs e)
    {
        if (_storage == null) return;
        var path = _storage.GetPath("log.csv");
        OpenLogsFolder();
    }

    private void InitializeTrayIcon()
    {
        _trayIcon = new NotifyIcon();
        _trayIcon.Text = "ProcastiNope";
        _trayIcon.Visible = true;

        _trayIcon.Icon = new Icon(Path.Combine(Application.StartupPath, "Assets", "focus.ico"));

        _trayContextMenu = new ContextMenuStrip();
        
        var openItem = new ToolStripMenuItem("Open");
        openItem.Click += (s, e) => ShowMainWindow();
        _trayContextMenu.Items.Add(openItem);
        
        var screenshotItem = new ToolStripMenuItem("Take Screenshot");
        screenshotItem.Click += async (s, e) => await TakeScreenshotFromTray();
        _trayContextMenu.Items.Add(screenshotItem);
        
        var logsItem = new ToolStripMenuItem("See Logs");
        logsItem.Click += (s, e) => OpenLogsFolder();
        _trayContextMenu.Items.Add(logsItem);
        
        _trayContextMenu.Items.Add(new ToolStripSeparator());
        
        var closeItem = new ToolStripMenuItem("Close");
        closeItem.Click += (s, e) => CloseApplication();
        _trayContextMenu.Items.Add(closeItem);
        
        _trayIcon.ContextMenuStrip = _trayContextMenu;
        _trayIcon.DoubleClick += (s, e) => ShowMainWindow();
    }

    private void SetupWindowBehavior()
    {
        this.FormClosing += MainWindow_FormClosing;
        
        this.WindowState = FormWindowState.Normal;
        this.ShowInTaskbar = true;
        this.Visible = true;
    }

    private void MainWindow_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
        }
    }

    private void ShowMainWindow()
    {
        this.Visible = true;
        this.ShowInTaskbar = true;
        this.WindowState = FormWindowState.Normal;
        this.BringToFront();
        this.Activate();
    }

    private void HideToTray()
    {
        this.Visible = false;
        this.ShowInTaskbar = false;
        this.WindowState = FormWindowState.Minimized;
    }

    private void OpenLogsFolder()
    {
        try
        {
            var logsPath = _storage?.BaseDirectory ?? 
                          Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), 
                                     "ProcastiNope", "ProcastiNope");
            
            if (Directory.Exists(logsPath))
            {
                Process.Start("explorer.exe", logsPath);
            }
            else
            {
                MessageBox.Show($"Logs folder not found: {logsPath}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open logs folder: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task TakeScreenshotFromTray()
    {
        await TakeScreenshot();
        ShowMainWindow();
        UpdateProductivityGrid();
    }

    private void CloseApplication()
    {
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        Application.Exit();
    }

    private void OnDataCleared(object? sender, EventArgs e)
    {
        try
        {
            if (_storage == null) return;
            
            var logPath = _storage.GetPath("log.csv");
            if (!File.Exists(logPath) || new FileInfo(logPath).Length == 0)
            {
                productivityChart.ClearStats();
                productivityGrid.Controls.Clear();
            }
            else
            {
                ComputeStats();
                UpdateProductivityGrid();
            }
        }
        catch
        {
            productivityChart.ClearStats();
            productivityGrid.Controls.Clear();
        }
    }

    private void CheckApiKeyConfiguration()
    {
        if (string.IsNullOrWhiteSpace(_cfg.ApiKey))
        {
            var result = MessageBox.Show(
                "No API key is configured.\n\nTo start using ProcastiNope, you need to configure your Together AI API key in the Settings.\n\nWould you like to open the Settings now?",
                "API Key Required",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);

            if (result == DialogResult.Yes)
            {
                button3_Click(this, EventArgs.Empty);
            }
        }
    }

}
