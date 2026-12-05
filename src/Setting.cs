using System.Drawing;

class Setting
{
    public class App
    {
        public const string ForceRemote = "--force-remote";
        public const string ShutdownBlockReason = "本当にシャットダウンしますか？";
    }
    public class TerminalSession
    {
        public const int PollMilliseconds = 2000;
        public const int RetryMilliseconds = 500;
        public const int RetryCountMax = 3;
    }
    public class Banner
    {
        public const int InputCheckMilliseconds = 200;
        public const uint BootTopMostMilliseconds = 2000;
        public const uint IdleTopMostMilliseconds = 30000;
        public const int EdgeMarginPixels = 8;
        public const BannerPositionMode Position = BannerPositionMode.BottomCenter;
    }
    public class Tray
    {
        public const string Headline = "リモートデスクトップ接続中\nかどうか監視しています";
        public const string ExitButtonText = "終了する";
    }
    public class Status
    {
        public class Unknown
        {
            public const string Text = "不明";
            public static Color Color = Color.Firebrick;
        }
        public class NotRemote
        {
            public const string Text = "未接続";
            public static Color Color = SystemColors.GrayText;
        }
        public class ActiveRemote
        {
            public const string Text = "接続中";
            public static Color Color = Color.ForestGreen;
        }
    }
}
