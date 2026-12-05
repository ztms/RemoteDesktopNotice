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
        UpdateStatus(TerminalSessionState.Unknown);
        icon.Visible = true;
    }

    public bool IsPopupVisible
    {
        get { return popup.Visible; }
    }

    public void UpdateStatus(TerminalSessionState state)
    {
        string statusText;
        Color statusColor;
        switch (state)
        {
            case TerminalSessionState.NotRemote:
            case TerminalSessionState.InactiveRemote:
                statusText = Setting.Status.NotRemote.Text;
                statusColor = Setting.Status.NotRemote.Color;
                break;
            case TerminalSessionState.ActiveRemote:
                statusText = Setting.Status.ActiveRemote.Text;
                statusColor = Setting.Status.ActiveRemote.Color;
                break;
            default:
                statusText = Setting.Status.Unknown.Text;
                statusColor = Setting.Status.Unknown.Color;
                break;
        }

        if (popup.StatusText != statusText)
        {
            popup.SetStatus(statusText, statusColor);
            icon.Text = Setting.Tray.Headline + "：" + statusText;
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
