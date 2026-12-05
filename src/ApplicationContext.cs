using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class ApplicationContext : System.Windows.Forms.ApplicationContext
{
    const string BuildTimestampResourceName = "RemoteDesktopNotice.BuildTimestamp";

    BannerForm bannerForm;
    TrayIcon trayIcon;
    TerminalSessionMonitor terminalSessionMonitor;
    bool shutdownBlockReasonRegistered;

    public ApplicationContext(bool forceRemote)
    {
        trayIcon = new TrayIcon("built at\n" + LoadBuildTimestamp() + " UTC");
        trayIcon.PopupOpening += OnPopupOpening;
        trayIcon.ExitClicked += OnExitClick;

        bannerForm = new BannerForm();
        bannerForm.QueryEndSession += OnQueryEndSession;
        bannerForm.WtsSessionChanged += OnWtsSessionChanged;
        bannerForm.StartZOrderMonitoring(delegate { return trayIcon.IsPopupVisible; });

        terminalSessionMonitor = new TerminalSessionMonitor(forceRemote);
        terminalSessionMonitor.StateUpdated += OnTerminalSessionStateUpdated;
        terminalSessionMonitor.Start();
    }

    void OnPopupOpening(object sender, EventArgs e)
    {
        bannerForm.EnsureAtBottomIfVisible();
    }

    void OnExitClick(object sender, EventArgs e)
    {
        ExitThread();
    }

    void OnWtsSessionChanged(object sender, EventArgs e)
    {
        terminalSessionMonitor.RefreshNow();
    }

    void OnQueryEndSession(object sender, CancelEventArgs e)
    {
        TerminalSessionState state = terminalSessionMonitor.GetCurrentState();

        bool isActiveRemote =
            state == TerminalSessionState.ActiveRemote ||
            (state == TerminalSessionState.Unknown &&
                terminalSessionMonitor.LastKnownState == TerminalSessionState.ActiveRemote);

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

    void OnTerminalSessionStateUpdated(TerminalSessionState state)
    {
        trayIcon.UpdateStatus(state);

        if (state == TerminalSessionState.Unknown)
        {
            bannerForm.HideBanner();
            return;
        }

        UpdateShutdownBlockReason(state);

        if (state == TerminalSessionState.ActiveRemote)
        {
            bool wasVisible = bannerForm.Visible;
            bannerForm.ShowBanner();
            if (!wasVisible)
            {
                bannerForm.UpdateZOrder(trayIcon.IsPopupVisible);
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
        terminalSessionMonitor.Dispose();
        trayIcon.Dispose();

        if (shutdownBlockReasonRegistered && bannerForm.IsHandleCreated)
        {
            ShutdownBlockReasonDestroy(bannerForm.Handle);
        }

        bannerForm.Dispose();
        base.ExitThreadCore();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool ShutdownBlockReasonCreate(IntPtr windowHandle, string reason);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool ShutdownBlockReasonDestroy(IntPtr windowHandle);
}
