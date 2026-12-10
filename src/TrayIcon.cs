using System;
using System.Drawing;
using System.Windows.Forms;

class TrayIcon : IDisposable
{
    Icon appIcon;
    NotifyIcon icon;
    TrayPopupForm popup;

    public event Action PopupOpening;
    public event Action ExitClicked;

    public TrayIcon()
    {
        // タスクトレイアイコン(NotifyIcon)の残骸が残る問題を回避するためにtry-catchでラップするらしい。残骸の挙動は未確認。
        try
        {
            appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            popup = new TrayPopupForm();
            popup.ExitClicked += OnPopupExitClicked;

            icon = new NotifyIcon();
            icon.Icon = appIcon;
            icon.MouseUp += OnIconMouseUp;
            icon.Visible = true;

            UpdateStatus(WTSSessionState.Unknown);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    void OnPopupExitClicked()
    {
        var handler = ExitClicked;
        if (handler != null) handler();
    }

    public bool IsPopupVisible
    {
        get { return popup.Visible; }
    }

    public void UpdateStatus(WTSSessionState state)
    {
        string statusText;
        Color statusColor;
        switch (state)
        {
            case WTSSessionState.NotRemote:
            case WTSSessionState.InactiveRemote:
                statusText = Setting.WTSSession_NotRemote_Text;
                statusColor = Setting.WTSSession_NotRemote_Color;
                break;
            case WTSSessionState.ActiveRemote:
                statusText = Setting.WTSSession_ActiveRemote_Text;
                statusColor = Setting.WTSSession_ActiveRemote_Color;
                break;
            default:
                statusText = Setting.WTSSession_Unknown_Text;
                statusColor = Setting.WTSSession_Unknown_Color;
                break;
        }

        if (popup.StatusText != statusText)
        {
            popup.SetStatus(statusText, statusColor);
            icon.Text = Setting.Tray_Headline + "：" + statusText;
        }
    }

    void OnIconMouseUp(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right && e.Button != MouseButtons.Left) return;

        if (popup.Visible)
        {
            popup.Hide();
            return;
        }

        // アイコンのクリックでポップアップが非アクティブになり閉じた直後なら、開き直さない。
        if (popup.IsJustDeactivated()) return;

        var handler = PopupOpening;
        if (handler != null) handler();

        popup.ShowAtCursor();
    }

    public void Dispose()
    {
        if (icon != null)
        {
            icon.Visible = false;
            icon.Dispose();
        }
        if (appIcon != null)
        {
            appIcon.Dispose();
        }
        if (popup != null)
        {
            popup.Dispose();
        }
    }
}
