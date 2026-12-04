using System;
using System.IO;
using System.Windows.Forms;

class Program
{
    const string MutexName = @"Local\RemoteDesktopNotice";

    [STAThread]
    static void Main(string[] args)
    {
        var forceRdp = false;
        if (args.Length == 1)
        {
            forceRdp = string.Equals(args[0], Setting.ForceRdpArgument, StringComparison.OrdinalIgnoreCase);
        }

        if (args.Length > 0 && !forceRdp)
        {
            var exeName = Path.GetFileName(Application.ExecutablePath);
            var usageText = "使用方法: " + exeName + " [" + Setting.ForceRdpArgument + "]";
            MessageBox.Show(usageText, "起動オプション", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        bool createdNew;
        using (new System.Threading.Mutex(true, MutexName, out createdNew))
        {
            if (!createdNew)
            {
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            MainApplicationContext context;
            try
            {
                context = new MainApplicationContext(forceRdp);
            }
            catch (InvalidDataException exception)
            {
                MessageBox.Show(exception.Message, "起動エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Application.Run(context);
        }
    }
}
