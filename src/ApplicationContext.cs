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
        tray.ExitClicked += OnTrayExitClicked;

        banner = new BannerForm(tray);
        banner.ShutdownOrRestartRequested += OnShutdownOrRestartRequested;
        banner.WtsSessionChanged += OnWtsSessionChanged;

        monitor = new WTSSessionMonitor();
        monitor.StateUpdated += OnSessionStateUpdated;
        monitor.UpdateState();
    }

    void OnTrayPopupOpening()
    {
        banner.EnsureAtBottomIfVisible();
    }

    void OnTrayExitClicked()
    {
        ExitThread();
    }

    void OnWtsSessionChanged()
    {
        monitor.UpdateState();
    }

    void OnShutdownOrRestartRequested(CancelEventArgs e)
    {
        WTSSessionState state = monitor.GetFreshState();

        if (monitor.StateHasActiveRemote(state))
        {
            UpdateShutdownBlockReason(WTSSessionState.ActiveRemote);
            e.Cancel = true;
            return;
        }

        if (state != WTSSessionState.Unknown)
        {
            UpdateShutdownBlockReason(state);
        }
    }

    void OnSessionStateUpdated(WTSSessionState state)
    {
        tray.UpdateStatus(state);

        if (state == WTSSessionState.Unknown)
        {
            banner.Disappear();
            return;
        }

        UpdateShutdownBlockReason(state);

        if (state == WTSSessionState.ActiveRemote)
        {
            bool wasVisible = banner.Visible;
            banner.Appear();
            if (!wasVisible)
            {
                banner.UpdateZOrder(tray.IsPopupVisible);
            }
        }
        else
        {
            banner.Disappear();
        }
    }

    void UpdateShutdownBlockReason(WTSSessionState state)
    {
        switch (state)
        {
            case WTSSessionState.ActiveRemote:
                if (!shutdownBlockReasonRegistered)
                {
                    shutdownBlockReasonRegistered = ShutdownBlockReasonCreate(banner.Handle, Setting.App.ShutdownBlockReason);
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
