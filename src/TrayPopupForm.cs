using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

class TrayPopupForm : Form
{
    const string BuildTimestampResourceName = "BuildTimestamp";

    Label headline;
    Label status;
    Label timestamp;
    CheckBox darkTheme;
    Button exitButton;
    Color borderColor = Color.FromArgb(190, 190, 190);
    Color statusDarkColor = Setting.WTSSession_Unknown_DarkColor;
    Color statusLightColor = Setting.WTSSession_Unknown_LightColor;
    Font baseFont;
    Font statusFont;
    Font timestampFont;
    int deactivatedTickCount = Environment.TickCount - Setting.Tray_ReopenGuard_Milliseconds;

    public event Action<Theme> ThemeChanged;
    public event Action ExitClicked;

    public TrayPopupForm()
    {
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = SystemColors.Window;
        Padding = new Padding(1);
        ShowInTaskbar = false;
        KeyPreview = true;
        AutoSize = true;
        TopMost = true;

        Font = baseFont = new Font("Yu Gothic UI", Font.Size, FontStyle.Regular);
        statusFont = new Font(baseFont.FontFamily, baseFont.Size + 5f, FontStyle.Bold);
        timestampFont = new Font("Consolas", Math.Max(7.5f, baseFont.Size - 1.5f), FontStyle.Regular);

        headline = new Label();
        headline.AutoSize = true;
        headline.Text = Setting.Tray_Headline;
        headline.TextAlign = ContentAlignment.MiddleCenter;
        headline.Anchor = AnchorStyles.None;
        headline.Margin = new Padding(0, 0, 0, 8);

        status = new Label();
        status.AutoSize = true;
        status.Font = statusFont;
        status.TextAlign = ContentAlignment.MiddleCenter;
        status.Anchor = AnchorStyles.None;
        status.Margin = new Padding(0, 0, 0, 10);

        timestamp = new Label();
        timestamp.AutoSize = true;
        timestamp.Font = timestampFont;
        timestamp.Text = string.Format(Setting.Tray_BuildTimestamp_Format, LoadBuildTimestamp());
        timestamp.TextAlign = ContentAlignment.MiddleCenter;
        timestamp.Anchor = AnchorStyles.None;
        timestamp.Margin = new Padding(0, 0, 0, 12);

        darkTheme = new CheckBox();
        darkTheme.Text = Setting.Tray_DarkTheme;
        darkTheme.AutoSize = true;
        darkTheme.Anchor = AnchorStyles.None;
        darkTheme.Margin = new Padding(0, 0, 0, 12);
        darkTheme.Click += delegate
        {
            var theme = darkTheme.Checked ? Theme.Dark : Theme.Light;
            ApplyTheme(theme);
            var handler = ThemeChanged;
            if (handler != null) handler(theme);
        };

        exitButton = new Button();
        exitButton.Text = Setting.Tray_ExitButton;
        exitButton.FlatStyle = FlatStyle.Flat;
        exitButton.AutoSize = true;
        exitButton.Padding = new Padding(9, 1, 9, 1);
        exitButton.MinimumSize = new Size(80, 26);
        exitButton.Anchor = AnchorStyles.None;
        exitButton.Margin = new Padding(0);
        exitButton.Click += delegate
        {
            Hide();
            var handler = ExitClicked;
            if (handler != null) handler();
        };

        var layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.Padding = new Padding(20, 16, 20, 10);
        layout.AutoSize = true;
        layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        layout.ColumnCount = 1;
        layout.RowCount = 5;
        layout.Controls.Add(headline, 0, 0);
        layout.Controls.Add(status, 0, 1);
        layout.Controls.Add(darkTheme, 0, 2);
        layout.Controls.Add(timestamp, 0, 3);
        layout.Controls.Add(exitButton, 0, 4);
        Controls.Add(layout);

        Deactivate += delegate
        {
            deactivatedTickCount = Environment.TickCount;
            Hide();
        };
        KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Hide();
        };
    }

    public bool IsJustDeactivated()
    {
        return unchecked(Environment.TickCount - deactivatedTickCount) < Setting.Tray_ReopenGuard_Milliseconds;
    }

    public string StatusText
    {
        get { return status.Text; }
    }

    public void SetTheme(Theme theme)
    {
        darkTheme.Checked = theme == Theme.Dark;
        ApplyTheme(theme);
    }

    void ApplyTheme(Theme theme)
    {
        if (theme == Theme.Dark)
        {
            BackColor = Color.FromArgb(38, 38, 38);
            borderColor = Color.FromArgb(72, 72, 72);
            headline.ForeColor = Color.FromArgb(170, 170, 170);
            status.ForeColor = statusDarkColor;
            timestamp.ForeColor = Color.FromArgb(170, 170, 170);
            darkTheme.ForeColor = Color.FromArgb(240, 240, 240);
            exitButton.BackColor = Color.FromArgb(52, 52, 52);
            exitButton.ForeColor = Color.FromArgb(240, 240, 240);
            exitButton.FlatAppearance.BorderColor = Color.FromArgb(85, 85, 85);
            exitButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(68, 68, 68);
            exitButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(42, 42, 42);
        }
        else
        {
            BackColor = SystemColors.Window;
            borderColor = Color.FromArgb(190, 190, 190);
            headline.ForeColor = SystemColors.GrayText;
            status.ForeColor = statusLightColor;
            timestamp.ForeColor = SystemColors.GrayText;
            darkTheme.ForeColor = SystemColors.ControlText;
            exitButton.BackColor = Color.FromArgb(240, 240, 240);
            exitButton.ForeColor = SystemColors.ControlText;
            exitButton.FlatAppearance.BorderColor = Color.FromArgb(190, 190, 190);
            exitButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(225, 225, 225);
            exitButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(210, 210, 210);
        }

        Invalidate();
    }

    public void SetStatus(string text, Color darkColor, Color lightColor)
    {
        status.Text = text;
        statusDarkColor = darkColor;
        statusLightColor = lightColor;
        status.ForeColor = darkTheme.Checked ? statusDarkColor : statusLightColor;
    }

    public void ShowAtCursor()
    {
        PerformLayout();
        var cursor = Cursor.Position;
        var area = Screen.FromPoint(cursor).WorkingArea;

        var spaceRight = area.Right - cursor.X;
        var spaceLeft = cursor.X - area.Left;
        var x = spaceRight >= spaceLeft ? cursor.X : cursor.X - Width;

        var spaceBottom = area.Bottom - cursor.Y;
        var spaceTop = cursor.Y - area.Top;
        var y = spaceBottom >= spaceTop ? cursor.Y : cursor.Y - Height;

        if (x + Width > area.Right) x = area.Right - Width;
        if (x < area.Left) x = area.Left;
        if (y < area.Top) y = area.Top;
        if (y + Height > area.Bottom) y = area.Bottom - Height;

        Location = new Point(x, y);
        Show();
        Activate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        ControlPaint.DrawBorder(e.Graphics, ClientRectangle, borderColor, ButtonBorderStyle.Solid);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            baseFont.Dispose();
            statusFont.Dispose();
            timestampFont.Dispose();
        }
        base.Dispose(disposing);
    }

    static string LoadBuildTimestamp()
    {
        var stream = typeof(TrayPopupForm).Assembly.GetManifestResourceStream(BuildTimestampResourceName);
        if (stream == null)
        {
            throw new InvalidDataException("ビルド日時リソースが見つかりません: " + BuildTimestampResourceName);
        }

        using (stream)
        using (var reader = new StreamReader(stream))
        {
            var timestamp = reader.ReadToEnd();
            if (string.IsNullOrWhiteSpace(timestamp))
            {
                throw new InvalidDataException("ビルド日時リソースが空です。");
            }

            return timestamp;
        }
    }
}
