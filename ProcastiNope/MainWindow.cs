using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ProcastiNope.Utils;
using System.ComponentModel;
using System.Text;
using System.Threading.Tasks.Dataflow;

namespace ProcastiNope;

public partial class MainWindow : Form
{
    private readonly Configuration _cfg;
    private readonly ILocalUserStorage _storage;
    private readonly IServiceProvider _services;
    private System.Windows.Forms.Timer _timer;
    public MainWindow(Configuration cfg, IServiceProvider services=null, ILocalUserStorage storage=null)
    {
        InitializeComponent();
        this.Text = "ProcastiNope";
        _cfg = cfg;
        if (services != null) _services = services;
        if (storage != null) _storage = storage;
        _timer = new System.Windows.Forms.Timer();
        _timer.Interval = cfg.Frequency * 60 * 1000;
        _timer.Tick += Timer_Tick;
        _timer.Start();
    }
    private void ComputeStats()
    {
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
    protected override async void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_storage != null)
        {
            ComputeStats();
        }
    }
    private async void Timer_Tick(object sender, EventArgs e)
    {
        await TakeScreenshot();
        ComputeStats();
    }
    private async Task TakeScreenshot()
    {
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
        var f2 = _services.GetRequiredService<SettingsWindow>();
        f2.ShowDialog();
        _timer.Interval = _cfg.Frequency * 60 * 1000;
    }
    private async void button2_Click(object sender, EventArgs e)
    {
        var path = _storage.GetPath("log.csv");
        this.textBox1.Text = path;
    }
}
