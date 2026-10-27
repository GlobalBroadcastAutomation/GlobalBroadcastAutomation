using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace GlobalBroadcastAutomation.Phase0
{
    public class PlayoutProgressBar : Control
    {
        private float _position;
        private bool _isDragging;
        public event EventHandler<float> SeekRequested;

        public float Position
        {
            get { return _position; }
            set
            {
                float clamped = Math.Max(0.0f, Math.Min(1.0f, value));
                if (Math.Abs(_position - clamped) > 0.001f)
                {
                    _position = clamped;
                    Invalidate();
                }
            }
        }

        public PlayoutProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Height = 14;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _isDragging = true;
                UpdatePositionFromMouse(e.X);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging && e.Button == MouseButtons.Left)
            {
                UpdatePositionFromMouse(e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isDragging)
            {
                _isDragging = false;
                UpdatePositionFromMouse(e.X);
            }
        }

        private void UpdatePositionFromMouse(int mouseX)
        {
            if (Width <= 0) return;
            float pos = Math.Max(0.0f, Math.Min(1.0f, (float)mouseX / Width));
            Position = pos;
            var handler = SeekRequested;
            if (handler != null)
            {
                handler(this, pos);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(24, 28, 36));

            int trackH = 4;
            int trackY = (Height - trackH) / 2;
            int totalW = Width;

            using (var bgBrush = new SolidBrush(Color.FromArgb(50, 60, 75)))
            {
                g.FillRectangle(bgBrush, 0, trackY, totalW, trackH);
            }

            int fillW = (int)Math.Round(totalW * _position);
            if (fillW > 0)
            {
                using (var fillBrush = new SolidBrush(Color.FromArgb(235, 45, 60)))
                {
                    g.FillRectangle(fillBrush, 0, trackY, fillW, trackH);
                }
            }

            int handleR = 5;
            int handleX = Math.Max(handleR, Math.Min(totalW - handleR, fillW));
            int handleY = Height / 2;
            using (var handleBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(handleBrush, handleX - handleR, handleY - handleR, handleR * 2, handleR * 2);
            }
        }
    }

    public class MainForm : Form
    {
        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);

        private sealed class SwfFolderUiBinding
        {
            public SwfOverlaySlot Slot;
            public FolderPlayoutController Controller;
            public CheckBox ChkEnable;
            public TextBox TxtPath;
            public Button BtnBrowse;
            public Button BtnRefresh;
            public Button BtnReset;
            public Label LblStatus;
        }

        private readonly SwfOverlaySlot _logoSlot;
        private readonly SwfOverlaySlot _tickerSlot;
        private readonly SwfOverlaySlot _graphicSlot;
        private readonly BroadcastOutputForm _outputForm;
        private readonly LibVlcVideoEngine _videoEngine;
        private readonly SwfRuntimeReport _runtimeReport;

        private readonly FolderPlayoutController _mediaController;
        private readonly FolderPlayoutController _logoController;
        private readonly FolderPlayoutController _tickerController;
        private readonly FolderPlayoutController _graphicController;
        private readonly PlayoutConfiguration _config;

        private readonly string _defaultLogoSwf;
        private readonly string _defaultTickerSwf;
        private readonly string _defaultGraphicSwf;
        private readonly string _corruptSwf;

        private SwfFolderUiBinding _logoBinding;
        private SwfFolderUiBinding _tickerBinding;
        private SwfFolderUiBinding _graphicBinding;

        private Label _lblOnAir;
        private Label _lblClock;
        private Label _lblPerfMetrics;

        // Section 1: Media
        private CheckBox _chkAutoMedia;
        private TextBox _txtMediaFolder;
        private Button _btnBrowseMediaFolder;
        private Button _btnRefreshMedia;
        private Label _lblMediaStatus;
        private ComboBox _cmbDisplays;
        private CheckBox _chkFullscreen;
        private ComboBox _cmbOutputResolution;
        private ComboBox _cmbVideoAspect;
        private Button _btnPrevious;
        private Button _btnPlayPause;
        private Button _btnNext;
        private PlayoutProgressBar _progressBar;
        private Label _lblPlaybackTime;
        private TrackBar _trackVolume;
        private Label _lblVolumePercent;

        // Section 3: Ads Playout & Scheduling
        private FolderPlayoutController _adsController;
        private LibVlcVideoEngine _adVideoEngine;
        private bool _userPausedRegularMedia = false;

        // Row 1: Ad Source
        private CheckBox _chkAdsEnabled;
        private TextBox _txtAdsFolder;
        private Button _btnBrowseAds;
        private Button _btnRefreshAds;
        private Button _btnStopAd;
        private DateTime _lastAdCheckpointUtc = DateTime.MinValue;

        // Row 2: Automatic Scheduling
        private CheckBox _chkAutoBreaks;
        private NumericUpDown _numIntervalMin;
        private NumericUpDown _numAdsPerBreak;
        private Button _btnStartTimer;
        private Label _lblCountdown;
        private Label _lblTimerState;

        // Row 3: Independent Ad Player
        private Button _btnAdPrev;
        private Button _btnAdPlayPause;
        private Button _btnAdNext;
        private PlayoutProgressBar _adProgressBar;
        private Label _lblAdPlaybackTime;
        private TrackBar _trackAdVolume;
        private Label _lblAdVolumePercent;
        private Label _lblAdCurrentInfo;

        // Ads Runtime State
        private bool _isAdBreakActive = false;
        private int _currentAdBreakTargetCount = 1;
        private int _currentAdBreakIndex = 0;
        private int _adConsecutiveFailureCount = 0;
        private const int MaxConsecutiveAdFailures = 3;
        private string _currentAdFilePath = null;
        private double _timerRemainingSeconds = 900.0;
        private long _lastTimerTickStopwatchTimestamp = 0;
        private bool _isTimerRunning = true;

        private ToolTip _toolTip;
        private RadioButton _radCleanBroadcastMode;
        private RadioButton _radLayoutEditMode;
        private TextBox _txtLogs;
        private bool _suppressEditorBarEvents;
        private bool _isInitializing = true;
        private long _pendingResumeTimeMs = 0;
        private string _pendingResumeFilePath = null;
        private int _seekRetryCount = 0;
        private long _pendingAdResumeTimeMs = 0;
        private string _pendingAdResumeFilePath = null;
        private int _adSeekRetryCount = 0;
        private DateTime _lastPeriodicPositionSaveUtc = DateTime.MinValue;
        private int _lastObservedMediaWidth = 0;
        private int _lastObservedMediaHeight = 0;

        private readonly System.Windows.Forms.Timer _telemetryTimer;
        private readonly System.Windows.Forms.Timer _playoutTickTimer;
        private readonly Process _currentProcess;
        private TimeSpan _lastCpuTime;
        private DateTime _lastCpuSampleWall;
        private readonly List<string> _benchmarkSamples = new List<string>();
        private readonly bool _autoTestMode;
        private int _autoTestTicks;

        public SwfOverlaySlot LogoSlot { get { return _logoSlot; } }
        public SwfOverlaySlot TickerSlot { get { return _tickerSlot; } }
        public SwfOverlaySlot GraphicSlot { get { return _graphicSlot; } }
        public BroadcastOutputForm OutputForm { get { return _outputForm; } }
        public LibVlcVideoEngine VideoEngine { get { return _videoEngine; } }
        public FolderPlayoutController MediaController { get { return _mediaController; } }

        public MainForm(bool autoTestMode = false)
        {
            _autoTestMode = autoTestMode;
            _currentProcess = Process.GetCurrentProcess();
            _lastCpuTime = _currentProcess.TotalProcessorTime;
            _lastCpuSampleWall = DateTime.UtcNow;

            Text = "Global Broadcast Automation — Playout Engine & Layout Editor";
            Size = new Size(990, 890);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(16, 16);
            BackColor = Color.FromArgb(24, 28, 36);
            ForeColor = Color.FromArgb(235, 240, 248);
            Font = new Font("Segoe UI", 9.0f, FontStyle.Regular);

            _runtimeReport = SwfRuntimeVerifier.InspectSystem();

            // 1. Load authoritative persistent configuration before controls or playback initialize
            _config = PlayoutConfiguration.Load();
            Logger.Info("CONFIG", "Authoritative configuration file path: " + PlayoutConfiguration.ConfigFilePath);

            // 2. Restore saved window geometry safely
            RestoreWindowGeometry();

            // 3. Ensure test assets exist once without redundant regeneration
            string genLogo, genTicker, genGraphic;
            SwfTestAssetGenerator.EnsureTestAssets(
                out genLogo,
                out genTicker,
                out genGraphic,
                out _corruptSwf);

            _defaultLogoSwf = ResolvePreferredSwfAsset(
                string.Empty,
                genLogo);
            _defaultTickerSwf = ResolvePreferredSwfAsset(
                string.Empty,
                genTicker);
            _defaultGraphicSwf = ResolvePreferredSwfAsset(
                string.Empty,
                genGraphic);

            // 4. Instantiate overlay slots & broadcast engine
            _logoSlot = new SwfOverlaySlot("Logo", OverlayPositionPreset.TopRight);
            _tickerSlot = new SwfOverlaySlot("Ticker", OverlayPositionPreset.BottomCenter);
            _graphicSlot = new SwfOverlaySlot("Graphic", OverlayPositionPreset.TopLeft);

            _outputForm = new BroadcastOutputForm(_logoSlot, _tickerSlot, _graphicSlot);
            _outputForm.OverlayInteractionUpdated += (s, e) =>
            {
                if (_isInitializing) return;
                SyncAllSlotControlsFromState();
                SaveCurrentStateDebounced();
            };
            _videoEngine = new LibVlcVideoEngine();
            _videoEngine.Volume = _config.MediaVolumePercent;
            _adVideoEngine = new LibVlcVideoEngine();
            _adVideoEngine.Volume = _config.AdsVolumePercent;

            // 5. Initialize Folder Controllers with Natural Sorting & File Watchers
            _mediaController = new FolderPlayoutController("Media", new string[] { ".mp4", ".mkv", ".avi", ".ts", ".mov", ".wmv", ".m4v", ".flv" });
            _logoController = new FolderPlayoutController("Logo", new string[] { ".swf" });
            _tickerController = new FolderPlayoutController("Ticker", new string[] { ".swf" });
            _graphicController = new FolderPlayoutController("Graphic", new string[] { ".swf" });
            _adsController = new FolderPlayoutController("Ads", new string[] { ".mp4", ".mkv", ".avi", ".ts", ".mov", ".wmv", ".m4v", ".flv" });

            WirePlayoutEvents();
            BuildInterface();

            Logger.OnLogLine += AppendLogLineThreadSafe;

            _telemetryTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _telemetryTimer.Tick += OnTelemetryTick;

            _playoutTickTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _playoutTickTimer.Tick += OnPlayoutTick;

            ResizeEnd += (s, e) => { if (!_isInitializing) SaveCurrentStateDebounced(); };
            LocationChanged += (s, e) => { if (!_isInitializing) SaveCurrentStateDebounced(); };

            Load += OnMainFormLoad;
        }

        public static string NormalizeDirectoryPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            string trimmed = path.Trim().Trim('"', '\'');
            if (string.IsNullOrEmpty(trimmed)) return string.Empty;

            trimmed = trimmed.Replace('/', '\\');

            bool isUnc = trimmed.StartsWith("\\\\");
            while (trimmed.Contains("\\\\\\"))
            {
                trimmed = trimmed.Replace("\\\\\\", "\\\\");
            }
            if (!isUnc)
            {
                while (trimmed.Contains("\\\\"))
                {
                    trimmed = trimmed.Replace("\\\\", "\\");
                }
            }

            if (trimmed.Length > 3 && trimmed.EndsWith("\\"))
            {
                trimmed = trimmed.TrimEnd('\\');
            }

            return trimmed;
        }

        private void RestoreWindowGeometry()
        {
            try
            {
                if (_config.WindowWidth >= 640 && _config.WindowHeight >= 480)
                {
                    Rectangle targetBounds = new Rectangle(_config.WindowX, _config.WindowY, _config.WindowWidth, _config.WindowHeight);
                    bool onScreen = false;
                    foreach (Screen scr in Screen.AllScreens)
                    {
                        if (scr.WorkingArea.IntersectsWith(targetBounds))
                        {
                            onScreen = true;
                            break;
                        }
                    }

                    if (onScreen)
                    {
                        Location = targetBounds.Location;
                        Size = targetBounds.Size;
                    }
                }

                if (_config.WindowState == 2)
                {
                    WindowState = FormWindowState.Maximized;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("CONFIG", "Could not restore window geometry: " + ex.Message);
            }
        }

        private static string ResolvePreferredSwfAsset(string realAssetPath, string fallbackGeneratedPath)
        {
            if (!string.IsNullOrEmpty(realAssetPath) && File.Exists(realAssetPath))
            {
                return realAssetPath;
            }
            return fallbackGeneratedPath;
        }

        public static void OpenWindowsExplorerSafe(string inputPath)
        {
            string targetPath = null;
            if (!string.IsNullOrEmpty(inputPath))
            {
                string p = NormalizeDirectoryPath(inputPath);
                if (Directory.Exists(p))
                {
                    try { targetPath = Path.GetFullPath(p); } catch { targetPath = p; }
                }
                else if (File.Exists(p))
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(p);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        {
                            targetPath = Path.GetFullPath(dir);
                        }
                    }
                    catch { }
                }
                else
                {
                    try
                    {
                        string cur = p;
                        while (!string.IsNullOrEmpty(cur))
                        {
                            cur = Path.GetDirectoryName(cur);
                            if (!string.IsNullOrEmpty(cur) && Directory.Exists(cur))
                            {
                                targetPath = Path.GetFullPath(cur);
                                break;
                            }
                        }
                    }
                    catch { }
                }
            }

            try
            {
                var psi = new ProcessStartInfo();
                psi.FileName = "explorer.exe";
                psi.UseShellExecute = true;

                if (!string.IsNullOrEmpty(targetPath) && Directory.Exists(targetPath))
                {
                    psi.Arguments = "\"" + targetPath + "\"";
                    Logger.Info("EXPLORER", "Opened Windows File Explorer at: " + targetPath);
                }
                else
                {
                    psi.Arguments = "shell:MyComputerFolder";
                    Logger.Info("EXPLORER", "Opened Windows File Explorer at This PC.");
                }

                Process.Start(psi);
            }
            catch (Exception ex)
            {
                Logger.Warn("EXPLORER", "Could not launch Windows File Explorer: " + ex.Message);
            }
        }

        private void WirePlayoutEvents()
        {
            // Media Playout Handlers
            _mediaController.PlayItemRequested += (filePath) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(PlayMediaFileSafe), filePath);
                    return;
                }
                PlayMediaFileSafe(filePath);
            };

            _mediaController.StatusChanged += (status) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(s => { if (_lblMediaStatus != null) _lblMediaStatus.Text = s; }), status);
                    return;
                }
                if (_lblMediaStatus != null) _lblMediaStatus.Text = status;
            };

            _videoEngine.MediaEnded += (s, e) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action(HandleMediaEndedThreadSafe));
                    return;
                }
                HandleMediaEndedThreadSafe();
            };

            _adVideoEngine.MediaEnded += (s, e) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action(HandleAdEndedThreadSafe));
                    return;
                }
                HandleAdEndedThreadSafe();
            };

            // Ads Playout Handlers
            _adsController.PlayItemRequested += (filePath) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(PlayAdFileSafe), filePath);
                    return;
                }
                PlayAdFileSafe(filePath);
            };

            _adsController.ClearRequested += () =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<List<string>, int>(HandleAdsPlaylistUpdated), new List<string>(), -1);
                    return;
                }
                HandleAdsPlaylistUpdated(new List<string>(), -1);
            };

            _adsController.StatusChanged += (status) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(s => UpdateAdsStatusDisplay()), status);
                    return;
                }
                UpdateAdsStatusDisplay();
            };

            _adsController.PlaylistUpdated += (list, idx) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<List<string>, int>(HandleAdsPlaylistUpdated), list, idx);
                    return;
                }
                HandleAdsPlaylistUpdated(list, idx);
            };

            // Logo SWF Playout Handlers
            _logoController.PlayItemRequested += (filePath) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(PlayLogoSwfSafe), filePath);
                    return;
                }
                PlayLogoSwfSafe(filePath);
            };

            _logoController.ClearRequested += () =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action(UnloadLogoSwf));
                    return;
                }
                UnloadLogoSwf();
            };

            _logoController.StatusChanged += (status) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(s => { if (_logoBinding != null && _logoBinding.LblStatus != null) _logoBinding.LblStatus.Text = s; }), status);
                    return;
                }
                if (_logoBinding != null && _logoBinding.LblStatus != null) _logoBinding.LblStatus.Text = status;
            };

            _logoController.PlaylistUpdated += (list, idx) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<List<string>, int>(HandleLogoPlaylistUpdated), list, idx);
                    return;
                }
                HandleLogoPlaylistUpdated(list, idx);
            };

            _logoSlot.AnimationCompleted += (s, e) =>
            {
                if (_logoController.IsEnabled && _logoController.ItemCount > 1)
                {
                    _logoController.PlayNext();
                }
            };

            // Ticker SWF Playout Handlers
            _tickerController.PlayItemRequested += (filePath) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(PlayTickerSwfSafe), filePath);
                    return;
                }
                PlayTickerSwfSafe(filePath);
            };

            _tickerController.ClearRequested += () =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action(UnloadTickerSwf));
                    return;
                }
                UnloadTickerSwf();
            };

            _tickerController.StatusChanged += (status) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(s => { if (_tickerBinding != null && _tickerBinding.LblStatus != null) _tickerBinding.LblStatus.Text = s; }), status);
                    return;
                }
                if (_tickerBinding != null && _tickerBinding.LblStatus != null) _tickerBinding.LblStatus.Text = status;
            };

            _tickerController.PlaylistUpdated += (list, idx) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<List<string>, int>(HandleTickerPlaylistUpdated), list, idx);
                    return;
                }
                HandleTickerPlaylistUpdated(list, idx);
            };

            _tickerSlot.AnimationCompleted += (s, e) =>
            {
                if (_tickerController.IsEnabled && _tickerController.ItemCount > 1)
                {
                    _tickerController.PlayNext();
                }
            };

            // Graphic SWF Playout Handlers
            _graphicController.PlayItemRequested += (filePath) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(PlayGraphicSwfSafe), filePath);
                    return;
                }
                PlayGraphicSwfSafe(filePath);
            };

            _graphicController.ClearRequested += () =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action(UnloadGraphicSwf));
                    return;
                }
                UnloadGraphicSwf();
            };

            _graphicController.StatusChanged += (status) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(s => { if (_graphicBinding != null && _graphicBinding.LblStatus != null) _graphicBinding.LblStatus.Text = s; }), status);
                    return;
                }
                if (_graphicBinding != null && _graphicBinding.LblStatus != null) _graphicBinding.LblStatus.Text = status;
            };

            _graphicController.PlaylistUpdated += (list, idx) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<List<string>, int>(HandleGraphicPlaylistUpdated), list, idx);
                    return;
                }
                HandleGraphicPlaylistUpdated(list, idx);
            };

            _graphicSlot.AnimationCompleted += (s, e) =>
            {
                if (_graphicController.IsEnabled && _graphicController.ItemCount > 1)
                {
                    _graphicController.PlayNext();
                }
            };

            _mediaController.PlaylistUpdated += (list, idx) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<List<string>, int>((l, i) =>
                    {
                        if (_lblMediaStatus != null)
                        {
                            string cur = (i >= 0 && i < l.Count) ? Path.GetFileName(l[i]) : "None";
                            _lblMediaStatus.Text = string.Format("Media {0}/{1}: {2}", i + 1, l.Count, cur);
                        }
                    }), list, idx);
                    return;
                }
                if (_lblMediaStatus != null)
                {
                    string cur = (idx >= 0 && idx < list.Count) ? Path.GetFileName(list[idx]) : "None";
                    _lblMediaStatus.Text = string.Format("Media {0}/{1}: {2}", idx + 1, list.Count, cur);
                }
            };
        }

        private void HandleMediaEndedThreadSafe()
        {
            _pendingResumeTimeMs = 0;
            _pendingResumeFilePath = null;
            _config.MediaPlaybackTimeMs = 0;
            _config.MediaPlaybackPositionSec = 0.0;

            if (_userPausedRegularMedia)
            {
                return;
            }

            // Normal regular video finished
            if (_mediaController.IsEnabled && _mediaController.ItemCount > 0)
            {
                _mediaController.PlayNext();
            }
            else if (!string.IsNullOrEmpty(_videoEngine.CurrentFilePath))
            {
                _videoEngine.LoadAndPlay(_videoEngine.CurrentFilePath, true);
            }
        }

        private void HandleAdEndedThreadSafe()
        {
            if (!_isAdBreakActive) return;
            Logger.Info("PLAYOUT-ADS", string.Format("Ad {0}/{1} finished natural playback (EOF).", _currentAdBreakIndex, _currentAdBreakTargetCount));
            OnAdInBreakFinished();
        }

        private void PlayAdFileSafe(string filePath)
        {
            if (_isAdBreakActive)
            {
                PlayAdFileInBreak(filePath);
            }
            else
            {
                StartAdBreak(1);
            }
        }

        private void StopAdAction()
        {
            if (!_isAdBreakActive && (_adVideoEngine == null || !_adVideoEngine.IsPlaying))
            {
                Logger.Info("PLAYOUT-ADS", "Stop Ad clicked, but no ad is currently playing.");
                return;
            }

            Logger.Info("PLAYOUT-ADS", "Stop Ad clicked: stopping active ad, cancelling ad break, and restoring regular program.");
            AdRecoveryManager.Clear();
            FinishAdBreak();
            if (_adProgressBar != null) _adProgressBar.Position = 0;
            if (_lblAdPlaybackTime != null) _lblAdPlaybackTime.Text = "00:00 / 00:00";
        }

        private void StartAdBreak(int requestedAdCount)
        {
            if (_isAdBreakActive)
            {
                Logger.Info("PLAYOUT-ADS", "Ad break is already in progress. Ignoring duplicate start request.");
                return;
            }

            if (_adsController == null || _adsController.ItemCount == 0)
            {
                Logger.Warn("PLAYOUT-ADS", "Cannot start ad break: no playable ad files available in " + _config.AdsFolderPath);
                UpdateAdsStatusDisplay();
                return;
            }

            _isAdBreakActive = true;
            _currentAdBreakTargetCount = Math.Max(1, requestedAdCount);
            _currentAdBreakIndex = 0;
            _adConsecutiveFailureCount = 0;

            // 1. Pause regular media if playing, preserving its exact playback position and timeline
            if (_videoEngine != null && _videoEngine.IsPlaying)
            {
                _videoEngine.Pause();
                Logger.Info("PLAYOUT-ADS", string.Format("Paused regular media '{0}' at {1:mm\\:ss} for ad break.",
                    Path.GetFileName(_videoEngine.CurrentFilePath),
                    TimeSpan.FromMilliseconds(_videoEngine.GetTimeMs())));
            }

            // 2. Hide ticker and graphic on broadcast output, show ad video viewport
            if (_outputForm != null)
            {
                _outputForm.IsAdBreakActive = true;
            }

            // 3. Save initial recovery checkpoint
            long curRegMs = (_videoEngine != null && _videoEngine.GetTimeMs() > 0) ? _videoEngine.GetTimeMs() : _config.MediaPlaybackTimeMs;
            string curRegPath = (_videoEngine != null && !string.IsNullOrEmpty(_videoEngine.CurrentFilePath)) ? _videoEngine.CurrentFilePath : _config.LastPlayedMediaFile;
            var initialCheckpoint = new AdRecoveryData
            {
                IsRecoveryPending = true,
                IsAdBreakActive = true,
                IsAdPlaying = true,
                CurrentAdFilePath = _adsController.CurrentFilePath ?? string.Empty,
                CurrentAdIndex = _adsController.CurrentIndex,
                AdPlaybackPositionMs = 0,
                TotalAdsInBreak = _currentAdBreakTargetCount,
                AdsRemainingInBreak = _currentAdBreakTargetCount,
                RegularMediaFilePath = curRegPath ?? string.Empty,
                RegularMediaPositionMs = curRegMs,
                PreviousTickerEnabled = _tickerSlot != null && _tickerSlot.Enabled,
                PreviousGraphicEnabled = _graphicSlot != null && _graphicSlot.Enabled,
                AutoBreaksEnabled = _config.AdsAutomaticBreaksEnabled
            };
            AdRecoveryManager.SaveCheckpoint(initialCheckpoint);

            // 4. Begin first ad in the break
            AdvanceToNextAdInBreak();
        }

        private void AdvanceToNextAdInBreak()
        {
            if (!_isAdBreakActive) return;

            if (_currentAdBreakIndex >= _currentAdBreakTargetCount)
            {
                FinishAdBreak();
                return;
            }

            _currentAdBreakIndex++;

            string nextAdPath = _adsController.CurrentFilePath;
            _adsController.SelectNext();

            if (string.IsNullOrEmpty(nextAdPath) || !File.Exists(nextAdPath))
            {
                nextAdPath = _adsController.CurrentFilePath;
            }

            if (string.IsNullOrEmpty(nextAdPath) || !File.Exists(nextAdPath))
            {
                _adConsecutiveFailureCount++;
                Logger.Warn("PLAYOUT-ADS", "Could not locate valid ad file for slot " + _currentAdBreakIndex);
                if (_adConsecutiveFailureCount >= MaxConsecutiveAdFailures)
                {
                    Logger.Error("PLAYOUT-ADS", "Consecutive ad failures reached threshold; terminating ad break.");
                    FinishAdBreak();
                    return;
                }
                AdvanceToNextAdInBreak();
                return;
            }

            PlayAdFileInBreak(nextAdPath);
        }

        private void PlayAdFileInBreak(string adFilePath)
        {
            if (!File.Exists(adFilePath))
            {
                _adConsecutiveFailureCount++;
                Logger.Warn("PLAYOUT-ADS", "Ad file not found: " + adFilePath);
                if (_adConsecutiveFailureCount >= MaxConsecutiveAdFailures)
                {
                    FinishAdBreak();
                    return;
                }
                AdvanceToNextAdInBreak();
                return;
            }

            _currentAdFilePath = adFilePath;
            _config.LastPlayedAdFile = adFilePath;
            if (_adsController != null)
            {
                _config.AdsCurrentIndex = _adsController.CurrentIndex;
            }
            if (!_isInitializing) SaveCurrentStateDebounced();

            Logger.Info("PLAYOUT-ADS", string.Format("Playing ad {0}/{1} on independent ad player: {2}",
                _currentAdBreakIndex, _currentAdBreakTargetCount, Path.GetFileName(adFilePath)));

            bool ok = _adVideoEngine.LoadAndPlay(adFilePath, false);
            if (!ok)
            {
                _adConsecutiveFailureCount++;
                Logger.Warn("PLAYOUT-ADS", "Failed to start ad video: " + adFilePath);
                if (_adConsecutiveFailureCount >= MaxConsecutiveAdFailures)
                {
                    FinishAdBreak();
                    return;
                }
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Thread.Sleep(200);
                    BeginInvoke(new Action(AdvanceToNextAdInBreak));
                });
                return;
            }

            _adConsecutiveFailureCount = 0;
            if (_btnAdPlayPause != null) _btnAdPlayPause.Text = "❚❚";
            UpdateAdsStatusDisplay();

            // Checkpoint active ad playout state
            try
            {
                long curRegMs = (_videoEngine != null && _videoEngine.GetTimeMs() > 0) ? _videoEngine.GetTimeMs() : _config.MediaPlaybackTimeMs;
                string curRegPath = (_videoEngine != null && !string.IsNullOrEmpty(_videoEngine.CurrentFilePath)) ? _videoEngine.CurrentFilePath : _config.LastPlayedMediaFile;
                int remainingAds = Math.Max(1, _currentAdBreakTargetCount - _currentAdBreakIndex + 1);
                var adCheckpoint = new AdRecoveryData
                {
                    IsRecoveryPending = true,
                    IsAdBreakActive = true,
                    IsAdPlaying = true,
                    CurrentAdFilePath = adFilePath,
                    CurrentAdIndex = _adsController != null ? _adsController.CurrentIndex : 0,
                    AdPlaybackPositionMs = 0,
                    TotalAdsInBreak = _currentAdBreakTargetCount,
                    AdsRemainingInBreak = remainingAds,
                    RegularMediaFilePath = curRegPath ?? string.Empty,
                    RegularMediaPositionMs = curRegMs,
                    PreviousTickerEnabled = _tickerSlot != null && _tickerSlot.Enabled,
                    PreviousGraphicEnabled = _graphicSlot != null && _graphicSlot.Enabled,
                    AutoBreaksEnabled = _config.AdsAutomaticBreaksEnabled
                };
                AdRecoveryManager.SaveCheckpoint(adCheckpoint);
            }
            catch { }
        }

        private void OnAdInBreakFinished()
        {
            if (!_isAdBreakActive) return;

            Logger.Info("PLAYOUT-ADS", string.Format("Ad {0}/{1} in break completed.", _currentAdBreakIndex, _currentAdBreakTargetCount));

            if (_currentAdBreakIndex < _currentAdBreakTargetCount)
            {
                AdvanceToNextAdInBreak();
            }
            else
            {
                FinishAdBreak();
            }
        }

        private void FinishAdBreak()
        {
            if (!_isAdBreakActive) return;
            _isAdBreakActive = false;
            _currentAdFilePath = null;
            _currentAdBreakIndex = 0;

            // Clear crash-recovery checkpoint since break completed/terminated
            AdRecoveryManager.Clear();

            Logger.Info("PLAYOUT-ADS", "=== AD BREAK COMPLETED ===");

            // 1. Stop ad engine
            try
            {
                if (_adVideoEngine != null)
                {
                    _adVideoEngine.Stop();
                }
            }
            catch { }

            // 2. Guaranteed restoration of Ticker and Graphic SWF overlays & broadcast canvas layout
            try
            {
                if (_outputForm != null)
                {
                    _outputForm.IsAdBreakActive = false;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("PLAYOUT-ADS", "Error restoring broadcast overlay state: " + ex.Message, ex);
            }

            // 3. Restart the countdown timer from configured interval minutes
            _timerRemainingSeconds = Math.Max(1, _config.AdsIntervalMinutes) * 60.0;
            _config.AdsTimerRemainingSeconds = _timerRemainingSeconds;
            _lastTimerTickStopwatchTimestamp = Stopwatch.GetTimestamp();
            SaveCurrentStateDebounced();

            // 4. Resume regular media unless user explicitly paused it
            if (!_userPausedRegularMedia && _videoEngine != null && !string.IsNullOrEmpty(_videoEngine.CurrentFilePath))
            {
                Logger.Info("PLAYOUT-ADS", string.Format(
                    "Resuming regular media '{0}' at {1:mm\\:ss}",
                    Path.GetFileName(_videoEngine.CurrentFilePath),
                    TimeSpan.FromMilliseconds(_videoEngine.GetTimeMs())));
                _videoEngine.Resume();
            }
            else if (!_userPausedRegularMedia && _mediaController != null && _mediaController.IsEnabled && _mediaController.ItemCount > 0)
            {
                _mediaController.PlayNext();
            }

            if (_btnAdPlayPause != null) _btnAdPlayPause.Text = "▶";
            UpdatePlayPauseButtonState();
            UpdateAdsStatusDisplay();
        }

        private void UpdateAdBreakTimer()
        {
            long currentTimestamp = Stopwatch.GetTimestamp();
            double elapsedSec = _lastTimerTickStopwatchTimestamp != 0
                ? (double)(currentTimestamp - _lastTimerTickStopwatchTimestamp) / Stopwatch.Frequency
                : 0.0;
            _lastTimerTickStopwatchTimestamp = currentTimestamp;

            if (!_config.AdsEnabled || !_config.AdsAutomaticBreaksEnabled)
            {
                return;
            }

            if (_isAdBreakActive)
            {
                // Timer is paused while an ad break is on air
                return;
            }

            if (_adsController == null || _adsController.ItemCount == 0)
            {
                // Suspend automatic countdown while no playable ads exist in the folder
                return;
            }

            if (!_isTimerRunning)
            {
                return;
            }

            if (elapsedSec > 0 && elapsedSec < 10.0)
            {
                _timerRemainingSeconds -= elapsedSec;
            }
            else if (elapsedSec >= 10.0)
            {
                _timerRemainingSeconds -= 1.0;
            }

            if (_timerRemainingSeconds <= 0)
            {
                _timerRemainingSeconds = 0;
                TriggerScheduledAdBreak();
            }
        }

        private void TriggerScheduledAdBreak()
        {
            if (_isAdBreakActive) return;

            if (!_config.AdsEnabled || _adsController == null || _adsController.ItemCount == 0)
            {
                Logger.Warn("PLAYOUT-ADS", "Ad timer reached 00:00, but no playable ads are configured. Suspending countdown until ads are added.");
                _timerRemainingSeconds = _config.AdsIntervalMinutes * 60.0;
                _config.AdsTimerRemainingSeconds = _timerRemainingSeconds;
                _lastTimerTickStopwatchTimestamp = Stopwatch.GetTimestamp();
                SaveCurrentStateDebounced();
                UpdateAdsStatusDisplay();
                return;
            }

            Logger.Info("PLAYOUT-ADS", string.Format("Ad break timer expired. Triggering scheduled break ({0} ad(s)).", _config.AdsPerBreak));
            StartAdBreak(_config.AdsPerBreak);
        }

        private void CommitAdsFolderPath(bool forceRefresh = false)
        {
            if (_isInitializing || _txtAdsFolder == null) return;
            string raw = _txtAdsFolder.Text;
            string normalized = NormalizeDirectoryPath(raw);

            if (File.Exists(normalized))
            {
                string parentDir = Path.GetDirectoryName(normalized);
                if (!string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
                {
                    _config.LastPlayedAdFile = normalized;
                    normalized = parentDir;
                    _txtAdsFolder.Text = normalized;
                }
            }

            bool folderChanged = !string.Equals(_config.AdsFolderPath, normalized, StringComparison.OrdinalIgnoreCase);
            if (folderChanged)
            {
                _config.LastPlayedAdFile = string.Empty;
                _config.AdsCurrentIndex = 0;
                _config.AdsFolderPath = normalized;

                if (Directory.Exists(normalized))
                {
                    Logger.Info("PLAYOUT-ADS", "Scanning ads folder: " + normalized);
                    _adsController.SetFolder(normalized, false, _config.LastPlayedAdFile, _config.AdsCurrentIndex);
                }
                else if (!string.IsNullOrEmpty(normalized))
                {
                    Logger.Warn("PLAYOUT-ADS", "Ads folder currently unavailable: " + normalized);
                }
                else
                {
                    _adsController.SetFolder(string.Empty, false);
                }
            }
            else if (forceRefresh)
            {
                // Folder path didn't change: Non-disruptive refresh without interrupting active ad or timer!
                RefreshAdsPlaylist();
            }
            SaveCurrentStateDebounced();
            UpdateAdsStatusDisplay();
        }

        private void UpdateAdsStatusDisplay()
        {
            if (_btnStartTimer != null)
            {
                _btnStartTimer.Text = _isTimerRunning ? "⏸ Pause" : "▶ Start";
            }

            // Update Countdown and Timer state
            if (_lblCountdown != null && _lblTimerState != null)
            {
                if (_isAdBreakActive)
                {
                    _lblTimerState.Text = "● On Air";
                    _lblTimerState.ForeColor = Color.FromArgb(255, 140, 40);
                    _lblCountdown.Text = string.Format("Ad Break On Air ({0}/{1})", _currentAdBreakIndex, _currentAdBreakTargetCount);
                    _lblCountdown.ForeColor = Color.FromArgb(255, 160, 50);
                }
                else if (!_config.AdsEnabled)
                {
                    _lblTimerState.Text = "● Disabled";
                    _lblTimerState.ForeColor = Color.FromArgb(145, 160, 180);
                    _lblCountdown.Text = "Ads Disabled";
                    _lblCountdown.ForeColor = Color.FromArgb(145, 160, 180);
                }
                else if (!_config.AdsAutomaticBreaksEnabled)
                {
                    _lblTimerState.Text = "● Standby";
                    _lblTimerState.ForeColor = Color.FromArgb(145, 160, 180);
                    _lblCountdown.Text = "Auto Breaks Off";
                    _lblCountdown.ForeColor = Color.FromArgb(145, 160, 180);
                }
                else if (_adsController == null || _adsController.ItemCount == 0)
                {
                    _lblTimerState.Text = "● Standby";
                    _lblTimerState.ForeColor = Color.FromArgb(145, 160, 180);
                    _lblCountdown.Text = "No Playable Ads";
                    _lblCountdown.ForeColor = Color.FromArgb(145, 160, 180);
                }
                else if (!_isTimerRunning)
                {
                    _lblTimerState.Text = "● Paused";
                    _lblTimerState.ForeColor = Color.FromArgb(255, 190, 80);
                    TimeSpan rem = TimeSpan.FromSeconds(Math.Max(0, (int)_timerRemainingSeconds));
                    _lblCountdown.Text = string.Format("Next break in {0:mm\\:ss} (Paused)", rem);
                    _lblCountdown.ForeColor = Color.FromArgb(255, 200, 100);
                }
                else
                {
                    _lblTimerState.Text = "● Timer Running";
                    _lblTimerState.ForeColor = Color.FromArgb(80, 220, 120);
                    TimeSpan rem = TimeSpan.FromSeconds(Math.Max(0, (int)Math.Ceiling(_timerRemainingSeconds)));
                    _lblCountdown.Text = string.Format("Next break in {0:mm\\:ss}", rem);
                    _lblCountdown.ForeColor = Color.FromArgb(100, 225, 255);
                }
            }

            // Update Current Ad info and playback controls
            int count = _adsController != null ? _adsController.ItemCount : 0;
            int curIdx = _adsController != null ? _adsController.CurrentIndex : -1;
            string curFile = _adsController != null ? _adsController.CurrentFilePath : null;
            string adFileName = !string.IsNullOrEmpty(curFile) ? Path.GetFileName(curFile) : "None";

            if (_lblAdCurrentInfo != null)
            {
                if (_isAdBreakActive)
                {
                    string activeName = !string.IsNullOrEmpty(_currentAdFilePath) ? Path.GetFileName(_currentAdFilePath) : adFileName;
                    _lblAdCurrentInfo.Text = string.Format("On Air ({0}/{1}): {2}", _currentAdBreakIndex, _currentAdBreakTargetCount, TruncateString(activeName, 26));
                    _lblAdCurrentInfo.ForeColor = Color.FromArgb(255, 160, 50);
                }
                else if (!_config.AdsEnabled)
                {
                    _lblAdCurrentInfo.Text = "Ads: Disabled";
                    _lblAdCurrentInfo.ForeColor = Color.FromArgb(145, 160, 180);
                }
                else
                {
                    _lblAdCurrentInfo.Text = count > 0
                        ? string.Format("Ad {0}/{1}: {2}", Math.Max(1, curIdx + 1), count, TruncateString(adFileName, 26))
                        : "Ad: None loaded";
                    _lblAdCurrentInfo.ForeColor = Color.FromArgb(180, 225, 255);
                }
            }

            if (_btnAdPlayPause != null)
            {
                if (_isAdBreakActive)
                {
                    bool isPlaying = _adVideoEngine != null && _adVideoEngine.IsPlaying;
                    _btnAdPlayPause.Text = isPlaying ? "❚❚" : "▶";
                }
                else
                {
                    _btnAdPlayPause.Text = "▶";
                }
            }
        }

        private static string TruncateString(string str, int maxLen)
        {
            if (string.IsNullOrEmpty(str) || str.Length <= maxLen) return str ?? string.Empty;
            return str.Substring(0, maxLen - 3) + "...";
        }

        private void PlayMediaFileSafe(string filePath)
        {
            if (!File.Exists(filePath))
            {
                Logger.Warn("PLAYOUT-MEDIA", "File not found: " + filePath + ". Advancing immediately to next video.");
                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                _config.MediaPlaybackTimeMs = 0;
                _config.MediaPlaybackPositionSec = 0.0;
                _mediaController.PlayNext();
                return;
            }

            bool isResumingStartup = (_pendingResumeTimeMs > 0 && !string.IsNullOrEmpty(_pendingResumeFilePath) &&
                                      string.Equals(filePath, _pendingResumeFilePath, StringComparison.OrdinalIgnoreCase));

            if (!isResumingStartup)
            {
                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                _config.MediaPlaybackTimeMs = 0;
                _config.MediaPlaybackPositionSec = 0.0;
            }

            _config.LastPlayedMediaFile = filePath;
            _config.MediaCurrentIndex = _mediaController.CurrentIndex;
            _lastObservedMediaWidth = 0;
            _lastObservedMediaHeight = 0;
            if (!_isInitializing) SaveCurrentStateDebounced();

            bool ok = _videoEngine.LoadAndPlay(filePath, false);
            if (!ok)
            {
                Logger.Warn("PLAYOUT-MEDIA", "Failed to play video: " + filePath + ". Advancing to next video.");
                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Thread.Sleep(250);
                    _mediaController.PlayNext();
                });
                return;
            }

            // If an ad break is active or user paused regular media, keep it paused
            if (_isAdBreakActive || _userPausedRegularMedia)
            {
                _videoEngine.Pause();
            }

            ApplyOutputAndVideoLayout();
            UpdatePlayPauseButtonState();
            UpdateAdsStatusDisplay();
        }

        private void UnloadLogoSwf()
        {
            _logoSlot.Unload();
            _config.LastPlayedLogoFile = string.Empty;
            if (!_isInitializing) SaveCurrentStateDebounced();
            if (_logoBinding != null && _logoBinding.LblStatus != null)
            {
                _logoBinding.LblStatus.Text = "Folder empty / No SWF files";
                _logoBinding.LblStatus.ForeColor = Color.FromArgb(145, 160, 180);
            }
            Logger.Info("RENDERER-LOGO", "Logo unloaded and cleared from broadcast output.");
        }

        private void HandleLogoPlaylistUpdated(List<string> list, int idx)
        {
            if (list == null || list.Count == 0)
            {
                UnloadLogoSwf();
                return;
            }

            if (idx >= 0 && idx < list.Count)
            {
                string targetFile = list[idx];
                string fileName = Path.GetFileName(targetFile);
                if (_logoBinding != null && _logoBinding.LblStatus != null)
                {
                    _logoBinding.LblStatus.Text = string.Format("Active {0}/{1}: {2}", idx + 1, list.Count, fileName);
                    _logoBinding.LblStatus.ForeColor = Color.FromArgb(180, 225, 255);
                }

                if (!_logoSlot.IsLoaded || !string.Equals(_config.LastPlayedLogoFile, targetFile, StringComparison.OrdinalIgnoreCase))
                {
                    PlayLogoSwfSafe(targetFile);
                }
            }
        }

        private void PlayLogoSwfSafe(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                UnloadLogoSwf();
                return;
            }

            _config.LastPlayedLogoFile = filePath;
            if (!_isInitializing) SaveCurrentStateDebounced();

            if (_logoSlot.LoadSwfSafe(filePath))
            {
                if (_config.LogoCustomX >= 0 && _config.LogoCustomY >= 0)
                {
                    _logoSlot.SetCustomPositionAndScale(_config.LogoCustomX, _config.LogoCustomY, _config.LogoScalePercent, _outputForm.CanvasWidth, _outputForm.CanvasHeight);
                }
                else
                {
                    _logoSlot.UpdateActualRenderRect(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                }
                Logger.Info("RENDERER-LOGO", string.Format("Renderer updated with active logo: '{0}'", Path.GetFileName(filePath)));
            }
            else
            {
                Logger.Warn("PLAYOUT-LOGO", "Failed to load SWF: " + filePath + ". Skipping to next logo.");
                _logoController.PlayNext();
            }
        }

        private void UnloadTickerSwf()
        {
            _tickerSlot.Unload();
            _config.LastPlayedTickerFile = string.Empty;
            if (!_isInitializing) SaveCurrentStateDebounced();
            if (_tickerBinding != null && _tickerBinding.LblStatus != null)
            {
                _tickerBinding.LblStatus.Text = "Folder empty / No SWF files";
                _tickerBinding.LblStatus.ForeColor = Color.FromArgb(145, 160, 180);
            }
            if (_outputForm != null)
            {
                _outputForm.SyncOverlayBounds();
            }
            Logger.Info("RENDERER-TICKER", "Ticker stopped, unloaded and cleared from broadcast output.");
        }

        private void HandleTickerPlaylistUpdated(List<string> list, int idx)
        {
            if (list == null || list.Count == 0)
            {
                UnloadTickerSwf();
                return;
            }

            if (idx >= 0 && idx < list.Count)
            {
                string targetFile = list[idx];
                string fileName = Path.GetFileName(targetFile);
                if (_tickerBinding != null && _tickerBinding.LblStatus != null)
                {
                    _tickerBinding.LblStatus.Text = string.Format("Active {0}/{1}: {2}", idx + 1, list.Count, fileName);
                    _tickerBinding.LblStatus.ForeColor = Color.FromArgb(180, 225, 255);
                }

                if (!_tickerSlot.IsLoaded || !string.Equals(_config.LastPlayedTickerFile, targetFile, StringComparison.OrdinalIgnoreCase))
                {
                    PlayTickerSwfSafe(targetFile);
                }
            }
        }

        private void PlayTickerSwfSafe(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                UnloadTickerSwf();
                return;
            }

            _config.LastPlayedTickerFile = filePath;
            if (!_isInitializing) SaveCurrentStateDebounced();

            if (_tickerSlot.LoadSwfSafe(filePath))
            {
                int tickerH = _config.TickerHeightCanvasPx > 0 ? _config.TickerHeightCanvasPx : 100;
                _tickerSlot.TickerHeightCanvasPx = tickerH;
                _tickerSlot.UpdateActualRenderRect(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                _outputForm.SyncOverlayBounds();
                Logger.Info("RENDERER-TICKER", string.Format("Renderer updated with active ticker: '{0}'", Path.GetFileName(filePath)));
            }
            else
            {
                Logger.Warn("PLAYOUT-TICKER", "Failed to load ticker SWF: " + filePath + ". Skipping to next ticker.");
                _tickerController.PlayNext();
            }
        }

        private void UnloadGraphicSwf()
        {
            _graphicSlot.Unload();
            _config.LastPlayedGraphicFile = string.Empty;
            if (!_isInitializing) SaveCurrentStateDebounced();
            if (_graphicBinding != null && _graphicBinding.LblStatus != null)
            {
                _graphicBinding.LblStatus.Text = "Folder empty / No SWF files";
                _graphicBinding.LblStatus.ForeColor = Color.FromArgb(145, 160, 180);
            }
            Logger.Info("RENDERER-GRAPHIC", "Graphic stopped, unloaded and cleared from broadcast output.");
        }

        private void HandleGraphicPlaylistUpdated(List<string> list, int idx)
        {
            if (list == null || list.Count == 0)
            {
                UnloadGraphicSwf();
                return;
            }

            if (idx >= 0 && idx < list.Count)
            {
                string targetFile = list[idx];
                string fileName = Path.GetFileName(targetFile);
                if (_graphicBinding != null && _graphicBinding.LblStatus != null)
                {
                    _graphicBinding.LblStatus.Text = string.Format("Active {0}/{1}: {2}", idx + 1, list.Count, fileName);
                    _graphicBinding.LblStatus.ForeColor = Color.FromArgb(180, 225, 255);
                }

                if (!_graphicSlot.IsLoaded || !string.Equals(_config.LastPlayedGraphicFile, targetFile, StringComparison.OrdinalIgnoreCase))
                {
                    PlayGraphicSwfSafe(targetFile);
                }
            }
        }

        private void PlayGraphicSwfSafe(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                UnloadGraphicSwf();
                return;
            }

            _config.LastPlayedGraphicFile = filePath;
            if (!_isInitializing) SaveCurrentStateDebounced();

            if (_graphicSlot.LoadSwfSafe(filePath))
            {
                if (_config.GraphicCustomX >= 0 && _config.GraphicCustomY >= 0)
                {
                    _graphicSlot.SetCustomPositionAndScale(_config.GraphicCustomX, _config.GraphicCustomY, _config.GraphicScalePercent, _outputForm.CanvasWidth, _outputForm.CanvasHeight);
                }
                else
                {
                    _graphicSlot.UpdateActualRenderRect(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                }
                Logger.Info("RENDERER-GRAPHIC", string.Format("Renderer updated with active graphic: '{0}'", Path.GetFileName(filePath)));
            }
            else
            {
                Logger.Warn("PLAYOUT-GRAPHIC", "Failed to load graphic SWF: " + filePath + ". Skipping to next graphic.");
                _graphicController.PlayNext();
            }
        }

        private void HandleAdsPlaylistUpdated(List<string> list, int idx)
        {
            if (list == null || list.Count == 0)
            {
                if (_isAdBreakActive)
                {
                    Logger.Info("PLAYOUT-ADS", "Ads folder is empty during active ad break. Stopping ad break immediately and restoring program.");
                    StopAdAction();
                }
                else if (_adVideoEngine != null && _adVideoEngine.IsPlaying)
                {
                    _adVideoEngine.Stop();
                }
                _currentAdFilePath = null;
                _config.LastPlayedAdFile = string.Empty;
                _config.AdsCurrentIndex = -1;
                SaveCurrentStateDebounced();
                UpdateAdsStatusDisplay();
                Logger.Info("RENDERER-ADS", "Ad player cleared: no ads remaining in folder.");
                return;
            }

            if (_isAdBreakActive && !string.IsNullOrEmpty(_currentAdFilePath) && !File.Exists(_currentAdFilePath))
            {
                Logger.Warn("PLAYOUT-ADS", "Currently playing ad file was deleted from disk: " + _currentAdFilePath + ". Advancing to next ad in break.");
                AdvanceToNextAdInBreak();
            }

            UpdateAdsStatusDisplay();
        }

        public void RefreshMediaPlaylist()
        {
            if (_mediaController != null)
            {
                _mediaController.RefreshPlaylist(false);
            }
        }

        public void RefreshLogoPlaylist()
        {
            if (_logoController != null)
            {
                _logoController.RefreshPlaylist(false);
            }
        }

        public void RefreshTickerPlaylist()
        {
            if (_tickerController != null)
            {
                _tickerController.RefreshPlaylist(false);
            }
        }

        public void RefreshGraphicPlaylist()
        {
            if (_graphicController != null)
            {
                _graphicController.RefreshPlaylist(false);
            }
        }

        public void RefreshAdsPlaylist()
        {
            if (_adsController != null)
            {
                _adsController.RefreshPlaylist(false);
            }
        }

        private void CommitMediaFolderPath(bool forceRefresh = false)
        {
            if (_isInitializing || _txtMediaFolder == null) return;
            string raw = _txtMediaFolder.Text;
            string normalized = NormalizeDirectoryPath(raw);

            if (File.Exists(normalized))
            {
                string parentDir = Path.GetDirectoryName(normalized);
                if (!string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
                {
                    _config.LastPlayedMediaFile = normalized;
                    normalized = parentDir;
                    _txtMediaFolder.Text = normalized;
                }
            }

            bool folderChanged = !string.Equals(_config.MediaFolderPath, normalized, StringComparison.OrdinalIgnoreCase);
            if (folderChanged)
            {
                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                _config.MediaPlaybackTimeMs = 0;
                _config.MediaPlaybackPositionSec = 0.0;
                _config.LastPlayedMediaFile = string.Empty;
                _config.MediaCurrentIndex = 0;
                _config.MediaFolderPath = normalized;

                if (Directory.Exists(normalized))
                {
                    _lblMediaStatus.Text = "Status: Loading folder...";
                    _lblMediaStatus.ForeColor = Color.FromArgb(130, 220, 255);
                    _mediaController.SetFolder(normalized, _config.MediaEnabled, _config.LastPlayedMediaFile, _config.MediaCurrentIndex);
                }
                else if (!string.IsNullOrEmpty(normalized))
                {
                    _lblMediaStatus.Text = "Warning: Folder currently unavailable: " + normalized;
                    _lblMediaStatus.ForeColor = Color.FromArgb(255, 180, 80);
                }
            }
            else if (forceRefresh)
            {
                // Folder path didn't change: Refresh playlist in memory without interrupting active playback!
                RefreshMediaPlaylist();
            }
            SaveCurrentStateDebounced();
        }

        private void BuildInterface()
        {
            // 1. Top Header Bar
            var headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 58,
                BackColor = Color.FromArgb(16, 20, 28),
                Padding = new Padding(12)
            };

            _lblOnAir = new Label
            {
                Text = "● ON AIR — GLOBAL BROADCAST AUTOMATION",
                ForeColor = Color.FromArgb(255, 60, 75),
                Font = new Font("Segoe UI", 12.0f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(14, 8)
            };

            _lblPerfMetrics = new Label
            {
                Text = "CPU: 0.0% | RAM: 0 MB",
                ForeColor = Color.FromArgb(130, 220, 255),
                Font = new Font("Consolas", 9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(14, 34)
            };

            _lblClock = new Label
            {
                Text = DateTime.Now.ToString("HH:mm:ss"),
                ForeColor = Color.White,
                Font = new Font("Consolas", 15.0f, FontStyle.Bold),
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(845, 14)
            };

            headerPanel.Controls.Add(_lblOnAir);
            headerPanel.Controls.Add(_lblPerfMetrics);
            headerPanel.Controls.Add(_lblClock);

            // 2. Main scrollable container
            var mainContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10),
                AutoScroll = true
            };

            int y = 6;

            // =========================================================================
            // Section 1: Media Playback & Output Display Settings
            // =========================================================================
            var grpVideo = CreateGroupBox("1. Media Playout (Continuous Video Folder) && Output Display", 10, y, 945, 150);
            y += 156;

            // Row 1: Display Monitor + Fullscreen + Canvas Resolution
            var lblDisp = new Label { Text = "Output Display:", Location = new Point(14, 24), AutoSize = true };
            _cmbDisplays = new ComboBox
            {
                Location = new Point(112, 20),
                Width = 250,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            Screen[] screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                Screen s = screens[i];
                _cmbDisplays.Items.Add(string.Format("Display {0}: {1} ({2}x{3}){4}",
                    i + 1, s.DeviceName, s.Bounds.Width, s.Bounds.Height, s.Primary ? " [Primary]" : " [HDMI]"));
            }

            int dispIdx = _config.OutputDisplayIndex;
            if (dispIdx >= 0 && dispIdx < screens.Length)
            {
                _cmbDisplays.SelectedIndex = dispIdx;
            }
            else
            {
                _cmbDisplays.SelectedIndex = screens.Length > 1 ? 1 : 0;
            }

            _chkFullscreen = new CheckBox
            {
                Text = "Fullscreen HDMI (F11)",
                Location = new Point(372, 22),
                AutoSize = true,
                Checked = _config.FullscreenHdmi
            };

            var lblOutRes = new Label { Text = "Canvas Resolution:", Location = new Point(535, 24), AutoSize = true };
            _cmbOutputResolution = new ComboBox
            {
                Location = new Point(655, 20),
                Width = 275,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbOutputResolution.Items.Add("1920×1080 @ 25 FPS (1080p Full HD)");
            _cmbOutputResolution.Items.Add("1280×720 @ 25 FPS (720p HD)");
            _cmbOutputResolution.Items.Add("Native Display Resolution @ 25 FPS");
            _cmbOutputResolution.SelectedIndex = Math.Max(0, Math.Min(_cmbOutputResolution.Items.Count - 1, _config.CanvasResolutionIndex));

            // Row 2: Media Folder + Browse + Refresh + Status
            _chkAutoMedia = new CheckBox
            {
                Text = "Media Folder:",
                Checked = _config.MediaEnabled,
                Location = new Point(14, 55),
                Width = 104,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };
            _chkAutoMedia.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _mediaController.IsEnabled = _chkAutoMedia.Checked;
                SaveCurrentStateDebounced();
            };

            _txtMediaFolder = new TextBox
            {
                Location = new Point(118, 53),
                Width = 530,
                BackColor = Color.FromArgb(35, 40, 52),
                ForeColor = Color.White,
                Text = _config.MediaFolderPath ?? string.Empty
            };
            _txtMediaFolder.TextChanged += (s, e) =>
            {
                if (_isInitializing) return;
                CommitMediaFolderPath(false);
            };
            _txtMediaFolder.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    CommitMediaFolderPath(true);
                }
            };
            _txtMediaFolder.Leave += (s, e) =>
            {
                CommitMediaFolderPath(false);
            };

            // Standard Windows File Explorer opener directly
            _btnBrowseMediaFolder = CreateButton("Browse Folder...", 654, 51, 115, 26, (s, e) =>
            {
                OpenWindowsExplorerSafe(_txtMediaFolder.Text);
            });

            _btnRefreshMedia = CreateButton("Refresh", 775, 51, 75, 26, (s, e) =>
            {
                CommitMediaFolderPath(true);
            });

            _lblMediaStatus = new Label
            {
                Text = "Status: Initializing media playout...",
                Location = new Point(118, 81),
                Width = 810,
                Height = 16,
                ForeColor = Color.FromArgb(130, 220, 255),
                Font = new Font("Consolas", 8.5f)
            };

            // Row 3: Aspect Ratio + Previous/Play/Next Controls + Progress Bar + Time + Volume Slider
            _toolTip = new ToolTip();

            var lblAspect = new Label { Text = "Media Aspect:", Location = new Point(14, 107), AutoSize = true };
            _cmbVideoAspect = new ComboBox
            {
                Location = new Point(102, 104),
                Width = 110,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbVideoAspect.Items.Add("Source / Auto");
            _cmbVideoAspect.Items.Add("16:9 (Widescreen)");
            _cmbVideoAspect.Items.Add("4:3 (Standard SD)");
            _cmbVideoAspect.Items.Add("1:1 (Square)");
            _cmbVideoAspect.SelectedIndex = Math.Max(0, Math.Min(_cmbVideoAspect.Items.Count - 1, _config.VideoAspectIndex));

            // Previous Button
            _btnPrevious = new Button
            {
                Text = "⏮",
                Location = new Point(218, 103),
                Size = new Size(32, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(35, 60, 95),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };
            _btnPrevious.FlatAppearance.BorderColor = Color.FromArgb(65, 100, 150);
            _toolTip.SetToolTip(_btnPrevious, "Previous Track");
            _btnPrevious.Click += (s, e) =>
            {
                if (_mediaController == null || _videoEngine == null) return;
                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                _config.MediaPlaybackTimeMs = 0;
                _config.MediaPlaybackPositionSec = 0.0;

                long timeMs = _videoEngine.GetTimeMs();
                if (timeMs > 3000)
                {
                    _videoEngine.SetPosition(0.0f);
                    UpdatePlaybackProgressUi();
                }
                else
                {
                    _mediaController.PlayPrevious();
                }
            };

            // Play / Pause Button
            _btnPlayPause = new Button
            {
                Text = "❚❚",
                Location = new Point(254, 103),
                Size = new Size(36, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(42, 85, 145),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11.0f, FontStyle.Bold)
            };
            _btnPlayPause.FlatAppearance.BorderColor = Color.FromArgb(75, 130, 200);
            _toolTip.SetToolTip(_btnPlayPause, "Pause");
            _btnPlayPause.Click += (s, e) =>
            {
                if (_isAdBreakActive)
                {
                    _userPausedRegularMedia = !_userPausedRegularMedia;
                    UpdatePlayPauseButtonState();
                    return;
                }
                if (_videoEngine == null) return;
                if (_videoEngine.IsPlaying)
                {
                    _videoEngine.Pause();
                    _userPausedRegularMedia = true;
                }
                else
                {
                    _videoEngine.Resume();
                    _userPausedRegularMedia = false;
                }
                UpdatePlayPauseButtonState();
            };

            // Next Button
            _btnNext = new Button
            {
                Text = "⏭",
                Location = new Point(294, 103),
                Size = new Size(32, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(35, 60, 95),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };
            _btnNext.FlatAppearance.BorderColor = Color.FromArgb(65, 100, 150);
            _toolTip.SetToolTip(_btnNext, "Next Track");
            _btnNext.Click += (s, e) =>
            {
                if (_mediaController == null) return;
                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                _config.MediaPlaybackTimeMs = 0;
                _config.MediaPlaybackPositionSec = 0.0;
                _mediaController.PlayNext();
            };

            // Progress Bar
            _progressBar = new PlayoutProgressBar
            {
                Location = new Point(332, 110),
                Size = new Size(308, 14)
            };
            _progressBar.SeekRequested += (s, fraction) =>
            {
                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                _videoEngine.SetPosition(fraction);
                UpdatePlaybackProgressUi();
            };

            // Playback Time
            _lblPlaybackTime = new Label
            {
                Text = "00:00 / 00:00",
                Location = new Point(646, 108),
                AutoSize = true,
                ForeColor = Color.FromArgb(180, 225, 255),
                Font = new Font("Consolas", 9.5f, FontStyle.Bold)
            };

            // Volume Control
            var lblVol = new Label
            {
                Text = "🔊",
                Location = new Point(748, 107),
                AutoSize = true,
                Font = new Font("Segoe UI", 10.0f)
            };

            _trackVolume = new TrackBar
            {
                Location = new Point(775, 105),
                Size = new Size(110, 26),
                Minimum = 0,
                Maximum = 100,
                Value = Math.Max(0, Math.Min(100, _config.MediaVolumePercent)),
                TickStyle = TickStyle.None
            };

            _lblVolumePercent = new Label
            {
                Text = _trackVolume.Value + "%",
                Location = new Point(888, 108),
                AutoSize = true,
                ForeColor = Color.FromArgb(180, 225, 255),
                Font = new Font("Consolas", 9.0f, FontStyle.Bold)
            };

            _trackVolume.ValueChanged += (s, e) =>
            {
                int val = _trackVolume.Value;
                _lblVolumePercent.Text = val + "%";
                _videoEngine.Volume = val;
                _config.MediaVolumePercent = val;
                if (!_isInitializing) SaveCurrentStateDebounced();
            };

            _chkFullscreen.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                ApplyOutputAndVideoLayout();
                SaveCurrentStateDebounced();
            };
            _cmbDisplays.SelectedIndexChanged += (s, e) =>
            {
                if (_isInitializing) return;
                ApplyOutputAndVideoLayout();
                SaveCurrentStateDebounced();
            };
            _cmbOutputResolution.SelectedIndexChanged += (s, e) =>
            {
                if (_isInitializing) return;
                ApplyOutputAndVideoLayout();
                SaveCurrentStateDebounced();
            };
            _cmbVideoAspect.SelectedIndexChanged += (s, e) =>
            {
                if (_isInitializing) return;
                ApplyOutputAndVideoLayout();
                SaveCurrentStateDebounced();
            };

            grpVideo.Controls.AddRange(new Control[]
            {
                lblDisp, _cmbDisplays, _chkFullscreen, lblOutRes, _cmbOutputResolution,
                _chkAutoMedia, _txtMediaFolder, _btnBrowseMediaFolder, _btnRefreshMedia, _lblMediaStatus,
                lblAspect, _cmbVideoAspect, _btnPrevious, _btnPlayPause, _btnNext, _progressBar, _lblPlaybackTime,
                lblVol, _trackVolume, _lblVolumePercent
            });

            // =========================================================================
            // Section 2: Interactive Visual Layout Editor & SWF Overlay Folders
            // =========================================================================
            var grpSwf = CreateGroupBox("2. SWF Overlays Continuous Playout && Interactive Layout Editor (Logo, Ticker && Graphic)", 10, y, 945, 222);
            y += 228;

            // Top Editor Mode Bar inside Section 2
            var editorBar = new Panel
            {
                Location = new Point(12, 22),
                Size = new Size(920, 34),
                BackColor = Color.FromArgb(18, 25, 36),
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblMode = new Label
            {
                Text = "Output Mode:",
                Location = new Point(14, 8),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(200, 230, 255)
            };

            _radCleanBroadcastMode = new RadioButton
            {
                Text = "Clean Broadcast Output Mode (ON AIR)",
                Location = new Point(116, 6),
                AutoSize = true,
                Checked = !_config.LayoutEditMode,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(120, 245, 160)
            };

            _radLayoutEditMode = new RadioButton
            {
                Text = "Layout Edit Mode (Mouse Drag / Resize Overlays)",
                Location = new Point(396, 6),
                AutoSize = true,
                Checked = _config.LayoutEditMode,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(80, 225, 255)
            };

            _radCleanBroadcastMode.CheckedChanged += (s, e) =>
            {
                if (_isInitializing || _suppressEditorBarEvents) return;
                if (_radCleanBroadcastMode.Checked)
                {
                    _outputForm.LayoutEditMode = false;
                    SaveCurrentStateDebounced();
                }
            };

            _radLayoutEditMode.CheckedChanged += (s, e) =>
            {
                if (_isInitializing || _suppressEditorBarEvents) return;
                if (_radLayoutEditMode.Checked)
                {
                    _outputForm.LayoutEditMode = true;
                    SaveCurrentStateDebounced();
                }
            };

            editorBar.Controls.AddRange(new Control[]
            {
                lblMode, _radCleanBroadcastMode, _radLayoutEditMode
            });
            grpSwf.Controls.Add(editorBar);

            _logoBinding = BuildSwfFolderRow(grpSwf, "Logo SWF:", _logoSlot, _logoController, 62, false, _config.LogoFolderPath, _config.LogoEnabled);
            _tickerBinding = BuildSwfFolderRow(grpSwf, "Ticker SWF:", _tickerSlot, _tickerController, 114, true, _config.TickerFolderPath, _config.TickerEnabled);
            _graphicBinding = BuildSwfFolderRow(grpSwf, "Graphic SWF:", _graphicSlot, _graphicController, 166, false, _config.GraphicFolderPath, _config.GraphicEnabled);

            // =========================================================================
            // Section 3: Ads Playout & Scheduling
            // =========================================================================
            var grpAds = CreateGroupBox("3. Ads Playout & Scheduling", 10, y, 945, 118);
            y += 124;

            // Row 1: Ad Source (Enable Checkbox, Folder Path, Browse, Refresh, Play Ad)
            _chkAdsEnabled = new CheckBox
            {
                Text = "Enable Ads:",
                Checked = _config.AdsEnabled,
                Location = new Point(14, 25),
                Width = 104,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(180, 225, 255)
            };
            _chkAdsEnabled.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _config.AdsEnabled = _chkAdsEnabled.Checked;
                if (_adsController != null) _adsController.IsEnabled = _config.AdsEnabled;
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
            };

            _txtAdsFolder = new TextBox
            {
                Location = new Point(118, 22),
                Width = 520,
                BackColor = Color.FromArgb(35, 40, 52),
                ForeColor = Color.White,
                Text = _config.AdsFolderPath ?? string.Empty
            };
            _txtAdsFolder.TextChanged += (s, e) =>
            {
                if (_isInitializing) return;
                CommitAdsFolderPath(false);
            };
            _txtAdsFolder.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    CommitAdsFolderPath(true);
                }
            };
            _txtAdsFolder.Leave += (s, e) =>
            {
                CommitAdsFolderPath(false);
            };

            _btnBrowseAds = CreateButton("Browse Folder...", 644, 20, 110, 26, (s, e) =>
            {
                OpenWindowsExplorerSafe(_txtAdsFolder.Text);
            });
            _toolTip.SetToolTip(_btnBrowseAds, "Open configured Ads folder in Windows File Explorer");

            _btnRefreshAds = CreateButton("Refresh", 760, 20, 72, 26, (s, e) =>
            {
                CommitAdsFolderPath(true);
            });
            _toolTip.SetToolTip(_btnRefreshAds, "Rescan Ads folder for video files");

            _btnStopAd = new Button
            {
                Text = "⬛ Stop Ad",
                Location = new Point(838, 20),
                Size = new Size(96, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(180, 30, 30),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            _btnStopAd.FlatAppearance.BorderColor = Color.FromArgb(220, 50, 50);
            _toolTip.SetToolTip(_btnStopAd, "Immediately stops active ad break and resumes regular program");
            _btnStopAd.Click += (s, e) => StopAdAction();

            // Row 2: Automatic Scheduling (Auto Breaks, Interval, Ads / Break, Start, Countdown, State)
            _chkAutoBreaks = new CheckBox
            {
                Text = "Auto Breaks",
                Checked = _config.AdsAutomaticBreaksEnabled,
                Location = new Point(14, 53),
                Width = 104,
                Font = new Font("Segoe UI", 9.0f),
                ForeColor = Color.FromArgb(200, 220, 240)
            };
            _chkAutoBreaks.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _config.AdsAutomaticBreaksEnabled = _chkAutoBreaks.Checked;
                _config.AdsSchedulingEnabled = _config.AdsAutomaticBreaksEnabled;
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
            };

            var lblInterval = new Label
            {
                Text = "Interval (min):",
                Location = new Point(122, 55),
                AutoSize = true,
                ForeColor = Color.FromArgb(180, 200, 225),
                Font = new Font("Segoe UI", 8.5f)
            };

            _numIntervalMin = new NumericUpDown
            {
                Location = new Point(208, 52),
                Width = 48,
                Minimum = 1,
                Maximum = 360,
                Value = Math.Max(1, Math.Min(360, _config.AdsIntervalMinutes)),
                BackColor = Color.FromArgb(35, 40, 52),
                ForeColor = Color.White
            };
            _numIntervalMin.ValueChanged += (s, e) =>
            {
                if (_isInitializing) return;
                int newInterval = Math.Max(1, (int)_numIntervalMin.Value);
                _config.AdsIntervalMinutes = newInterval;
                _config.AdsInterval = newInterval;
                if (_isTimerRunning)
                {
                    _timerRemainingSeconds = newInterval * 60.0;
                    _lastTimerTickStopwatchTimestamp = Stopwatch.GetTimestamp();
                }
                else
                {
                    _timerRemainingSeconds = newInterval * 60.0;
                }
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
            };

            var lblPerBreak = new Label
            {
                Text = "Ads / Break:",
                Location = new Point(268, 55),
                AutoSize = true,
                ForeColor = Color.FromArgb(180, 200, 225),
                Font = new Font("Segoe UI", 8.5f)
            };

            _numAdsPerBreak = new NumericUpDown
            {
                Location = new Point(346, 52),
                Width = 44,
                Minimum = 1,
                Maximum = 20,
                Value = Math.Max(1, Math.Min(20, _config.AdsPerBreak)),
                BackColor = Color.FromArgb(35, 40, 52),
                ForeColor = Color.White
            };
            _numAdsPerBreak.ValueChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _config.AdsPerBreak = Math.Max(1, (int)_numAdsPerBreak.Value);
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
            };

            _btnStartTimer = CreateButton(_config.AdsTimerRunning ? "⏸ Pause" : "▶ Start", 402, 50, 74, 26, (s, e) =>
            {
                if (!_isTimerRunning)
                {
                    _isTimerRunning = true;
                    _config.AdsTimerRunning = true;
                    if (_timerRemainingSeconds <= 0)
                    {
                        _timerRemainingSeconds = Math.Max(1, _config.AdsIntervalMinutes) * 60.0;
                    }
                    _lastTimerTickStopwatchTimestamp = Stopwatch.GetTimestamp();
                    _btnStartTimer.Text = "⏸ Pause";
                }
                else
                {
                    _isTimerRunning = false;
                    _config.AdsTimerRunning = false;
                    _btnStartTimer.Text = "▶ Start";
                }
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
            });
            _toolTip.SetToolTip(_btnStartTimer, "Start or pause automatic ad break countdown");

            _lblCountdown = new Label
            {
                Location = new Point(486, 54),
                Size = new Size(280, 18),
                Font = new Font("Consolas", 9.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 225, 255),
                Text = "Next break in --:--"
            };

            _lblTimerState = new Label
            {
                Location = new Point(772, 54),
                Size = new Size(162, 18),
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(80, 220, 120),
                Text = "● Timer Running"
            };

            // Row 3: Independent Ad Player (Previous, Play/Pause, Next, Timeline, Time, Volume, Info)
            _btnAdPrev = new Button
            {
                Text = "⏮",
                Location = new Point(14, 80),
                Size = new Size(32, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(35, 60, 95),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };
            _btnAdPrev.FlatAppearance.BorderColor = Color.FromArgb(65, 100, 150);
            _toolTip.SetToolTip(_btnAdPrev, "Previous Ad in playlist");
            _btnAdPrev.Click += (s, e) =>
            {
                if (_adsController == null) return;
                _adsController.SelectPrevious();
                _config.AdsCurrentIndex = _adsController.CurrentIndex;
                _config.LastPlayedAdFile = _adsController.CurrentFilePath;
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
                if (_isAdBreakActive)
                {
                    string path = _adsController.CurrentFilePath;
                    if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    {
                        PlayAdFileInBreak(path);
                    }
                }
            };

            _btnAdPlayPause = new Button
            {
                Text = "▶",
                Location = new Point(50, 80),
                Size = new Size(36, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(42, 85, 145),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11.0f, FontStyle.Bold)
            };
            _btnAdPlayPause.FlatAppearance.BorderColor = Color.FromArgb(75, 130, 200);
            _toolTip.SetToolTip(_btnAdPlayPause, "Play / Pause Ad");
            _btnAdPlayPause.Click += (s, e) =>
            {
                if (_isAdBreakActive)
                {
                    if (_adVideoEngine != null)
                    {
                        if (_adVideoEngine.IsPlaying)
                        {
                            _adVideoEngine.Pause();
                            _btnAdPlayPause.Text = "▶";
                            AdRecoveryManager.UpdatePlaybackState(false, _adVideoEngine.GetTimeMs());
                        }
                        else
                        {
                            _adVideoEngine.Resume();
                            _btnAdPlayPause.Text = "❚❚";
                            AdRecoveryManager.UpdatePlaybackState(true, _adVideoEngine.GetTimeMs());
                        }
                    }
                }
                else
                {
                    if (!_config.AdsEnabled)
                    {
                        Logger.Warn("PLAYOUT-ADS", "Ads are disabled. Enable Ads first.");
                        return;
                    }
                    if (_adsController == null || _adsController.ItemCount == 0)
                    {
                        Logger.Warn("PLAYOUT-ADS", "No ads found in Ads folder.");
                        return;
                    }
                    StartAdBreak(1);
                }
            };

            _btnAdNext = new Button
            {
                Text = "⏭",
                Location = new Point(90, 80),
                Size = new Size(32, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(35, 60, 95),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };
            _btnAdNext.FlatAppearance.BorderColor = Color.FromArgb(65, 100, 150);
            _toolTip.SetToolTip(_btnAdNext, "Next Ad in playlist");
            _btnAdNext.Click += (s, e) =>
            {
                if (_adsController == null) return;
                _adsController.SelectNext();
                _config.AdsCurrentIndex = _adsController.CurrentIndex;
                _config.LastPlayedAdFile = _adsController.CurrentFilePath;
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
                if (_isAdBreakActive)
                {
                    string path = _adsController.CurrentFilePath;
                    if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    {
                        PlayAdFileInBreak(path);
                    }
                }
            };

            _adProgressBar = new PlayoutProgressBar
            {
                Location = new Point(128, 87),
                Size = new Size(250, 14)
            };
            _adProgressBar.SeekRequested += (s, frac) =>
            {
                if (_adVideoEngine != null && _isAdBreakActive)
                {
                    _adVideoEngine.SetPosition(frac);
                    UpdateAdPlaybackProgressUi();
                }
            };

            _lblAdPlaybackTime = new Label
            {
                Text = "00:00 / 00:00",
                Location = new Point(384, 85),
                Size = new Size(92, 18),
                ForeColor = Color.FromArgb(170, 200, 230),
                Font = new Font("Consolas", 8.0f)
            };

            var lblAdVol = new Label
            {
                Text = "Vol:",
                Location = new Point(482, 85),
                AutoSize = true,
                ForeColor = Color.FromArgb(160, 180, 200),
                Font = new Font("Segoe UI", 8.5f)
            };

            _trackAdVolume = new TrackBar
            {
                Location = new Point(510, 80),
                Size = new Size(90, 24),
                Minimum = 0,
                Maximum = 100,
                Value = Math.Max(0, Math.Min(100, _config.AdsVolumePercent)),
                TickStyle = TickStyle.None
            };
            _trackAdVolume.ValueChanged += (s, e) =>
            {
                int val = _trackAdVolume.Value;
                _lblAdVolumePercent.Text = val + "%";
                if (_adVideoEngine != null) _adVideoEngine.Volume = val;
                _config.AdsVolumePercent = val;
                if (!_isInitializing) SaveCurrentStateDebounced();
            };

            _lblAdVolumePercent = new Label
            {
                Text = _config.AdsVolumePercent + "%",
                Location = new Point(604, 85),
                Size = new Size(38, 18),
                ForeColor = Color.FromArgb(160, 200, 240),
                Font = new Font("Consolas", 8.5f)
            };

            _lblAdCurrentInfo = new Label
            {
                Location = new Point(646, 85),
                Size = new Size(288, 18),
                ForeColor = Color.FromArgb(180, 225, 255),
                Font = new Font("Consolas", 8.5f, FontStyle.Bold),
                Text = "Ad: Standby"
            };

            grpAds.Controls.AddRange(new Control[]
            {
                _chkAdsEnabled, _txtAdsFolder, _btnBrowseAds, _btnRefreshAds, _btnStopAd,
                _chkAutoBreaks, lblInterval, _numIntervalMin, lblPerBreak, _numAdsPerBreak,
                _btnStartTimer, _lblCountdown, _lblTimerState,
                _btnAdPrev, _btnAdPlayPause, _btnAdNext, _adProgressBar, _lblAdPlaybackTime,
                lblAdVol, _trackAdVolume, _lblAdVolumePercent, _lblAdCurrentInfo
            });

            // =========================================================================
            // Section 4: Live Diagnostic Log Console
            // =========================================================================
            var grpLogs = CreateGroupBox("4. Real-Time Playout && SWF Renderer Log", 10, y, 945, 210);
            var btnOpenLogs = CreateButton("Open Logs Folder", 802, 14, 130, 24, (s, e) =>
            {
                OpenWindowsExplorerSafe(Logger.LogDirectory);
            });
            _txtLogs = new TextBox
            {
                Location = new Point(12, 42),
                Size = new Size(920, 158),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(14, 17, 22),
                ForeColor = Color.FromArgb(200, 220, 240),
                Font = new Font("Consolas", 8.5f)
            };
            grpLogs.Controls.Add(btnOpenLogs);
            grpLogs.Controls.Add(_txtLogs);

            mainContainer.Controls.Add(grpVideo);
            mainContainer.Controls.Add(grpSwf);
            mainContainer.Controls.Add(grpAds);
            mainContainer.Controls.Add(grpLogs);

            Controls.Add(mainContainer);
            Controls.Add(headerPanel);
        }

        private SwfFolderUiBinding BuildSwfFolderRow(
            GroupBox parent,
            string title,
            SwfOverlaySlot slot,
            FolderPlayoutController controller,
            int rowY,
            bool isTickerSlot,
            string initialPath,
            bool initialEnabled)
        {
            var binding = new SwfFolderUiBinding
            {
                Slot = slot,
                Controller = controller
            };

            var chkEnable = new CheckBox
            {
                Text = title,
                Checked = initialEnabled,
                Location = new Point(14, rowY + 3),
                Width = 104,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };
            chkEnable.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                slot.Enabled = chkEnable.Checked;
                controller.IsEnabled = chkEnable.Checked;
                if (isTickerSlot)
                {
                    ApplyOutputAndVideoLayout();
                }
                SaveCurrentStateDebounced();
            };

            var txtPath = new TextBox
            {
                Location = new Point(118, rowY + 1),
                Width = 530,
                BackColor = Color.FromArgb(35, 40, 52),
                ForeColor = Color.White,
                Text = initialPath ?? string.Empty
            };

            Action commitSlot = () =>
            {
                if (_isInitializing) return;
                string path = NormalizeDirectoryPath(txtPath.Text);
                if (Directory.Exists(path))
                {
                    if (!string.Equals(controller.FolderPath, path, StringComparison.OrdinalIgnoreCase))
                    {
                        controller.SetFolder(path, true);
                    }
                    else
                    {
                        controller.RefreshPlaylist(false);
                    }
                }
                else if (File.Exists(path) && string.Equals(Path.GetExtension(path), ".swf", StringComparison.OrdinalIgnoreCase))
                {
                    slot.LoadSwfSafe(path);
                    if (slot.Preset != OverlayPositionPreset.Custom)
                    {
                        slot.ApplySensibleInitialScaleAndPosition(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                    }
                    else
                    {
                        slot.UpdateActualRenderRect(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                    }
                    if (isTickerSlot) ApplyOutputAndVideoLayout();

                    string pDir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(pDir) && Directory.Exists(pDir))
                    {
                        if (!string.Equals(controller.FolderPath, pDir, StringComparison.OrdinalIgnoreCase))
                        {
                            controller.SetFolder(pDir, true, path);
                        }
                        else
                        {
                            controller.RefreshPlaylist(false);
                        }
                    }
                }
                else if (!string.IsNullOrEmpty(path))
                {
                    binding.LblStatus.Text = "Warning: Folder currently unavailable: " + path;
                    binding.LblStatus.ForeColor = Color.FromArgb(255, 180, 80);
                }
                else
                {
                    slot.Unload();
                    controller.SetFolder(string.Empty);
                    binding.LblStatus.Text = "No folder configured";
                    binding.LblStatus.ForeColor = Color.FromArgb(145, 160, 180);
                }
                SaveCurrentStateDebounced();
            };

            txtPath.TextChanged += (s, e) => commitSlot();
            txtPath.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    commitSlot();
                }
            };
            txtPath.Leave += (s, e) => commitSlot();

            // Standard Windows File Explorer opener directly
            var btnBrowse = CreateButton("Browse Folder...", 654, rowY - 1, 115, 25, (s, e) =>
            {
                OpenWindowsExplorerSafe(txtPath.Text);
            });

            var btnRefresh = CreateButton("Refresh", 775, rowY - 1, 75, 25, (s, e) =>
            {
                controller.RefreshPlaylist(false);
            });

            var btnReset = CreateButton("Reset", 856, rowY - 1, 75, 25, (s, e) =>
            {
                if (isTickerSlot)
                {
                    slot.TickerHeightCanvasPx = 100;
                    slot.ApplySensibleInitialScaleAndPosition(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                    ApplyOutputAndVideoLayout();
                }
                else
                {
                    slot.Preset = string.Equals(slot.SlotName, "Logo", StringComparison.OrdinalIgnoreCase)
                        ? OverlayPositionPreset.TopRight
                        : OverlayPositionPreset.TopLeft;
                    slot.ApplySensibleInitialScaleAndPosition(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                }
                _outputForm.RaiseOverlayInteractionUpdated();
                if (!_isInitializing) SaveCurrentStateDebounced();
            });

            var lblStatus = new Label
            {
                Text = "Status: Waiting for folder...",
                Location = new Point(118, rowY + 26),
                Width = 810,
                Height = 16,
                ForeColor = Color.FromArgb(130, 220, 255),
                Font = new Font("Consolas", 8.5f)
            };

            binding.ChkEnable = chkEnable;
            binding.TxtPath = txtPath;
            binding.BtnBrowse = btnBrowse;
            binding.BtnRefresh = btnRefresh;
            binding.BtnReset = btnReset;
            binding.LblStatus = lblStatus;

            parent.Controls.AddRange(new Control[]
            {
                chkEnable, txtPath, btnBrowse, btnRefresh, btnReset, lblStatus
            });

            return binding;
        }

        private void UpdatePlayPauseButtonState()
        {
            if (_btnPlayPause == null || _videoEngine == null) return;
            bool isPlaying = _videoEngine.IsPlaying;
            _btnPlayPause.Text = isPlaying ? "❚❚" : "▶";
            if (_toolTip != null)
            {
                _toolTip.SetToolTip(_btnPlayPause, isPlaying ? "Pause" : "Play");
            }
            if (_lblOnAir != null)
            {
                if (isPlaying)
                {
                    _lblOnAir.ForeColor = Color.FromArgb(255, 60, 75);
                    _lblOnAir.Text = "● ON AIR — GLOBAL BROADCAST AUTOMATION";
                }
                else
                {
                    _lblOnAir.ForeColor = Color.FromArgb(145, 155, 170);
                    _lblOnAir.Text = "○ PAUSED — GLOBAL BROADCAST AUTOMATION";
                }
            }
        }

        private void UpdatePlaybackProgressUi()
        {
            if (_videoEngine == null) return;
            long timeMs = _videoEngine.GetTimeMs();
            long lenMs = _videoEngine.GetLengthMs();
            TimeSpan cur = TimeSpan.FromMilliseconds(timeMs);
            TimeSpan tot = TimeSpan.FromMilliseconds(lenMs);

            if (_lblPlaybackTime != null)
            {
                _lblPlaybackTime.Text = string.Format("{0:mm\\:ss} / {1:mm\\:ss}", cur, tot);
            }
            if (_progressBar != null && lenMs > 0)
            {
                _progressBar.Position = (float)timeMs / (float)lenMs;
            }
        }

        private void UpdateAdPlaybackProgressUi()
        {
            if (_adVideoEngine == null) return;
            if (_isAdBreakActive)
            {
                long timeMs = _adVideoEngine.GetTimeMs();
                long lenMs = _adVideoEngine.GetLengthMs();
                TimeSpan cur = TimeSpan.FromMilliseconds(timeMs);
                TimeSpan tot = TimeSpan.FromMilliseconds(lenMs);

                if (_lblAdPlaybackTime != null)
                {
                    _lblAdPlaybackTime.Text = string.Format("{0:mm\\:ss} / {1:mm\\:ss}", cur, tot);
                }
                if (_adProgressBar != null && lenMs > 0)
                {
                    _adProgressBar.Position = (float)timeMs / (float)lenMs;
                }
            }
            else
            {
                if (_lblAdPlaybackTime != null)
                {
                    _lblAdPlaybackTime.Text = "00:00 / 00:00";
                }
                if (_adProgressBar != null)
                {
                    _adProgressBar.Position = 0.0f;
                }
            }
        }

        public void SyncAllSlotControlsFromState()
        {
            if (_logoBinding != null && _logoSlot != null)
                _logoBinding.ChkEnable.Checked = _logoSlot.Enabled;
            if (_tickerBinding != null && _tickerSlot != null)
                _tickerBinding.ChkEnable.Checked = _tickerSlot.Enabled;
            if (_graphicBinding != null && _graphicSlot != null)
                _graphicBinding.ChkEnable.Checked = _graphicSlot.Enabled;

            if (_outputForm != null && _outputForm.OverlayForm != null)
            {
                _suppressEditorBarEvents = true;
                try
                {
                    if (_radLayoutEditMode != null && _radCleanBroadcastMode != null)
                    {
                        _radLayoutEditMode.Checked = _outputForm.LayoutEditMode;
                        _radCleanBroadcastMode.Checked = !_outputForm.LayoutEditMode;
                    }
                }
                finally
                {
                    _suppressEditorBarEvents = false;
                }
            }
        }

        private void OnMainFormLoad(object sender, EventArgs e)
        {
            // 1. Initialize canvas dimensions and media aspect ratio from persistent configuration
            OutputResolutionMode resMode = (_config.CanvasResolutionIndex == 1)
                ? OutputResolutionMode.Canvas1280x720_25Fps
                : OutputResolutionMode.Canvas1920x1080_25Fps;

            VideoAspectMode aspectMode = VideoAspectMode.SourceAuto;
            if (_config.VideoAspectIndex == 1) aspectMode = VideoAspectMode.Aspect16_9;
            else if (_config.VideoAspectIndex == 2) aspectMode = VideoAspectMode.Aspect4_3;
            else if (_config.VideoAspectIndex == 3) aspectMode = VideoAspectMode.Aspect1_1;

            Screen[] screens = Screen.AllScreens;
            int screenIdx = Math.Max(0, Math.Min(screens.Length - 1, _config.OutputDisplayIndex));
            Screen targetScreen = screens[screenIdx];

            _outputForm.ConfigureOutputAndVideoLayout(
                targetScreen,
                _config.FullscreenHdmi,
                resMode,
                aspectMode,
                VideoScaleMode.FitContain,
                16.0f,
                9.0f,
                _videoEngine,
                false);

            // 2. Restore persistent overlay geometry in logical canvas coordinates
            RestoreOverlaySlotSettings();

            // 3. Restore layout edit mode if active
            if (_config.LayoutEditMode)
            {
                _outputForm.LayoutEditMode = true;
                _radLayoutEditMode.Checked = true;
            }

            SyncAllSlotControlsFromState();

            // 4. Initialize LibVLC bound strictly to VideoViewportPanel for regular media
            _videoEngine.Initialize(_outputForm.VideoRenderHandle);
            _videoEngine.Volume = _config.MediaVolumePercent;
            _outputForm.AttachVideoEngine(_videoEngine);

            // 4b. Initialize independent LibVLC engine bound strictly to AdVideoRenderHandle for ads
            _adVideoEngine.Initialize(_outputForm.AdVideoRenderHandle);
            _adVideoEngine.Volume = _config.AdsVolumePercent;
            _outputForm.AttachAdVideoEngine(_adVideoEngine);

            // 5. Start output
            _outputForm.Show();
            ApplyOutputAndVideoLayout();

            // 4b. Initialize ad break countdown timer deterministically from persistent state
            _isTimerRunning = _config.AdsTimerRunning;
            double configuredIntervalSec = Math.Max(1, _config.AdsIntervalMinutes) * 60.0;
            if (_config.AdsTimerRemainingSeconds > 0 && _config.AdsTimerRemainingSeconds <= configuredIntervalSec)
            {
                _timerRemainingSeconds = _config.AdsTimerRemainingSeconds;
                Logger.Info("PLAYOUT-ADS", string.Format("Restored ad countdown timer at {0:mm\\:ss} ({1:F1}s) from persistent state.",
                    TimeSpan.FromSeconds(_timerRemainingSeconds), _timerRemainingSeconds));
            }
            else
            {
                _timerRemainingSeconds = configuredIntervalSec;
            }
            _lastTimerTickStopwatchTimestamp = Stopwatch.GetTimestamp();

            // 5. Prepare startup media position resume if saved state exists
            var pendingAdRecovery = AdRecoveryManager.Load();
            if (pendingAdRecovery != null && pendingAdRecovery.IsRecoveryPending &&
                !string.IsNullOrEmpty(pendingAdRecovery.RegularMediaFilePath) && File.Exists(pendingAdRecovery.RegularMediaFilePath))
            {
                _pendingResumeTimeMs = pendingAdRecovery.RegularMediaPositionMs;
                _pendingResumeFilePath = pendingAdRecovery.RegularMediaFilePath;
                _seekRetryCount = 0;
                Logger.Info("RECOVERY", string.Format("Crash recovery: restoring regular media checkpoint '{0}' at {1:mm\\:ss} ({2} ms)",
                    Path.GetFileName(_pendingResumeFilePath), TimeSpan.FromMilliseconds(_pendingResumeTimeMs), _pendingResumeTimeMs));
            }
            else if (!string.IsNullOrEmpty(_config.LastPlayedMediaFile) && File.Exists(_config.LastPlayedMediaFile))
            {
                long resumeMs = _config.MediaPlaybackTimeMs;
                if (resumeMs <= 0 && _config.MediaPlaybackPositionSec > 0)
                {
                    resumeMs = (long)(_config.MediaPlaybackPositionSec * 1000.0);
                }

                if (resumeMs >= 1000)
                {
                    _pendingResumeTimeMs = resumeMs;
                    _pendingResumeFilePath = _config.LastPlayedMediaFile;
                    _seekRetryCount = 0;
                    Logger.Info("PLAYOUT-MEDIA", string.Format("Prepared resume for '{0}' at saved position {1:mm\\:ss} ({2} ms)",
                        Path.GetFileName(_pendingResumeFilePath), TimeSpan.FromMilliseconds(resumeMs), resumeMs));
                }
            }

            // 6. Start each playout source sequentially on background tasks without UI lag
            StartPlayoutSources();

            // 7. Check and execute crash recovery if previous session crashed during an ad break
            CheckAndExecuteCrashRecovery();

            // 8. Control and geometry restoration complete; enable automatic save flow
            _isInitializing = false;

            _telemetryTimer.Start();
            _playoutTickTimer.Start();
        }

        private void CheckAndExecuteCrashRecovery()
        {
            try
            {
                var recoveryData = AdRecoveryManager.Load();
                if (recoveryData == null || !recoveryData.IsRecoveryPending)
                {
                    return;
                }

                Logger.Info("RECOVERY", "Discovered pending crash-recovery checkpoint from abnormal termination.");

                if (string.IsNullOrEmpty(recoveryData.CurrentAdFilePath) || !File.Exists(recoveryData.CurrentAdFilePath))
                {
                    Logger.Warn("RECOVERY", "Interrupted ad file not found: " + (recoveryData.CurrentAdFilePath ?? "empty") + ". Discarding recovery checkpoint.");
                    AdRecoveryManager.Clear();
                    return;
                }

                int total = Math.Max(1, recoveryData.TotalAdsInBreak);
                int remaining = Math.Max(1, recoveryData.AdsRemainingInBreak);
                int breakIndex = Math.Max(1, total - remaining + 1);

                Logger.Info("RECOVERY", string.Format("Initiating crash recovery: Resuming interrupted ad '{0}' at {1:mm\\:ss} ({2} ms), break ad {3}/{4}",
                    Path.GetFileName(recoveryData.CurrentAdFilePath),
                    TimeSpan.FromMilliseconds(recoveryData.AdPlaybackPositionMs),
                    recoveryData.AdPlaybackPositionMs,
                    breakIndex,
                    total));

                // 1. Pause regular media immediately if playing
                if (_videoEngine != null && _videoEngine.IsPlaying)
                {
                    _videoEngine.Pause();
                }

                // 2. Set active break parameters
                _isAdBreakActive = true;
                _currentAdBreakTargetCount = total;
                _currentAdBreakIndex = breakIndex;
                _currentAdFilePath = recoveryData.CurrentAdFilePath;

                if (_adsController != null)
                {
                    _adsController.SelectFile(recoveryData.CurrentAdFilePath);
                }

                // 3. Hide ticker and graphic on broadcast output, show ad viewport
                if (_outputForm != null)
                {
                    _outputForm.IsAdBreakActive = true;
                }

                // 4. Play the interrupted ad video and seek to saved position
                bool ok = _adVideoEngine.LoadAndPlay(recoveryData.CurrentAdFilePath, false);
                if (ok)
                {
                    long targetSeekMs = recoveryData.AdPlaybackPositionMs;
                    if (targetSeekMs > 1000)
                    {
                        _pendingAdResumeTimeMs = targetSeekMs;
                        _pendingAdResumeFilePath = recoveryData.CurrentAdFilePath;
                        _adSeekRetryCount = 0;

                        ThreadPool.QueueUserWorkItem(_ =>
                        {
                            Thread.Sleep(300);
                            try
                            {
                                if (_adVideoEngine != null && _isAdBreakActive)
                                {
                                    _adVideoEngine.SetTimeMs(targetSeekMs);
                                    Logger.Info("RECOVERY", "Initial seek for recovered ad player to " + targetSeekMs + " ms.");
                                }
                            }
                            catch { }
                        });
                    }

                    if (!recoveryData.IsAdPlaying)
                    {
                        ThreadPool.QueueUserWorkItem(_ =>
                        {
                            Thread.Sleep(450);
                            try
                            {
                                if (_adVideoEngine != null && _isAdBreakActive)
                                {
                                    _adVideoEngine.Pause();
                                    if (InvokeRequired)
                                        BeginInvoke(new Action(() => { if (_btnAdPlayPause != null) _btnAdPlayPause.Text = "▶"; }));
                                    else if (_btnAdPlayPause != null)
                                        _btnAdPlayPause.Text = "▶";
                                }
                            }
                            catch { }
                        });
                    }
                    else
                    {
                        if (_btnAdPlayPause != null) _btnAdPlayPause.Text = "❚❚";
                    }

                    UpdateAdsStatusDisplay();
                }
                else
                {
                    Logger.Warn("RECOVERY", "Failed to load recovered ad video. Terminating recovery break.");
                    FinishAdBreak();
                }
            }
            catch (Exception ex)
            {
                Logger.Error("RECOVERY", "Exception during crash recovery: " + ex.Message, ex);
                AdRecoveryManager.Clear();
                FinishAdBreak();
            }
        }

        private void RestoreOverlaySlotSettings()
        {
            int cw = _outputForm != null ? _outputForm.CanvasWidth : 1920;
            int ch = _outputForm != null ? _outputForm.CanvasHeight : 1080;

            // Logo Slot Position & Scale
            if (_config.LogoCustomX >= 0 && _config.LogoCustomY >= 0)
            {
                _logoSlot.SetCustomPositionAndScale(_config.LogoCustomX, _config.LogoCustomY, _config.LogoScalePercent, cw, ch);
            }
            else
            {
                _logoSlot.Preset = (OverlayPositionPreset)_config.LogoPreset;
                _logoSlot.ScalePercent = _config.LogoScalePercent > 0 ? _config.LogoScalePercent : 100.0f;
                _logoSlot.UpdateActualRenderRect(cw, ch);
            }
            _logoSlot.Enabled = _config.LogoEnabled;

            // Ticker Slot Height & Positioning
            _tickerSlot.TickerHeightCanvasPx = _config.TickerHeightCanvasPx > 0 ? _config.TickerHeightCanvasPx : 100;
            _tickerSlot.Enabled = _config.TickerEnabled;
            _tickerSlot.UpdateActualRenderRect(cw, ch);

            // Graphic Slot Position & Scale
            if (_config.GraphicCustomX >= 0 && _config.GraphicCustomY >= 0)
            {
                _graphicSlot.SetCustomPositionAndScale(_config.GraphicCustomX, _config.GraphicCustomY, _config.GraphicScalePercent, cw, ch);
            }
            else
            {
                _graphicSlot.Preset = (OverlayPositionPreset)_config.GraphicPreset;
                _graphicSlot.ScalePercent = _config.GraphicScalePercent > 0 ? _config.GraphicScalePercent : 100.0f;
                _graphicSlot.UpdateActualRenderRect(cw, ch);
            }
            _graphicSlot.Enabled = _config.GraphicEnabled;
        }

        private void StartPlayoutSources()
        {
            // Media Playout Source
            _mediaController.IsEnabled = _config.MediaEnabled;
            string savedMediaFolder = NormalizeDirectoryPath(_config.MediaFolderPath);
            if (!string.IsNullOrEmpty(savedMediaFolder))
            {
                _txtMediaFolder.Text = savedMediaFolder;
                if (Directory.Exists(savedMediaFolder))
                {
                    _mediaController.SetFolder(savedMediaFolder, _config.MediaAutoPlay && _config.MediaEnabled, _config.LastPlayedMediaFile, _config.MediaCurrentIndex);
                }
                else
                {
                    _lblMediaStatus.Text = "Warning: Saved folder is currently unavailable: " + savedMediaFolder;
                    _lblMediaStatus.ForeColor = Color.FromArgb(255, 180, 80);
                    Logger.Warn("PLAYOUT-MEDIA", "Saved folder unavailable: " + savedMediaFolder);
                }
            }
            else
            {
                // First run without saved configuration: use fallback demo asset
                string defFolder = string.Empty;
                if (Directory.Exists(defFolder))
                {
                    _txtMediaFolder.Text = defFolder;
                    _config.MediaFolderPath = defFolder;
                    _mediaController.SetFolder(defFolder, true);
                    _config.SaveDebounced();
                }
                else
                {
                    string defFile = FindDefaultMp4File();
                    if (!string.IsNullOrEmpty(defFile) && File.Exists(defFile))
                    {
                        string dir = Path.GetDirectoryName(defFile);
                        _txtMediaFolder.Text = dir;
                        _config.MediaFolderPath = dir;
                        _config.LastPlayedMediaFile = defFile;
                        _mediaController.SetFolder(dir, true, defFile);
                        _config.SaveDebounced();
                    }
                }
            }

            // Logo SWF Source
            _logoController.IsEnabled = _config.LogoEnabled;
            string savedLogoFolder = NormalizeDirectoryPath(_config.LogoFolderPath);
            if (!string.IsNullOrEmpty(savedLogoFolder))
            {
                _logoBinding.TxtPath.Text = savedLogoFolder;
                if (Directory.Exists(savedLogoFolder))
                {
                    _logoController.SetFolder(savedLogoFolder, _config.LogoEnabled, _config.LastPlayedLogoFile);
                }
                else if (File.Exists(savedLogoFolder))
                {
                    _logoSlot.LoadSwfSafe(savedLogoFolder);
                    if (_config.LogoCustomX >= 0 && _config.LogoCustomY >= 0)
                        _logoSlot.SetCustomPositionAndScale(_config.LogoCustomX, _config.LogoCustomY, _config.LogoScalePercent, _outputForm.CanvasWidth, _outputForm.CanvasHeight);
                    else
                        _logoSlot.UpdateActualRenderRect(_outputForm.CanvasWidth, _outputForm.CanvasHeight);

                    string parentDir = Path.GetDirectoryName(savedLogoFolder);
                    if (!string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
                    {
                        _logoController.SetFolder(parentDir, _config.LogoEnabled, savedLogoFolder);
                    }
                }
                else
                {
                    _logoBinding.LblStatus.Text = "Warning: Saved folder unavailable: " + savedLogoFolder;
                    _logoBinding.LblStatus.ForeColor = Color.FromArgb(255, 180, 80);
                    Logger.Warn("PLAYOUT-LOGO", "Saved folder unavailable: " + savedLogoFolder);
                }
            }
            else
            {
                string preferred = string.Empty;
                if (Directory.Exists(preferred))
                {
                    _logoBinding.TxtPath.Text = preferred;
                    _config.LogoFolderPath = preferred;
                    _logoController.SetFolder(preferred, true);
                    _config.SaveDebounced();
                }
                else
                {
                    _logoBinding.TxtPath.Text = _defaultLogoSwf;
                    if (_logoSlot.LoadSwfSafe(_defaultLogoSwf))
                    {
                        if (_config.LogoCustomX >= 0 && _config.LogoCustomY >= 0)
                        {
                            _logoSlot.SetCustomPositionAndScale(_config.LogoCustomX, _config.LogoCustomY, _config.LogoScalePercent, _outputForm.CanvasWidth, _outputForm.CanvasHeight);
                        }
                        else
                        {
                            _logoSlot.ApplySensibleInitialScaleAndPosition(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                        }
                    }
                    if (File.Exists(_defaultLogoSwf))
                    {
                        string pDir = Path.GetDirectoryName(_defaultLogoSwf);
                        if (Directory.Exists(pDir))
                        {
                            _logoController.SetFolder(pDir, true, _defaultLogoSwf);
                        }
                    }
                }
            }

            // Ticker SWF Source
            _tickerController.IsEnabled = _config.TickerEnabled;
            string savedTickerFolder = NormalizeDirectoryPath(_config.TickerFolderPath);
            if (!string.IsNullOrEmpty(savedTickerFolder))
            {
                _tickerBinding.TxtPath.Text = savedTickerFolder;
                if (Directory.Exists(savedTickerFolder))
                {
                    _tickerController.SetFolder(savedTickerFolder, _config.TickerEnabled, _config.LastPlayedTickerFile);
                }
                else if (File.Exists(savedTickerFolder))
                {
                    _tickerSlot.LoadSwfSafe(savedTickerFolder);
                    int tickerH = _config.TickerHeightCanvasPx > 0 ? _config.TickerHeightCanvasPx : 100;
                    _tickerSlot.TickerHeightCanvasPx = tickerH;
                    _tickerSlot.UpdateActualRenderRect(_outputForm.CanvasWidth, _outputForm.CanvasHeight);

                    string parentDir = Path.GetDirectoryName(savedTickerFolder);
                    if (!string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
                    {
                        _tickerController.SetFolder(parentDir, _config.TickerEnabled, savedTickerFolder);
                    }
                }
                else
                {
                    _tickerBinding.LblStatus.Text = "Warning: Saved folder unavailable: " + savedTickerFolder;
                    _tickerBinding.LblStatus.ForeColor = Color.FromArgb(255, 180, 80);
                    Logger.Warn("PLAYOUT-TICKER", "Saved folder unavailable: " + savedTickerFolder);
                }
            }
            else
            {
                string preferred = string.Empty;
                if (Directory.Exists(preferred))
                {
                    _tickerBinding.TxtPath.Text = preferred;
                    _config.TickerFolderPath = preferred;
                    _tickerController.SetFolder(preferred, true);
                    _config.SaveDebounced();
                }
                else
                {
                    _tickerBinding.TxtPath.Text = _defaultTickerSwf;
                    if (_tickerSlot.LoadSwfSafe(_defaultTickerSwf))
                    {
                        int tickerH = _config.TickerHeightCanvasPx > 0 ? _config.TickerHeightCanvasPx : 100;
                        _tickerSlot.TickerHeightCanvasPx = tickerH;
                        _tickerSlot.UpdateActualRenderRect(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                    }
                    if (File.Exists(_defaultTickerSwf))
                    {
                        string pDir = Path.GetDirectoryName(_defaultTickerSwf);
                        if (Directory.Exists(pDir))
                        {
                            _tickerController.SetFolder(pDir, true, _defaultTickerSwf);
                        }
                    }
                }
            }

            // Graphic SWF Source
            _graphicController.IsEnabled = _config.GraphicEnabled;
            string savedGraphicFolder = NormalizeDirectoryPath(_config.GraphicFolderPath);
            if (!string.IsNullOrEmpty(savedGraphicFolder))
            {
                _graphicBinding.TxtPath.Text = savedGraphicFolder;
                if (Directory.Exists(savedGraphicFolder))
                {
                    _graphicController.SetFolder(savedGraphicFolder, _config.GraphicEnabled, _config.LastPlayedGraphicFile);
                }
                else if (File.Exists(savedGraphicFolder))
                {
                    _graphicSlot.LoadSwfSafe(savedGraphicFolder);
                    _graphicSlot.UpdateActualRenderRect(_outputForm.CanvasWidth, _outputForm.CanvasHeight);

                    string parentDir = Path.GetDirectoryName(savedGraphicFolder);
                    if (!string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
                    {
                        _graphicController.SetFolder(parentDir, _config.GraphicEnabled, savedGraphicFolder);
                    }
                }
                else
                {
                    _graphicBinding.LblStatus.Text = "Warning: Saved folder unavailable: " + savedGraphicFolder;
                    _graphicBinding.LblStatus.ForeColor = Color.FromArgb(255, 180, 80);
                    Logger.Warn("PLAYOUT-GRAPHIC", "Saved folder unavailable: " + savedGraphicFolder);
                }
            }
            else
            {
                string preferred = string.Empty;
                if (Directory.Exists(preferred))
                {
                    _graphicBinding.TxtPath.Text = preferred;
                    _config.GraphicFolderPath = preferred;
                    _graphicController.SetFolder(preferred, true);
                    _config.SaveDebounced();
                }
                else
                {
                    _graphicBinding.TxtPath.Text = _defaultGraphicSwf;
                    if (_graphicSlot.LoadSwfSafe(_defaultGraphicSwf))
                    {
                        if (_config.GraphicCustomX >= 0 && _config.GraphicCustomY >= 0)
                        {
                            _graphicSlot.SetCustomPositionAndScale(_config.GraphicCustomX, _config.GraphicCustomY, _config.GraphicScalePercent, _outputForm.CanvasWidth, _outputForm.CanvasHeight);
                        }
                        else
                        {
                            _graphicSlot.ApplySensibleInitialScaleAndPosition(_outputForm.CanvasWidth, _outputForm.CanvasHeight);
                        }
                    }
                    if (File.Exists(_defaultGraphicSwf))
                    {
                        string pDir = Path.GetDirectoryName(_defaultGraphicSwf);
                        if (Directory.Exists(pDir))
                        {
                            _graphicController.SetFolder(pDir, true, _defaultGraphicSwf);
                        }
                    }
                }
            }

            // Ads Playout Source
            _adsController.IsEnabled = _config.AdsEnabled;
            string savedAdsFolder = NormalizeDirectoryPath(_config.AdsFolderPath);
            if (!string.IsNullOrEmpty(savedAdsFolder))
            {
                _txtAdsFolder.Text = savedAdsFolder;
                if (Directory.Exists(savedAdsFolder))
                {
                    _adsController.SetFolder(savedAdsFolder, false, _config.LastPlayedAdFile, _config.AdsCurrentIndex);
                }
                else if (File.Exists(savedAdsFolder))
                {
                    string pDir = Path.GetDirectoryName(savedAdsFolder);
                    if (!string.IsNullOrEmpty(pDir) && Directory.Exists(pDir))
                    {
                        _txtAdsFolder.Text = pDir;
                        _config.AdsFolderPath = pDir;
                        _config.LastPlayedAdFile = savedAdsFolder;
                        _adsController.SetFolder(pDir, false, savedAdsFolder, _config.AdsCurrentIndex);
                    }
                }
                else
                {
                    Logger.Warn("PLAYOUT-ADS", "Saved ads folder unavailable: " + savedAdsFolder);
                }
            }
            else
            {
                string preferred = string.Empty;
                if (Directory.Exists(preferred))
                {
                    _txtAdsFolder.Text = preferred;
                    _config.AdsFolderPath = preferred;
                    _adsController.SetFolder(preferred, false);
                    _config.SaveDebounced();
                }
            }
            UpdateAdsStatusDisplay();
        }

        public void SaveCurrentStateDebounced()
        {
            if (_isInitializing || _config == null) return;

            // Media
            _config.MediaFolderPath = NormalizeDirectoryPath(_txtMediaFolder != null ? _txtMediaFolder.Text : _config.MediaFolderPath);
            _config.MediaEnabled = _chkAutoMedia != null && _chkAutoMedia.Checked;
            _config.MediaVolumePercent = _trackVolume != null ? _trackVolume.Value : _config.MediaVolumePercent;
            _config.OutputDisplayIndex = _cmbDisplays != null ? _cmbDisplays.SelectedIndex : 0;
            _config.FullscreenHdmi = _chkFullscreen != null && _chkFullscreen.Checked;
            _config.CanvasResolutionIndex = _cmbOutputResolution != null ? _cmbOutputResolution.SelectedIndex : 0;
            _config.VideoAspectIndex = _cmbVideoAspect != null ? _cmbVideoAspect.SelectedIndex : 0;
            if (_videoEngine != null)
            {
                long curTimeMs = _videoEngine.GetTimeMs();
                if (curTimeMs > 0 && !_isAdBreakActive)
                {
                    _config.MediaPlaybackTimeMs = curTimeMs;
                    _config.MediaPlaybackPositionSec = Math.Round(curTimeMs / 1000.0, 2);
                }
                if (!string.IsNullOrEmpty(_videoEngine.CurrentFilePath) && !_isAdBreakActive)
                {
                    _config.LastPlayedMediaFile = _videoEngine.CurrentFilePath;
                }
            }
            if (_mediaController != null && _mediaController.CurrentIndex >= 0)
            {
                _config.MediaCurrentIndex = _mediaController.CurrentIndex;
            }

            // Logo
            if (_logoBinding != null)
            {
                _config.LogoFolderPath = NormalizeDirectoryPath(_logoBinding.TxtPath.Text);
                _config.LogoEnabled = _logoSlot.Enabled;
                _config.LogoCustomX = _logoSlot.CustomX;
                _config.LogoCustomY = _logoSlot.CustomY;
                _config.LogoScalePercent = _logoSlot.ScalePercent;
                _config.LogoPreset = (int)_logoSlot.Preset;
            }

            // Ticker
            if (_tickerBinding != null)
            {
                _config.TickerFolderPath = NormalizeDirectoryPath(_tickerBinding.TxtPath.Text);
                _config.TickerEnabled = _tickerSlot.Enabled;
                _config.TickerHeightCanvasPx = _tickerSlot.TickerHeightCanvasPx;
            }

            // Graphic
            if (_graphicBinding != null)
            {
                _config.GraphicFolderPath = NormalizeDirectoryPath(_graphicBinding.TxtPath.Text);
                _config.GraphicEnabled = _graphicSlot.Enabled;
                _config.GraphicCustomX = _graphicSlot.CustomX;
                _config.GraphicCustomY = _graphicSlot.CustomY;
                _config.GraphicScalePercent = _graphicSlot.ScalePercent;
                _config.GraphicPreset = (int)_graphicSlot.Preset;
            }

            // Ads
            if (_txtAdsFolder != null)
            {
                _config.AdsFolderPath = NormalizeDirectoryPath(_txtAdsFolder.Text);
            }
            _config.AdsEnabled = _chkAdsEnabled != null && _chkAdsEnabled.Checked;
            _config.AdsAutomaticBreaksEnabled = _chkAutoBreaks != null && _chkAutoBreaks.Checked;
            _config.AdsSchedulingEnabled = _config.AdsAutomaticBreaksEnabled;
            _config.AdsIntervalMinutes = _numIntervalMin != null ? (int)_numIntervalMin.Value : _config.AdsIntervalMinutes;
            _config.AdsInterval = _config.AdsIntervalMinutes;
            _config.AdsPerBreak = _numAdsPerBreak != null ? (int)_numAdsPerBreak.Value : _config.AdsPerBreak;
            _config.AdsTimerRunning = _isTimerRunning;
            _config.AdsTimerRemainingSeconds = Math.Max(0.0, Math.Round(_timerRemainingSeconds, 1));
            _config.AdsVolumePercent = _trackAdVolume != null ? _trackAdVolume.Value : _config.AdsVolumePercent;
            if (_adsController != null && _adsController.CurrentIndex >= 0)
            {
                _config.AdsCurrentIndex = _adsController.CurrentIndex;
                if (!string.IsNullOrEmpty(_adsController.CurrentFilePath))
                {
                    _config.LastPlayedAdFile = _adsController.CurrentFilePath;
                }
            }

            // Window & View
            if (WindowState == FormWindowState.Normal)
            {
                _config.WindowX = Location.X;
                _config.WindowY = Location.Y;
                _config.WindowWidth = Width;
                _config.WindowHeight = Height;
                _config.WindowState = 0;
            }
            else if (WindowState == FormWindowState.Maximized)
            {
                _config.WindowState = 2;
            }
            _config.LayoutEditMode = _outputForm != null && _outputForm.LayoutEditMode;

            _config.SaveDebounced();
        }

        public void ApplyOutputAndVideoLayout()
        {
            if (_outputForm == null || _outputForm.IsDisposed) return;

            Screen[] screens = Screen.AllScreens;
            int idx = Math.Max(0, Math.Min(screens.Length - 1, _cmbDisplays.SelectedIndex));

            OutputResolutionMode resMode = OutputResolutionMode.Canvas1920x1080_25Fps;
            if (_cmbOutputResolution.SelectedIndex == 1) resMode = OutputResolutionMode.Canvas1280x720_25Fps;
            else if (_cmbOutputResolution.SelectedIndex == 2) resMode = OutputResolutionMode.NativeDisplay_25Fps;

            VideoAspectMode aspectMode = VideoAspectMode.SourceAuto;
            if (_cmbVideoAspect.SelectedIndex == 1) aspectMode = VideoAspectMode.Aspect16_9;
            else if (_cmbVideoAspect.SelectedIndex == 2) aspectMode = VideoAspectMode.Aspect4_3;
            else if (_cmbVideoAspect.SelectedIndex == 3) aspectMode = VideoAspectMode.Aspect1_1;

            _outputForm.ConfigureOutputAndVideoLayout(
                screens[idx],
                _chkFullscreen.Checked,
                resMode,
                aspectMode,
                VideoScaleMode.FitContain,
                16.0f,
                9.0f,
                _videoEngine,
                true);

            SyncAllSlotControlsFromState();
        }

        public void SetMediaAspectMode(VideoAspectMode mode)
        {
            int idx = 0;
            if (mode == VideoAspectMode.Aspect16_9) idx = 1;
            else if (mode == VideoAspectMode.Aspect4_3) idx = 2;
            else if (mode == VideoAspectMode.Aspect1_1) idx = 3;
            _cmbVideoAspect.SelectedIndex = idx;
        }

        public void SetCanvasResolutionMode(OutputResolutionMode mode)
        {
            int idx = 0;
            if (mode == OutputResolutionMode.Canvas1280x720_25Fps) idx = 1;
            else if (mode == OutputResolutionMode.NativeDisplay_25Fps) idx = 2;
            _cmbOutputResolution.SelectedIndex = idx;
        }

        public void SetLayoutEditMode(bool enabled)
        {
            if (enabled) _radLayoutEditMode.Checked = true;
            else _radCleanBroadcastMode.Checked = true;
        }

        public void GetSlotUiValues(string slotName, out int uiX, out int uiY, out float uiScalePercent)
        {
            SwfOverlaySlot s = _logoSlot;
            if (string.Equals(slotName, "Ticker", StringComparison.OrdinalIgnoreCase)) s = _tickerSlot;
            else if (string.Equals(slotName, "Graphic", StringComparison.OrdinalIgnoreCase)) s = _graphicSlot;

            uiX = s.CustomX;
            uiY = s.CustomY;
            uiScalePercent = s.ScalePercent;
        }

        public void TriggerCorruptSwfTest()
        {
            Logger.Info("FAULT-TEST", "Testing error handling with intentionally corrupt SWF file: " + _corruptSwf);
            using (var testSlot = new SwfOverlaySlot("FaultTest", OverlayPositionPreset.Center))
            {
                bool ok = testSlot.LoadSwfSafe(_corruptSwf);
                if (!ok)
                {
                    Logger.Info("FAULT-TEST", "PASS: Corrupt SWF was rejected and logged safely without interrupting active video or overlays.");
                }
            }
        }

        private void OnPlayoutTick(object sender, EventArgs e)
        {
            if (_videoEngine != null)
            {
                _videoEngine.CheckWatchdogAndGetStatus();

                // If in SourceAuto aspect mode, update layout as soon as source dimensions are detected or change
                int sw, sh;
                if (_videoEngine.TryGetVideoDimensions(out sw, out sh) && sw > 0 && sh > 0)
                {
                    if (sw != _lastObservedMediaWidth || sh != _lastObservedMediaHeight)
                    {
                        _lastObservedMediaWidth = sw;
                        _lastObservedMediaHeight = sh;
                        if (_outputForm != null && _outputForm.AspectMode == VideoAspectMode.SourceAuto)
                        {
                            _outputForm.UpdateVideoViewportLayout(_videoEngine);
                        }
                    }
                }

                // Handle pending startup seek when LibVLC is loaded and ready
                if (_pendingResumeTimeMs > 0 && !string.IsNullOrEmpty(_pendingResumeFilePath) &&
                    string.Equals(_videoEngine.CurrentFilePath, _pendingResumeFilePath, StringComparison.OrdinalIgnoreCase))
                {
                    long lengthMs = _videoEngine.GetLengthMs();
                    bool isPlaying = _videoEngine.IsPlaying;
                    long curTime = _videoEngine.GetTimeMs();

                    if (lengthMs > 0 || isPlaying)
                    {
                        long targetTime = _pendingResumeTimeMs;
                        if (lengthMs > 0 && targetTime >= lengthMs - 1000)
                        {
                            targetTime = Math.Max(0, lengthMs - 3000);
                        }

                        if (_seekRetryCount == 0 || (_seekRetryCount % 3 == 0 && Math.Abs(curTime - targetTime) > 3000))
                        {
                            _videoEngine.SetTimeMs(targetTime);
                        }
                        _seekRetryCount++;

                        if (Math.Abs(curTime - targetTime) < 2500 || _seekRetryCount >= 12)
                        {
                            Logger.Info("PLAYOUT-MEDIA", string.Format("Successfully resumed '{0}' at {1:mm\\:ss} (target: {2:mm\\:ss})",
                                Path.GetFileName(_pendingResumeFilePath), TimeSpan.FromMilliseconds(curTime), TimeSpan.FromMilliseconds(targetTime)));
                            _pendingResumeTimeMs = 0;
                            _pendingResumeFilePath = null;
                            _seekRetryCount = 0;

                            if (_isAdBreakActive || _userPausedRegularMedia)
                            {
                                _videoEngine.Pause();
                            }
                        }
                    }
                }

                UpdatePlaybackProgressUi();
            }

            if (_adVideoEngine != null)
            {
                _adVideoEngine.CheckWatchdogAndGetStatus();

                // Handle pending startup ad seek when LibVLC is loaded and ready
                if (_pendingAdResumeTimeMs > 0 && !string.IsNullOrEmpty(_pendingAdResumeFilePath) &&
                    string.Equals(_adVideoEngine.CurrentFilePath, _pendingAdResumeFilePath, StringComparison.OrdinalIgnoreCase))
                {
                    long lengthMs = _adVideoEngine.GetLengthMs();
                    bool isPlaying = _adVideoEngine.IsPlaying;
                    long curTime = _adVideoEngine.GetTimeMs();

                    if (lengthMs > 0 || isPlaying)
                    {
                        long targetTime = _pendingAdResumeTimeMs;
                        if (lengthMs > 0 && targetTime >= lengthMs - 1000)
                        {
                            targetTime = Math.Max(0, lengthMs - 2000);
                        }

                        if (_adSeekRetryCount == 0 || (_adSeekRetryCount % 3 == 0 && Math.Abs(curTime - targetTime) > 2500))
                        {
                            _adVideoEngine.SetTimeMs(targetTime);
                        }
                        _adSeekRetryCount++;

                        if (Math.Abs(curTime - targetTime) < 2500 || _adSeekRetryCount >= 12)
                        {
                            Logger.Info("RECOVERY", string.Format("Successfully resumed ad '{0}' at {1:mm\\:ss} (target: {2:mm\\:ss})",
                                Path.GetFileName(_pendingAdResumeFilePath), TimeSpan.FromMilliseconds(curTime), TimeSpan.FromMilliseconds(targetTime)));
                            _pendingAdResumeTimeMs = 0;
                            _pendingAdResumeFilePath = null;
                            _adSeekRetryCount = 0;
                        }
                    }
                }

                UpdateAdPlaybackProgressUi();
            }
        }

        private void OnTelemetryTick(object sender, EventArgs e)
        {
            _lblClock.Text = DateTime.Now.ToString("HH:mm:ss");

            UpdatePlayPauseButtonState();

            // Ad countdown timer processing
            UpdateAdBreakTimer();

            // Periodically capture playback positions and timer state in background
            if ((DateTime.UtcNow - _lastPeriodicPositionSaveUtc).TotalSeconds >= 5.0)
            {
                _lastPeriodicPositionSaveUtc = DateTime.UtcNow;
                _config.AdsTimerRemainingSeconds = Math.Max(0.0, Math.Round(_timerRemainingSeconds, 1));
                if (_videoEngine != null && _videoEngine.IsPlaying && !_isAdBreakActive)
                {
                    long timeMs = _videoEngine.GetTimeMs();
                    if (timeMs > 0)
                    {
                        _config.MediaPlaybackTimeMs = timeMs;
                        _config.MediaPlaybackPositionSec = Math.Round(timeMs / 1000.0, 2);
                        if (!string.IsNullOrEmpty(_videoEngine.CurrentFilePath))
                        {
                            _config.LastPlayedMediaFile = _videoEngine.CurrentFilePath;
                        }
                        if (_mediaController != null && _mediaController.CurrentIndex >= 0)
                        {
                            _config.MediaCurrentIndex = _mediaController.CurrentIndex;
                        }
                    }
                }
                SaveCurrentStateDebounced();
            }

            // Periodically checkpoint active ad playback position every ~2 seconds for crash recovery
            if (_isAdBreakActive && _adVideoEngine != null && _adVideoEngine.IsPlaying)
            {
                if ((DateTime.UtcNow - _lastAdCheckpointUtc).TotalSeconds >= 2.0)
                {
                    _lastAdCheckpointUtc = DateTime.UtcNow;
                    long adMs = _adVideoEngine.GetTimeMs();
                    if (adMs > 0)
                    {
                        AdRecoveryManager.UpdatePlaybackPosition(adMs);
                    }
                }
            }

            UpdateAdsStatusDisplay();

            // Re-verify video viewport layout if LibVLC updated source dimensions
            _outputForm.UpdateVideoViewportLayout(_videoEngine);

            _currentProcess.Refresh();
            DateTime now = DateTime.UtcNow;
            TimeSpan curCpu = _currentProcess.TotalProcessorTime;
            double wallMs = Math.Max(1.0, (now - _lastCpuSampleWall).TotalMilliseconds);
            double cpuMs = (curCpu - _lastCpuTime).TotalMilliseconds;
            double cpuPercent = (cpuMs / (wallMs * Environment.ProcessorCount)) * 100.0;
            _lastCpuTime = curCpu;
            _lastCpuSampleWall = now;

            double workingSetMb = _currentProcess.WorkingSet64 / (1024.0 * 1024.0);

            _lblPerfMetrics.Text = string.Format("CPU: {0:F1}% | RAM: {1:F1} MB", cpuPercent, workingSetMb);

            double privateMb = _currentProcess.PrivateMemorySize64 / (1024.0 * 1024.0);
            uint gdiObjects = GetGuiResources(_currentProcess.Handle, 0);
            float overlayFps = _outputForm.OverlayForm.MeasuredFps;
            long totalFrames = _outputForm.OverlayForm.TotalFramesComposited;
            string detailedLine = string.Format(
                "CPU: {0:F1}% | Working Set RAM: {1:F1} MB (Private: {2:F1} MB) | GDI Handles: {3} | SWF Overlay FPS: {4:F1} ({5} frames)",
                cpuPercent, workingSetMb, privateMb, gdiObjects, overlayFps, totalFrames);
            _benchmarkSamples.Add(string.Format("[{0:HH:mm:ss}] {1}", DateTime.Now, detailedLine));

            if (_autoTestMode)
            {
                _autoTestTicks++;
                if (_autoTestTicks == 3)
                {
                    TriggerCorruptSwfTest();
                }
                else if (_autoTestTicks == 5)
                {
                    CaptureLiveScreenshot();
                }
                else if (_autoTestTicks >= 8)
                {
                    _telemetryTimer.Stop();
                    _playoutTickTimer.Stop();
                    string reportPath = SaveBenchmarkReport();
                    Logger.Info("AUTO-TEST", "Completed automated Phase 0 hardware test. Report: " + reportPath);
                    Close();
                }
            }
        }

        private void CaptureLiveScreenshot()
        {
            try
            {
                Rectangle bounds = Screen.PrimaryScreen.Bounds;
                using (var bmp = new Bitmap(bounds.Width, bounds.Height))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                    string shotPath = Path.Combine(Logger.LogDirectory, "phase0_live_capture.png");
                    bmp.Save(shotPath, System.Drawing.Imaging.ImageFormat.Png);
                    Logger.Info("AUTO-TEST", "Captured live broadcast + SWF overlay screenshot: " + shotPath);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("AUTO-TEST", "Could not capture desktop screenshot: " + ex.Message);
            }
        }

        public string SaveBenchmarkReport()
        {
            string reportPath = Path.Combine(Logger.LogDirectory, "phase0_benchmark_report.txt");
            var sb = new StringBuilder();
            sb.AppendLine("================================================================================");
            sb.AppendLine("GLOBAL BROADCAST AUTOMATION — CONTINUOUS FOLDER PLAYOUT TEST REPORT");
            sb.AppendLine("================================================================================");
            sb.AppendLine("Timestamp           : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("OS Version          : " + Environment.OSVersion + " (" + (IntPtr.Size * 8) + "-bit process)");
            sb.AppendLine("Processor Count     : " + Environment.ProcessorCount + " logical cores");
            sb.AppendLine("Video Engine        : LibVLC (" + (_videoEngine.VlcDirectory ?? "N/A") + ")");
            sb.AppendLine("Active Video File   : " + (_videoEngine.CurrentFilePath ?? "None"));
            sb.AppendLine("Media Folder        : " + (_mediaController.FolderPath ?? "None") + " (" + _mediaController.ItemCount + " items)");
            sb.AppendLine("Logo Folder         : " + (_logoController.FolderPath ?? "None") + " (" + _logoController.ItemCount + " items)");
            sb.AppendLine("Ticker Folder       : " + (_tickerController.FolderPath ?? "None") + " (" + _tickerController.ItemCount + " items)");
            sb.AppendLine("Graphic Folder      : " + (_graphicController.FolderPath ?? "None") + " (" + _graphicController.ItemCount + " items)");
            sb.AppendLine("Ads Folder          : " + (_adsController != null && !string.IsNullOrEmpty(_adsController.FolderPath) ? _adsController.FolderPath + " (" + _adsController.ItemCount + " items)" : "None") + " | Enabled: " + _config.AdsEnabled + " | Scheduled: " + _config.AdsSchedulingEnabled + " (every " + _config.AdsInterval + " videos)");
            sb.AppendLine("Output Summary      : " + _outputForm.GetActiveOutputSummary(_videoEngine));
            sb.AppendLine("Flash.ocx Registered: " + _runtimeReport.IsFlashActiveXRegistered + " (" + _runtimeReport.ActiveXOcxPath + ")");
            sb.AppendLine("Active SWF Engine   : " + _runtimeReport.ActiveEngineName);
            sb.AppendLine("--------------------------------------------------------------------------------");
            sb.AppendLine("LIVE TELEMETRY SAMPLES (1-SECOND INTERVALS):");
            foreach (string s in _benchmarkSamples)
            {
                sb.AppendLine("  " + s);
            }
            sb.AppendLine("================================================================================");

            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            return reportPath;
        }

        private void AppendLogLineThreadSafe(string line)
        {
            if (IsDisposed || _txtLogs == null || _txtLogs.IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string>(AppendLogLineThreadSafe), line); } catch { }
                return;
            }
            _txtLogs.AppendText(line + Environment.NewLine);
        }

        private static string FindDefaultMp4File()
        {
            string preferredMp4 = string.Empty;
            if (File.Exists(preferredMp4))
            {
                return preferredMp4;
            }

            string candidateDir = string.Empty;
            if (Directory.Exists(candidateDir))
            {
                try
                {
                    foreach (string file in Directory.EnumerateFiles(candidateDir, "*.mp4"))
                    {
                        return file;
                    }
                }
                catch { }
            }
            return string.Empty;
        }

        private static GroupBox CreateGroupBox(string title, int x, int y, int w, int h)
        {
            return new GroupBox
            {
                Text = title,
                Location = new Point(x, y),
                Size = new Size(w, h),
                ForeColor = Color.FromArgb(130, 195, 255)
            };
        }

        private static Button CreateButton(string text, int x, int y, int w, int h, EventHandler onClick)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(42, 85, 145),
                ForeColor = Color.White
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(75, 130, 200);
            btn.Click += onClick;
            return btn;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _telemetryTimer.Stop();
            _playoutTickTimer.Stop();
            Logger.OnLogLine -= AppendLogLineThreadSafe;

            // Preserve active ad break state if an ad break is currently in progress
            if (_isAdBreakActive)
            {
                if (_adVideoEngine != null)
                {
                    long adMs = _adVideoEngine.GetTimeMs();
                    if (adMs > 0)
                    {
                        AdRecoveryManager.UpdatePlaybackPosition(adMs);
                    }
                }
            }
            else
            {
                // Clear ad recovery state only when no ad break is active
                AdRecoveryManager.Clear();
            }

            // Save and flush persistent playout configuration synchronously
            try
            {
                _config.AdsTimerRemainingSeconds = Math.Max(0.0, Math.Round(_timerRemainingSeconds, 1));
                SaveCurrentStateDebounced();
                _config.FlushPendingSave();
            }
            catch (Exception ex)
            {
                Logger.Warn("CONFIG", "Could not flush playout config on exit: " + ex.Message);
            }

            SaveBenchmarkReport();

            if (_mediaController != null) _mediaController.Dispose();
            if (_adsController != null) _adsController.Dispose();
            if (_logoController != null) _logoController.Dispose();
            if (_tickerController != null) _tickerController.Dispose();
            if (_graphicController != null) _graphicController.Dispose();
            if (_playoutTickTimer != null) _playoutTickTimer.Dispose();

            if (_videoEngine != null) _videoEngine.Dispose();
            if (_adVideoEngine != null) _adVideoEngine.Dispose();
            if (_outputForm != null && !_outputForm.IsDisposed) _outputForm.Dispose();
            if (_logoSlot != null) _logoSlot.Dispose();
            if (_tickerSlot != null) _tickerSlot.Dispose();
            if (_graphicSlot != null) _graphicSlot.Dispose();

            Logger.Info("SYSTEM", "=== Global Broadcast Automation Playout Engine Shutdown Cleanly ===");
            base.OnFormClosing(e);
        }
    }
}
