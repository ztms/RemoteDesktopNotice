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
    static readonly uint LastInputInfoSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));

    Timer timer;
    Image image;
    TrayIcon tray;
    PictureBox box;
    uint wakeTickCount;
    bool isJustWaked;
    bool notificationRegistered;

    public event Action<CancelEventArgs> ShutdownOrRestartRequested;
    public event Action WTSSessionChanged;

    public BannerForm(TrayIcon tray, Theme theme)
    {
        this.tray = tray;

        // タイトルとアイコンは、シャットダウン保留時にWindowsが表示するアプリ名・アイコンとして使われる。
        Text = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;

        box = new PictureBox();
        box.Location = Point.Empty;
        box.BackColor = Color.Transparent;
        box.SizeMode = PictureBoxSizeMode.Normal;

        SetTheme(theme);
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
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW;
            cp.ExStyle |= WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }

    // 接続中になったときに呼ばれる。
    public void Wake()
    {
        wakeTickCount = unchecked((uint)Environment.TickCount);
        isJustWaked = true;
        RefreshVisibility();
        if (!timer.Enabled) timer.Start();
    }

    public void Sleep()
    {
        if (timer.Enabled) timer.Stop();
        if (Visible) Hide();
        isJustWaked = false;
    }

    public void SetTheme(Theme theme)
    {
        var oldImage = image;
        box.Image = image = LoadImage(theme);
        box.Size = Size = image.Size;
        if (oldImage != null) oldImage.Dispose();
        if (Visible) Position();
    }

    public void ForceTopMost()
    {
        if (Visible) BringToTopMost();
    }

    void RefreshVisibility()
    {
        if (!tray.IsPopupVisible && !IsJustWaked() && !IsIdleEnough())
        {
            if (Visible) Hide();
            return;
        }

        if (!Visible)
        {
            Position();
            Show();
            BringToTopMost();
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_QUERYENDSESSION)
        {
            if ((m.LParam.ToInt64() & (ENDSESSION_CLOSEAPP | ENDSESSION_LOGOFF)) == 0)
            {
                var handler = ShutdownOrRestartRequested;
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
            var handler = WTSSessionChanged;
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
        RefreshVisibility();
    }

    bool IsIdleEnough()
    {
        var info = new LASTINPUTINFO();
        info.cbSize = LastInputInfoSize;

        if (!GetLastInputInfo(ref info)) return false;

        var time = unchecked((uint)Environment.TickCount - info.dwTime);
        return time >= Setting.Banner_Show_Idle_Milliseconds;
    }

    // 期限切れでフラグを下ろすため、TickCount が一周しても再び真になることはない。
    bool IsJustWaked()
    {
        if (!isJustWaked) return false;

        var time = unchecked((uint)Environment.TickCount - wakeTickCount);
        if (time < Setting.Banner_Show_Wake_Milliseconds) return true;

        isJustWaked = false;
        return false;
    }

    // 非表示中は最前面である必要がないため、表示時にだけ最前面へ移動する。
    void BringToTopMost()
    {
        SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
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

    // 非表示中は次回表示時に位置を計算するため不要。
    void RepositionIfVisible()
    {
        if (Visible) Position();
    }

    void Position()
    {
        var screen = Screen.PrimaryScreen;
        if (screen == null)
        {
            if (Screen.AllScreens.Length == 0) return;
            screen = Screen.AllScreens[0];
        }

        var area = screen.WorkingArea;
        var x = area.Left + (area.Width - Width) / 2;
        var y = CalculateTop(Setting.Banner_Position, area, Height);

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

    static Image LoadImage(Theme theme)
    {
        var resource = theme == Theme.Light ? BannerLightResource : BannerDarkResource;
        var stream = typeof(BannerForm).Assembly.GetManifestResourceStream(resource);

        if (stream == null)
        {
            throw new InvalidDataException("埋め込み画像リソースが見つかりません: " + resource);
        }

        using (stream)
        {
            try
            {
                using (var image = Image.FromStream(stream)) return new Bitmap(image);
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
        var icon = Icon;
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

        // ウィンドウ破棄後に解放する。
        if (disposing) icon.Dispose();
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
