using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;

namespace GlobalBroadcastAutomation.Phase0
{
    public static class Logger
    {
        private static readonly ConcurrentQueue<string> _logQueue = new ConcurrentQueue<string>();
        private static readonly object _fileLock = new object();
        private static string _logFilePath;
        private static string _logDir;

        public static event Action<string> OnLogLine;

        public static string LogFilePath { get { return _logFilePath; } }
        public static string LogDirectory { get { return _logDir; } }

        public static void Initialize()
        {
            try
            {
                _logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                if (!Directory.Exists(_logDir))
                {
                    Directory.CreateDirectory(_logDir);
                }
            }
            catch
            {
                try
                {
                    _logDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlobalBroadcastAutomationBeta", "logs");
                    if (!Directory.Exists(_logDir))
                    {
                        Directory.CreateDirectory(_logDir);
                    }
                }
                catch { }
            }

            try
            {
                if (!string.IsNullOrEmpty(_logDir))
                {
                    _logFilePath = Path.Combine(_logDir, "playout.log");
                    Info("SYSTEM", "=== Global Broadcast Automation Started ===");
                    Info("SYSTEM", string.Format("OS: {0} ({1}-bit process)", Environment.OSVersion, IntPtr.Size * 8));
                }
            }
            catch { }
        }

        public static void Info(string category, string message)
        {
            Write("INFO", category, message);
        }

        public static void Warn(string category, string message)
        {
            Write("WARN", category, message);
        }

        public static void Error(string category, string message, Exception ex = null)
        {
            string full = ex == null
                ? message
                : string.Format("{0} | Exception: {1}: {2} | StackTrace: {3}",
                    message, ex.GetType().FullName, ex.Message,
                    (ex.StackTrace ?? "N/A").Replace("\r\n", " => ").Replace("\n", " => "));
            Write("ERROR", category, full);
        }

        private static void Write(string level, string category, string message)
        {
            string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss.fff}] [{1}] [{2}] {3}", DateTime.Now, level, category, message);
            _logQueue.Enqueue(line);

            try
            {
                lock (_fileLock)
                {
                    if (!string.IsNullOrEmpty(_logFilePath))
                    {
                        File.AppendAllText(_logFilePath, line + Environment.NewLine, Encoding.UTF8);
                    }
                }
            }
            catch
            {
                // Never crash playout due to logging I/O failure
            }

            var handler = OnLogLine;
            if (handler != null)
            {
                try
                {
                    handler(line);
                }
                catch
                {
                }
            }
        }
    }
}
