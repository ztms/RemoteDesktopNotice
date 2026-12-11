using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

class BannerForm : Form
{
    const string BannerResource = "Banner";

    const int WM_WTSSESSION_CHANGE = 0x02B1;
    const int WM_QUERYENDSESSION = 0x0011;
    const int NOTIFY_FOR_THIS_SESSION = 0;
    const long ENDSESSION_CLOSEAPP = 0x00000001L;
    const long ENDSESSION_LOGOFF = 0x80000000L;

    const int WS_EX_TOOLWINDOW = 0x00000080;
    const int WS_EX_NOACTIVATE = 0x08000000;
    const int WS_EX_LAYERED = 0x00080000;
    const int ULW_ALPHA = 0x00000002;
    const byte AC_SRC_OVER = 0x00;
    const byte AC_SRC_ALPHA = 0x01;
    const uint SWP_NOSIZE = 0x0001;
    const uint SWP_NOMOVE = 0x0002;
    const uint SWP_NOACTIVATE = 0x0010;

    static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    static readonly uint LastInputInfoSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));

    Timer timer;
    Bitmap image;
    TrayIcon tray;
    uint wakeTickCount;
    bool isJustWaked;
    bool notificationRegistered;
    int bannerIndex;
    bool imageDirErrorNotified;
    HashSet<string> imageLoadErrorsNotified = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public event Action<CancelEventArgs> ShutdownOrRestartRequested;
    public event Action WTSSessionChanged;

    public BannerForm(TrayIcon tray)
    {
        this.tray = tray;

        // タイトルとアイコンは、シャットダウン保留時にWindowsが表示するアプリ名・アイコンとして使われる。
        Text = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;

        RefreshImage();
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
            // 画像の透明・半透明部分をデスクトップと合成して表示するため、レイヤードウィンドウにする。
            cp.ExStyle |= WS_EX_LAYERED;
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
        if (Visible) HideBanner();
        isJustWaked = false;
    }

    // レイヤードウィンドウの内容を画像で置き換える。OnPaint は使われない。
    void UpdateLayeredImage()
    {
        var screenDc = GetDC(IntPtr.Zero);
        var memoryDc = CreateCompatibleDC(screenDc);
        var bitmap = image.GetHbitmap(Color.FromArgb(0));
        var oldBitmap = SelectObject(memoryDc, bitmap);
        try
        {
            var location = new POINT(Left, Top);
            var size = new SIZE(image.Width, image.Height);
            var source = new POINT(0, 0);
            var blend = new BLENDFUNCTION();
            blend.BlendOp = AC_SRC_OVER;
            blend.SourceConstantAlpha = 255;
            blend.AlphaFormat = AC_SRC_ALPHA;

            UpdateLayeredWindow(Handle, screenDc, ref location, ref size, memoryDc, ref source, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            SelectObject(memoryDc, oldBitmap);
            DeleteObject(bitmap);
            DeleteDC(memoryDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    void RefreshVisibility()
    {
        // トレイポップアップ表示中はバナーも表示して結びつきを明示する
        if (tray.IsPopupVisible)
        {
            if (!Visible)
            {
                ShowBanner(false);
            }
            return;
        }

        if (!IsJustWaked() && !IsIdleEnough())
        {
            if (Visible) HideBanner();
            return;
        }

        if (!Visible)
        {
            ShowBanner(true);
        }
    }

    void ShowBanner(bool bringToTopMost)
    {
        Position();
        Show();
        UpdateLayeredImage();

        if (bringToTopMost) BringToTopMost();
    }

    void HideBanner()
    {
        Hide();
        RefreshImage();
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
        UpdateLayeredImage();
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
        var y = area.Bottom - Height;

        Location = new Point(x, y);
    }

    void RefreshImage()
    {
        var dir = Path.GetDirectoryName(Application.ExecutablePath);
        var basename = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
        var imageDir = Path.Combine(dir, basename);

        if (Directory.Exists(imageDir))
        {
            var files = new List<string>();
            try
            {
                foreach (var file in Directory.GetFiles(imageDir))
                {
                    var ext = Path.GetExtension(file);
                    if (ext == null) continue;

                    ext = ext.ToLowerInvariant();
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg")
                    {
                        files.Add(file);
                    }
                }
            }
            catch (IOException ex)
            {
                NotifyImageDirectoryError(imageDir, ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                NotifyImageDirectoryError(imageDir, ex);
            }

            if (files.Count > 0)
            {
                var banners = files.ToArray();
                Array.Sort(banners, delegate(string s1, string s2)
                {
                    return StringComparer.OrdinalIgnoreCase.Compare(Path.GetFileName(s1), Path.GetFileName(s2));
                });

                var index = bannerIndex % banners.Length;
                Bitmap newImage = null;
                try
                {
                    using (var source = Image.FromFile(banners[index]))
                    {
                        newImage = new Bitmap(source);
                    }
                }
                catch (ArgumentException ex)
                {
                    NotifyImageLoadError(banners[index], ex);
                }
                catch (IOException ex)
                {
                    NotifyImageLoadError(banners[index], ex);
                }
                catch (UnauthorizedAccessException ex)
                {
                    NotifyImageLoadError(banners[index], ex);
                }
                catch (OutOfMemoryException ex)
                {
                    NotifyImageLoadError(banners[index], ex);
                }
                catch (ExternalException ex)
                {
                    NotifyImageLoadError(banners[index], ex);
                }

                if (newImage != null)
                {
                    var oldImage = image;
                    image = newImage;
                    Size = image.Size;
                    if (oldImage != null) oldImage.Dispose();
                    bannerIndex++;
                    return;
                }
            }
        }

        if (image == null)
        {
            image = LoadImage(BannerResource);
            Size = image.Size;
        }
    }

    void NotifyImageDirectoryError(string directory, Exception ex)
    {
        if (imageDirErrorNotified) return;
        imageDirErrorNotified = true;

        var message = "バナー画像フォルダを読み込めませんでした。\n\n" + directory + "\n\n" + ex.Message;
        MessageBox.Show(this, message, "バナー画像フォルダの読み込みエラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    void NotifyImageLoadError(string file, Exception ex)
    {
        if (!imageLoadErrorsNotified.Add(file)) return;

        var message = "バナー画像を読み込めませんでした。\n\n" + file + "\n\n" + ex.Message;
        MessageBox.Show(this, message, "バナー画像の読み込みエラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    static Bitmap LoadImage(string resource)
    {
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
            catch (ArgumentException ex)
            {
                throw new InvalidDataException("埋め込み画像を読み込めません。", ex);
            }
            catch (OutOfMemoryException ex)
            {
                throw new InvalidDataException("埋め込み画像を読み込めません。", ex);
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
        if (disposing && icon != null) icon.Dispose();
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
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

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool GetLastInputInfo(ref LASTINPUTINFO inputInfo);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wtsapi32.dll", SetLastError = true)]
    static extern bool WTSRegisterSessionNotification(IntPtr windowHandle, int flags);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("wtsapi32.dll", SetLastError = true)]
    static extern bool WTSUnRegisterSessionNotification(IntPtr windowHandle);

    [StructLayout(LayoutKind.Sequential)]
    struct POINT
    {
        public int x;
        public int y;
        public POINT(int x, int y) { this.x = x; this.y = y; }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct SIZE
    {
        public int cx;
        public int cy;
        public SIZE(int cx, int cy) { this.cx = cx; this.cy = cy; }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct BLENDFUNCTION
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(
        IntPtr windowHandle,
        IntPtr destinationDc,
        ref POINT destinationPoint,
        ref SIZE size,
        IntPtr sourceDc,
        ref POINT sourcePoint,
        int colorKey,
        ref BLENDFUNCTION blend,
        int flags);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll")]
    static extern IntPtr GetDC(IntPtr windowHandle);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll")]
    static extern int ReleaseDC(IntPtr windowHandle, IntPtr dc);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr gdiObject);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr gdiObject);
}
