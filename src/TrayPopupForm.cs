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
    RadioButton dark;
    RadioButton light;
    Button exitButton;
    BannerTheme currentTheme = BannerTheme.Dark;
    Color borderColor = Color.FromArgb(190, 190, 190);
    Color statusDarkColor = Setting.WTSSession_Unknown_DarkColor;
    Color statusLightColor = Setting.WTSSession_Unknown_LightColor;
    Font baseFont;
    Font statusFont;
    Font timestampFont;

    public event Action<BannerTheme> ThemeChanged;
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
        statusFont = new Font(baseFont.FontFamily, baseFont.Size + 5f, FontStyle.Bold);
        timestampFont = new Font("Consolas", Math.Max(7.5f, baseFont.Size - 1.5f), FontStyle.Regular);

        headline = new Label();
        headline.AutoSize = true;
        headline.Text = Setting.Tray_Headline;
        headline.TextAlign = ContentAlignment.MiddleCenter;
        headline.Anchor = AnchorStyles.None;
        headline.Margin = new Padding(0, 0, 0, 6);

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

        dark = new RadioButton();
        dark.Text = Setting.Tray_Theme_Dark;
        dark.AutoSize = true;
        dark.Checked = true;
        dark.Margin = new Padding(0, 0, 12, 0);
        dark.CheckedChanged += delegate
        {
            if (dark.Checked)
            {
                ApplyTheme(BannerTheme.Dark);
                Action<BannerTheme> handler = ThemeChanged;
                if (handler != null) handler(BannerTheme.Dark);
            }
        };

        light = new RadioButton();
        light.Text = Setting.Tray_Theme_Light;
        light.AutoSize = true;
        light.Margin = new Padding(0);
        light.CheckedChanged += delegate
        {
            if (light.Checked)
            {
                ApplyTheme(BannerTheme.Light);
                Action<BannerTheme> handler = ThemeChanged;
                if (handler != null) handler(BannerTheme.Light);
            }
        };

        var themePanel = new FlowLayoutPanel();
        themePanel.AutoSize = true;
        themePanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        themePanel.WrapContents = false;
        themePanel.Anchor = AnchorStyles.None;
        themePanel.Margin = new Padding(3, 0, 0, 12);
        themePanel.Controls.Add(dark);
        themePanel.Controls.Add(light);

        exitButton = new Button();
        exitButton.Text = Setting.Tray_ExitButton;
        exitButton.FlatStyle = FlatStyle.Flat;
        exitButton.AutoSize = true;
        exitButton.Padding = new Padding(10, 2, 10, 2);
        exitButton.MinimumSize = new Size(100, 28);
        exitButton.Anchor = AnchorStyles.None;
        exitButton.Margin = new Padding(0);
        exitButton.Click += delegate
        {
            Hide();
            Action handler = ExitClicked;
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
        layout.Controls.Add(themePanel, 0, 2);
        layout.Controls.Add(timestamp, 0, 3);
        layout.Controls.Add(exitButton, 0, 4);
        Controls.Add(layout);

        Deactivate += delegate { Hide(); };
        KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Hide();
        };

        ApplyTheme(BannerTheme.Dark);
    }

    public string StatusText
    {
        get { return status.Text; }
    }

    public void SetTheme(BannerTheme theme)
    {
        dark.Checked = theme == BannerTheme.Dark;
        light.Checked = theme == BannerTheme.Light;
        ApplyTheme(theme);
    }

    void ApplyTheme(BannerTheme theme)
    {
        currentTheme = theme;
        if (theme == BannerTheme.Dark)
        {
            BackColor = Color.FromArgb(38, 38, 38);
            borderColor = Color.FromArgb(72, 72, 72);
            headline.ForeColor = Color.FromArgb(170, 170, 170);
            status.ForeColor = statusDarkColor;
            timestamp.ForeColor = Color.FromArgb(170, 170, 170);
            dark.ForeColor = Color.FromArgb(240, 240, 240);
            light.ForeColor = Color.FromArgb(240, 240, 240);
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
            dark.ForeColor = SystemColors.ControlText;
            light.ForeColor = SystemColors.ControlText;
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
        status.ForeColor = currentTheme == BannerTheme.Dark ? statusDarkColor : statusLightColor;
    }

    public void ShowAtCursor()
    {
        PerformLayout();
        Point cursor = Cursor.Position;
        Rectangle workingArea = Screen.FromPoint(cursor).WorkingArea;

        int x = cursor.X;
        int y = cursor.Y - Height;

        if (x + Width > workingArea.Right) x = workingArea.Right - Width;

        if (x < workingArea.Left) x = workingArea.Left;

        if (y < workingArea.Top) y = workingArea.Top;

        if (y + Height > workingArea.Bottom) y = workingArea.Bottom - Height;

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
