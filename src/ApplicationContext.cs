using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class ApplicationContext : System.Windows.Forms.ApplicationContext
{
    TrayIcon tray;
    BannerForm banner;
    WTSSessionMonitor monitor;
    bool shutdownBlockReasonRegistered;

    public ApplicationContext()
    {
        tray = new TrayIcon();
        tray.PopupOpening += OnTrayPopupOpening;
        tray.ThemeChanged += OnTrayThemeChanged;
        tray.ExitClicked += OnTrayExitClicked;

        banner = new BannerForm(tray);
        banner.ShutdownOrRestartRequested += OnShutdownOrRestartRequested;
        banner.WTSSessionChanged += OnWTSSessionChanged;

        monitor = new WTSSessionMonitor();
        monitor.StateUpdated += OnWTSSessionStateUpdated;
        monitor.UpdateState();
    }

    void OnTrayPopupOpening()
    {
        banner.ForceTopMost();
    }

    void OnTrayThemeChanged(BannerTheme theme)
    {
        banner.SetTheme(theme);
    }

    void OnTrayExitClicked()
    {
        ExitThread();
    }

    void OnWTSSessionChanged()
    {
        monitor.UpdateState();
    }

    void OnShutdownOrRestartRequested(CancelEventArgs e)
    {
        WTSSessionState state = monitor.GetFreshState();

        if (monitor.StateHasActiveRemote(state))
        {
            SetShutdownBlockReason(WTSSessionState.ActiveRemote);
            e.Cancel = true;
            return;
        }

        if (state != WTSSessionState.Unknown)
        {
            SetShutdownBlockReason(state);
        }
    }

    void OnWTSSessionStateUpdated(WTSSessionState state)
    {
        tray.UpdateStatus(state);

        if (state == WTSSessionState.Unknown)
        {
            banner.Disappear();
            return;
        }

        SetShutdownBlockReason(state);

        if (state == WTSSessionState.ActiveRemote)
        {
            banner.Appear();
        }
        else
        {
            banner.Disappear();
        }
    }

    void SetShutdownBlockReason(WTSSessionState state)
    {
        switch (state)
        {
            case WTSSessionState.ActiveRemote:
                if (!shutdownBlockReasonRegistered)
                {
                    shutdownBlockReasonRegistered = ShutdownBlockReasonCreate(banner.Handle, Setting.ShutdownBlockReason);
                }
                break;
            case WTSSessionState.InactiveRemote:
            case WTSSessionState.NotRemote:
                if (shutdownBlockReasonRegistered && ShutdownBlockReasonDestroy(banner.Handle))
                {
                    shutdownBlockReasonRegistered = false;
                }
                break;
        }
    }

    protected override void ExitThreadCore()
    {
        monitor.Dispose();
        tray.Dispose();

        if (shutdownBlockReasonRegistered && banner.IsHandleCreated)
        {
            ShutdownBlockReasonDestroy(banner.Handle);
        }

        banner.Dispose();
        base.ExitThreadCore();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool ShutdownBlockReasonCreate(IntPtr windowHandle, string reason);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool ShutdownBlockReasonDestroy(IntPtr windowHandle);
}
