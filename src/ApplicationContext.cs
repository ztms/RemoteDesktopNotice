using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class ApplicationContext : System.Windows.Forms.ApplicationContext
{
    const string BuildTimestampResourceName = "RemoteDesktopNotice.BuildTimestamp";
    const int NOTIFY_FOR_THIS_SESSION = 0;

    bool forceRemote;
    uint startupTickCount;
    BannerForm bannerForm;
    TrayIcon trayIcon;
    Timer pollTimer;
    Timer retryTimer;
    Timer inputTimer;
    bool notificationRegistered;
    bool shutdownBlockReasonRegistered;
    bool hasReportedInputInfoError;
    bool hasSeenRemoteSession;
    int retryCount;
    TerminalSessionState lastKnownState = TerminalSessionState.Unknown;

    public ApplicationContext(bool forceRemote)
    {
        this.forceRemote = forceRemote;
        startupTickCount = unchecked((uint)Environment.TickCount);

        bannerForm = new BannerForm();
        bannerForm.QueryEndSession += OnQueryEndSession;
        bannerForm.WtsSessionChanged += OnWtsSessionChanged;

        trayIcon = new TrayIcon("built at\n" + LoadBuildTimestamp() + " UTC");
        trayIcon.PopupOpening += OnPopupOpening;
        trayIcon.ExitClicked += OnExitClick;

        pollTimer = new Timer();
        pollTimer.Interval = Setting.TerminalSession.PollMilliseconds;
        pollTimer.Tick += OnPollTimerTick;

        retryTimer = new Timer();
        retryTimer.Interval = Setting.TerminalSession.RetryMilliseconds;
        retryTimer.Tick += OnRetryTimerTick;

        inputTimer = new Timer();
        inputTimer.Interval = Setting.Banner.InputCheckMilliseconds;
        inputTimer.Tick += OnInputTimerTick;

        StartMonitoring();
    }

    void StartMonitoring()
    {
        notificationRegistered = WTSRegisterSessionNotification(bannerForm.Handle, NOTIFY_FOR_THIS_SESSION);

        pollTimer.Start();
        inputTimer.Start();
        RefreshDisplay();
    }

    void OnPopupOpening(object sender, EventArgs e)
    {
        bannerForm.EnsureAtBottomIfVisible();
    }

    void OnExitClick(object sender, EventArgs e)
    {
        ExitThread();
    }

    void OnPollTimerTick(object sender, EventArgs e)
    {
        if (!retryTimer.Enabled)
        {
            retryCount = 0;
            RefreshDisplay();
        }
    }

    void OnRetryTimerTick(object sender, EventArgs e)
    {
        retryTimer.Stop();
        RefreshDisplay();
    }

    void OnWtsSessionChanged(object sender, EventArgs e)
    {
        if (!retryTimer.Enabled)
        {
            retryCount = 0;
            RefreshDisplay();
        }
    }

    void OnQueryEndSession(object sender, CancelEventArgs e)
    {
        TerminalSessionState state = GetCurrentTerminalSessionState();

        if (state != TerminalSessionState.Unknown)
        {
            lastKnownState = state;
        }

        bool isActiveRemote =
            state == TerminalSessionState.ActiveRemote ||
            (state == TerminalSessionState.Unknown && lastKnownState == TerminalSessionState.ActiveRemote);

        if (isActiveRemote)
        {
            UpdateShutdownBlockReason(TerminalSessionState.ActiveRemote);
            e.Cancel = true;
            return;
        }

        if (state != TerminalSessionState.Unknown)
        {
            UpdateShutdownBlockReason(state);
        }
    }

    void OnInputTimerTick(object sender, EventArgs e)
    {
        if (!bannerForm.Visible)
        {
            bannerForm.ApplyZOrder(false);
            return;
        }

        if (trayIcon.IsPopupVisible)
        {
            return;
        }

        bannerForm.ApplyZOrder(ShouldBannerBeTopMost());
    }

    bool ShouldBannerBeTopMost()
    {
        if (trayIcon.IsPopupVisible)
        {
            return false;
        }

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

    void RefreshDisplay()
    {
        TerminalSessionState state = GetCurrentTerminalSessionState();

        if (state == TerminalSessionState.ActiveRemote || state == TerminalSessionState.InactiveRemote)
        {
            hasSeenRemoteSession = true;
        }
        else if (state == TerminalSessionState.NotRemote && hasSeenRemoteSession)
        {
            state = TerminalSessionState.InactiveRemote;
        }

        trayIcon.UpdateStatus(state);

        if (state == TerminalSessionState.Unknown)
        {
            if (retryCount < Setting.TerminalSession.RetryCountMax)
            {
                retryCount++;
                retryTimer.Start();
            }

            bannerForm.HideBanner();
            return;
        }

        retryCount = 0;
        retryTimer.Stop();
        lastKnownState = state;
        UpdateShutdownBlockReason(state);

        if (state == TerminalSessionState.ActiveRemote)
        {
            bool wasVisible = bannerForm.Visible;
            bannerForm.ShowBanner();
            if (!wasVisible)
            {
                bannerForm.ApplyZOrder(ShouldBannerBeTopMost());
            }
        }
        else
        {
            bannerForm.HideBanner();
        }
    }

    void UpdateShutdownBlockReason(TerminalSessionState state)
    {
        switch (state)
        {
            case TerminalSessionState.ActiveRemote:
                if (!shutdownBlockReasonRegistered)
                {
                    shutdownBlockReasonRegistered = ShutdownBlockReasonCreate(bannerForm.Handle, Setting.App.ShutdownBlockReason);
                }
                break;
            case TerminalSessionState.InactiveRemote:
            case TerminalSessionState.NotRemote:
                if (shutdownBlockReasonRegistered && ShutdownBlockReasonDestroy(bannerForm.Handle))
                {
                    shutdownBlockReasonRegistered = false;
                }
                break;
        }
    }

    TerminalSessionState GetCurrentTerminalSessionState()
    {
        return forceRemote ? TerminalSessionState.ActiveRemote : TerminalSession.GetState();
    }

    static string LoadBuildTimestamp()
    {
        Stream timestampStream = typeof(ApplicationContext).Assembly.GetManifestResourceStream(BuildTimestampResourceName);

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

    protected override void ExitThreadCore()
    {
        pollTimer.Stop();
        pollTimer.Dispose();
        inputTimer.Stop();
        inputTimer.Dispose();
        retryTimer.Stop();
        retryTimer.Dispose();
        trayIcon.Dispose();

        if (shutdownBlockReasonRegistered && bannerForm.IsHandleCreated)
        {
            ShutdownBlockReasonDestroy(bannerForm.Handle);
        }

        if (notificationRegistered && bannerForm.IsHandleCreated)
        {
            WTSUnRegisterSessionNotification(bannerForm.Handle);
        }

        bannerForm.Dispose();
        base.ExitThreadCore();
    }

    [DllImport("wtsapi32.dll", SetLastError = true)]
    static extern bool WTSRegisterSessionNotification(IntPtr windowHandle, int flags);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    static extern bool WTSUnRegisterSessionNotification(IntPtr windowHandle);

    [StructLayout(LayoutKind.Sequential)]
    struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool GetLastInputInfo(ref LASTINPUTINFO inputInfo);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool ShutdownBlockReasonCreate(IntPtr windowHandle, string reason);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool ShutdownBlockReasonDestroy(IntPtr windowHandle);
}
