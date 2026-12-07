using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

class ApplicationContext : System.Windows.Forms.ApplicationContext
{
    TrayIcon tray;
    BannerForm banner;
    WTSSessionMonitor monitor;
    bool shutdownBlockReasonRegistered;

    public ApplicationContext()
    {
        // タスクトレイアイコン(NotifyIcon)の残骸が残る問題を回避するためにtry-catchでラップするらしい。残骸の挙動は未確認。
        try
        {
            BannerTheme theme = GetDefaultTheme();

            tray = new TrayIcon();
            tray.PopupOpening += OnTrayPopupOpening;
            tray.ThemeChanged += OnTrayThemeChanged;
            tray.ExitClicked += OnTrayExitClicked;

            banner = new BannerForm(tray, theme);
            banner.ShutdownOrRestartRequested += OnShutdownOrRestartRequested;
            banner.WTSSessionChanged += OnWTSSessionChanged;

            tray.SetTheme(theme);

            monitor = new WTSSessionMonitor();
            monitor.StateRefreshed += OnWTSSessionStateRefreshed;
            monitor.RefreshState();
        }
        catch
        {
            if (monitor != null) monitor.Dispose();
            if (banner != null) banner.Dispose();
            if (tray != null) tray.Dispose();
            throw;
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
        monitor.RefreshState();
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

    void OnWTSSessionStateRefreshed(WTSSessionState state)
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
        if (!banner.IsHandleCreated) return;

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
