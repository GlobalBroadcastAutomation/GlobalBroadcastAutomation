using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace GlobalBroadcastAutomation.Phase0
{
    public class PlayoutConfiguration
    {
        public int Version { get; set; }

        // Media Settings
        public string MediaFolderPath { get; set; }
        public bool MediaEnabled { get; set; }
        public bool MediaShuffleEnabled { get; set; }
        public string LastPlayedMediaFile { get; set; }
        public int MediaVolumePercent { get; set; }
        public int MediaCurrentIndex { get; set; }
        public double MediaPlaybackPositionSec { get; set; }
        public long MediaPlaybackTimeMs { get; set; }
        public bool MediaAutoPlay { get; set; }
        public bool MediaRepeat { get; set; }
        public int OutputDisplayIndex { get; set; }
        public bool FullscreenHdmi { get; set; }
        public int CanvasResolutionIndex { get; set; }
        public int VideoAspectIndex { get; set; }
        public bool AutoLaunchOnStartup { get; set; }

        // Web Remote Authentication
        public string WebRemoteUsername { get; set; }
        public string WebRemotePassword { get; set; }
        public bool WebRemoteAuthRequired { get; set; }

        // Logo SWF Settings
        public string LogoFolderPath { get; set; }
        public bool LogoEnabled { get; set; }
        public string LastPlayedLogoFile { get; set; }
        public int LogoCustomX { get; set; }
        public int LogoCustomY { get; set; }
        public float LogoScalePercent { get; set; }
        public int LogoPreset { get; set; }

        // Ticker SWF Settings
        public string TickerFolderPath { get; set; }
        public bool TickerEnabled { get; set; }
        public string LastPlayedTickerFile { get; set; }
        public int TickerHeightCanvasPx { get; set; }

        // Graphic SWF Settings
        public string GraphicFolderPath { get; set; }
        public bool GraphicEnabled { get; set; }
        public string LastPlayedGraphicFile { get; set; }
        public int GraphicCustomX { get; set; }
        public int GraphicCustomY { get; set; }
        public float GraphicScalePercent { get; set; }
        public int GraphicPreset { get; set; }

        // Now Playing Overlay Settings
        public bool NowPlayingEnabled { get; set; }
        public int NowPlayingIntervalMinutes { get; set; }
        public int NowPlayingDurationSeconds { get; set; }
        public int NowPlayingTextPercent { get; set; }
        public int NowPlayingCustomX { get; set; }
        public int NowPlayingCustomY { get; set; }
        public float NowPlayingScalePercent { get; set; }

        // Ads Settings
        public string AdsFolderPath { get; set; }
        public bool AdsEnabled { get; set; }
        public bool AdsAutomaticBreaksEnabled { get; set; }
        public int AdsIntervalMinutes { get; set; }
        public int AdsPerBreak { get; set; }
        public bool AdsTimerRunning { get; set; }
        public int AdsVolumePercent { get; set; }
        public string LastPlayedAdFile { get; set; }
        public int AdsCurrentIndex { get; set; }
        public double AdsTimerRemainingSeconds { get; set; }

        public bool AdsSchedulingEnabled
        {
            get { return AdsAutomaticBreaksEnabled; }
            set { AdsAutomaticBreaksEnabled = value; }
        }
        public int AdsInterval
        {
            get { return AdsIntervalMinutes; }
            set { AdsIntervalMinutes = value; }
        }

        // Application Window & View Settings
        public int WindowX { get; set; }
        public int WindowY { get; set; }
        public int WindowWidth { get; set; }
        public int WindowHeight { get; set; }
        public int WindowState { get; set; } // 0 = Normal, 2 = Maximized
        public bool LayoutEditMode { get; set; }

        private readonly object _saveLock = new object();
        private System.Threading.Timer _debounceTimer;

        public PlayoutConfiguration()
        {
            Version = 1;

            MediaFolderPath = string.Empty;
            MediaEnabled = true;
            MediaShuffleEnabled = false;
            LastPlayedMediaFile = string.Empty;
            MediaVolumePercent = 100;
            MediaCurrentIndex = 0;
            MediaPlaybackPositionSec = 0.0;
            MediaPlaybackTimeMs = 0;
            MediaAutoPlay = true;
            MediaRepeat = true;
            OutputDisplayIndex = 1;
            FullscreenHdmi = true;
            CanvasResolutionIndex = 0; // 1080p
            VideoAspectIndex = 0; // Source / Auto
            AutoLaunchOnStartup = false;
            WebRemoteUsername = string.Empty;
            WebRemotePassword = Guid.NewGuid().ToString("N");
            WebRemoteAuthRequired = true;

            LogoFolderPath = string.Empty;
            LogoEnabled = true;
            LastPlayedLogoFile = string.Empty;
            LogoCustomX = -1;
            LogoCustomY = -1;
            LogoScalePercent = 100.0f;
            LogoPreset = 1; // TopRight

            TickerFolderPath = string.Empty;
            TickerEnabled = true;
            LastPlayedTickerFile = string.Empty;
            TickerHeightCanvasPx = 100;

            GraphicFolderPath = string.Empty;
            GraphicEnabled = true;
            LastPlayedGraphicFile = string.Empty;
            GraphicCustomX = -1;
            GraphicCustomY = -1;
            GraphicScalePercent = 100.0f;
            GraphicPreset = 0; // TopLeft

            NowPlayingEnabled = true;
            NowPlayingIntervalMinutes = 5;
            NowPlayingDurationSeconds = 6;
            NowPlayingTextPercent = 100;
            NowPlayingCustomX = 60;
            NowPlayingCustomY = 80;
            NowPlayingScalePercent = 100.0f;

            AdsFolderPath = string.Empty;
            AdsEnabled = false;
            AdsAutomaticBreaksEnabled = true;
            AdsIntervalMinutes = 15;
            AdsPerBreak = 1;
            AdsTimerRunning = true;
            AdsVolumePercent = 100;
            LastPlayedAdFile = string.Empty;
            AdsCurrentIndex = 0;
            AdsTimerRemainingSeconds = 900.0;

            WindowX = 16;
            WindowY = 16;
            WindowWidth = 990;
            WindowHeight = 890;
            WindowState = 0;
            LayoutEditMode = false;
        }

        public static string ConfigDirectory
        {
            get
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(localAppData, "GlobalBroadcastAutomation");
            }
        }

        public static string ConfigFilePath
        {
            get
            {
                return Path.Combine(ConfigDirectory, "playout_config.json");
            }
        }

        public static PlayoutConfiguration Load()
        {
            string primaryPath = ConfigFilePath;
            string backupPath = primaryPath + ".bak";
            string legacyPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "playout_config.json");

            // Migrate legacy configuration from base directory if present and primary does not exist
            if (!File.Exists(primaryPath) && File.Exists(legacyPath))
            {
                try
                {
                    Directory.CreateDirectory(ConfigDirectory);
                    File.Copy(legacyPath, primaryPath, true);
                    Logger.Info("CONFIG", "Migrated legacy configuration from " + legacyPath + " to: " + primaryPath);
                }
                catch (Exception ex)
                {
                    Logger.Warn("CONFIG", "Could not migrate legacy configuration: " + ex.Message);
                }
            }

            // Attempt to load from primary configuration file
            if (File.Exists(primaryPath))
            {
                try
                {
                    var config = ParseConfigFile(primaryPath);
                    if (config != null)
                    {
                        Logger.Info("CONFIG", "Configuration file location: " + primaryPath);
                        Logger.Info("CONFIG", "Successfully loaded playout configuration (v" + config.Version + ") from primary store.");
                        return config;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error("CONFIG", "Failed to deserialize primary configuration file: " + primaryPath + " (" + ex.Message + "). Attempting backup...", ex);
                }
            }

            // Attempt to load from backup file if primary failed or was absent
            if (File.Exists(backupPath))
            {
                try
                {
                    var config = ParseConfigFile(backupPath);
                    if (config != null)
                    {
                        Logger.Info("CONFIG", "Successfully restored playout configuration from backup file: " + backupPath);
                        // Restore primary from backup
                        try { File.Copy(backupPath, primaryPath, true); } catch { }
                        return config;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error("CONFIG", "Failed to load backup configuration file: " + backupPath, ex);
                }
            }

            // Defaults only if neither primary nor backup exists or can be parsed
            Logger.Info("CONFIG", "No existing configuration found. Creating new configuration at: " + primaryPath);
            var defaultConfig = new PlayoutConfiguration();
            defaultConfig.Save();
            return defaultConfig;
        }

        private static PlayoutConfiguration ParseConfigFile(string path)
        {
            var config = new PlayoutConfiguration();
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length == 0) return null;

            int parsedFields = 0;
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("//") || line == "{" || line == "}")
                    continue;

                int colonIdx = line.IndexOf(':');
                if (colonIdx <= 0) continue;

                string key = line.Substring(0, colonIdx).Trim().Trim('"', '\'');
                string val = UnescapeJson(line.Substring(colonIdx + 1).Trim().TrimEnd(',').Trim().Trim('"', '\''));

                int intVal;
                float floatVal;
                bool boolVal;

                switch (key)
                {
                    case "Version":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.Version = intVal;
                        parsedFields++;
                        break;

                    // Media
                    case "MediaFolderPath": config.MediaFolderPath = val; parsedFields++; break;
                    case "MediaEnabled":
                        if (bool.TryParse(val, out boolVal)) config.MediaEnabled = boolVal;
                        parsedFields++;
                        break;
                    case "MediaShuffleEnabled":
                        if (bool.TryParse(val, out boolVal)) config.MediaShuffleEnabled = boolVal;
                        parsedFields++;
                        break;
                    case "LastPlayedMediaFile": config.LastPlayedMediaFile = val; parsedFields++; break;
                    case "MediaVolumePercent":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.MediaVolumePercent = intVal;
                        parsedFields++;
                        break;
                    case "MediaCurrentIndex":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.MediaCurrentIndex = intVal;
                        parsedFields++;
                        break;
                    case "MediaPlaybackPositionSec":
                        double dblVal;
                        if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out dblVal)) config.MediaPlaybackPositionSec = dblVal;
                        parsedFields++;
                        break;
                    case "MediaPlaybackTimeMs":
                        long lngVal;
                        if (long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out lngVal)) config.MediaPlaybackTimeMs = lngVal;
                        parsedFields++;
                        break;
                    case "MediaAutoPlay":
                        if (bool.TryParse(val, out boolVal)) config.MediaAutoPlay = boolVal;
                        parsedFields++;
                        break;
                    case "MediaRepeat":
                        if (bool.TryParse(val, out boolVal)) config.MediaRepeat = boolVal;
                        parsedFields++;
                        break;
                    case "OutputDisplayIndex":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.OutputDisplayIndex = intVal;
                        parsedFields++;
                        break;
                    case "FullscreenHdmi":
                        if (bool.TryParse(val, out boolVal)) config.FullscreenHdmi = boolVal;
                        parsedFields++;
                        break;
                    case "CanvasResolutionIndex":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.CanvasResolutionIndex = intVal;
                        parsedFields++;
                        break;
                    case "AutoLaunchOnStartup":
                        if (bool.TryParse(val, out boolVal)) config.AutoLaunchOnStartup = boolVal;
                        parsedFields++;
                        break;
                    case "WebRemoteUsername": config.WebRemoteUsername = val; parsedFields++; break;
                    case "WebRemotePassword": config.WebRemotePassword = val; parsedFields++; break;
                    case "WebRemoteAuthRequired":
                        if (bool.TryParse(val, out boolVal)) config.WebRemoteAuthRequired = boolVal;
                        parsedFields++;
                        break;
                    case "VideoAspectIndex":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.VideoAspectIndex = intVal;
                        parsedFields++;
                        break;

                    // Logo
                    case "LogoFolderPath": config.LogoFolderPath = val; parsedFields++; break;
                    case "LogoEnabled":
                        if (bool.TryParse(val, out boolVal)) config.LogoEnabled = boolVal;
                        parsedFields++;
                        break;
                    case "LastPlayedLogoFile": config.LastPlayedLogoFile = val; parsedFields++; break;
                    case "LogoCustomX":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.LogoCustomX = intVal;
                        parsedFields++;
                        break;
                    case "LogoCustomY":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.LogoCustomY = intVal;
                        parsedFields++;
                        break;
                    case "LogoScalePercent":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out floatVal)) config.LogoScalePercent = floatVal;
                        parsedFields++;
                        break;
                    case "LogoPreset":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.LogoPreset = intVal;
                        parsedFields++;
                        break;

                    // Ticker
                    case "TickerFolderPath": config.TickerFolderPath = val; parsedFields++; break;
                    case "TickerEnabled":
                        if (bool.TryParse(val, out boolVal)) config.TickerEnabled = boolVal;
                        parsedFields++;
                        break;
                    case "LastPlayedTickerFile": config.LastPlayedTickerFile = val; parsedFields++; break;
                    case "TickerHeightCanvasPx":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.TickerHeightCanvasPx = intVal;
                        parsedFields++;
                        break;

                    // Graphic
                    case "GraphicFolderPath": config.GraphicFolderPath = val; parsedFields++; break;
                    case "GraphicEnabled":
                        if (bool.TryParse(val, out boolVal)) config.GraphicEnabled = boolVal;
                        parsedFields++;
                        break;
                    case "LastPlayedGraphicFile": config.LastPlayedGraphicFile = val; parsedFields++; break;
                    case "GraphicCustomX":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.GraphicCustomX = intVal;
                        parsedFields++;
                        break;
                    case "GraphicCustomY":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.GraphicCustomY = intVal;
                        parsedFields++;
                        break;
                    case "GraphicScalePercent":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out floatVal)) config.GraphicScalePercent = floatVal;
                        parsedFields++;
                        break;
                    case "GraphicPreset":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.GraphicPreset = intVal;
                        parsedFields++;
                        break;

                    // Now Playing Overlay
                    case "NowPlayingEnabled":
                        if (bool.TryParse(val, out boolVal)) config.NowPlayingEnabled = boolVal;
                        parsedFields++;
                        break;
                    case "NowPlayingIntervalMinutes":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.NowPlayingIntervalMinutes = intVal;
                        parsedFields++;
                        break;
                    case "NowPlayingDurationSeconds":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.NowPlayingDurationSeconds = intVal;
                        parsedFields++;
                        break;
                    case "NowPlayingTextPercent":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.NowPlayingTextPercent = intVal;
                        parsedFields++;
                        break;
                    case "NowPlayingCustomX":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.NowPlayingCustomX = intVal;
                        parsedFields++;
                        break;
                    case "NowPlayingCustomY":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.NowPlayingCustomY = intVal;
                        parsedFields++;
                        break;
                    case "NowPlayingScalePercent":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out floatVal)) config.NowPlayingScalePercent = floatVal;
                        parsedFields++;
                        break;

                    // Ads
                    case "AdsFolderPath": config.AdsFolderPath = val; parsedFields++; break;
                    case "AdsEnabled":
                        if (bool.TryParse(val, out boolVal)) config.AdsEnabled = boolVal;
                        parsedFields++;
                        break;
                    case "AdsAutomaticBreaksEnabled":
                    case "AdsSchedulingEnabled":
                        if (bool.TryParse(val, out boolVal)) config.AdsAutomaticBreaksEnabled = boolVal;
                        parsedFields++;
                        break;
                    case "AdsIntervalMinutes":
                    case "AdsInterval":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.AdsIntervalMinutes = intVal;
                        parsedFields++;
                        break;
                    case "AdsPerBreak":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.AdsPerBreak = intVal;
                        parsedFields++;
                        break;
                    case "AdsTimerRunning":
                        if (bool.TryParse(val, out boolVal)) config.AdsTimerRunning = boolVal;
                        parsedFields++;
                        break;
                    case "AdsVolumePercent":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.AdsVolumePercent = Math.Max(0, Math.Min(100, intVal));
                        parsedFields++;
                        break;
                    case "AdsTimerRemainingSeconds":
                        double dblTimer;
                        if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out dblTimer)) config.AdsTimerRemainingSeconds = dblTimer;
                        parsedFields++;
                        break;
                    case "AdsMaxDurationSec":
                    case "AdsMaxDurationEnabled":
                        // Tolerated for backward compatibility
                        break;
                    case "LastPlayedAdFile": config.LastPlayedAdFile = val; parsedFields++; break;
                    case "AdsCurrentIndex":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.AdsCurrentIndex = intVal;
                        parsedFields++;
                        break;

                    // Window & UI
                    case "WindowX":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.WindowX = intVal;
                        parsedFields++;
                        break;
                    case "WindowY":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.WindowY = intVal;
                        parsedFields++;
                        break;
                    case "WindowWidth":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.WindowWidth = intVal;
                        parsedFields++;
                        break;
                    case "WindowHeight":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.WindowHeight = intVal;
                        parsedFields++;
                        break;
                    case "WindowState":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal)) config.WindowState = intVal;
                        parsedFields++;
                        break;
                    case "LayoutEditMode":
                        if (bool.TryParse(val, out boolVal)) config.LayoutEditMode = boolVal;
                        parsedFields++;
                        break;
                }
            }

            return parsedFields > 0 ? config : null;
        }

        public void SaveDebounced(int delayMs = 600)
        {
            lock (_saveLock)
            {
                if (_debounceTimer == null)
                {
                    _debounceTimer = new System.Threading.Timer(_ => Save(), null, delayMs, Timeout.Infinite);
                }
                else
                {
                    try
                    {
                        _debounceTimer.Change(delayMs, Timeout.Infinite);
                    }
                    catch
                    {
                        _debounceTimer = new System.Threading.Timer(_ => Save(), null, delayMs, Timeout.Infinite);
                    }
                }
            }
        }

        public void FlushPendingSave()
        {
            lock (_saveLock)
            {
                if (_debounceTimer != null)
                {
                    try { _debounceTimer.Change(Timeout.Infinite, Timeout.Infinite); } catch { }
                }
                Save();
            }
        }

        public void Save()
        {
            lock (_saveLock)
            {
                string path = ConfigFilePath;
                string tempPath = path + ".tmp";
                string backupPath = path + ".bak";

                try
                {
                    string dir = ConfigDirectory;
                    if (!Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    var sb = new StringBuilder();
                    sb.AppendLine("{");
                    sb.AppendLine(string.Format("  \"Version\": {0},", Version));

                    // Media
                    sb.AppendLine(string.Format("  \"MediaFolderPath\": \"{0}\",", EscapeJson(MediaFolderPath)));
                    sb.AppendLine(string.Format("  \"MediaEnabled\": {0},", MediaEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"MediaShuffleEnabled\": {0},", MediaShuffleEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"LastPlayedMediaFile\": \"{0}\",", EscapeJson(LastPlayedMediaFile)));
                    sb.AppendLine(string.Format("  \"MediaVolumePercent\": {0},", MediaVolumePercent));
                    sb.AppendLine(string.Format("  \"MediaCurrentIndex\": {0},", MediaCurrentIndex));
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"MediaPlaybackPositionSec\": {0:F2},", MediaPlaybackPositionSec));
                    sb.AppendLine(string.Format("  \"MediaPlaybackTimeMs\": {0},", MediaPlaybackTimeMs));
                    sb.AppendLine(string.Format("  \"MediaAutoPlay\": {0},", MediaAutoPlay.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"MediaRepeat\": {0},", MediaRepeat.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"OutputDisplayIndex\": {0},", OutputDisplayIndex));
                    sb.AppendLine(string.Format("  \"FullscreenHdmi\": {0},", FullscreenHdmi.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"CanvasResolutionIndex\": {0},", CanvasResolutionIndex));
                    sb.AppendLine(string.Format("  \"VideoAspectIndex\": {0},", VideoAspectIndex));
                    sb.AppendLine(string.Format("  \"AutoLaunchOnStartup\": {0},", AutoLaunchOnStartup.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"WebRemoteUsername\": \"{0}\",", EscapeJson(WebRemoteUsername)));
                    sb.AppendLine(string.Format("  \"WebRemotePassword\": \"{0}\",", EscapeJson(WebRemotePassword)));
                    sb.AppendLine(string.Format("  \"WebRemoteAuthRequired\": {0},", WebRemoteAuthRequired.ToString().ToLowerInvariant()));

                    // Logo
                    sb.AppendLine(string.Format("  \"LogoFolderPath\": \"{0}\",", EscapeJson(LogoFolderPath)));
                    sb.AppendLine(string.Format("  \"LogoEnabled\": {0},", LogoEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"LastPlayedLogoFile\": \"{0}\",", EscapeJson(LastPlayedLogoFile)));
                    sb.AppendLine(string.Format("  \"LogoCustomX\": {0},", LogoCustomX));
                    sb.AppendLine(string.Format("  \"LogoCustomY\": {0},", LogoCustomY));
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"LogoScalePercent\": {0:F1},", LogoScalePercent));
                    sb.AppendLine(string.Format("  \"LogoPreset\": {0},", LogoPreset));

                    // Ticker
                    sb.AppendLine(string.Format("  \"TickerFolderPath\": \"{0}\",", EscapeJson(TickerFolderPath)));
                    sb.AppendLine(string.Format("  \"TickerEnabled\": {0},", TickerEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"LastPlayedTickerFile\": \"{0}\",", EscapeJson(LastPlayedTickerFile)));
                    sb.AppendLine(string.Format("  \"TickerHeightCanvasPx\": {0},", TickerHeightCanvasPx));

                    // Graphic
                    sb.AppendLine(string.Format("  \"GraphicFolderPath\": \"{0}\",", EscapeJson(GraphicFolderPath)));
                    sb.AppendLine(string.Format("  \"GraphicEnabled\": {0},", GraphicEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"LastPlayedGraphicFile\": \"{0}\",", EscapeJson(LastPlayedGraphicFile)));
                    sb.AppendLine(string.Format("  \"GraphicCustomX\": {0},", GraphicCustomX));
                    sb.AppendLine(string.Format("  \"GraphicCustomY\": {0},", GraphicCustomY));
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"GraphicScalePercent\": {0:F1},", GraphicScalePercent));
                    sb.AppendLine(string.Format("  \"GraphicPreset\": {0},", GraphicPreset));

                    // Now Playing Overlay
                    sb.AppendLine(string.Format("  \"NowPlayingEnabled\": {0},", NowPlayingEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"NowPlayingIntervalMinutes\": {0},", NowPlayingIntervalMinutes));
                    sb.AppendLine(string.Format("  \"NowPlayingDurationSeconds\": {0},", NowPlayingDurationSeconds));
                    sb.AppendLine(string.Format("  \"NowPlayingTextPercent\": {0},", NowPlayingTextPercent > 0 ? NowPlayingTextPercent : 100));
                    sb.AppendLine(string.Format("  \"NowPlayingCustomX\": {0},", NowPlayingCustomX));
                    sb.AppendLine(string.Format("  \"NowPlayingCustomY\": {0},", NowPlayingCustomY));
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"NowPlayingScalePercent\": {0:F1},", NowPlayingScalePercent));

                    // Ads
                    sb.AppendLine(string.Format("  \"AdsFolderPath\": \"{0}\",", EscapeJson(AdsFolderPath)));
                    sb.AppendLine(string.Format("  \"AdsEnabled\": {0},", AdsEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"AdsAutomaticBreaksEnabled\": {0},", AdsAutomaticBreaksEnabled.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"AdsIntervalMinutes\": {0},", AdsIntervalMinutes));
                    sb.AppendLine(string.Format("  \"AdsPerBreak\": {0},", AdsPerBreak));
                    sb.AppendLine(string.Format("  \"AdsTimerRunning\": {0},", AdsTimerRunning.ToString().ToLowerInvariant()));
                    sb.AppendLine(string.Format("  \"AdsVolumePercent\": {0},", AdsVolumePercent));
                    sb.AppendLine(string.Format("  \"LastPlayedAdFile\": \"{0}\",", EscapeJson(LastPlayedAdFile)));
                    sb.AppendLine(string.Format("  \"AdsCurrentIndex\": {0},", AdsCurrentIndex));
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  \"AdsTimerRemainingSeconds\": {0:F1},", AdsTimerRemainingSeconds));

                    // Window & UI
                    sb.AppendLine(string.Format("  \"WindowX\": {0},", WindowX));
                    sb.AppendLine(string.Format("  \"WindowY\": {0},", WindowY));
                    sb.AppendLine(string.Format("  \"WindowWidth\": {0},", WindowWidth));
                    sb.AppendLine(string.Format("  \"WindowHeight\": {0},", WindowHeight));
                    sb.AppendLine(string.Format("  \"WindowState\": {0},", WindowState));
                    sb.AppendLine(string.Format("  \"LayoutEditMode\": {0}", LayoutEditMode.ToString().ToLowerInvariant()));

                    sb.AppendLine("}");

                    File.WriteAllText(tempPath, sb.ToString(), Encoding.UTF8);

                    if (File.Exists(path))
                    {
                        try { File.Copy(path, backupPath, true); } catch { }
                        try { File.Delete(path); } catch { }
                    }

                    File.Move(tempPath, path);
                    Logger.Info("CONFIG", "Successful atomic save of configuration to: " + path);
                }
                catch (Exception ex)
                {
                    Logger.Error("CONFIG", "Save failure writing playout configuration to: " + path, ex);
                    if (File.Exists(tempPath))
                    {
                        try { File.Delete(tempPath); } catch { }
                    }
                }
            }
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            while (s.Contains("\\\\"))
            {
                s = s.Replace("\\\\", "\\");
            }
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static string UnescapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            while (s.Contains("\\\\"))
            {
                s = s.Replace("\\\\", "\\");
            }
            return s.Replace("\\\"", "\"");
        }
    }
}
