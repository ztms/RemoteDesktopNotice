using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

class BannerForm : Form
{
    const string BannerDarkResource = "BannerDark";
    const string BannerLightResource = "BannerLight";

    const int WM_WTSSESSION_CHANGE = 0x02B1;
    const int WM_QUERYENDSESSION = 0x0011;
    const int NOTIFY_FOR_THIS_SESSION = 0;
    const long ENDSESSION_CLOSEAPP = 0x00000001L;
    const long ENDSESSION_LOGOFF = 0x80000000L;

    const int WS_EX_TOOLWINDOW = 0x00000080;
    const int WS_EX_NOACTIVATE = 0x08000000;
    const uint SWP_NOSIZE = 0x0001;
    const uint SWP_NOMOVE = 0x0002;
    const uint SWP_NOACTIVATE = 0x0010;

    static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
    static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
    static readonly uint LastInputInfoSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));

    Timer timer;
    Image image;
    TrayIcon tray;
    PictureBox box;
    BannerTheme theme;
    uint bootTickCount;
    bool notificationRegistered;
    bool isTopMost;
    bool isBottom;

    public event Action<CancelEventArgs> ShutdownOrRestartRequested;
    public event Action WTSSessionChanged;

    public BannerForm(TrayIcon tray)
    {
        this.tray = tray;
        bootTickCount = unchecked((uint)Environment.TickCount);

        Text = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;

        box = new PictureBox();
        box.Location = Point.Empty;
        box.BackColor = Color.Transparent;
        box.SizeMode = PictureBoxSizeMode.Normal;

        SetTheme(GetDefaultTheme());
        Controls.Add(box);
        CreateHandle();

        timer = new Timer();
        timer.Interval = Setting.UserInput_Polling_Milliseconds;
        timer.Tick += OnTimerTick;

        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW;
            cp.ExStyle |= WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }

    public void Appear()
    {
        Position();

        if (!Visible)
        {
            Show();
            RefreshZOrder();
        }

        if (!timer.Enabled) timer.Start();
    }

    public void Disappear()
    {
        if (timer.Enabled) timer.Stop();

        if (Visible) Hide();

        if (isTopMost) SetTopMost(false);

        isBottom = false;
    }

    public BannerTheme Theme
    {
        get { return theme; }
    }

    public void SetTheme(BannerTheme theme)
    {
        if (image != null && this.theme == theme) return;

        if (image != null) image.Dispose();
        box.Image = image = LoadImage(theme);
        box.Size = Size = image.Size;
        this.theme = theme;
        Position();
    }

    public void ForceTopMost()
    {
        if (Visible)
        {
            SetTopMost(true);
            isBottom = false;
        }
    }

    void RefreshZOrder()
    {
        if (!Visible)
        {
            if (isTopMost) SetTopMost(false);
            isBottom = false;
            return;
        }

        if (ShouldBeTopMost())
        {
            if (!isTopMost) SetTopMost(true);
            isBottom = false;
        }
        else if (isTopMost || !isBottom)
        {
            SetBottom();
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_QUERYENDSESSION)
        {
            if ((m.LParam.ToInt64() & (ENDSESSION_CLOSEAPP | ENDSESSION_LOGOFF)) == 0)
            {
                Action<CancelEventArgs> handler = ShutdownOrRestartRequested;
                if (handler != null)
                {
                    var args = new CancelEventArgs(false);
                    handler(args);
                    if (args.Cancel)
                    {
                        m.Result = IntPtr.Zero;
                        return;
                    }
                }
            }
        }

        if (m.Msg == WM_WTSSESSION_CHANGE)
        {
            Action handler = WTSSessionChanged;
            if (handler != null) handler();
        }

        base.WndProc(ref m);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        notificationRegistered = WTSRegisterSessionNotification(Handle, NOTIFY_FOR_THIS_SESSION);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (notificationRegistered)
        {
            WTSUnRegisterSessionNotification(Handle);
            notificationRegistered = false;
        }

        base.OnHandleDestroyed(e);
    }

    void OnTimerTick(object sender, EventArgs e)
    {
        RefreshZOrder();
    }

    bool ShouldBeTopMost()
    {
        if (IsBootTopMost()) return true;

        if (tray.IsPopupVisible) return true;

        var inputInfo = new LASTINPUTINFO();
        inputInfo.cbSize = LastInputInfoSize;

        if (!GetLastInputInfo(ref inputInfo)) return false;

        uint time = unchecked((uint)Environment.TickCount - inputInfo.dwTime);
        return time >= Setting.Banner_TopMost_Idle_Milliseconds;
    }

    bool IsBootTopMost()
    {
        uint time = unchecked((uint)Environment.TickCount - bootTickCount);
        return time < Setting.Banner_TopMost_Boot_Milliseconds;
    }

    void SetBottom()
    {
        if (isTopMost && !SetTopMost(false))
        {
            isBottom = false;
            return;
        }

        if (!IsHandleCreated) return;

        bool moved = SetWindowPos(Handle, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

        if (!moved)
        {
            isBottom = false;
            return;
        }

        isBottom = true;
    }

    bool SetTopMost(bool value)
    {
        if (!IsHandleCreated) return false;

        IntPtr insertAfter = value ? HWND_TOPMOST : HWND_NOTOPMOST;
        bool moved = SetWindowPos(Handle, insertAfter, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

        if (moved) isTopMost = value;

        return moved;
    }

    void OnDisplaySettingsChanged(object sender, EventArgs e)
    {
        if (IsDisposed || !IsHandleCreated) return;

        if (InvokeRequired)
        {
            BeginInvoke(new Action(RepositionIfVisible));
            return;
        }

        RepositionIfVisible();
    }

    void RepositionIfVisible()
    {
        if (Visible) Position();
    }

    void Position()
    {
        Screen screen = Screen.PrimaryScreen;
        if (screen == null)
        {
            if (Screen.AllScreens.Length == 0) return;
            screen = Screen.AllScreens[0];
        }

        Rectangle area = screen.WorkingArea;
        int x = area.Left + (area.Width - Width) / 2;
        int y = CalculateTop(Setting.Banner_Position, area, Height);

        Location = new Point(x, y);
    }

    static int CalculateTop(BannerPosition position, Rectangle area, int bannerHeight)
    {
        switch (position)
        {
            case BannerPosition.BottomCenter:
                return area.Bottom - bannerHeight - Setting.Banner_Margin_Pixels;
            case BannerPosition.TopCenter:
                return area.Top + Setting.Banner_Margin_Pixels;
            case BannerPosition.Center:
                return area.Top + (area.Height - bannerHeight) / 2;
            default:
                throw new InvalidOperationException("未対応のバナー表示位置です: " + position);
        }
    }

    static BannerTheme GetDefaultTheme()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                if (key != null)
                {
                    object value = key.GetValue("SystemUsesLightTheme");
                    if (value is int && (int)value != 0)
                    {
                        return BannerTheme.Light;
                    }
                }
            }
        }
        catch
        {
        }

        return BannerTheme.Dark;
    }

    static Image LoadImage(BannerTheme theme)
    {
        string resource = theme == BannerTheme.Light ? BannerLightResource : BannerDarkResource;
        Stream stream = typeof(BannerForm).Assembly.GetManifestResourceStream(resource);

        if (stream == null)
        {
            throw new InvalidDataException("埋め込み画像リソースが見つかりません: " + resource);
        }

        using (stream)
        {
            try
            {
                using (Image image = Image.FromStream(stream)) return new Bitmap(image);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("埋め込み画像を読み込めません。", exception);
            }
            catch (OutOfMemoryException exception)
            {
                throw new InvalidDataException("埋め込み画像を読み込めません。", exception);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

            if (timer != null)
            {
                timer.Stop();
                timer.Dispose();
            }

            image.Dispose();
        }

        base.Dispose(disposing);
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(
        IntPtr windowHandle,
        IntPtr windowInsertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [StructLayout(LayoutKind.Sequential)]
    struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool GetLastInputInfo(ref LASTINPUTINFO inputInfo);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    static extern bool WTSRegisterSessionNotification(IntPtr windowHandle, int flags);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    static extern bool WTSUnRegisterSessionNotification(IntPtr windowHandle);
}
