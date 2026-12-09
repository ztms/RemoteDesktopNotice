using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

class MainContext : ApplicationContext
{
    TrayIcon tray;
    BannerForm banner;
    WTSSessionMonitor monitor;
    bool shutdownBlockReasonRegistered;

    public MainContext()
    {
        // タスクトレイアイコン(NotifyIcon)の残骸が残る問題を回避するためにtry-catchでラップするらしい。残骸の挙動は未確認。
        try
        {
            var theme = IsSystemUsingLightTheme() ? Theme.Light : Theme.Dark;

            tray = new TrayIcon(theme);
            tray.PopupOpening += OnTrayPopupOpening;
            tray.ThemeChanged += OnTrayThemeChanged;
            tray.ExitClicked += OnTrayExitClicked;

            banner = new BannerForm(tray, theme);
            banner.ShutdownOrRestartRequested += OnShutdownOrRestartRequested;
            banner.WTSSessionChanged += OnWTSSessionChanged;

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

    static bool IsSystemUsingLightTheme()
    {
        try
        {
            var keyName = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            using (var key = Registry.CurrentUser.OpenSubKey(keyName))
            {
                if (key != null)
                {
                    var value = key.GetValue("SystemUsesLightTheme");
                    return value is int && (int)value != 0;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    void OnTrayPopupOpening()
    {
        banner.ForceTopMost();
    }

    void OnTrayThemeChanged(Theme theme)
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
        // 最新の状態を反映（変化があればバナーやブロック理由もイベント経由で更新される）。
        monitor.RefreshState();
        if (monitor.LastKnownState != WTSSessionState.ActiveRemote) return;

        SetShutdownBlockReason(WTSSessionState.ActiveRemote);
        e.Cancel = true;
    }

    void OnWTSSessionStateRefreshed(WTSSessionState state)
    {
        tray.UpdateStatus(state);
        SetShutdownBlockReason(state);

        if (state == WTSSessionState.ActiveRemote)
        {
            banner.Wake();
        }
        else
        {
            banner.Sleep();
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

        if (shutdownBlockReasonRegistered)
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
