using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class BannerForm : Form
{
    const string ImageResourceName = "BannerImage";

    const int WM_WTSSESSION_CHANGE = 0x02B1;
    const int WM_QUERYENDSESSION = 0x0011;
    const long ENDSESSION_CLOSEAPP = 0x00000001L;
    const long ENDSESSION_LOGOFF = 0x80000000L;
    const int NOTIFY_FOR_THIS_SESSION = 0;

    const int WS_EX_TOOLWINDOW = 0x00000080;
    const int WS_EX_NOACTIVATE = 0x08000000;
    const uint SWP_NOSIZE = 0x0001;
    const uint SWP_NOMOVE = 0x0002;
    const uint SWP_NOACTIVATE = 0x0010;
    static IntPtr HWND_BOTTOM = new IntPtr(1);

    Image image;
    PictureBox box;
    Timer zOrderTimer;
    Func<bool> isTrayPopupVisible;
    uint startupTickCount;
    bool notificationRegistered;
    bool hasReportedInputInfoError;
    bool hasReportedZOrderError;
    bool isAtBottom;

    public event Action<CancelEventArgs> ShutdownOrRestartRequested;
    public event Action WtsSessionChanged;

    public BannerForm(Func<bool> isTrayPopupVisible)
    {
        this.isTrayPopupVisible = isTrayPopupVisible;
        startupTickCount = unchecked((uint)Environment.TickCount);
        image = LoadImage();
        Text = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Firebrick;
        Size = image.Size;

        box = new PictureBox();
        box.Location = Point.Empty;
        box.Size = image.Size;
        box.BackColor = Color.Transparent;
        box.SizeMode = PictureBoxSizeMode.Normal;
        box.Image = image;
        Controls.Add(box);

        CreateHandle();

        zOrderTimer = new Timer();
        zOrderTimer.Interval = Setting.Banner.InputCheckMilliseconds;
        zOrderTimer.Tick += OnZOrderTimerTick;
        zOrderTimer.Start();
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

    public void ShowBanner()
    {
        Position();

        if (!Visible)
        {
            Show();
        }
    }

    public void HideBanner()
    {
        if (Visible)
        {
            Hide();
        }

        if (TopMost)
        {
            TopMost = false;
        }

        isAtBottom = false;
    }

    public void ApplyZOrder(bool topMost)
    {
        if (!Visible)
        {
            if (TopMost)
            {
                TopMost = false;
            }
            isAtBottom = false;
            return;
        }

        if (topMost)
        {
            if (!TopMost)
            {
                TopMost = true;
            }
            isAtBottom = false;
        }
        else if (TopMost || !isAtBottom)
        {
            MoveToBottomOfZOrder();
        }
    }

    public void EnsureAtBottomIfVisible()
    {
        if (Visible && (TopMost || !isAtBottom))
        {
            MoveToBottomOfZOrder();
        }
    }

    public void UpdateZOrder(bool trayPopupVisible)
    {
        if (!Visible)
        {
            ApplyZOrder(false);
            return;
        }

        if (trayPopupVisible)
        {
            return;
        }

        ApplyZOrder(ShouldBeTopMost());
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
            Action handler = WtsSessionChanged;
            if (handler != null)
            {
                handler();
            }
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

    void OnZOrderTimerTick(object sender, EventArgs e)
    {
        UpdateZOrder(isTrayPopupVisible());
    }

    bool ShouldBeTopMost()
    {
        if (IsBootTopMostActive())
        {
            return true;
        }

        var inputInfo = new LASTINPUTINFO();
        inputInfo.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));

        if (!GetLastInputInfo(ref inputInfo))
        {
            if (!hasReportedInputInfoError)
            {
                System.Diagnostics.Trace.WriteLine(new Win32Exception(Marshal.GetLastWin32Error()).Message);
                hasReportedInputInfoError = true;
            }

            return false;
        }

        hasReportedInputInfoError = false;
        uint idleMilliseconds = unchecked((uint)Environment.TickCount - inputInfo.dwTime);
        return idleMilliseconds >= Setting.Banner.IdleTopMostMilliseconds;
    }

    bool IsBootTopMostActive()
    {
        uint elapsedSinceStartup = unchecked((uint)Environment.TickCount - startupTickCount);
        return elapsedSinceStartup < Setting.Banner.BootTopMostMilliseconds;
    }

    void MoveToBottomOfZOrder()
    {
        if (TopMost)
        {
            TopMost = false;
        }

        if (!IsHandleCreated)
        {
            return;
        }

        bool moved = SetWindowPos(Handle, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

        if (!moved)
        {
            if (!hasReportedZOrderError)
            {
                System.Diagnostics.Trace.WriteLine(new Win32Exception(Marshal.GetLastWin32Error()).Message);
                hasReportedZOrderError = true;
            }

            isAtBottom = false;
            return;
        }

        hasReportedZOrderError = false;
        isAtBottom = true;
    }

    void Position()
    {
        Screen screen = Screen.PrimaryScreen;
        if (screen == null)
        {
            screen = Screen.AllScreens[0];
        }

        Rectangle area = screen.WorkingArea;
        int x = area.Left + (area.Width - Width) / 2;
        int y = CalculateTop(Setting.Banner.Position, area, Height);

        Location = new Point(x, y);
    }

    static int CalculateTop(BannerPositionMode position, Rectangle area, int bannerHeight)
    {
        switch (position)
        {
            case BannerPositionMode.BottomCenter:
                return area.Bottom - bannerHeight - Setting.Banner.EdgeMarginPixels;
            case BannerPositionMode.TopCenter:
                return area.Top + Setting.Banner.EdgeMarginPixels;
            case BannerPositionMode.Center:
                return area.Top + (area.Height - bannerHeight) / 2;
            default:
                throw new InvalidOperationException("未対応のバナー表示位置です: " + position);
        }
    }

    static Image LoadImage()
    {
        Stream imageStream = typeof(BannerForm).Assembly.GetManifestResourceStream(ImageResourceName);

        if (imageStream == null)
        {
            throw new InvalidDataException("埋め込み画像リソースが見つかりません: " + ImageResourceName);
        }

        using (imageStream)
        {
            try
            {
                using (Image sourceImage = Image.FromStream(imageStream)) return new Bitmap(sourceImage);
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
            if (zOrderTimer != null)
            {
                zOrderTimer.Stop();
                zOrderTimer.Dispose();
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
