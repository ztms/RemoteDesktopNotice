using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RemoteDesktopNotice
{
    internal sealed class MainApplicationContext : ApplicationContext
    {
        private const string BuildTimestampResourceName = "RemoteDesktopNotice.BuildTimestamp";
        private const int NOTIFY_FOR_THIS_SESSION = 0;

        private readonly bool forceRdp;
        private readonly uint startupTickCount;
        private readonly BannerForm bannerForm;
        private readonly TrayIcon trayIcon;
        private readonly Timer pollTimer;
        private readonly Timer retryTimer;
        private readonly Timer inputTimer;
        private bool notificationRegistered;
        private bool shutdownBlockReasonRegistered;
        private bool hasReportedInputInfoError;
        private bool hasSeenRdpSession;
        private int retryCount;
        private RdpSessionState lastKnownState = RdpSessionState.Unknown;

        public MainApplicationContext(bool forceRdp)
        {
            this.forceRdp = forceRdp;
            startupTickCount = unchecked((uint)Environment.TickCount);

            bannerForm = new BannerForm();
            bannerForm.QueryEndSession += OnQueryEndSession;
            bannerForm.WtsSessionChanged += OnWtsSessionChanged;

            string buildTimestampText =
                AppSettings.TrayBuildTimestampCaption + "\n" + LoadBuildTimestamp() + " " + AppSettings.TrayBuildTimestampZone;
            trayIcon = new TrayIcon(buildTimestampText);
            trayIcon.PopupOpening += OnTrayPopupOpening;
            trayIcon.ExitClicked += OnTrayExitClick;

            pollTimer = new Timer();
            pollTimer.Interval = AppSettings.SessionPollIntervalMilliseconds;
            pollTimer.Tick += OnPollTimerTick;

            retryTimer = new Timer();
            retryTimer.Interval = RdpSessionMonitor.RetryIntervalMilliseconds;
            retryTimer.Tick += OnRetryTimerTick;

            inputTimer = new Timer();
            inputTimer.Interval = AppSettings.InputCheckIntervalMilliseconds;
            inputTimer.Tick += OnInputTimerTick;

            StartMonitoring();
        }

        private void StartMonitoring()
        {
            notificationRegistered = WTSRegisterSessionNotification(bannerForm.Handle, NOTIFY_FOR_THIS_SESSION);

            pollTimer.Start();
            inputTimer.Start();
            RefreshRdpState();
        }

        private void OnTrayPopupOpening(object sender, EventArgs e)
        {
            bannerForm.EnsureAtBottomIfVisible();
        }

        private void OnTrayExitClick(object sender, EventArgs e)
        {
            ExitThread();
        }

        private void OnPollTimerTick(object sender, EventArgs e)
        {
            if (!retryTimer.Enabled)
            {
                retryCount = 0;
                RefreshRdpState();
            }
        }

        private void OnRetryTimerTick(object sender, EventArgs e)
        {
            retryTimer.Stop();
            RefreshRdpState();
        }

        private void OnWtsSessionChanged(object sender, EventArgs e)
        {
            if (!retryTimer.Enabled)
            {
                retryCount = 0;
                RefreshRdpState();
            }
        }

        private void OnQueryEndSession(object sender, CancelEventArgs e)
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

        private void OnInputTimerTick(object sender, EventArgs e)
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

        private bool ShouldBannerBeTopMost()
        {
            if (trayIcon.IsPopupVisible)
            {
                return false;
            }

            if (IsStartupTopMostActive())
            {
                return true;
            }

            LASTINPUTINFO lastInputInfo = new LASTINPUTINFO();
            lastInputInfo.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));

            if (!GetLastInputInfo(ref lastInputInfo))
            {
                if (!hasReportedInputInfoError)
                {
                    System.Diagnostics.Trace.WriteLine(new Win32Exception(Marshal.GetLastWin32Error()).Message);
                    hasReportedInputInfoError = true;
                }

                return false;
            }

            hasReportedInputInfoError = false;
            uint idleMilliseconds = unchecked((uint)Environment.TickCount - lastInputInfo.dwTime);
            return idleMilliseconds >= AppSettings.IdleTopMostDelayMilliseconds;
        }

        private bool IsStartupTopMostActive()
        {
            uint elapsedSinceStartup = unchecked((uint)Environment.TickCount - startupTickCount);
            return elapsedSinceStartup < AppSettings.StartupTopMostDurationMilliseconds;
        }

        private void RefreshRdpState()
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

        private void UpdateShutdownBlockReason(RdpSessionState state)
        {
            if (state == RdpSessionState.Active)
            {
                if (!shutdownBlockReasonRegistered)
                {
                    shutdownBlockReasonRegistered = ShutdownBlockReasonCreate(bannerForm.Handle, AppSettings.ShutdownBlockReason);
                }
            }
            else if ((state == RdpSessionState.Inactive || state == RdpSessionState.NotRdp) &&
                     shutdownBlockReasonRegistered && ShutdownBlockReasonDestroy(bannerForm.Handle))
            {
                shutdownBlockReasonRegistered = false;
            }
        }

        private RdpSessionState GetCurrentSessionState()
        {
            return forceRdp ? RdpSessionState.Active : RdpSessionMonitor.GetCurrentSessionState();
        }

        private static string LoadBuildTimestamp()
        {
            Stream timestampStream = typeof(MainApplicationContext).Assembly
                .GetManifestResourceStream(BuildTimestampResourceName);

            if (timestampStream == null)
            {
                throw new InvalidDataException("ビルド日時リソースが見つかりません: " + BuildTimestampResourceName);
            }

            using (timestampStream)
            using (StreamReader reader = new StreamReader(timestampStream))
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
        private static extern bool WTSRegisterSessionNotification(IntPtr windowHandle, int flags);

        [DllImport("wtsapi32.dll", SetLastError = true)]
        private static extern bool WTSUnRegisterSessionNotification(IntPtr windowHandle);

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO lastInputInfo);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool ShutdownBlockReasonCreate(IntPtr windowHandle, string reason);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ShutdownBlockReasonDestroy(IntPtr windowHandle);
    }
}
