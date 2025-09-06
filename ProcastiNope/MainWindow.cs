using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ProcastiNope.Utils;
using System.ComponentModel;
using System.Text;
using System.Threading.Tasks.Dataflow;
using System.Diagnostics;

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
        var result = new StringBuilder();
        result.AppendLine($"Last day: {stats.LastDayFocus*100:F2}%");
        result.AppendLine($"Last week: {stats.LastWeekFocus*100:F2}%");
        result.AppendLine($"Overall: {stats.LifeTimeFocus*100:F2}%");
        if (stats.TopTimeWasters.Length > 0)
        {
            result.AppendLine($"Top time wasters: {string.Join(", ", stats.TopTimeWasters)}");
        }
        if (stats.TopProductivity.Length > 0)
        {
            result.AppendLine($"Top productivity apps: {string.Join(", ", stats.TopProductivity)}");
        }
        var tsFocus = TimeSpan.FromSeconds(stats.LastDayFocusTimeInSeconds);
        result.AppendLine($"Focus time (past 24h): {tsFocus.Hours}h {tsFocus.Minutes}m");
        var tsUnfocus = TimeSpan.FromSeconds(stats.LastDayUnfocusTimeInSeconds);
        result.AppendLine($"Unfocus time (past 24h): {tsUnfocus.Hours}h {tsUnfocus.Minutes}m");
        this.textBox1.Text = result.ToString();
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_storage != null)
        {
            ComputeStats();
        }
    }
    private async void Timer_Tick(object? sender, EventArgs e)
    {
        await TakeScreenshot();
        ComputeStats();
    }
    private async Task TakeScreenshot()
    {
        if (_storage == null) return;
        
        this.textBox1.Text = "Analizando...";
        using var bmp = ProcastiNope.Utils.ImageUtils.TakeScreenshot();
        var windowTitles = Utils.ExtractAppNames.GetWindowTitles();
        var b64 = ProcastiNope.Utils.ImageUtils.ConvertToBase64Jpg(bmp, quality: 10L);
        var result = await Utils.TogetherClient.AnalyzeScreenshotAsync(b64, windowTitles, _cfg.ApiKey, _cfg.Model);
        var now = DateTime.UtcNow.ToString("o");
        await _storage.AppendTextAsync("log.csv", $"\n{now},"+result.ToCsv());
        this.textBox1.Text = result.ToString();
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
    }
    private void button3_Click(object sender, EventArgs e)
    {
        if (_services == null) return;
        var f2 = _services.GetRequiredService<SettingsWindow>();
        f2.ShowDialog();
        _timer.Interval = _cfg.Frequency * 60 * 1000;
    }
    private void button2_Click(object sender, EventArgs e)
    {
        if (_storage == null) return;
        var path = _storage.GetPath("log.csv");
        this.textBox1.Text = path;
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
        
        this.WindowState = FormWindowState.Minimized;
        this.ShowInTaskbar = false;
        this.Visible = false;
    }

    private void MainWindow_FormClosing(object? sender, FormClosingEventArgs e)
    {
        // Only allow closing if we're explicitly shutting down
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

    private void CloseApplication()
    {
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        Application.Exit();
    }

}
