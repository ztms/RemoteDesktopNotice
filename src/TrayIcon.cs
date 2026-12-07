using System;
using System.Drawing;
using System.Windows.Forms;

class TrayIcon : IDisposable
{
    Icon appIcon;
    NotifyIcon icon;
    TrayPopupForm popup;

    public event Action PopupOpening;
    public event Action<BannerTheme> ThemeChanged;
    public event Action ExitClicked;

    public TrayIcon(BannerTheme theme)
    {
        // タスクトレイアイコン(NotifyIcon)の残骸が残る問題を回避するためにtry-catchでラップするらしい。残骸の挙動は未確認。
        try
        {
            appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            popup = new TrayPopupForm();
            popup.ThemeChanged += OnPopupThemeChanged;
            popup.ExitClicked += OnPopupExitClicked;

            icon = new NotifyIcon();
            icon.Icon = appIcon;
            icon.MouseUp += OnIconMouseUp;
            icon.Visible = true;

            UpdateStatus(WTSSessionState.Unknown);
            SetTheme(theme);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    void OnPopupThemeChanged(BannerTheme theme)
    {
        Action<BannerTheme> handler = ThemeChanged;
        if (handler != null) handler(theme);
    }

    void OnPopupExitClicked()
    {
        Action handler = ExitClicked;
        if (handler != null) handler();
    }

    public bool IsPopupVisible
    {
        get { return popup.Visible; }
    }

    public void SetTheme(BannerTheme theme)
    {
        popup.SetTheme(theme);
    }

    public void UpdateStatus(WTSSessionState state)
    {
        string statusText;
        Color statusDarkColor;
        Color statusLightColor;
        switch (state)
        {
            case WTSSessionState.NotRemote:
            case WTSSessionState.InactiveRemote:
                statusText = Setting.WTSSession_NotRemote_Text;
                statusDarkColor = Setting.WTSSession_NotRemote_DarkColor;
                statusLightColor = Setting.WTSSession_NotRemote_LightColor;
                break;
            case WTSSessionState.ActiveRemote:
                statusText = Setting.WTSSession_ActiveRemote_Text;
                statusDarkColor = Setting.WTSSession_ActiveRemote_DarkColor;
                statusLightColor = Setting.WTSSession_ActiveRemote_LightColor;
                break;
            default:
                statusText = Setting.WTSSession_Unknown_Text;
                statusDarkColor = Setting.WTSSession_Unknown_DarkColor;
                statusLightColor = Setting.WTSSession_Unknown_LightColor;
                break;
        }

        if (popup.StatusText != statusText)
        {
            popup.SetStatus(statusText, statusDarkColor, statusLightColor);
            icon.Text = Setting.Tray_Headline + "：" + statusText;
        }
    }

    void OnIconMouseUp(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right && e.Button != MouseButtons.Left) return;

        Action handler = PopupOpening;
        if (handler != null) handler();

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
