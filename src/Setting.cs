using System.Drawing;

class Setting
{
    public const BannerPositionMode BannerPosition = BannerPositionMode.BottomCenter;
    public const string ForceRdpArgument = "--force-rdp";
    public const string ShutdownBlockReason = "本当にシャットダウンしますか？";
    public const string TrayBuildTimestampTitle = "built at";
    public const string TrayBuildTimestampZone = "UTC";
    public const string TrayStatusTitle = "リモートデスクトップ接続中\nかどうかを監視しています";
    public const string TrayStatus_NotConnected_Text = "未接続";
    public static Color TrayStatus_NotConnected_Color = SystemColors.GrayText;
    public const string TrayStatus_Connected_Text = "接続中";
    public static Color TrayStatus_Connected_Color = Color.ForestGreen;
    public const string TrayStatus_Unknown_Text = "不明";
    public static Color TrayStatus_Unknown_Color = Color.Firebrick;
    public const string TrayExitButtonText = "終了する";
    public const uint StartupTopMostDurationMilliseconds = 2000;
    public const uint IdleTopMostDelayMilliseconds = 10000;
    public const int SessionPollIntervalMilliseconds = 2000;
    public const int SessionRetryIntervalMilliseconds = 300;
    public const int SessionRetryCountMax = 3;
    public const int InputCheckIntervalMilliseconds = 100;
    public const int BannerEdgeMarginPixels = 8;
}
