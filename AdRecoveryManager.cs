using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace GlobalBroadcastAutomation.Phase0
{
    public class AdRecoveryData
    {
        public bool IsRecoveryPending { get; set; }
        public bool IsAdBreakActive { get; set; }
        public bool IsAdPlaying { get; set; }
        public string CurrentAdFilePath { get; set; }
        public int CurrentAdIndex { get; set; }
        public long AdPlaybackPositionMs { get; set; }
        public int AdsRemainingInBreak { get; set; }
        public int TotalAdsInBreak { get; set; }
        public string RegularMediaFilePath { get; set; }
        public long RegularMediaPositionMs { get; set; }
        public bool PreviousTickerEnabled { get; set; }
        public bool PreviousGraphicEnabled { get; set; }
        public bool AutoBreaksEnabled { get; set; }
        public string CheckpointUtcString { get; set; }

        public AdRecoveryData()
        {
            IsRecoveryPending = false;
            IsAdBreakActive = false;
            IsAdPlaying = false;
            CurrentAdFilePath = string.Empty;
            CurrentAdIndex = 0;
            AdPlaybackPositionMs = 0;
            AdsRemainingInBreak = 1;
            TotalAdsInBreak = 1;
            RegularMediaFilePath = string.Empty;
            RegularMediaPositionMs = 0;
            PreviousTickerEnabled = true;
            PreviousGraphicEnabled = true;
            AutoBreaksEnabled = true;
            CheckpointUtcString = DateTime.UtcNow.ToString("o");
        }
    }

    public static class AdRecoveryManager
    {
        private static readonly object _fileLock = new object();
        private static AdRecoveryData _currentData = new AdRecoveryData();

        public static string RecoveryFilePath
        {
            get
            {
                return Path.Combine(PlayoutConfiguration.ConfigDirectory, "playout_ad_recovery.json");
            }
        }

        public static AdRecoveryData CurrentData
        {
            get { lock (_fileLock) { return _currentData; } }
        }

        public static void SaveCheckpoint(AdRecoveryData data)
        {
            if (data == null) return;
            lock (_fileLock)
            {
                _currentData = data;
                string path = RecoveryFilePath;
                string tempPath = path + ".tmp";
                try
                {
                    string dir = Path.GetDirectoryName(path);
                    if (!Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    var sb = new StringBuilder();
                    sb.AppendLine("{");
                    sb.AppendLine(string.Format("  \"IsRecoveryPending\": {0},", data.IsRecoveryPending.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"IsAdBreakActive\": {0},", data.IsAdBreakActive.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"IsAdPlaying\": {0},", data.IsAdPlaying.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"CurrentAdFilePath\": \"{0}\",", EscapeJson(data.CurrentAdFilePath)));
                    sb.AppendLine(string.Format("  \"CurrentAdIndex\": {0},", data.CurrentAdIndex));
                    sb.AppendLine(string.Format("  \"AdPlaybackPositionMs\": {0},", data.AdPlaybackPositionMs));
                    sb.AppendLine(string.Format("  \"AdsRemainingInBreak\": {0},", data.AdsRemainingInBreak));
                    sb.AppendLine(string.Format("  \"TotalAdsInBreak\": {0},", data.TotalAdsInBreak));
                    sb.AppendLine(string.Format("  \"RegularMediaFilePath\": \"{0}\",", EscapeJson(data.RegularMediaFilePath)));
                    sb.AppendLine(string.Format("  \"RegularMediaPositionMs\": {0},", data.RegularMediaPositionMs));
                    sb.AppendLine(string.Format("  \"PreviousTickerEnabled\": {0},", data.PreviousTickerEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"PreviousGraphicEnabled\": {0},", data.PreviousGraphicEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"AutoBreaksEnabled\": {0},", data.AutoBreaksEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"CheckpointUtc\": \"{0}\"", EscapeJson(data.CheckpointUtcString ?? DateTime.UtcNow.ToString("o"))));
                    sb.AppendLine("}");

                    File.WriteAllText(tempPath, sb.ToString(), Encoding.UTF8);

                    if (File.Exists(path))
                    {
                        try { File.Delete(path); } catch { }
                    }
                    File.Move(tempPath, path);
                }
                catch (Exception ex)
                {
                    Logger.Warn("RECOVERY", "Could not write ad recovery checkpoint: " + ex.Message);
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                }
            }
        }

        public static void UpdatePlaybackPosition(long timeMs)
        {
            lock (_fileLock)
            {
                if (_currentData != null && _currentData.IsRecoveryPending)
                {
                    _currentData.AdPlaybackPositionMs = timeMs;
                    _currentData.CheckpointUtcString = DateTime.UtcNow.ToString("o");
                    SaveCheckpoint(_currentData);
                }
            }
        }

        public static void UpdatePlaybackState(bool isPlaying, long timeMs)
        {
            lock (_fileLock)
            {
                if (_currentData != null && _currentData.IsRecoveryPending)
                {
                    _currentData.IsAdPlaying = isPlaying;
                    _currentData.AdPlaybackPositionMs = timeMs;
                    _currentData.CheckpointUtcString = DateTime.UtcNow.ToString("o");
                    SaveCheckpoint(_currentData);
                }
            }
        }

        public static void Clear()
        {
            lock (_fileLock)
            {
                _currentData = new AdRecoveryData { IsRecoveryPending = false };
                string path = RecoveryFilePath;
                try
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn("RECOVERY", "Could not delete ad recovery file: " + ex.Message);
                }
            }
        }

        public static AdRecoveryData Load()
        {
            lock (_fileLock)
            {
                string path = RecoveryFilePath;
                if (!File.Exists(path)) return null;

                try
                {
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    var data = new AdRecoveryData();
                    foreach (string rawLine in lines)
                    {
                        string line = rawLine.Trim();
                        if (string.IsNullOrEmpty(line) || line == "{" || line == "}") continue;
                        if (line.EndsWith(",")) line = line.Substring(0, line.Length - 1).Trim();

                        int colonIdx = line.IndexOf(':');
                        if (colonIdx <= 0) continue;

                        string key = line.Substring(0, colonIdx).Trim().Trim('"');
                        string val = line.Substring(colonIdx + 1).Trim();
                        if (val.StartsWith("\"") && val.EndsWith("\"") && val.Length >= 2)
                        {
                            val = val.Substring(1, val.Length - 2).Replace("\\\\", "\\").Replace("\\\"", "\"");
                        }

                        bool boolVal;
                        int intVal;
                        long longVal;

                        switch (key)
                        {
                            case "IsRecoveryPending":
                                if (bool.TryParse(val, out boolVal)) data.IsRecoveryPending = boolVal;
                                break;
                            case "IsAdBreakActive":
                                if (bool.TryParse(val, out boolVal)) data.IsAdBreakActive = boolVal;
                                break;
                            case "IsAdPlaying":
                                if (bool.TryParse(val, out boolVal)) data.IsAdPlaying = boolVal;
                                break;
                            case "CurrentAdFilePath":
                                data.CurrentAdFilePath = val;
                                break;
                            case "CurrentAdIndex":
                                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) data.CurrentAdIndex = intVal;
                                break;
                            case "AdPlaybackPositionMs":
                                if (long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out longVal)) data.AdPlaybackPositionMs = longVal;
                                break;
                            case "AdsRemainingInBreak":
                                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) data.AdsRemainingInBreak = intVal;
                                break;
                            case "TotalAdsInBreak":
                                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) data.TotalAdsInBreak = intVal;
                                break;
                            case "RegularMediaFilePath":
                                data.RegularMediaFilePath = val;
                                break;
                            case "RegularMediaPositionMs":
                                if (long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out longVal)) data.RegularMediaPositionMs = longVal;
                                break;
                            case "PreviousTickerEnabled":
                                if (bool.TryParse(val, out boolVal)) data.PreviousTickerEnabled = boolVal;
                                break;
                            case "PreviousGraphicEnabled":
                                if (bool.TryParse(val, out boolVal)) data.PreviousGraphicEnabled = boolVal;
                                break;
                            case "AutoBreaksEnabled":
                                if (bool.TryParse(val, out boolVal)) data.AutoBreaksEnabled = boolVal;
                                break;
                            case "CheckpointUtc":
                                data.CheckpointUtcString = val;
                                break;
                        }
                    }
                    _currentData = data;
                    return data;
                }
                catch (Exception ex)
                {
                    Logger.Error("RECOVERY", "Failed to parse ad recovery state file: " + ex.Message, ex);
                    return null;
                }
            }
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
