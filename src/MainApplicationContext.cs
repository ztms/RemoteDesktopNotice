using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class MainApplicationContext : ApplicationContext
{
    const string BuildTimestampResourceName = "RemoteDesktopNotice.BuildTimestamp";
    const int NOTIFY_FOR_THIS_SESSION = 0;

    bool forceRdp;
    uint startupTickCount;
    BannerForm bannerForm;
    TrayIcon trayIcon;
    Timer pollTimer;
    Timer retryTimer;
    Timer inputTimer;
    bool notificationRegistered;
    bool shutdownBlockReasonRegistered;
    bool hasReportedInputInfoError;
    bool hasSeenRdpSession;
    int retryCount;
    RdpSessionState lastKnownState = RdpSessionState.Unknown;

    public MainApplicationContext(bool forceRdp)
    {
        this.forceRdp = forceRdp;
        startupTickCount = unchecked((uint)Environment.TickCount);

        bannerForm = new BannerForm();
        bannerForm.QueryEndSession += OnQueryEndSession;
        bannerForm.WtsSessionChanged += OnWtsSessionChanged;

        var timestamp = Setting.TrayBuildTimestampTitle + "\n" + LoadBuildTimestamp() + " " + Setting.TrayBuildTimestampZone;
        trayIcon = new TrayIcon(timestamp);
        trayIcon.PopupOpening += OnPopupOpening;
        trayIcon.ExitClicked += OnExitClick;

        pollTimer = new Timer();
        pollTimer.Interval = Setting.SessionPollIntervalMilliseconds;
        pollTimer.Tick += OnPollTimerTick;

        retryTimer = new Timer();
        retryTimer.Interval = RdpSessionMonitor.RetryIntervalMilliseconds;
        retryTimer.Tick += OnRetryTimerTick;

        inputTimer = new Timer();
        inputTimer.Interval = Setting.InputCheckIntervalMilliseconds;
        inputTimer.Tick += OnInputTimerTick;

        StartMonitoring();
    }

    void StartMonitoring()
    {
        notificationRegistered = WTSRegisterSessionNotification(bannerForm.Handle, NOTIFY_FOR_THIS_SESSION);

        pollTimer.Start();
        inputTimer.Start();
        RefreshRdpState();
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
            RefreshRdpState();
        }
    }

    void OnRetryTimerTick(object sender, EventArgs e)
    {
        retryTimer.Stop();
        RefreshRdpState();
    }

    void OnWtsSessionChanged(object sender, EventArgs e)
    {
        if (!retryTimer.Enabled)
        {
            retryCount = 0;
            RefreshRdpState();
        }
    }

    void OnQueryEndSession(object sender, CancelEventArgs e)
    {
        RdpSessionState state = GetCurrentSessionState();

        if (state != RdpSessionState.Unknown)
        {
            lastKnownState = state;
        }

        bool rdpIsActive =
            state == RdpSessionState.Active ||
            (state == RdpSessionState.Unknown && lastKnownState == RdpSessionState.Active);

        if (rdpIsActive)
        {
            UpdateShutdownBlockReason(RdpSessionState.Active);
            e.Cancel = true;
            return;
        }

        if (state != RdpSessionState.Unknown)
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

        if (IsStartupTopMostActive())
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
        return idleMilliseconds >= Setting.IdleTopMostDelayMilliseconds;
    }

    bool IsStartupTopMostActive()
    {
        uint elapsedSinceStartup = unchecked((uint)Environment.TickCount - startupTickCount);
        return elapsedSinceStartup < Setting.StartupTopMostDurationMilliseconds;
    }

    void RefreshRdpState()
    {
        RdpSessionState state = GetCurrentSessionState();

        if (state == RdpSessionState.Active || state == RdpSessionState.Inactive)
        {
            hasSeenRdpSession = true;
        }
        else if (state == RdpSessionState.NotRdp && hasSeenRdpSession)
        {
            state = RdpSessionState.Inactive;
        }

        trayIcon.UpdateStatus(state);

        if (state == RdpSessionState.Unknown)
        {
            if (retryCount < RdpSessionMonitor.MaximumRetryCount)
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

        if (state == RdpSessionState.Active)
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

    void UpdateShutdownBlockReason(RdpSessionState state)
    {
        switch (state)
        {
            case RdpSessionState.Active:
                if (!shutdownBlockReasonRegistered)
                {
                    shutdownBlockReasonRegistered = ShutdownBlockReasonCreate(bannerForm.Handle, Setting.ShutdownBlockReason);
                }
                break;
            case RdpSessionState.Inactive:
            case RdpSessionState.NotRdp:
                if (shutdownBlockReasonRegistered && ShutdownBlockReasonDestroy(bannerForm.Handle))
                {
                    shutdownBlockReasonRegistered = false;
                }
                break;
        }
    }

    RdpSessionState GetCurrentSessionState()
    {
        return forceRdp ? RdpSessionState.Active : RdpSessionMonitor.GetState();
    }

    static string LoadBuildTimestamp()
    {
        Stream timestampStream = typeof(MainApplicationContext).Assembly.GetManifestResourceStream(BuildTimestampResourceName);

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
