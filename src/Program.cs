using System;
using System.IO;
using System.Windows.Forms;

class Program
{
    const string MutexName = @"Local\xtMSdFY9CYntKzgQ";

    static bool forceRemote = false;
    public static bool IsForceRemote() { return forceRemote; }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 1)
        {
            forceRemote = string.Equals(args[0], Setting.App.ForceRemote, StringComparison.OrdinalIgnoreCase);
        }

        if (args.Length > 0 && !forceRemote)
        {
            var exeName = Path.GetFileName(Application.ExecutablePath);
            var usageText = "使用方法: " + exeName + " [" + Setting.App.ForceRemote + "]";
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

            ApplicationContext context;
            try
            {
                context = new ApplicationContext();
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
