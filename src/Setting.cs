using System.Drawing;

namespace RemoteDesktopNotice
{
    internal static class Setting
    {
        internal const BannerPositionMode BannerPosition = BannerPositionMode.BottomCenter;
        internal const string ForceRdpArgument = "--force-rdp";
        internal const string ShutdownBlockReason = "本当にシャットダウンしますか？";
        internal const string TrayBuildTimestampTitle = "built at";
        internal const string TrayBuildTimestampZone = "UTC";
        internal const string TrayStatusTitle = "リモートデスクトップ";
        internal static class TrayStatus
        {
            internal static readonly TrayStatusDisplay NotConnected = new TrayStatusDisplay("未接続", SystemColors.GrayText);
            internal static readonly TrayStatusDisplay Connected = new TrayStatusDisplay("接続中", Color.ForestGreen);
            internal static readonly TrayStatusDisplay Unknown = new TrayStatusDisplay("不明", Color.Firebrick);
        }
        internal const string TrayExitButtonText = "監視を終了する";
        internal const uint StartupTopMostDurationMilliseconds = 2000;
        internal const uint IdleTopMostDelayMilliseconds = 10000;
        internal const int SessionPollIntervalMilliseconds = 2000;
        internal const int InputCheckIntervalMilliseconds = 100;
        internal const int BannerEdgeMarginPixels = 8;
    }

    internal sealed class TrayStatusDisplay
    {
        internal readonly string Text;
        internal readonly Color Color;

        internal TrayStatusDisplay(string text, Color color)
        {
            Text = text;
            Color = color;
        }
    }
}
