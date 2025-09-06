using ProcastiNope.Models;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace ProcastiNope;

public partial class ProductivityChart : UserControl
{
    private UsageStats? _stats;
    private bool _isRecalculating = false;
    private const int CircleSize = 200;
    private const int CircleMargin = 20;

    public ProductivityChart()
    {
        InitializeComponent();
        SetStyle(ControlStyles.AllPaintingInWmPaint | 
                 ControlStyles.UserPaint | 
                 ControlStyles.DoubleBuffer | 
                 ControlStyles.ResizeRedraw, true);
    }

    private void InitializeComponent()
    {
        this.Size = new Size(400, 370);
        this.BackColor = SystemColors.Control;
    }

    public void UpdateStats(UsageStats stats)
    {
        _stats = stats;
        _isRecalculating = false;
        this.Invalidate(); // Trigger repaint
    }

    public void ShowRecalculating()
    {
        _isRecalculating = true;
        this.Invalidate(); // Trigger repaint
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

        if (_isRecalculating)
        {
            DrawRecalculatingMessage(g);
            return;
        }

        if (_stats == null)
        {
            DrawNoDataMessage(g);
            return;
        }

        DrawCircularChart(g);
        DrawTimeLabels(g);
        DrawTopTimeWasters(g);
    }

    private void DrawRecalculatingMessage(Graphics g)
    {
        var font = new Font("Segoe UI", 16, FontStyle.Bold);
        var brush = new SolidBrush(Color.Gray);
        var text = "Recalculating...";
        
        var size = g.MeasureString(text, font);
        var x = (this.Width - size.Width) / 2;
        var y = (this.Height - size.Height) / 2;
        
        g.DrawString(text, font, brush, x, y);
        
        font.Dispose();
        brush.Dispose();
    }

    private void DrawNoDataMessage(Graphics g)
    {
        var font = new Font("Segoe UI", 12);
        var brush = new SolidBrush(Color.Gray);
        var text = "No data available";
        
        var size = g.MeasureString(text, font);
        var x = (this.Width - size.Width) / 2;
        var y = (this.Height - size.Height) / 2;
        
        g.DrawString(text, font, brush, x, y);
        
        font.Dispose();
        brush.Dispose();
    }

    private void DrawCircularChart(Graphics g)
    {
        // Draw title first
        var titleFont = new Font("Segoe UI", 12, FontStyle.Bold);
        var titleBrush = new SolidBrush(Color.FromArgb(52, 73, 94));
        var titleText = "Last 24 Hours";
        var titleSize = g.MeasureString(titleText, titleFont);
        var titleX = (this.Width - titleSize.Width) / 2;
        var titleY = 5;
        g.DrawString(titleText, titleFont, titleBrush, titleX, titleY);
        titleFont.Dispose();
        titleBrush.Dispose();
        
        var centerX = this.Width / 2;
        var centerY = CircleSize / 2 + CircleMargin + 20; // Add space for title
        var radius = CircleSize / 2;
        
        var rect = new Rectangle(centerX - radius, centerY - radius, CircleSize, CircleSize);
        
        // Calculate angles
        var totalSeconds = _stats!.LastDayFocusTimeInSeconds + _stats.LastDayUnfocusTimeInSeconds;
        if (totalSeconds == 0)
        {
            // Draw empty circle
            using var grayBrush = new SolidBrush(Color.LightGray);
            g.FillEllipse(grayBrush, rect);
            return;
        }
        
        var focusAngle = (float)(_stats.LastDayFocusTimeInSeconds * 360.0 / totalSeconds);
        var unfocusAngle = 360f - focusAngle;
        
        // Draw focused time (green)
        using var focusBrush = new SolidBrush(Color.FromArgb(46, 204, 113)); // Nice green
        g.FillPie(focusBrush, rect, -90, focusAngle);
        
        // Draw unfocused time (red)
        using var unfocusBrush = new SolidBrush(Color.FromArgb(231, 76, 60)); // Nice red
        g.FillPie(unfocusBrush, rect, -90 + focusAngle, unfocusAngle);
        
        // Draw border
        using var borderPen = new Pen(Color.White, 3);
        g.DrawEllipse(borderPen, rect);
        
        // Draw percentage in center
        var focusPercentage = Math.Round(_stats.LastDayFocus * 100, 1);
        var percentText = $"{focusPercentage}%";
        var percentFont = new Font("Segoe UI", 24, FontStyle.Bold);
        var percentBrush = new SolidBrush(Color.FromArgb(52, 73, 94)); // Dark gray
        
        var percentSize = g.MeasureString(percentText, percentFont);
        var percentX = centerX - percentSize.Width / 2;
        var percentY = centerY - percentSize.Height / 2;
        
        g.DrawString(percentText, percentFont, percentBrush, percentX, percentY);
        
        // Draw "Focus" label below percentage
        var labelFont = new Font("Segoe UI", 10);
        var labelText = "Focus";
        var labelSize = g.MeasureString(labelText, labelFont);
        var labelX = centerX - labelSize.Width / 2;
        var labelY = percentY + percentSize.Height - 5;
        
        g.DrawString(labelText, labelFont, percentBrush, labelX, labelY);
        
        percentFont.Dispose();
        percentBrush.Dispose();
        labelFont.Dispose();
    }

    private void DrawTimeLabels(Graphics g)
    {
        if (_stats == null) return;
        
        var y = CircleSize + CircleMargin * 2 + 30; // Add space for title
        var font = new Font("Segoe UI", 11, FontStyle.Bold);
        
        // Focused time
        var focusTime = TimeSpan.FromSeconds(_stats.LastDayFocusTimeInSeconds);
        var focusText = $"Focused: {focusTime.Hours}h {focusTime.Minutes}m";
        var focusBrush = new SolidBrush(Color.FromArgb(46, 204, 113));
        g.DrawString(focusText, font, focusBrush, 20, y);
        
        // Unfocused time
        var unfocusTime = TimeSpan.FromSeconds(_stats.LastDayUnfocusTimeInSeconds);
        var unfocusText = $"Unfocused: {unfocusTime.Hours}h {unfocusTime.Minutes}m";
        var unfocusBrush = new SolidBrush(Color.FromArgb(231, 76, 60));
        var unfocusSize = g.MeasureString(unfocusText, font);
        g.DrawString(unfocusText, font, unfocusBrush, this.Width - unfocusSize.Width - 20, y);
        
        font.Dispose();
        focusBrush.Dispose();
        unfocusBrush.Dispose();
    }

    private void DrawTopTimeWasters(Graphics g)
    {
        if (_stats == null || _stats.TopTimeWasters.Length == 0) return;
        
        var y = CircleSize + CircleMargin * 2 + 60; // Add space for title
        var font = new Font("Segoe UI", 10);
        var brush = new SolidBrush(Color.FromArgb(52, 73, 94));
        
        // Title
        var titleFont = new Font("Segoe UI", 11, FontStyle.Bold);
        g.DrawString("Top Time Wasters:", titleFont, brush, 20, y);
        
        // List time wasters
        for (int i = 0; i < Math.Min(3, _stats.TopTimeWasters.Length); i++)
        {
            var wasterY = y + 25 + (i * 20);
            var wasterText = $"• {_stats.TopTimeWasters[i]}";
            g.DrawString(wasterText, font, brush, 30, wasterY);
        }
        
        font.Dispose();
        titleFont.Dispose();
        brush.Dispose();
    }
}
