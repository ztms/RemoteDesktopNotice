using System;
using System.Drawing;
using System.Windows.Forms;

namespace RemoteDesktopNotice
{
    internal sealed class TrayIcon : IDisposable
    {
        private readonly Icon trayIconImage;
        private readonly NotifyIcon trayIcon;
        private readonly TrayPopupForm trayPopup;

        public event EventHandler PopupOpening;
        public event EventHandler ExitClicked;

        public TrayIcon(string buildTimestampText)
        {
            trayIconImage = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            trayPopup = new TrayPopupForm(buildTimestampText);
            trayPopup.ExitClicked += delegate
            {
                EventHandler handler = ExitClicked;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            };

            trayIcon = new NotifyIcon();
            trayIcon.Icon = trayIconImage;
            trayIcon.MouseUp += OnTrayIconMouseUp;
            UpdateStatus(RdpSessionState.Unknown);
            trayIcon.Visible = true;
        }

        public bool IsPopupVisible
        {
            get { return trayPopup.Visible; }
        }

        public void UpdateStatus(RdpSessionState state)
        {
            string status;
            switch (state)
            {
                case RdpSessionState.NotRdp:
                case RdpSessionState.Inactive:
                    status = AppSettings.TrayStatusNotConnected;
                    break;
                case RdpSessionState.Active:
                    status = AppSettings.TrayStatusConnected;
                    break;
                default:
                    status = AppSettings.TrayStatusUnknown;
                    break;
            }

            if (trayPopup.StatusText != status)
            {
                trayPopup.StatusText = status;
                trayIcon.Text = AppSettings.TrayStatusTitle + "：" + status;
            }
        }

        private void OnTrayIconMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right && e.Button != MouseButtons.Left)
            {
                return;
            }

            EventHandler openingHandler = PopupOpening;
            if (openingHandler != null)
            {
                openingHandler(this, EventArgs.Empty);
            }

            if (trayPopup.Visible)
            {
                trayPopup.Hide();
            }
            else
            {
                trayPopup.ShowAtCursor();
            }
        }

        public void Dispose()
        {
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayIconImage.Dispose();
            trayPopup.Dispose();
        }
    }
}
