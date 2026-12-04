using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RemoteDesktopNotice
{
    internal sealed class BannerForm : Form
    {
        private const string BannerImageResourceName = "RemoteDesktopNotice.BannerImage";

        private const int WM_WTSSESSION_CHANGE = 0x02B1;
        private const int WM_QUERYENDSESSION = 0x0011;

        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        private readonly Image bannerImage;
        private readonly PictureBox banner;
        private bool hasReportedZOrderError;
        private bool isAtBottom;

        public event CancelEventHandler QueryEndSession;
        public event EventHandler WtsSessionChanged;

        public BannerForm()
        {
            bannerImage = LoadBannerImage();
            Text = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Firebrick;
            Size = bannerImage.Size;

            banner = new PictureBox();
            banner.Location = Point.Empty;
            banner.Size = bannerImage.Size;
            banner.BackColor = Color.Transparent;
            banner.SizeMode = PictureBoxSizeMode.Normal;
            banner.Image = bannerImage;
            Controls.Add(banner);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                cp.ExStyle |= WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public void ShowBanner(bool topMost)
        {
            PositionBanner();

            if (!Visible)
            {
                Show();
            }

            ApplyZOrder(topMost);
        }

        public void HideBanner()
        {
            if (Visible)
            {
                Hide();
            }

            if (TopMost)
            {
                TopMost = false;
            }

            isAtBottom = false;
        }

        public void ApplyZOrder(bool topMost)
        {
            if (!Visible)
            {
                if (TopMost)
                {
                    TopMost = false;
                }
                isAtBottom = false;
                return;
            }

            if (topMost)
            {
                if (!TopMost)
                {
                    TopMost = true;
                }
                isAtBottom = false;
            }
            else if (TopMost || !isAtBottom)
            {
                MoveToBottomOfZOrder();
            }
        }

        public void EnsureAtBottomIfVisible()
        {
            if (Visible && (TopMost || !isAtBottom))
            {
                MoveToBottomOfZOrder();
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_QUERYENDSESSION && m.LParam == IntPtr.Zero)
            {
                CancelEventHandler handler = QueryEndSession;
                if (handler != null)
                {
                    CancelEventArgs args = new CancelEventArgs(false);
                    handler(this, args);
                    if (args.Cancel)
                    {
                        m.Result = IntPtr.Zero;
                        return;
                    }
                }
            }

            if (m.Msg == WM_WTSSESSION_CHANGE)
            {
                EventHandler handler = WtsSessionChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }

            base.WndProc(ref m);
        }

        private void MoveToBottomOfZOrder()
        {
            if (TopMost)
            {
                TopMost = false;
            }

            if (!IsHandleCreated)
            {
                return;
            }

            bool moved = SetWindowPos(Handle, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

            if (!moved)
            {
                if (!hasReportedZOrderError)
                {
                    System.Diagnostics.Trace.WriteLine(new Win32Exception(Marshal.GetLastWin32Error()).Message);
                    hasReportedZOrderError = true;
                }

                isAtBottom = false;
                return;
            }

            hasReportedZOrderError = false;
            isAtBottom = true;
        }

        private void PositionBanner()
        {
            Screen screen = Screen.PrimaryScreen;
            if (screen == null)
            {
                screen = Screen.AllScreens[0];
            }

            Rectangle area = screen.WorkingArea;
            int x = area.Left + (area.Width - Width) / 2;
            int y = CalculateBannerTop(AppSettings.BannerPosition, area, Height);

            Location = new Point(x, y);
        }

        private static int CalculateBannerTop(BannerPositionMode position, Rectangle area, int bannerHeight)
        {
            switch (position)
            {
                case BannerPositionMode.BottomCenter:
                    return area.Bottom - bannerHeight - AppSettings.BannerEdgeMarginPixels;
                case BannerPositionMode.TopCenter:
                    return area.Top + AppSettings.BannerEdgeMarginPixels;
                case BannerPositionMode.Center:
                    return area.Top + (area.Height - bannerHeight) / 2;
                default:
                    throw new InvalidOperationException("未対応のバナー表示位置です: " + position);
            }
        }

        private static Image LoadBannerImage()
        {
            Stream imageStream = typeof(BannerForm).Assembly
                .GetManifestResourceStream(BannerImageResourceName);

            if (imageStream == null)
            {
                throw new InvalidDataException("埋め込み画像リソースが見つかりません: " + BannerImageResourceName);
            }

            using (imageStream)
            {
                try
                {
                    using (Image sourceImage = Image.FromStream(imageStream)) return new Bitmap(sourceImage);
                }
                catch (ArgumentException exception)
                {
                    throw new InvalidDataException("埋め込み画像を読み込めません。", exception);
                }
                catch (OutOfMemoryException exception)
                {
                    throw new InvalidDataException("埋め込み画像を読み込めません。", exception);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                bannerImage.Dispose();
            }

            base.Dispose(disposing);
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(
            IntPtr windowHandle,
            IntPtr windowInsertAfter,
            int x,
            int y,
            int width,
            int height,
            uint flags);
    }
}
