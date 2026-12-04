using System;
using System.Drawing;
using System.Windows.Forms;

namespace RemoteDesktopNotice
{
    internal sealed class TrayPopupForm : Form
    {
        private readonly Label statusValueLabel;
        private readonly Font baseFont;
        private readonly Font statusValueFont;
        private readonly Font buildTimestampFont;

        public event EventHandler ExitClicked;

        public TrayPopupForm(string buildTimestampText)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = SystemColors.Window;
            Padding = new Padding(1);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            KeyPreview = true;

            baseFont = new Font("Yu Gothic UI", Font.Size, FontStyle.Regular);
            Font = baseFont;
            statusValueFont = new Font(baseFont.FontFamily, baseFont.Size + 5f, FontStyle.Bold);
            buildTimestampFont = new Font("Consolas", Math.Max(7.5f, baseFont.Size - 1.5f), FontStyle.Regular);

            Label statusTitleLabel = new Label();
            statusTitleLabel.AutoSize = true;
            statusTitleLabel.Text = Setting.TrayStatusTitle;
            statusTitleLabel.ForeColor = SystemColors.GrayText;
            statusTitleLabel.TextAlign = ContentAlignment.MiddleCenter;
            statusTitleLabel.Anchor = AnchorStyles.None;
            statusTitleLabel.Margin = new Padding(0, 0, 0, 2);

            statusValueLabel = new Label();
            statusValueLabel.AutoSize = true;
            statusValueLabel.Font = statusValueFont;
            statusValueLabel.TextAlign = ContentAlignment.MiddleCenter;
            statusValueLabel.Anchor = AnchorStyles.None;
            statusValueLabel.Margin = new Padding(0, 0, 0, 10);

            Label buildTimestampLabel = new Label();
            buildTimestampLabel.AutoSize = true;
            buildTimestampLabel.Font = buildTimestampFont;
            buildTimestampLabel.Text = buildTimestampText;
            buildTimestampLabel.ForeColor = SystemColors.GrayText;
            buildTimestampLabel.TextAlign = ContentAlignment.MiddleCenter;
            buildTimestampLabel.Anchor = AnchorStyles.None;
            buildTimestampLabel.Margin = new Padding(0, 0, 0, 12);

            Button exitButton = new Button();
            exitButton.Text = Setting.TrayExitButtonText;
            exitButton.AutoSize = true;
            exitButton.Padding = new Padding(10, 2, 10, 2);
            exitButton.MinimumSize = new Size(120, 28);
            exitButton.Anchor = AnchorStyles.None;
            exitButton.Margin = new Padding(0);
            exitButton.Click += delegate
            {
                Hide();
                EventHandler handler = ExitClicked;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            };

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Padding = new Padding(20, 16, 20, 10);
            layout.AutoSize = true;
            layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            layout.ColumnCount = 1;
            layout.RowCount = 4;
            layout.Controls.Add(statusTitleLabel, 0, 0);
            layout.Controls.Add(statusValueLabel, 0, 1);
            layout.Controls.Add(buildTimestampLabel, 0, 2);
            layout.Controls.Add(exitButton, 0, 3);
            Controls.Add(layout);

            Deactivate += delegate { Hide(); };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    Hide();
                }
            };
        }

        public string StatusText
        {
            get { return statusValueLabel.Text; }
        }

        public void SetStatus(TrayStatusDisplay status)
        {
            statusValueLabel.Text = status.Text;
            statusValueLabel.ForeColor = status.Color;
        }

        public void ShowAtCursor()
        {
            PerformLayout();
            Point cursor = Cursor.Position;
            Rectangle workingArea = Screen.FromPoint(cursor).WorkingArea;

            int x = cursor.X;
            int y = cursor.Y - Height;

            if (x + Width > workingArea.Right)
            {
                x = workingArea.Right - Width;
            }

            if (x < workingArea.Left)
            {
                x = workingArea.Left;
            }

            if (y < workingArea.Top)
            {
                y = workingArea.Top;
            }

            if (y + Height > workingArea.Bottom)
            {
                y = workingArea.Bottom - Height;
            }

            Location = new Point(x, y);
            Show();
            Activate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            ControlPaint.DrawBorder(e.Graphics, ClientRectangle, Color.FromArgb(190, 190, 190), ButtonBorderStyle.Solid);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                baseFont.Dispose();
                statusValueFont.Dispose();
                buildTimestampFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
