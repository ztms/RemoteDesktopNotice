using System;
using System.IO;
using System.Windows.Forms;

namespace RemoteDesktopNotice
{
    internal static class Program
    {
        private const string SingleInstanceMutexName = @"Local\RemoteDesktopNotice";

        [STAThread]
        private static void Main(string[] args)
        {
            bool forceRdp =
                args.Length == 1 &&
                string.Equals(args[0], AppSettings.ForceRdpArgument, StringComparison.OrdinalIgnoreCase);

            if (args.Length > 0 && !forceRdp)
            {
                MessageBox.Show(
                    "使用方法: " +
                    Path.GetFileName(Application.ExecutablePath) +
                    " [" + AppSettings.ForceRdpArgument + "]",
                    "起動オプション",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            bool createdNew;
            using (System.Threading.Mutex instanceMutex =
                new System.Threading.Mutex(true, SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                MainApplicationContext applicationContext;
                try
                {
                    applicationContext = new MainApplicationContext(forceRdp);
                }
                catch (InvalidDataException exception)
                {
                    MessageBox.Show(exception.Message, "起動エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                Application.Run(applicationContext);
            }
        }
    }
}
