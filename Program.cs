using System;
using System.Windows.Forms;

namespace GlobalBroadcastAutomation.Phase0
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args != null && args.Length >= 2 && string.Equals(args[0], "--watchdog-worker", StringComparison.OrdinalIgnoreCase))
            {
                int ppid;
                if (int.TryParse(args[1], out ppid) && ppid > 0)
                {
                    WatchdogGuardian.RunGuardianLoop(ppid);
                    return;
                }
            }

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

            try
            {
                // Hardware License Check (Offline Anti-Piracy Protection)
                if (!autoTest && !HardwareLicenseManager.IsLicensed())
                {
                    if (!HardwareLicenseManager.PromptActivationDialog())
                    {
                        // User cancelled activation or closed window
                        return;
                    }
                }

                Application.Run(new MainForm(autoTest));
            }
            catch (Exception ex)
            {
                Logger.Error("STARTUP-FATAL", "Fatal error during startup", ex);
                MessageBox.Show("Global Broadcasting Unit encountered an issue:\r\n\r\n" + ex.Message + "\r\n\r\n" + (ex.InnerException != null ? ex.InnerException.Message : ""), "Startup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
