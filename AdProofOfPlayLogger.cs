using System;
using System.IO;
using System.Text;

namespace GlobalBroadcastAutomation.Phase0
{
    /// <summary>
    /// Feature #13: As-Run Commercial Proof-of-Play CSV Logger.
    /// Automatically records exact broadcast start time, stop time, duration, and status for every commercial.
    /// Generates daily reports in logs\proof_of_play\AdsProofOfPlay_YYYY-MM-DD.csv for sponsor billing.
    /// </summary>
    public static class AdProofOfPlayLogger
    {
        private static readonly object _syncLock = new object();
        private static string _currentAdFilePath;
        private static DateTime _currentAdStartTimeUtc;

        public static string ProofDirectory
        {
            get
            {
                string dir = Path.Combine(Logger.LogDirectory, "proof_of_play");
                if (!Directory.Exists(dir))
                {
                    try { Directory.CreateDirectory(dir); } catch { }
                }
                return dir;
            }
        }

        public static void RecordAdStart(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return;
            lock (_syncLock)
            {
                _currentAdFilePath = filePath;
                _currentAdStartTimeUtc = DateTime.UtcNow;
            }
        }

        public static void RecordAdEnd(bool completed)
        {
            lock (_syncLock)
            {
                if (string.IsNullOrEmpty(_currentAdFilePath)) return;

                DateTime now = DateTime.UtcNow;
                double durationSec = (now - _currentAdStartTimeUtc).TotalSeconds;
                if (durationSec < 0.1) durationSec = 0.1;

                string fileName = Path.GetFileName(_currentAdFilePath);
                string status = completed ? "Completed" : "Skipped/Stopped";
                string dateStr = now.ToString("yyyy-MM-dd");
                string timeStr = now.ToString("HH:mm:ss");
                string isoTimestamp = now.ToString("yyyy-MM-dd HH:mm:ss");

                string csvPath = Path.Combine(ProofDirectory, "AdsProofOfPlay_" + dateStr + ".csv");

                try
                {
                    bool fileExists = File.Exists(csvPath);
                    using (var sw = new StreamWriter(csvPath, true, Encoding.UTF8))
                    {
                        if (!fileExists)
                        {
                            sw.WriteLine("Timestamp,Date,Time,AdFileName,DurationSeconds,Status");
                        }
                        sw.WriteLine(string.Format("\"{0}\",\"{1}\",\"{2}\",\"{3}\",{4:F1},\"{5}\"",
                            isoTimestamp, dateStr, timeStr, EscapeCsv(fileName), durationSec, status));
                    }
                    Logger.Info("PROOF-OF-PLAY", string.Format("Logged ad proof-of-play: '{0}' ({1:F1}s, {2}) to {3}",
                        fileName, durationSec, status, Path.GetFileName(csvPath)));
                }
                catch (Exception ex)
                {
                    Logger.Error("PROOF-OF-PLAY", "Failed to write ad proof-of-play log: " + ex.Message);
                }
                finally
                {
                    _currentAdFilePath = null;
                }
            }
        }

        private static string EscapeCsv(string field)
        {
            if (string.IsNullOrEmpty(field)) return string.Empty;
            return field.Replace("\"", "\"\"");
        }
    }
}
