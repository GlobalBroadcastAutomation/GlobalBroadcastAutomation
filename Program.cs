using System;
using System.Windows.Forms;

namespace GlobalBroadcastAutomation.Phase0
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Logger.Initialize();

            Application.ThreadException += (s, e) =>
            {
                Logger.Error("UNHANDLED-UI", "Caught UI thread exception without crashing.", e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                Logger.Error("UNHANDLED-DOMAIN", "Caught AppDomain exception.", e.ExceptionObject as Exception);
            };

            bool autoTest = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--autotest", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "--test", StringComparison.OrdinalIgnoreCase))
                    {
                        autoTest = true;
                    }
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(autoTest));
        }
    }
}
