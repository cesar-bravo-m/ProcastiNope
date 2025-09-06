using ProcastiNope.Utils;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ProcastiNope;

public partial class ScreenshotDialog : Form
{
    private readonly string _screenshotPath;
    private readonly UsageRow _entry;
    private PictureBox _pictureBox = null!;
    private TextBox _descriptionBox = null!;

    public ScreenshotDialog(string screenshotPath, UsageRow entry)
    {
        _screenshotPath = screenshotPath;
        _entry = entry;
        InitializeComponent();
        LoadScreenshot();
        LoadEntryData();
    }

    private void InitializeComponent()
    {
        this.Text = "Screenshot Details";
        this.Size = new Size(1200, 800);
        this.StartPosition = FormStartPosition.CenterParent;
        this.FormBorderStyle = FormBorderStyle.Sizable;
        this.MinimumSize = new Size(800, 600);

        // Create main layout
        var mainPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            Padding = new Padding(10)
        };

        // Set row styles
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 70F)); // Picture row
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 30F)); // Description row

        // Picture box with scroll
        var picturePanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BorderStyle = BorderStyle.FixedSingle
        };

        _pictureBox = new PictureBox
        {
            SizeMode = PictureBoxSizeMode.AutoSize,
            Location = new Point(0, 0)
        };

        picturePanel.Controls.Add(_pictureBox);

        // Description text box
        _descriptionBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 9F),
            BackColor = SystemColors.Control
        };

        // Add controls to main panel
        mainPanel.Controls.Add(picturePanel, 0, 0);
        mainPanel.Controls.Add(_descriptionBox, 0, 1);

        this.Controls.Add(mainPanel);

        // Add close button
        var closeButton = new Button
        {
            Text = "Close",
            Size = new Size(75, 23),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            DialogResult = DialogResult.OK
        };

        closeButton.Location = new Point(this.Width - closeButton.Width - 20, this.Height - closeButton.Height - 50);
        this.Controls.Add(closeButton);
        this.AcceptButton = closeButton;

        // Handle resize to reposition close button
        this.Resize += (s, e) =>
        {
            closeButton.Location = new Point(this.Width - closeButton.Width - 30, this.Height - closeButton.Height - 60);
        };
    }

    private void LoadScreenshot()
    {
        try
        {
            if (File.Exists(_screenshotPath))
            {
                using var fs = new FileStream(_screenshotPath, FileMode.Open, FileAccess.Read);
                _pictureBox.Image = Image.FromStream(fs);
            }
            else
            {
                _pictureBox.Image = null;
                _pictureBox.Text = "Screenshot not found";
            }
        }
        catch (Exception ex)
        {
            _pictureBox.Image = null;
            _pictureBox.Text = $"Error loading screenshot: {ex.Message}";
        }
    }

    private void LoadEntryData()
    {
        var timeStr = _entry.Time.ToString("yyyy-MM-dd HH:mm:ss");
        _descriptionBox.Text = timeStr + " -- " + _entry.Description;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _pictureBox?.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
