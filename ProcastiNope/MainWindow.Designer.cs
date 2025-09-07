namespace ProcastiNope
{
    partial class MainWindow
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (components != null)
                {
                    components.Dispose();
                }
                _trayIcon?.Dispose();
                _trayContextMenu?.Dispose();
                _timer?.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            button1 = new Button();
            productivityChart = new ProductivityChart();
            button3 = new Button();
            productivityGrid = new FlowLayoutPanel();
            SuspendLayout();
            // 
            // button1
            // 
            button1.Location = new Point(6, 7);
            button1.Margin = new Padding(2);
            button1.Name = "button1";
            button1.Size = new Size(107, 20);
            button1.TabIndex = 0;
            button1.Text = "Take Screenshot";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // productivityChart
            // 
            productivityChart.BackColor = SystemColors.Control;
            productivityChart.Location = new Point(117, 7);
            productivityChart.Name = "productivityChart";
            productivityChart.Size = new Size(471, 286);
            productivityChart.TabIndex = 4;
            // 
            // button3
            // 
            button3.Location = new Point(6, 32);
            button3.Name = "button3";
            button3.Size = new Size(106, 23);
            button3.TabIndex = 8;
            button3.Text = "Settings";
            button3.UseVisualStyleBackColor = true;
            button3.Click += button3_Click;
            // 
            // productivityGrid
            // 
            productivityGrid.FlowDirection = FlowDirection.TopDown;
            productivityGrid.Location = new Point(28, 61);
            productivityGrid.Name = "productivityGrid";
            productivityGrid.Size = new Size(105, 154);
            productivityGrid.TabIndex = 9;
            // 
            // MainWindow
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(600, 252);
            Controls.Add(productivityGrid);
            Controls.Add(button3);
            Controls.Add(productivityChart);
            Controls.Add(button1);
            Margin = new Padding(2);
            Name = "MainWindow";
            Text = "Form1";
            ResumeLayout(false);
        }

        #endregion

        private Button button1;
        private ProductivityChart productivityChart;
        private Button button3;
        private FlowLayoutPanel productivityGrid;
    }
}
