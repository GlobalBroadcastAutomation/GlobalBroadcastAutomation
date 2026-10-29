using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace GlobalBroadcastAutomation.Phase0
{
    /// <summary>
    /// Feature #14: 24/7 Watchdog Auto-Restart Guardian.
    /// Runs as an ultra-lightweight supervisor process. If the broadcast playout engine
    /// is terminated unexpectedly (e.g. crash, freeze, task-kill), it immediately relaunches
    /// the application and restores playback state from checkpoint.
    /// </summary>
    public static class WatchdogGuardian
    {
        private static string CleanExitMarkerPath
        {
            get { return Path.Combine(Logger.LogDirectory, ".clean_exit"); }
        }

        public static void SignalCleanExit()
        {
            try
            {
                File.WriteAllText(CleanExitMarkerPath, DateTime.UtcNow.ToString("o"));
            }
            catch { }
        }

        public static void ClearCleanExitMarker()
        {
            try
            {
                if (File.Exists(CleanExitMarkerPath))
                {
                    File.Delete(CleanExitMarkerPath);
                }
            }
            catch { }
        }

        public static void EnsureGuardianRunning()
        {
            try
            {
                ClearCleanExitMarker();

                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                int currentPid = Process.GetCurrentProcess().Id;

                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "--watchdog-worker " + currentPid,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                Process.Start(psi);
                Logger.Info("WATCHDOG", "24/7 Watchdog Guardian supervisor spawned for PID " + currentPid);
            }
            catch (Exception ex)
            {
                Logger.Warn("WATCHDOG", "Could not spawn Watchdog Guardian: " + ex.Message);
            }
        }

        public static void RunGuardianLoop(int parentPid)
        {
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                Process parent = null;
                try
                {
                    parent = Process.GetProcessById(parentPid);
                }
                catch
                {
                    return; // Parent already gone
                }

                parent.WaitForExit();

                // Small grace period for disk write flushing
                Thread.Sleep(500);

                if (File.Exists(CleanExitMarkerPath))
                {
                    // Clean user-initiated shutdown, do not restart
                    ClearCleanExitMarker();
                    return;
                }

                // Abnormal exit or crash detected! Relaunch immediately.
                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    UseShellExecute = true
                };
                Process.Start(psi);
            }
            catch { }
        }
    }
}
