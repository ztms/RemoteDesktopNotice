using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class ApplicationContext : System.Windows.Forms.ApplicationContext
{
    const string BuildTimestampResourceName = "RemoteDesktopNotice.BuildTimestamp";

    TrayIcon tray;
    BannerForm banner;
    TerminalSession session;
    bool shutdownBlockReasonRegistered;

    public ApplicationContext(bool forceRemote)
    {
        tray = new TrayIcon("built at\n" + LoadBuildTimestamp() + " UTC");
        tray.PopupOpening += OnTrayPopupOpening;
        tray.ExitClicked += OnTrayExitClicked;

        banner = new BannerForm(delegate { return tray.IsPopupVisible; });
        banner.ShutdownOrRestartRequested += OnShutdownOrRestartRequested;
        banner.WtsSessionChanged += OnWtsSessionChanged;

        session = new TerminalSession(forceRemote);
        session.StateUpdated += OnSessionStateUpdated;
        session.UpdateState();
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
        session.UpdateState();
    }

    void OnShutdownOrRestartRequested(CancelEventArgs e)
    {
        TerminalSessionState state = session.GetCurrentState();

        bool isActiveRemote =
            state == TerminalSessionState.ActiveRemote ||
            (state == TerminalSessionState.Unknown &&
                session.LastKnownState == TerminalSessionState.ActiveRemote);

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

    void OnSessionStateUpdated(TerminalSessionState state)
    {
        tray.UpdateStatus(state);

        if (state == TerminalSessionState.Unknown)
        {
            banner.HideBanner();
            return;
        }

        UpdateShutdownBlockReason(state);

        if (state == TerminalSessionState.ActiveRemote)
        {
            bool wasVisible = banner.Visible;
            banner.ShowBanner();
            if (!wasVisible)
            {
                banner.UpdateZOrder(tray.IsPopupVisible);
            }
        }
        else
        {
            banner.HideBanner();
        }
    }

    void UpdateShutdownBlockReason(TerminalSessionState state)
    {
        switch (state)
        {
            case TerminalSessionState.ActiveRemote:
                if (!shutdownBlockReasonRegistered)
                {
                    shutdownBlockReasonRegistered = ShutdownBlockReasonCreate(banner.Handle, Setting.App.ShutdownBlockReason);
                }
                break;
            case TerminalSessionState.InactiveRemote:
            case TerminalSessionState.NotRemote:
                if (shutdownBlockReasonRegistered && ShutdownBlockReasonDestroy(banner.Handle))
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
        session.Dispose();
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
