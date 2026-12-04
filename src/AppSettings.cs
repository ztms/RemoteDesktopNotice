namespace RemoteDesktopNotice
{
    internal static class AppSettings
    {
        internal const BannerPositionMode BannerPosition = BannerPositionMode.BottomCenter;
        internal const string ForceRdpArgument = "--force-rdp";
        internal const string ShutdownBlockReason = "本当にシャットダウンしますか？";
        internal const string TrayBuildTimestampCaption = "built at";
        internal const string TrayBuildTimestampZone = "UTC";
        internal const string TrayStatusTitle = "リモートデスクトップ";
        internal const string TrayStatusNotConnected = "未接続";
        internal const string TrayStatusConnected = "接続中";
        internal const string TrayStatusUnknown = "不明";
        internal const string TrayExitButtonText = "監視を終了する";
        internal const uint StartupTopMostDurationMilliseconds = 2000;
        internal const uint IdleTopMostDelayMilliseconds = 10000;
        internal const int SessionPollIntervalMilliseconds = 2000;
        internal const int InputCheckIntervalMilliseconds = 100;
        internal const int BannerEdgeMarginPixels = 8;
    }
}
