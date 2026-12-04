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
            TrayStatusDisplay status;
            switch (state)
            {
                case RdpSessionState.NotRdp:
                case RdpSessionState.Inactive:
                    status = Setting.TrayStatus.NotConnected;
                    break;
                case RdpSessionState.Active:
                    status = Setting.TrayStatus.Connected;
                    break;
                default:
                    status = Setting.TrayStatus.Unknown;
                    break;
            }

            if (trayPopup.StatusText != status.Text)
            {
                trayPopup.SetStatus(status);
                trayIcon.Text = Setting.TrayStatusTitle + "：" + status.Text;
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
