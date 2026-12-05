using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

class TrayPopupForm : Form
{
    const string BuildTimestampResourceName = "BuildTimestamp";

    Label statusValue;
    Font baseFont;
    Font statusValueFont;
    Font timestampFont;

    public event Action ExitClicked;

    public TrayPopupForm()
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
        timestampFont = new Font("Consolas", Math.Max(7.5f, baseFont.Size - 1.5f), FontStyle.Regular);

        var statusTitle = new Label();
        statusTitle.AutoSize = true;
        statusTitle.Text = Setting.Tray.Headline;
        statusTitle.ForeColor = SystemColors.GrayText;
        statusTitle.TextAlign = ContentAlignment.MiddleCenter;
        statusTitle.Anchor = AnchorStyles.None;
        statusTitle.Margin = new Padding(0, 0, 0, 2);

        statusValue = new Label();
        statusValue.AutoSize = true;
        statusValue.Font = statusValueFont;
        statusValue.TextAlign = ContentAlignment.MiddleCenter;
        statusValue.Anchor = AnchorStyles.None;
        statusValue.Margin = new Padding(0, 0, 0, 10);

        var timestampLabel = new Label();
        timestampLabel.AutoSize = true;
        timestampLabel.Font = timestampFont;
        timestampLabel.Text = string.Format(Setting.Tray.BuildTimestampFormat, LoadBuildTimestamp());
        timestampLabel.ForeColor = SystemColors.GrayText;
        timestampLabel.TextAlign = ContentAlignment.MiddleCenter;
        timestampLabel.Anchor = AnchorStyles.None;
        timestampLabel.Margin = new Padding(0, 0, 0, 12);

        var exitButton = new Button();
        exitButton.Text = Setting.Tray.ExitButtonText;
        exitButton.AutoSize = true;
        exitButton.Padding = new Padding(10, 2, 10, 2);
        exitButton.MinimumSize = new Size(100, 28);
        exitButton.Anchor = AnchorStyles.None;
        exitButton.Margin = new Padding(0);
        exitButton.Click += delegate
        {
            Hide();
            Action handler = ExitClicked;
            if (handler != null)
            {
                handler();
            }
        };

        var layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.Padding = new Padding(20, 16, 20, 10);
        layout.AutoSize = true;
        layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        layout.ColumnCount = 1;
        layout.RowCount = 4;
        layout.Controls.Add(statusTitle, 0, 0);
        layout.Controls.Add(statusValue, 0, 1);
        layout.Controls.Add(timestampLabel, 0, 2);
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
        get { return statusValue.Text; }
    }

    public void SetStatus(string text, Color color)
    {
        statusValue.Text = text;
        statusValue.ForeColor = color;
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
            timestampFont.Dispose();
        }
        base.Dispose(disposing);
    }

    static string LoadBuildTimestamp()
    {
        Stream timestampStream = typeof(TrayPopupForm).Assembly.GetManifestResourceStream(BuildTimestampResourceName);

        if (timestampStream == null)
        {
            throw new InvalidDataException("ビルド日時リソースが見つかりません: " + BuildTimestampResourceName);
        }

        using (timestampStream)
        using (var reader = new StreamReader(timestampStream))
        {
            string timestamp = reader.ReadToEnd();
            if (string.IsNullOrWhiteSpace(timestamp))
            {
                throw new InvalidDataException("ビルド日時リソースが空です。");
            }

            return timestamp;
        }
    }
}
