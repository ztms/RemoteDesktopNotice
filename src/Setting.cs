using System.Drawing;

class Setting
{
    public const string ForceRemoteArg = "--force-remote";
    public const string ShutdownBlockReason = "本当にシャットダウンしますか？";

    public const string Tray_Headline = "リモートデスクトップ接続中\nかどうか監視しています";
    public const string Tray_Theme_Dark = "ダーク";
    public const string Tray_Theme_Light = "ライト";
    public const string Tray_ExitButton = "終了する";
    public const string Tray_BuildTimestamp_Format = "built at\n{0} UTC";

    public const string WTSSession_Unknown_Text = "不明";
    public static Color WTSSession_Unknown_DarkColor = Color.FromArgb(242, 118, 108);
    public static Color WTSSession_Unknown_LightColor = Color.Firebrick;

    public const string WTSSession_NotRemote_Text = "未接続";
    public static Color WTSSession_NotRemote_DarkColor = Color.FromArgb(170, 170, 170);
    public static Color WTSSession_NotRemote_LightColor = SystemColors.GrayText;

    public const string WTSSession_ActiveRemote_Text = "接続中";
    public static Color WTSSession_ActiveRemote_DarkColor = Color.FromArgb(108, 212, 130);
    public static Color WTSSession_ActiveRemote_LightColor = Color.ForestGreen;

    public const int WTSSession_Polling_Milliseconds = 10000;
    public const int UserInput_Polling_Milliseconds = 200;

    public const uint Banner_TopMost_Boot_Milliseconds = 2000;
    public const uint Banner_TopMost_Idle_Milliseconds = 30000;

    public const BannerPosition Banner_Position = BannerPosition.BottomCenter;
    public const int Banner_Margin_Pixels = 8;
}
