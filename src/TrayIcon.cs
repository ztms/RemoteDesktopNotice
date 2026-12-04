using System;
using System.Drawing;
using System.Windows.Forms;

class TrayIcon : IDisposable
{
    Icon appIcon;
    NotifyIcon icon;
    TrayPopupForm popup;

    public event EventHandler PopupOpening;
    public event EventHandler ExitClicked;

    public TrayIcon(string timestampText)
    {
        appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        popup = new TrayPopupForm(timestampText);
        popup.ExitClicked += delegate
        {
            EventHandler handler = ExitClicked;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        };

        icon = new NotifyIcon();
        icon.Icon = appIcon;
        icon.MouseUp += OnIconMouseUp;
        UpdateStatus(RdpSessionState.Unknown);
        icon.Visible = true;
    }

    public bool IsPopupVisible
    {
        get { return popup.Visible; }
    }

    public void UpdateStatus(RdpSessionState state)
    {
        string statusText;
        Color statusColor;
        switch (state)
        {
            case RdpSessionState.NotRdp:
            case RdpSessionState.Inactive:
                statusText = Setting.TrayStatus_NotConnected_Text;
                statusColor = Setting.TrayStatus_NotConnected_Color;
                break;
            case RdpSessionState.Active:
                statusText = Setting.TrayStatus_Connected_Text;
                statusColor = Setting.TrayStatus_Connected_Color;
                break;
            default:
                statusText = Setting.TrayStatus_Unknown_Text;
                statusColor = Setting.TrayStatus_Unknown_Color;
                break;
        }

        if (popup.StatusText != statusText)
        {
            popup.SetStatus(statusText, statusColor);
            icon.Text = Setting.TrayStatusTitle + "：" + statusText;
        }
    }

    void OnIconMouseUp(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right && e.Button != MouseButtons.Left)
        {
            return;
        }

        EventHandler handler = PopupOpening;
        if (handler != null)
        {
            handler(this, EventArgs.Empty);
        }

        if (popup.Visible)
        {
            popup.Hide();
        }
        else
        {
            popup.ShowAtCursor();
        }
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        appIcon.Dispose();
        popup.Dispose();
    }
}
