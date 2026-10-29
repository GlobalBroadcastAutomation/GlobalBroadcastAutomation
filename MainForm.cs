using Microsoft.Win32;
using System;
using System.Globalization;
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
    internal static class Gruvbox
    {
        // User-Specified Clean Color Palette
        public static readonly Color MainBg = Color.FromArgb(18, 18, 18);          // #121212 - Application background
        public static readonly Color PanelBg = Color.FromArgb(30, 30, 30);         // #1E1E1E - Sections and control panels
        public static readonly Color Border = Color.FromArgb(52, 52, 52);          // #343434 - Borders, input fields and secondary buttons
        public static readonly Color IvoryText = Color.FromArgb(232, 227, 216);    // #E8E3D8 - Text, labels and icons
        public static readonly Color OrangeAccent = Color.FromArgb(255, 138, 61);   // #FF8A3D - Active toggles, playback and highlights
        public static readonly Color OrangeHover = Color.FromArgb(232, 117, 46);   // #E8752E - Darker orange for hover and pressed states
        public static readonly Color SecondaryText = Color.FromArgb(167, 161, 150);// #A7A196 - Subtitles and less important labels
        public static readonly Color TimelineTrack = Color.FromArgb(65, 65, 65);   // #414141 - Unplayed timeline and slider tracks
        public static readonly Color SuccessStatus = Color.FromArgb(165, 173, 85); // #A5AD55 - Status indicators and license details
        public static readonly Color WarningReset = Color.FromArgb(255, 69, 69);   // #FF4545 - Reset buttons and warning actions

        // Compatibility aliases for legacy Gruvbox properties
        public static readonly Color Bg0 = Color.FromArgb(18, 18, 18);
        public static readonly Color Bg1 = Color.FromArgb(30, 30, 30);
        public static readonly Color Bg2 = Color.FromArgb(22, 22, 22);
        public static readonly Color Bg3 = Color.FromArgb(52, 52, 52);
        public static readonly Color BgHover = Color.FromArgb(44, 44, 44);

        public static readonly Color Fg0 = Color.FromArgb(232, 227, 216);
        public static readonly Color FgMuted = Color.FromArgb(167, 161, 150);

        public static readonly Color Orange = Color.FromArgb(255, 138, 61);
        public static readonly Color Green = Color.FromArgb(165, 173, 85);
        public static readonly Color Red = Color.FromArgb(255, 69, 69);
        public static readonly Color Aqua = Color.FromArgb(232, 227, 216);
        public static readonly Color Yellow = Color.FromArgb(255, 138, 61);
        public static readonly Color Blue = Color.FromArgb(52, 52, 52);
        public static readonly Color Purple = Color.FromArgb(52, 52, 52);
        public static readonly Color Sec1Header = Color.FromArgb(30, 30, 30);
        public static readonly Color Sec2Header = Color.FromArgb(30, 30, 30);
        public static readonly Color Sec3Header = Color.FromArgb(30, 30, 30);
        public static readonly Color Sec4Header = Color.FromArgb(30, 30, 30);
    }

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
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Gruvbox.PanelBg);

            int trackH = 4;
            int trackY = (Height - trackH) / 2;
            int totalW = Width;

            using (var bgBrush = new SolidBrush(Gruvbox.TimelineTrack))
            {
                g.FillRectangle(bgBrush, 0, trackY, totalW, trackH);
            }

            int fillW = (int)Math.Round(totalW * _position);
            if (fillW > 0)
            {
                using (var fillBrush = new SolidBrush(Gruvbox.OrangeAccent))
                {
                    g.FillRectangle(fillBrush, 0, trackY, fillW, trackH);
                }
            }

            int handleR = 6;
            int handleX = Math.Max(handleR, Math.Min(totalW - handleR, fillW));
            int handleY = Height / 2;
            using (var handleBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(handleBrush, handleX - handleR, handleY - handleR, handleR * 2, handleR * 2);
            }
        }
    }

    public class ModernToggleSwitch : CheckBox
    {
        private bool _isHovered;

        public ModernToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(38, 20);
            Cursor = Cursors.Hand;
            Text = string.Empty;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _isHovered = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            Color parentBg = Parent != null ? Parent.BackColor : Gruvbox.PanelBg;
            g.Clear(parentBg);

            int w = Width;
            int h = Height;

            Color trackColor = Checked
                ? (_isHovered ? Gruvbox.OrangeHover : Gruvbox.OrangeAccent)
                : (_isHovered ? Color.FromArgb(70, 70, 70) : Gruvbox.TimelineTrack);

            using (var brush = new SolidBrush(trackColor))
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                int arcD = h - 1;
                path.AddArc(0, 0, arcD, arcD, 90, 180);
                path.AddArc(w - arcD - 1, 0, arcD, arcD, 270, 180);
                path.CloseFigure();
                g.FillPath(brush, path);
            }

            int knobD = h - 6;
            int knobX = Checked ? (w - knobD - 3) : 3;
            int knobY = 3;

            using (var knobBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(knobBrush, knobX, knobY, knobD, knobD);
            }
        }
    }

    public class ModernSlider : Control
    {
        private int _value = 50;
        private int _minimum = 0;
        private int _maximum = 100;
        private bool _isDragging;

        public event EventHandler ValueChanged;

        public int Minimum
        {
            get { return _minimum; }
            set { _minimum = value; Invalidate(); }
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = value; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_minimum, Math.Min(_maximum, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                    var h = ValueChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
        }

        public ModernSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Height = 16;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _isDragging = true;
                UpdateFromMouse(e.X);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging && e.Button == MouseButtons.Left)
            {
                UpdateFromMouse(e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isDragging)
            {
                _isDragging = false;
                UpdateFromMouse(e.X);
            }
        }

        private void UpdateFromMouse(int mouseX)
        {
            if (Width <= 0 || _maximum <= _minimum) return;
            float fraction = (float)mouseX / (float)Width;
            fraction = Math.Max(0.0f, Math.Min(1.0f, fraction));
            Value = _minimum + (int)Math.Round(fraction * (_maximum - _minimum));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : Gruvbox.PanelBg;
            g.Clear(parentBg);

            int trackH = 4;
            int trackY = (Height - trackH) / 2;
            int totalW = Width;

            using (var trackBrush = new SolidBrush(Gruvbox.TimelineTrack))
            {
                g.FillRectangle(trackBrush, 0, trackY, totalW, trackH);
            }

            float fraction = _maximum > _minimum ? (float)(_value - _minimum) / (float)(_maximum - _minimum) : 0f;
            int fillW = (int)Math.Round(totalW * fraction);
            if (fillW > 0)
            {
                using (var fillBrush = new SolidBrush(Gruvbox.OrangeAccent))
                {
                    g.FillRectangle(fillBrush, 0, trackY, fillW, trackH);
                }
            }

            int knobR = 6;
            int knobX = Math.Max(knobR, Math.Min(totalW - knobR, fillW));
            int knobY = Height / 2;
            using (var knobBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(knobBrush, knobX - knobR, knobY - knobR, knobR * 2, knobR * 2);
            }
        }
    }

    public class CircularIconButton : Button
    {
        private bool _isHovered;
        public Color AccentColor = Gruvbox.OrangeAccent;
        public Color HoverColor = Gruvbox.OrangeHover;

        public CircularIconButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Size = new Size(42, 42);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _isHovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _isHovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : Gruvbox.PanelBg;
            g.Clear(parentBg);

            int d = Math.Min(Width, Height) - 2;
            int x = (Width - d) / 2;
            int y = (Height - d) / 2;

            using (var brush = new SolidBrush(_isHovered ? HoverColor : AccentColor))
            {
                g.FillEllipse(brush, x, y, d, d);
            }

            if (Image != null)
            {
                int imgX = (Width - Image.Width) / 2;
                int imgY = (Height - Image.Height) / 2;
                g.DrawImage(Image, imgX, imgY, Image.Width, Image.Height);
            }
        }
    }

    public class MainForm : Form
    {
                [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern uint SetThreadExecutionState(uint esFlags);

        private const uint ES_CONTINUOUS = 0x80000000;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;
        private const uint ES_DISPLAY_REQUIRED = 0x00000002;
        private const uint ES_AWAYMODE_REQUIRED = 0x00000040;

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
        private readonly SwfOverlaySlot _nowPlayingSlot;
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
        private Label _lblTopLicense;
        private Action _layoutTopRightHeader;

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
        private ModernSlider _trackVolume;
        private Label _lblOnAirTitle;
        private ModernToggleSwitch _swCleanMode;
        private ModernToggleSwitch _swLayoutMode;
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
        private ModernSlider _trackAdVolume;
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

        private ToolTip _toolTip = new ToolTip();
        private RadioButton _radCleanBroadcastMode;
        private RadioButton _radLayoutEditMode;
        private CheckBox _chkNowPlayingEnabled;
        private CheckBox _chkMediaShuffle;
        private NumericUpDown _numNowPlayingInterval;
        private NumericUpDown _numNowPlayingDuration;
        private NumericUpDown _numNowPlayingTextPercent;
        private Button _btnPreviewNowPlaying;
        private Button _btnPreviewUpNext;
        private Button _btnResetNowPlaying;
        private Label _lblNowPlayingStatus;
        private bool _hasTriggeredUpNextForCurrentTrack;
        private Label _lblStatusStrip;
        private Label _lblRemoteUrl;
        private Button _btnUnlockRemote;
        private Button _btnCopyRemote;
        private Button _btnOpenRemote;
        private Button _btnChangePassword;
        private Label _lblSection4License;
        private class CollapsibleSectionInfo
        {
            public GroupBox Box;
            public Panel HeaderPanel;
            public Label ArrowLabel;
            public Label TitleLabel;
            public Label HintLabel;
            public string Title;
            public int ExpandedHeight;
            public bool IsExpanded = true;
            public int TargetHeight;
            public System.Windows.Forms.Timer AnimTimer;
            public List<Control> Children = new List<Control>();
        }

        private readonly List<CollapsibleSectionInfo> _collapsibleSections = new List<CollapsibleSectionInfo>();
        private GroupBox _grpVideoRef;
        private GroupBox _grpSwfRef;
        private GroupBox _grpAdsRef;
        private GroupBox _grpSection4Ref;

        private bool _isRemoteUrlUnlocked = false;
        private Button _btnToggleAutoStartup;
        private WebRemoteServer _webRemoteServer;
        private string _lastAlertMessage = string.Empty;
        private double _latestCpuPercent = 0.0;
        private double _latestWorkingSetMb = 0.0;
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
        public SwfOverlaySlot NowPlayingSlot { get { return _nowPlayingSlot; } }
        public BroadcastOutputForm OutputForm { get { return _outputForm; } }
        public LibVlcVideoEngine VideoEngine { get { return _videoEngine; } }
        public FolderPlayoutController MediaController { get { return _mediaController; } }

        public MainForm(bool autoTestMode = false)
        {
            _autoTestMode = autoTestMode;
            try
            {
                SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED | ES_AWAYMODE_REQUIRED);
            }
            catch { }
            _currentProcess = Process.GetCurrentProcess();
            _lastCpuTime = _currentProcess.TotalProcessorTime;
            _lastCpuSampleWall = DateTime.UtcNow;

            Text = "Global Broadcast Automation — Playout Engine & Layout Editor";
            Size = new Size(1060, 920);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(16, 16);
            BackColor = Gruvbox.Bg0;
            ForeColor = Gruvbox.Fg0;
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
            _nowPlayingSlot = new SwfOverlaySlot("NowPlaying", OverlayPositionPreset.Custom)
            {
                IsCustomRenderSlot = true,
                CustomBaseWidth = 460.0f,
                CustomBaseHeight = 70.0f,
                CustomX = _config.NowPlayingCustomX > 0 ? _config.NowPlayingCustomX : 60,
                CustomY = _config.NowPlayingCustomY > 0 ? _config.NowPlayingCustomY : 80,
                ScalePercent = _config.NowPlayingScalePercent > 0 ? _config.NowPlayingScalePercent : 100.0f,
                Enabled = _config.NowPlayingEnabled
            };

            _outputForm = new BroadcastOutputForm(_logoSlot, _tickerSlot, _graphicSlot, _nowPlayingSlot);
            _outputForm.ConfigureNowPlaying(
                _config.NowPlayingEnabled,
                _config.NowPlayingIntervalMinutes,
                _config.NowPlayingDurationSeconds,
                _config.NowPlayingTextPercent > 0 ? _config.NowPlayingTextPercent : 100);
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

            _mediaController.ClearRequested += () =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<List<string>, int>(HandleMediaPlaylistUpdated), new List<string>(), -1);
                    return;
                }
                HandleMediaPlaylistUpdated(new List<string>(), -1);
            };

            _mediaController.StatusChanged += (status) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action<string>(s =>
                    {
                        if (_lblMediaStatus != null)
                        {
                            if (_chkAutoMedia != null && !_chkAutoMedia.Checked)
                            {
                                string curPath = NormalizeDirectoryPath(_config.MediaFolderPath);
                                if (string.IsNullOrEmpty(curPath) || !Directory.Exists(curPath))
                                {
                                    _lblMediaStatus.Text = "No folder configured";
                                }
                                else
                                {
                                    _lblMediaStatus.Text = "Media Playout Disabled (Toggle Switch OFF)";
                                }
                                _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
                            }
                            else
                            {
                                _lblMediaStatus.Text = s;
                            }
                        }
                    }), status);
                    return;
                }
                if (_lblMediaStatus != null)
                {
                    if (_chkAutoMedia != null && !_chkAutoMedia.Checked)
                    {
                        string curPath = NormalizeDirectoryPath(_config.MediaFolderPath);
                        if (string.IsNullOrEmpty(curPath) || !Directory.Exists(curPath))
                        {
                            _lblMediaStatus.Text = "No folder configured";
                        }
                        else
                        {
                            _lblMediaStatus.Text = "Media Playout Disabled (Toggle Switch OFF)";
                        }
                        _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
                    }
                    else
                    {
                        _lblMediaStatus.Text = status;
                    }
                }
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
                    BeginInvoke(new Action<List<string>, int>(HandleMediaPlaylistUpdated), list, idx);
                    return;
                }
                HandleMediaPlaylistUpdated(list, idx);
            };
        }

        private void HandleMediaEndedThreadSafe()
        {
            if (_chkAutoMedia != null && !_chkAutoMedia.Checked)
            {
                return;
            }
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
            else if (!string.IsNullOrEmpty(_videoEngine.CurrentFilePath) && File.Exists(_videoEngine.CurrentFilePath))
            {
                _videoEngine.LoadAndPlay(_videoEngine.CurrentFilePath, true);
            }
        }

        private void HandleAdEndedThreadSafe()
        {
            if (!_isAdBreakActive) return;
            Logger.Info("PLAYOUT-ADS", string.Format("Ad {0}/{1} reached EOF; draining audio buffer so speech is not cut off.", _currentAdBreakIndex, _currentAdBreakTargetCount));
            var drainTimer = new System.Windows.Forms.Timer { Interval = 400 };
            drainTimer.Tick += (s, e) =>
            {
                drainTimer.Stop();
                drainTimer.Dispose();
                OnAdInBreakFinished();
            };
            drainTimer.Start();
        }

        private void PlayAdFileSafe(string filePath)
        {
            if (!_config.AdsEnabled)
            {
                Logger.Info("PLAYOUT-ADS", "Ads are disabled. Ignoring play request.");
                return;
            }

            if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath) && _adsController != null)
            {
                _adsController.SelectFile(filePath);
            }

            if (_isAdBreakActive)
            {
                PlayAdFileInBreak(filePath);
            }
            // When an ad break is NOT active, selecting a file only prepares it in the controller.
            // Ads will ONLY play when scheduled by the timer or triggered by the user.
        }

        private void StopAdAction()
        {
            if (!_isAdBreakActive && (_adVideoEngine == null || !_adVideoEngine.IsPlaying))
            {
                Logger.Info("PLAYOUT-ADS", "Stop Ad clicked, but no ad is currently playing.");
                return;
            }

            Logger.Info("PLAYOUT-ADS", "Stop Ad clicked: stopping active ad, cancelling ad break, and restoring regular program.");
            AdProofOfPlayLogger.RecordAdEnd(false);
            AdRecoveryManager.Clear();
            FinishAdBreak();
            if (_adProgressBar != null) _adProgressBar.Position = 0;
            if (_lblAdPlaybackTime != null) _lblAdPlaybackTime.Text = "00:00 / 00:00";
        }

        private void StartAdBreak(int requestedAdCount)
        {
            if (!_config.AdsEnabled)
            {
                Logger.Info("PLAYOUT-ADS", "Ads are disabled. Ignoring ad break request.");
                return;
            }

            if (_isInitializing)
            {
                Logger.Info("PLAYOUT-ADS", "System is initializing. Ignoring ad break request.");
                return;
            }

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

            // 1. Instantly silence and pause regular media synchronously to prevent any audio bleed or overlap
            if (_videoEngine != null && _videoEngine.IsPlaying)
            {
                _videoEngine.Mute();
                _videoEngine.Pause();
                Logger.Info("PLAYOUT-ADS", string.Format("Muted & paused regular media '{0}' at {1:mm\\:ss} for ad break.",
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

            // 4. Begin first ad in the break immediately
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

            // Immediately ensure regular media is muted and paused
            if (_videoEngine != null && _videoEngine.IsPlaying)
            {
                _videoEngine.Mute();
                _videoEngine.Pause();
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

            _adVideoEngine.Volume = _config.AdsVolumePercent;
            bool ok = _adVideoEngine.LoadAndPlay(adFilePath, false);
            if (ok)
            {
                _adVideoEngine.Volume = _config.AdsVolumePercent;
                AdProofOfPlayLogger.RecordAdStart(adFilePath);
            }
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
            if (_btnAdPlayPause != null) UpdateAdPlayPauseButtonState(true);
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
            AdProofOfPlayLogger.RecordAdEnd(true);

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
            AdProofOfPlayLogger.RecordAdEnd(false);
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

            // 4. Resume regular media with smooth audio unduck unless user explicitly paused it
            if (!_userPausedRegularMedia && _videoEngine != null && !string.IsNullOrEmpty(_videoEngine.CurrentFilePath))
            {
                Logger.Info("PLAYOUT-ADS", string.Format(
                    "Resuming regular media '{0}' at {1:mm\\:ss} with audio unduck",
                    Path.GetFileName(_videoEngine.CurrentFilePath),
                    TimeSpan.FromMilliseconds(_videoEngine.GetTimeMs())));
                UnduckAudio(_config.MediaVolumePercent);
            }
            else if (!_userPausedRegularMedia && _mediaController != null && _mediaController.IsEnabled && _mediaController.ItemCount > 0)
            {
                _mediaController.PlayNext();
            }

            if (_btnAdPlayPause != null) UpdateAdPlayPauseButtonState(false);
            UpdatePlayPauseButtonState();
            UpdateAdsStatusDisplay();
        }

        private void DuckAudioAndExecute(Action onComplete)
        {
            if (_videoEngine == null || !_videoEngine.IsPlaying || _videoEngine.Volume <= 0)
            {
                onComplete();
                return;
            }

            int initialVol = _videoEngine.Volume;
            int steps = 8;
            int stepTimeMs = 35; // ~280ms smooth fade
            int currentStep = 0;
            var duckTimer = new System.Windows.Forms.Timer { Interval = stepTimeMs };
            duckTimer.Tick += (s, e) =>
            {
                currentStep++;
                float progress = (float)currentStep / steps;
                int newVol = (int)(initialVol * (1.0f - progress));
                if (_videoEngine != null)
                {
                    _videoEngine.Volume = Math.Max(0, newVol);
                }
                if (currentStep >= steps)
                {
                    duckTimer.Stop();
                    duckTimer.Dispose();
                    onComplete();
                }
            };
            duckTimer.Start();
        }

        private void UnduckAudio(int targetVolume)
        {
            if (_videoEngine == null) return;
            int finalVol = Math.Max(0, Math.Min(100, targetVolume));
            _videoEngine.Volume = 0;
            _videoEngine.Unmute();
            _videoEngine.Resume();

            int steps = 10;
            int stepTimeMs = 35; // ~350ms smooth ramp
            int currentStep = 0;
            var unduckTimer = new System.Windows.Forms.Timer { Interval = stepTimeMs };
            unduckTimer.Tick += (s, e) =>
            {
                currentStep++;
                float progress = (float)currentStep / steps;
                int newVol = (int)(finalVol * progress);
                if (_videoEngine != null)
                {
                    _videoEngine.Volume = Math.Min(100, Math.Max(0, newVol));
                }
                if (currentStep >= steps)
                {
                    if (_videoEngine != null) _videoEngine.Volume = finalVol;
                    unduckTimer.Stop();
                    unduckTimer.Dispose();
                }
            };
            unduckTimer.Start();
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

            if (string.IsNullOrEmpty(normalized))
            {
                _config.AdsFolderPath = string.Empty;
                _config.LastPlayedAdFile = string.Empty;
                _config.AdsCurrentIndex = -1;
                
                if (_adVideoEngine != null)
                {
                    try { _adVideoEngine.Stop(); } catch { }
                }
                if (_adsController != null)
                {
                    _adsController.SetFolder(string.Empty, false);
                }
                FinishAdBreak();
                if (_lblAdCurrentInfo != null)
                {
                    _lblAdCurrentInfo.Text = "No folder configured";
                    _lblAdCurrentInfo.ForeColor = Gruvbox.SecondaryText;
                }
                if (_lblAdPlaybackTime != null)
                {
                    _lblAdPlaybackTime.Text = "00:00 / 00:00";
                }
                if (_adProgressBar != null)
                {
                    _adProgressBar.Position = 0;
                }
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
                return;
            }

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
                else
                {
                    Logger.Warn("PLAYOUT-ADS", "Ads folder currently unavailable: " + normalized);
                }
            }
            else if (forceRefresh)
            {
                RefreshAdsPlaylist();
            }
            SaveCurrentStateDebounced();
            UpdateAdsStatusDisplay();
        }

        private void UpdateAdsStatusDisplay()
        {
            if (_btnStartTimer != null)
            {
                UpdateAdsTimerButtonState();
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
                else if (string.IsNullOrEmpty(_config.AdsFolderPath))
                {
                    _lblTimerState.Text = "● Disabled";
                    _lblTimerState.ForeColor = Color.FromArgb(145, 160, 180);
                    _lblCountdown.Text = "No folder configured";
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
                    if (string.IsNullOrEmpty(_config.AdsFolderPath))
                    {
                        _lblAdCurrentInfo.Text = "No folder configured";
                        _lblAdCurrentInfo.ForeColor = Gruvbox.SecondaryText;
                    }
                    else
                    {
                        _lblAdCurrentInfo.Text = count > 0
                            ? string.Format("Ad {0}/{1}: {2}", Math.Max(1, curIdx + 1), count, TruncateString(adFileName, 26))
                            : "Ad: None loaded";
                        _lblAdCurrentInfo.ForeColor = Color.FromArgb(180, 225, 255);
                    }
                }
            }

            if (_btnAdPlayPause != null)
            {
                if (_isAdBreakActive)
                {
                    bool isPlaying = _adVideoEngine != null && _adVideoEngine.IsPlaying;
                    UpdateAdPlayPauseButtonState(isPlaying);
                }
                else
                {
                    UpdateAdPlayPauseButtonState(false);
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
            if (_chkAutoMedia != null && !_chkAutoMedia.Checked)
            {
                Logger.Warn("PLAYOUT-MEDIA", "Media playout is disabled (toggle switch is OFF).");
                return;
            }
            string configMediaDir = NormalizeDirectoryPath(_config.MediaFolderPath);
            if (string.IsNullOrEmpty(configMediaDir) || !Directory.Exists(configMediaDir))
            {
                Logger.Warn("PLAYOUT-MEDIA", "No media folder configured.");
                return;
            }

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

            _hasTriggeredUpNextForCurrentTrack = false;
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
            if (_outputForm != null)
            {
                _outputForm.TriggerNowPlayingDisplay();
            }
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

        private void HandleMediaClearRequested()
        {
            if (_videoEngine != null)
            {
                try { _videoEngine.Stop(); } catch { }
            }
            _pendingResumeTimeMs = 0;
            _pendingResumeFilePath = null;
            _config.LastPlayedMediaFile = string.Empty;
            _config.MediaCurrentIndex = -1;
            _config.MediaPlaybackTimeMs = 0;
            _config.MediaPlaybackPositionSec = 0;
            if (_lblMediaStatus != null)
            {
                _lblMediaStatus.Text = "No folder configured";
                _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
            }
            if (_lblPlaybackTime != null)
            {
                _lblPlaybackTime.Text = "00:00 / 00:00";
            }
            if (_progressBar != null)
            {
                _progressBar.Position = 0;
            }
            UpdatePlayPauseButtonState();
            SaveCurrentStateDebounced();
            Logger.Info("RENDERER-MEDIA", "Media player cleared: No folder configured.");
        }

        private void HandleMediaPlaylistUpdated(List<string> list, int idx)
        {
            if (list == null || list.Count == 0)
            {
                HandleMediaClearRequested();
                return;
            }

            if (_chkAutoMedia != null && !_chkAutoMedia.Checked)
            {
                if (_lblMediaStatus != null)
                {
                    _lblMediaStatus.Text = "Media Playout Disabled (Toggle Switch OFF)";
                    _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
                }
                return;
            }

            string cur = (idx >= 0 && idx < list.Count) ? Path.GetFileName(list[idx]) : "None";
            if (_lblMediaStatus != null)
            {
                _lblMediaStatus.Text = string.Format("Media {0}/{1}: {2}", idx + 1, list.Count, cur);
                _lblMediaStatus.ForeColor = Color.FromArgb(130, 220, 255);
            }

            // If active video file was deleted from disk while playing, advance safely to next available video
            if (!string.IsNullOrEmpty(_videoEngine.CurrentFilePath) && !File.Exists(_videoEngine.CurrentFilePath))
            {
                Logger.Warn("PLAYOUT-MEDIA", "Currently playing media file was deleted from disk: " + _videoEngine.CurrentFilePath + ". Advancing to next available video.");
                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                _mediaController.PlayNext();
                return;
            }

            // If player is idle or not playing, and user hasn't explicitly paused and not in an ad break:
            // Auto-start playout of the current/first item, exactly like Logo/Ticker/Graphic
            if ((!_videoEngine.IsPlaying || string.IsNullOrEmpty(_videoEngine.CurrentFilePath)) && !_userPausedRegularMedia && !_isAdBreakActive && _mediaController.IsEnabled)
            {
                string targetFile = (idx >= 0 && idx < list.Count) ? list[idx] : list[0];
                if (!string.IsNullOrEmpty(targetFile) && File.Exists(targetFile))
                {
                    PlayMediaFileSafe(targetFile);
                }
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

                private static bool IsAutoStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("GlobalBroadcastAutomation");
                        return val != null;
                    }
                }
            }
            catch { }
            return false;
        }

        private static void SetAutoStartup(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key != null)
                    {
                        if (enable)
                        {
                            key.SetValue("GlobalBroadcastAutomation", "\"" + Application.ExecutablePath + "\"");
                            Logger.Info("SYSTEM", "Enabled automatic startup with Windows in registry HKCU\\...\\Run");
                        }
                        else
                        {
                            key.DeleteValue("GlobalBroadcastAutomation", false);
                            Logger.Info("SYSTEM", "Disabled automatic startup with Windows in registry");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("SYSTEM", "Failed to update Windows auto-startup registry: " + ex.Message);
            }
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

            if (string.IsNullOrEmpty(normalized))
            {
                _config.MediaFolderPath = string.Empty;
                _config.LastPlayedMediaFile = string.Empty;
                _config.MediaCurrentIndex = -1;
                _config.MediaPlaybackTimeMs = 0;
                _config.MediaPlaybackPositionSec = 0.0;
                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;

                if (_videoEngine != null)
                {
                    try { _videoEngine.Stop(); } catch { }
                }
                if (_mediaController != null)
                {
                    _mediaController.SetFolder(string.Empty, false);
                }
                HandleMediaClearRequested();
                SaveCurrentStateDebounced();
                return;
            }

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
                    bool isMediaActive = _chkAutoMedia != null ? _chkAutoMedia.Checked : _config.MediaEnabled;
                    if (isMediaActive)
                    {
                        _lblMediaStatus.Text = "Status: Loading folder...";
                        _lblMediaStatus.ForeColor = Color.FromArgb(130, 220, 255);
                    }
                    else
                    {
                        _lblMediaStatus.Text = "Media Playout Disabled (Toggle Switch OFF)";
                        _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
                    }
                    _mediaController.SetFolder(normalized, isMediaActive, _config.LastPlayedMediaFile, _config.MediaCurrentIndex);
                }
                else
                {
                    _lblMediaStatus.Text = "Warning: Folder currently unavailable: " + normalized;
                    _lblMediaStatus.ForeColor = Color.FromArgb(255, 180, 80);
                }
            }
            else if (forceRefresh)
            {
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
                Height = 52,
                BackColor = Gruvbox.MainBg,
                Padding = new Padding(12)
            };
            headerPanel.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                // Subtle bottom border #343434
                using (var pen = new Pen(Gruvbox.Border, 1.0f))
                {
                    g.DrawLine(pen, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
                }

                // Broadcast Antenna Icon in Orange Accent (#FF8A3D)
                using (var pen = new Pen(Gruvbox.OrangeAccent, 2.0f))
                using (var brush = new SolidBrush(Gruvbox.OrangeAccent))
                {
                    int cx = 26;
                    int cy = 25;

                    // Mast & Base
                    g.DrawLine(pen, cx, cy - 2, cx, cy + 10);
                    g.DrawLine(pen, cx - 4, cy + 10, cx + 4, cy + 10);
                    // Central transmitter dot
                    g.FillEllipse(brush, cx - 3, cy - 5, 6, 6);

                    // Left & Right inner signal waves
                    g.DrawArc(pen, cx - 8, cy - 10, 16, 16, 135, 90);
                    g.DrawArc(pen, cx - 8, cy - 10, 16, 16, 315, 90);

                    // Left & Right outer signal waves
                    g.DrawArc(pen, cx - 13, cy - 15, 26, 26, 135, 90);
                    g.DrawArc(pen, cx - 13, cy - 15, 26, 26, 315, 90);
                }
            };

            _lblOnAir = new Label
            {
                Visible = false
            };

            _lblPerfMetrics = new Label
            {
                Text = "CPU: 0.0% | RAM: 0 MB",
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(320, 16),
                Visible = true
            };

            _lblOnAirTitle = new Label
            {
                Text = "OnAir",
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 12.0f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(46, 14)
            };

            var lblAppName = new Label
            {
                Text = "Global Broadcast Automation",
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(106, 15)
            };

            _lblClock = new Label
            {
                Text = DateTime.Now.ToString("HH:mm:ss"),
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 15.0f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(845, 12)
            };

            _lblTopLicense = new Label
            {
                Text = "🛡️ License: Checking...",
                ForeColor = Gruvbox.SuccessStatus,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(480, 16),
                Cursor = Cursors.Hand
            };
            _lblTopLicense.Click += (s, e) =>
            {
                HardwareLicenseManager.PromptActivationDialog(this);
                UpdateLicenseBadgeState();
            };
            if (_toolTip != null) _toolTip.SetToolTip(_lblTopLicense, "Click to view or renew Hardware Playout License");

            Action layoutTopRight = () =>
            {
                if (headerPanel == null || _lblClock == null || _lblTopLicense == null) return;
                int clockX = headerPanel.ClientSize.Width - _lblClock.PreferredWidth - 18;
                _lblClock.Location = new Point(Math.Max(520, clockX), 12);

                int licX = _lblClock.Left - _lblTopLicense.PreferredWidth - 24;
                _lblTopLicense.Location = new Point(Math.Max(360, licX), 16);

                if (_lblPerfMetrics != null && _lblPerfMetrics.Visible)
                {
                    int perfX = _lblTopLicense.Left - _lblPerfMetrics.PreferredWidth - 24;
                    _lblPerfMetrics.Location = new Point(Math.Max(200, perfX), 16);
                }
            };
            _layoutTopRightHeader = layoutTopRight;
            headerPanel.Resize += (s, e) => layoutTopRight();
            this.Resize += (s, e) => layoutTopRight();

            headerPanel.Controls.Add(_lblOnAirTitle);
            headerPanel.Controls.Add(lblAppName);
            headerPanel.Controls.Add(_lblPerfMetrics);
            headerPanel.Controls.Add(_lblTopLicense);
            headerPanel.Controls.Add(_lblClock);

            // 2. Main scrollable container
            var mainContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10),
                AutoScroll = true,
                BackColor = Gruvbox.MainBg
            };

            int y = 6;

            // =========================================================================
            // Section 1: Media Playout
            // =========================================================================
            var grpVideo = CreateGroupBox("Media Playout", 10, y, 1020, 186, Gruvbox.Border, 1, "Media Playout");
            _grpVideoRef = grpVideo;
            y += 194;

            // Row 1: Output Display + Media Aspect + Canvas Resolution (Icons removed per user request)
            var lblDisp = new Label { Text = "Output Display", Location = new Point(16, 36), AutoSize = true, ForeColor = Gruvbox.SecondaryText, Font = new Font("Segoe UI", 8.5f) };
            _cmbDisplays = new ComboBox
            {
                Location = new Point(16, 52),
                Width = 330,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.0f)
            };
            StyleDarkComboBox(_cmbDisplays);
            Screen[] screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                Screen s = screens[i];
                _cmbDisplays.Items.Add(string.Format("Display {0}: {1} ({2}x{3}){4}",
                    i + 1, s.DeviceName, s.Bounds.Width, s.Bounds.Height, s.Primary ? " (Primary)" : " (HDMI)"));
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
                Visible = false,
                Checked = _config.FullscreenHdmi
            };

            var lblAspect = new Label { Text = "Media Aspect", Location = new Point(366, 36), AutoSize = true, ForeColor = Gruvbox.SecondaryText, Font = new Font("Segoe UI", 8.5f) };
            _cmbVideoAspect = new ComboBox
            {
                Location = new Point(366, 52),
                Width = 220,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.0f)
            };
            StyleDarkComboBox(_cmbVideoAspect);
            _cmbVideoAspect.Items.Add("Source / Auto");
            _cmbVideoAspect.Items.Add("16:9 (Widescreen)");
            _cmbVideoAspect.Items.Add("4:3 (Standard SD)");
            _cmbVideoAspect.Items.Add("1:1 (Square)");
            _cmbVideoAspect.SelectedIndex = Math.Max(0, Math.Min(_cmbVideoAspect.Items.Count - 1, _config.VideoAspectIndex));

            var lblOutRes = new Label { Text = "Canvas Resolution", Location = new Point(606, 36), AutoSize = true, ForeColor = Gruvbox.SecondaryText, Font = new Font("Segoe UI", 8.5f) };
            _cmbOutputResolution = new ComboBox
            {
                Location = new Point(606, 52),
                Width = 398,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.0f)
            };
            StyleDarkComboBox(_cmbOutputResolution);
            _cmbOutputResolution.Items.Add("1920×1080 @ 25 FPS (1080p Full HD)");
            _cmbOutputResolution.Items.Add("1280×720 @ 25 FPS (720p HD)");
            _cmbOutputResolution.Items.Add("Native Display Resolution @ 25 FPS");
            _cmbOutputResolution.SelectedIndex = Math.Max(0, Math.Min(_cmbOutputResolution.Items.Count - 1, _config.CanvasResolutionIndex));

            // Row 2: Media Folder + Browse + Refresh + Shuffle
            _chkAutoMedia = new ModernToggleSwitch
            {
                Checked = _config.MediaEnabled,
                Location = new Point(16, 91),
                Size = new Size(38, 20)
            };
            _chkAutoMedia.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _config.MediaEnabled = _chkAutoMedia.Checked;
                if (_mediaController != null)
                {
                    _mediaController.IsEnabled = _chkAutoMedia.Checked;
                }

                if (!_chkAutoMedia.Checked)
                {
                    if (_videoEngine != null && _videoEngine.IsPlaying)
                    {
                        try { _videoEngine.Pause(); } catch { }
                        _userPausedRegularMedia = true;
                    }
                    UpdatePlayPauseButtonState();

                    if (_lblMediaStatus != null)
                    {
                        string curPath = NormalizeDirectoryPath(_config.MediaFolderPath);
                        if (string.IsNullOrEmpty(curPath) || !Directory.Exists(curPath))
                        {
                            _lblMediaStatus.Text = "No folder configured";
                            _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
                        }
                        else
                        {
                            _lblMediaStatus.Text = "Media Playout Disabled (Toggle Switch OFF)";
                            _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
                        }
                    }
                }
                else
                {
                    string curPath = NormalizeDirectoryPath(_config.MediaFolderPath);
                    if (string.IsNullOrEmpty(curPath) || !Directory.Exists(curPath))
                    {
                        if (_lblMediaStatus != null)
                        {
                            _lblMediaStatus.Text = "No folder configured";
                            _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
                        }
                    }
                    else
                    {
                        _userPausedRegularMedia = false;
                        if (_mediaController != null && _mediaController.ItemCount > 0)
                        {
                            var snapshot = _mediaController.GetPlaylistSnapshot();
                            int idx = _mediaController.CurrentIndex;
                            string name = (idx >= 0 && idx < snapshot.Count) ? Path.GetFileName(snapshot[idx]) : (snapshot.Count > 0 ? Path.GetFileName(snapshot[0]) : "None");
                            if (_lblMediaStatus != null)
                            {
                                _lblMediaStatus.Text = string.Format("Media {0}/{1}: {2}", Math.Max(1, idx + 1), snapshot.Count, name);
                                _lblMediaStatus.ForeColor = Color.FromArgb(130, 220, 255);
                            }

                            if (_videoEngine != null && !_videoEngine.IsPlaying && !_isAdBreakActive)
                            {
                                if (!string.IsNullOrEmpty(_videoEngine.CurrentFilePath) && File.Exists(_videoEngine.CurrentFilePath))
                                {
                                    _videoEngine.Resume();
                                }
                                else
                                {
                                    string target = !string.IsNullOrEmpty(_mediaController.CurrentFilePath) ? _mediaController.CurrentFilePath : (snapshot.Count > 0 ? snapshot[0] : null);
                                    if (!string.IsNullOrEmpty(target) && File.Exists(target))
                                    {
                                        PlayMediaFileSafe(target);
                                    }
                                }
                            }
                            UpdatePlayPauseButtonState();
                        }
                        else
                        {
                            CommitMediaFolderPath(true);
                        }
                    }
                }
                SaveCurrentStateDebounced();
            };

            var lblMediaFolder = new Label
            {
                Text = "Media Folder",
                Location = new Point(60, 92),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Gruvbox.IvoryText,
                Cursor = Cursors.Hand
            };
            lblMediaFolder.Click += (s, e) => { _chkAutoMedia.Checked = !_chkAutoMedia.Checked; };

            _txtMediaFolder = new TextBox
            {
                Location = new Point(156, 88),
                Width = 648,
                Height = 26,
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Gruvbox.IvoryText,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.0f),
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

            _btnBrowseMediaFolder = CreateButton("", 812, 88, 34, 26, (s, e) =>
            {
                OpenWindowsExplorerSafe(_txtMediaFolder.Text);
            });
            _btnBrowseMediaFolder.Image = AppIcons.Folder;
            _btnBrowseMediaFolder.ImageAlign = ContentAlignment.MiddleCenter;
            if (_toolTip != null) _toolTip.SetToolTip(_btnBrowseMediaFolder, "Browse Media Folder");

            _btnRefreshMedia = CreateButton("", 852, 88, 34, 26, (s, e) =>
            {
                CommitMediaFolderPath(true);
            });
            _btnRefreshMedia.Image = AppIcons.Refresh;
            _btnRefreshMedia.ImageAlign = ContentAlignment.MiddleCenter;
            if (_toolTip != null) _toolTip.SetToolTip(_btnRefreshMedia, "Refresh Playout Files");

            var lblShuffle = new Label
            {
                Text = "Shuffle",
                Location = new Point(910, 92),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f),
                ForeColor = Gruvbox.IvoryText,
                Cursor = Cursors.Hand
            };

            _chkMediaShuffle = new ModernToggleSwitch
            {
                Checked = _config.MediaShuffleEnabled,
                Location = new Point(964, 91),
                Size = new Size(38, 20)
            };
            lblShuffle.Click += (s, e) => { _chkMediaShuffle.Checked = !_chkMediaShuffle.Checked; };
            _chkMediaShuffle.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                if (_mediaController != null)
                {
                    _mediaController.IsShuffleEnabled = _chkMediaShuffle.Checked;
                }
                SaveCurrentStateDebounced();
            };
            _toolTip.SetToolTip(_chkMediaShuffle, "Non-repeating random playlist shuffle");

            _lblMediaStatus = new Label
            {
                Text = "Status: Initializing media playout...",
                Location = new Point(156, 116),
                Width = 840,
                Height = 16,
                ForeColor = Gruvbox.SecondaryText,
                Font = new Font("Segoe UI", 8.5f)
            };

            // Row 3: Playback Controls + Timeline Track + Volume
            _btnPrevious = CreateButton("", 16, 137, 36, 32, (s, e) =>
            {
                if (_chkAutoMedia != null && !_chkAutoMedia.Checked) return;
                string currentPath = NormalizeDirectoryPath(_config.MediaFolderPath);
                if (string.IsNullOrEmpty(currentPath) || !Directory.Exists(currentPath)) return;
                if (_mediaController == null || _mediaController.ItemCount == 0 || _videoEngine == null) return;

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
            });
            _btnPrevious.Image = AppIcons.Prev;
            _btnPrevious.ImageAlign = ContentAlignment.MiddleCenter;
            _toolTip.SetToolTip(_btnPrevious, "Previous Track");

            _btnPlayPause = new CircularIconButton
            {
                Location = new Point(58, 132),
                Size = new Size(42, 42),
                Image = AppIcons.Play
            };
            _toolTip.SetToolTip(_btnPlayPause, "Start / Pause Playout");
            _btnPlayPause.Click += (s, e) =>
            {
                if (_chkAutoMedia != null && !_chkAutoMedia.Checked)
                {
                    Logger.Warn("PLAYOUT-MEDIA", "Media playout is disabled. Enable Media Folder toggle first.");
                    return;
                }
                string currentPath = NormalizeDirectoryPath(_config.MediaFolderPath);
                if (string.IsNullOrEmpty(currentPath) || !Directory.Exists(currentPath))
                {
                    Logger.Warn("PLAYOUT-MEDIA", "No media folder configured. Please select a valid folder first.");
                    return;
                }
                if (_mediaController == null || _mediaController.ItemCount == 0)
                {
                    Logger.Warn("PLAYOUT-MEDIA", "No media files found in folder.");
                    return;
                }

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
                    if (string.IsNullOrEmpty(_videoEngine.CurrentFilePath) && _mediaController != null && _mediaController.ItemCount > 0)
                    {
                        var snapshot = _mediaController.GetPlaylistSnapshot();
                        string target = (!string.IsNullOrEmpty(_mediaController.CurrentFilePath) ? _mediaController.CurrentFilePath : (snapshot.Count > 0 ? snapshot[0] : null));
                        if (!string.IsNullOrEmpty(target) && File.Exists(target))
                        {
                            PlayMediaFileSafe(target);
                        }
                        else
                        {
                            _videoEngine.Resume();
                        }
                    }
                    else
                    {
                        _videoEngine.Resume();
                    }
                    _userPausedRegularMedia = false;
                }
                UpdatePlayPauseButtonState();
            };

            _btnNext = CreateButton("", 106, 137, 36, 32, (s, e) =>
            {
                if (_chkAutoMedia != null && !_chkAutoMedia.Checked) return;
                string currentPath = NormalizeDirectoryPath(_config.MediaFolderPath);
                if (string.IsNullOrEmpty(currentPath) || !Directory.Exists(currentPath)) return;
                if (_mediaController == null || _mediaController.ItemCount == 0) return;

                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                _config.MediaPlaybackTimeMs = 0;
                _config.MediaPlaybackPositionSec = 0.0;
                _mediaController.PlayNext();
            });
            _btnNext.Image = AppIcons.Next;
            _btnNext.ImageAlign = ContentAlignment.MiddleCenter;
            _toolTip.SetToolTip(_btnNext, "Next Track");

            _lblPlaybackTime = new Label
            {
                Text = "00:00 / 00:00",
                Location = new Point(156, 144),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Consolas", 9.5f, FontStyle.Bold)
            };

            _progressBar = new PlayoutProgressBar
            {
                Location = new Point(260, 147),
                Size = new Size(460, 14)
            };
            _progressBar.SeekRequested += (s, fraction) =>
            {
                if (_chkAutoMedia != null && !_chkAutoMedia.Checked) return;
                string currentPath = NormalizeDirectoryPath(_config.MediaFolderPath);
                if (string.IsNullOrEmpty(currentPath) || !Directory.Exists(currentPath)) return;
                if (_videoEngine == null || (!_videoEngine.IsPlaying && _videoEngine.GetLengthMs() <= 0)) return;

                _pendingResumeTimeMs = 0;
                _pendingResumeFilePath = null;
                _videoEngine.SetPosition(fraction);
                UpdatePlaybackProgressUi();
            };

            var lblVolIcon = new Label
            {
                Text = "🔊",
                Location = new Point(734, 143),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 10.0f)
            };

            _trackVolume = new ModernSlider
            {
                Location = new Point(760, 147),
                Size = new Size(160, 14),
                Minimum = 0,
                Maximum = 100,
                Value = Math.Max(0, Math.Min(100, _config.MediaVolumePercent))
            };

            _lblVolumePercent = new Label
            {
                Text = _trackVolume.Value + "%",
                Location = new Point(930, 144),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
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
                lblDisp, _cmbDisplays, lblAspect, _cmbVideoAspect, lblOutRes, _cmbOutputResolution,
                _chkAutoMedia, lblMediaFolder, _txtMediaFolder, _btnBrowseMediaFolder, _btnRefreshMedia, lblShuffle, _chkMediaShuffle, _lblMediaStatus,
                _btnPrevious, _btnPlayPause, _btnNext, _lblPlaybackTime, _progressBar,
                lblVolIcon, _trackVolume, _lblVolumePercent
            });

            // =========================================================================
            // Section 2: Interactive Visual Layout Editor & SWF Overlay Folders
            // =========================================================================
            var grpSwf = CreateGroupBox("Overlay", 10, y, 1020, 244, Gruvbox.Border, 2, "Overlay");
            _grpSwfRef = grpSwf;
            y += 252;

            _radCleanBroadcastMode = new RadioButton { Visible = false, Checked = !_config.LayoutEditMode };
            _radLayoutEditMode = new RadioButton { Visible = false, Checked = _config.LayoutEditMode };

            _swCleanMode = new ModernToggleSwitch
            {
                Location = new Point(200, 8),
                Checked = !_config.LayoutEditMode
            };
            var lblCleanMode = new Label
            {
                Text = "Clean Broadcast Output Mode (ON AIR)",
                Location = new Point(244, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = _swCleanMode.Checked ? Gruvbox.IvoryText : Gruvbox.SecondaryText,
                Cursor = Cursors.Hand
            };
            lblCleanMode.Click += (s, e) => { _swCleanMode.Checked = true; };

            _swLayoutMode = new ModernToggleSwitch
            {
                Location = new Point(560, 8),
                Checked = _config.LayoutEditMode
            };
            var lblLayoutMode = new Label
            {
                Text = "Layout Edit Mode (Mouse Drag / Resize Overlays)",
                Location = new Point(604, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = _swLayoutMode.Checked ? Gruvbox.IvoryText : Gruvbox.SecondaryText,
                Cursor = Cursors.Hand
            };
            lblLayoutMode.Click += (s, e) => { _swLayoutMode.Checked = true; };

            bool modeUpdating = false;
            _swCleanMode.CheckedChanged += (s, e) =>
            {
                if (modeUpdating || _isInitializing) return;
                modeUpdating = true;
                if (_swCleanMode.Checked)
                {
                    _swLayoutMode.Checked = false;
                    lblCleanMode.ForeColor = Gruvbox.IvoryText;
                    lblLayoutMode.ForeColor = Gruvbox.SecondaryText;
                    _outputForm.LayoutEditMode = false;
                    _radCleanBroadcastMode.Checked = true;
                    SaveCurrentStateDebounced();
                }
                else if (!_swLayoutMode.Checked)
                {
                    _swCleanMode.Checked = true;
                }
                modeUpdating = false;
            };

            _swLayoutMode.CheckedChanged += (s, e) =>
            {
                if (modeUpdating || _isInitializing) return;
                modeUpdating = true;
                if (_swLayoutMode.Checked)
                {
                    _swCleanMode.Checked = false;
                    lblLayoutMode.ForeColor = Gruvbox.IvoryText;
                    lblCleanMode.ForeColor = Gruvbox.SecondaryText;
                    _outputForm.LayoutEditMode = true;
                    _radLayoutEditMode.Checked = true;
                    SaveCurrentStateDebounced();
                }
                else if (!_swCleanMode.Checked)
                {
                    _swLayoutMode.Checked = true;
                }
                modeUpdating = false;
            };

            grpSwf.Controls.AddRange(new Control[]
            {
                _swCleanMode, lblCleanMode, _swLayoutMode, lblLayoutMode
            });

            _logoBinding = BuildSwfFolderRow(grpSwf, "Logo", _logoSlot, _logoController, 42, false, _config.LogoFolderPath, _config.LogoEnabled);
            _tickerBinding = BuildSwfFolderRow(grpSwf, "Ticker", _tickerSlot, _tickerController, 92, true, _config.TickerFolderPath, _config.TickerEnabled);
            _graphicBinding = BuildSwfFolderRow(grpSwf, "Graphics", _graphicSlot, _graphicController, 142, false, _config.GraphicFolderPath, _config.GraphicEnabled);

            // Row 5: Now Playing Badge Overlay
            int npRowY = 196;
            _chkNowPlayingEnabled = new ModernToggleSwitch
            {
                Checked = _config.NowPlayingEnabled,
                Location = new Point(16, npRowY),
                Size = new Size(38, 20)
            };
            _chkNowPlayingEnabled.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _nowPlayingSlot.Enabled = _chkNowPlayingEnabled.Checked;
                _outputForm.ConfigureNowPlaying(
                    _chkNowPlayingEnabled.Checked,
                    (int)_numNowPlayingInterval.Value,
                    (int)_numNowPlayingDuration.Value,
                    (int)_numNowPlayingTextPercent.Value);
                SaveCurrentStateDebounced();
            };

            var lblNowPlayingTitle = new Label
            {
                Text = "Now Playing",
                Location = new Point(60, npRowY + 2),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Gruvbox.IvoryText,
                Cursor = Cursors.Hand
            };
            lblNowPlayingTitle.Click += (s, e) => { _chkNowPlayingEnabled.Checked = !_chkNowPlayingEnabled.Checked; };

            var lblNpInterval = new Label
            {
                Text = "Interval (min):",
                Location = new Point(156, npRowY + 3),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 9.0f)
            };

            _numNowPlayingInterval = new NumericUpDown
            {
                Location = new Point(244, npRowY + 1),
                Width = 46,
                Minimum = 1,
                Maximum = 120,
                Value = Math.Max(1, Math.Min(120, _config.NowPlayingIntervalMinutes)),
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Gruvbox.IvoryText,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.0f)
            };
            _numNowPlayingInterval.ValueChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _outputForm.ConfigureNowPlaying(
                    _chkNowPlayingEnabled.Checked,
                    (int)_numNowPlayingInterval.Value,
                    (int)_numNowPlayingDuration.Value,
                    (int)_numNowPlayingTextPercent.Value);
                SaveCurrentStateDebounced();
            };

            var lblNpDuration = new Label
            {
                Text = "Duration (s):",
                Location = new Point(304, npRowY + 3),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 9.0f)
            };

            _numNowPlayingDuration = new NumericUpDown
            {
                Location = new Point(384, npRowY + 1),
                Width = 46,
                Minimum = 1,
                Maximum = 60,
                Value = Math.Max(1, Math.Min(60, _config.NowPlayingDurationSeconds)),
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Gruvbox.IvoryText,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.0f)
            };
            _numNowPlayingDuration.ValueChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _outputForm.ConfigureNowPlaying(
                    _chkNowPlayingEnabled.Checked,
                    (int)_numNowPlayingInterval.Value,
                    (int)_numNowPlayingDuration.Value,
                    (int)_numNowPlayingTextPercent.Value);
                SaveCurrentStateDebounced();
            };

            var lblNpPercent = new Label
            {
                Text = "Text Opacity (%):",
                Location = new Point(444, npRowY + 3),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 9.0f)
            };

            _numNowPlayingTextPercent = new NumericUpDown
            {
                Location = new Point(554, npRowY + 1),
                Width = 48,
                Minimum = 10,
                Maximum = 100,
                Increment = 5,
                Value = Math.Max(10, Math.Min(100, _config.NowPlayingTextPercent > 0 ? _config.NowPlayingTextPercent : 100)),
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Gruvbox.IvoryText,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.0f)
            };
            _numNowPlayingTextPercent.ValueChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _outputForm.ConfigureNowPlaying(
                    _chkNowPlayingEnabled.Checked,
                    (int)_numNowPlayingInterval.Value,
                    (int)_numNowPlayingDuration.Value,
                    (int)_numNowPlayingTextPercent.Value);
                SaveCurrentStateDebounced();
            };
            _toolTip.SetToolTip(_numNowPlayingTextPercent, "Percentage / Opacity of media title shown in badge");

            _btnPreviewNowPlaying = CreateButton("▶ Now Playing", 620, npRowY - 1, 108, 28, (s, e) =>
            {
                _outputForm.TriggerNowPlayingDisplay((int)_numNowPlayingDuration.Value);
            });
            _toolTip.SetToolTip(_btnPreviewNowPlaying, "Preview Now Playing badge on broadcast output");

            _btnPreviewUpNext = CreateButton("📋 Up Next", 736, npRowY - 1, 92, 28, (s, e) =>
            {
                string nextF = _mediaController != null ? _mediaController.GetNextFilePath() : null;
                string title = !string.IsNullOrEmpty(nextF) ? Path.GetFileNameWithoutExtension(nextF) : "Upcoming Track Title";
                _outputForm.TriggerUpNextDisplay(title, (int)_numNowPlayingDuration.Value);
            });
            _toolTip.SetToolTip(_btnPreviewUpNext, "Preview Up Next badge on broadcast output");

            _btnResetNowPlaying = CreateButton("↺ Reset Position", 836, npRowY - 1, 124, 28, (s, e) =>
            {
                _nowPlayingSlot.SetCustomPositionAndScale(60, 80, 100.0f, _outputForm.CanvasWidth, _outputForm.CanvasHeight);
                _outputForm.RaiseOverlayInteractionUpdated();
                SaveCurrentStateDebounced();
            });
            _toolTip.SetToolTip(_btnResetNowPlaying, "Reset Now Playing badge position to default");

            _lblNowPlayingStatus = new Label
            {
                Visible = false,
                Text = string.Format("Pos: ({0}, {1}) | Scale: {2:F0}%",
                    _nowPlayingSlot.CustomX, _nowPlayingSlot.CustomY, _nowPlayingSlot.ScalePercent)
            };

            grpSwf.Controls.AddRange(new Control[]
            {
                _chkNowPlayingEnabled, lblNowPlayingTitle, lblNpInterval, _numNowPlayingInterval,
                lblNpDuration, _numNowPlayingDuration,
                lblNpPercent, _numNowPlayingTextPercent,
                _btnPreviewNowPlaying, _btnPreviewUpNext, _btnResetNowPlaying, _lblNowPlayingStatus
            });

            // =========================================================================
            // Section 3: Commercials Ads Playout Scheduling
            // =========================================================================
            var grpAds = CreateGroupBox("Commercials Ads Playout Scheduling", 10, y, 1020, 154, Gruvbox.Border, 3, "Commercials Ads Playout Scheduling");
            _grpAdsRef = grpAds;
            y += 162;

            // Row 1: Ad Source (Modern Toggle Switch, Folder Path, Browse, Refresh, Stop Ad)
            _chkAdsEnabled = new ModernToggleSwitch
            {
                Checked = _config.AdsEnabled,
                Location = new Point(16, 38),
                Size = new Size(38, 20)
            };
            _chkAdsEnabled.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _config.AdsEnabled = _chkAdsEnabled.Checked;
                if (_adsController != null) _adsController.IsEnabled = _config.AdsEnabled;
                if (!_config.AdsEnabled && _isAdBreakActive)
                {
                    StopAdAction();
                }
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
            };

            var lblEnableAds = new Label
            {
                Text = "Enable Ads",
                Location = new Point(60, 39),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Gruvbox.IvoryText,
                Cursor = Cursors.Hand
            };
            lblEnableAds.Click += (s, e) => { _chkAdsEnabled.Checked = !_chkAdsEnabled.Checked; };

            _txtAdsFolder = new TextBox
            {
                Location = new Point(156, 36),
                Width = 648,
                Height = 26,
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Gruvbox.IvoryText,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.0f),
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

            _btnBrowseAds = CreateButton("", 812, 36, 34, 26, (s, e) =>
            {
                OpenWindowsExplorerSafe(_txtAdsFolder.Text);
            });
            _btnBrowseAds.Image = AppIcons.Folder;
            _btnBrowseAds.ImageAlign = ContentAlignment.MiddleCenter;
            _toolTip.SetToolTip(_btnBrowseAds, "Browse Ads Folder");

            _btnRefreshAds = CreateButton("", 852, 36, 34, 26, (s, e) =>
            {
                CommitAdsFolderPath(true);
            });
            _btnRefreshAds.Image = AppIcons.Refresh;
            _btnRefreshAds.ImageAlign = ContentAlignment.MiddleCenter;
            _toolTip.SetToolTip(_btnRefreshAds, "Refresh Ads Playout Files");

            _btnStopAd = new Button
            {
                Text = "■ Stop",
                Location = new Point(894, 36),
                Size = new Size(80, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Gruvbox.WarningReset,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand
            };
            _btnStopAd.FlatAppearance.BorderColor = Gruvbox.WarningReset;
            _toolTip.SetToolTip(_btnStopAd, "Immediately stop active ad break and resume regular media");
            _btnStopAd.Click += (s, e) => StopAdAction();

            // Row 2: Automatic Scheduling (Modern Toggle Switch, Interval, Ads/Break, Timer Button, Status)
            _chkAutoBreaks = new ModernToggleSwitch
            {
                Checked = _config.AdsAutomaticBreaksEnabled,
                Location = new Point(16, 73),
                Size = new Size(38, 20)
            };
            _chkAutoBreaks.CheckedChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _config.AdsAutomaticBreaksEnabled = _chkAutoBreaks.Checked;
                _config.AdsSchedulingEnabled = _config.AdsAutomaticBreaksEnabled;
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
            };

            var lblAutoBreaks = new Label
            {
                Text = "Auto Breaks",
                Location = new Point(60, 74),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Gruvbox.IvoryText,
                Cursor = Cursors.Hand
            };
            lblAutoBreaks.Click += (s, e) => { _chkAutoBreaks.Checked = !_chkAutoBreaks.Checked; };

            var lblInterval = new Label
            {
                Text = "Interval (min):",
                Location = new Point(156, 75),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 9.0f)
            };

            _numIntervalMin = new NumericUpDown
            {
                Location = new Point(244, 72),
                Width = 46,
                Minimum = 1,
                Maximum = 360,
                Value = Math.Max(1, Math.Min(360, _config.AdsIntervalMinutes)),
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Gruvbox.IvoryText,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.0f)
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
                Location = new Point(304, 75),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 9.0f)
            };

            _numAdsPerBreak = new NumericUpDown
            {
                Location = new Point(384, 72),
                Width = 46,
                Minimum = 1,
                Maximum = 20,
                Value = Math.Max(1, Math.Min(20, _config.AdsPerBreak)),
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Gruvbox.IvoryText,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.0f)
            };
            _numAdsPerBreak.ValueChanged += (s, e) =>
            {
                if (_isInitializing) return;
                _config.AdsPerBreak = Math.Max(1, (int)_numAdsPerBreak.Value);
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
            };

            _btnStartTimer = CreateButton("", 448, 70, 92, 26, (s, e) =>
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
                }
                else
                {
                    _isTimerRunning = false;
                    _config.AdsTimerRunning = false;
                }
                UpdateAdsTimerButtonState();
                UpdateAdsStatusDisplay();
                SaveCurrentStateDebounced();
            });
            UpdateAdsTimerButtonState();
            _toolTip.SetToolTip(_btnStartTimer, "Start or pause automatic ad break countdown");

            _lblCountdown = new Label
            {
                Location = new Point(554, 74),
                Size = new Size(200, 18),
                Font = new Font("Consolas", 9.0f, FontStyle.Bold),
                ForeColor = Gruvbox.OrangeAccent,
                Text = "Next break in --:--"
            };

            _lblTimerState = new Label
            {
                Location = new Point(760, 74),
                Size = new Size(180, 18),
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Gruvbox.SuccessStatus,
                Text = "● Timer Running"
            };

            // Row 3: Independent Ad Playout Controls (Matching Section 1)
            _btnAdPrev = CreateButton("", 16, 107, 36, 32, (s, e) =>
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
            });
            _btnAdPrev.Image = AppIcons.Prev;
            _btnAdPrev.ImageAlign = ContentAlignment.MiddleCenter;
            _toolTip.SetToolTip(_btnAdPrev, "Previous Ad");

            _btnAdPlayPause = new CircularIconButton
            {
                Location = new Point(58, 102),
                Size = new Size(42, 42),
                Image = AppIcons.Play
            };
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
                            UpdateAdPlayPauseButtonState(false);
                            AdRecoveryManager.UpdatePlaybackState(false, _adVideoEngine.GetTimeMs());
                        }
                        else
                        {
                            if (_videoEngine != null && _videoEngine.IsPlaying)
                            {
                                _videoEngine.Mute();
                                _videoEngine.Pause();
                            }
                            _adVideoEngine.Resume();
                            UpdateAdPlayPauseButtonState(true);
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

            _btnAdNext = CreateButton("", 106, 107, 36, 32, (s, e) =>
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
            });
            _btnAdNext.Image = AppIcons.Next;
            _btnAdNext.ImageAlign = ContentAlignment.MiddleCenter;
            _toolTip.SetToolTip(_btnAdNext, "Next Ad");

            _lblAdPlaybackTime = new Label
            {
                Text = "00:00 / 00:00",
                Location = new Point(156, 114),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Consolas", 9.5f, FontStyle.Bold)
            };

            _adProgressBar = new PlayoutProgressBar
            {
                Location = new Point(260, 117),
                Size = new Size(380, 14)
            };
            _adProgressBar.SeekRequested += (s, frac) =>
            {
                if (_adVideoEngine != null && _isAdBreakActive)
                {
                    _adVideoEngine.SetPosition(frac);
                    UpdateAdPlaybackProgressUi();
                }
            };

            var lblAdVol = new Label
            {
                Text = "🔊",
                Location = new Point(652, 113),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 10.0f)
            };

            _trackAdVolume = new ModernSlider
            {
                Location = new Point(678, 117),
                Size = new Size(130, 14),
                Minimum = 0,
                Maximum = 100,
                Value = Math.Max(0, Math.Min(100, _config.AdsVolumePercent))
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
                Location = new Point(816, 114),
                AutoSize = true,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };

            _lblAdCurrentInfo = new Label
            {
                Location = new Point(874, 114),
                Size = new Size(140, 18),
                ForeColor = Gruvbox.SecondaryText,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Text = "Ad: Standby"
            };

            grpAds.Controls.AddRange(new Control[]
            {
                _chkAdsEnabled, lblEnableAds, _txtAdsFolder, _btnBrowseAds, _btnRefreshAds, _btnStopAd,
                _chkAutoBreaks, lblAutoBreaks, lblInterval, _numIntervalMin, lblPerBreak, _numAdsPerBreak,
                _btnStartTimer, _lblCountdown, _lblTimerState,
                _btnAdPrev, _btnAdPlayPause, _btnAdNext, _lblAdPlaybackTime, _adProgressBar,
                lblAdVol, _trackAdVolume, _lblAdVolumePercent, _lblAdCurrentInfo
            });

            // =========================================================================
            // Section 4: System Status, As-Run Proof-of-Play & Web Remote Controller
            // =========================================================================
            var grpSection4 = CreateGroupBox("As-Run Proof Logs & Remote Web Automation", 10, y, 1020, 74, Gruvbox.Border, 4, "As-Run Proof Logs & Remote Web Automation");
            _grpSection4Ref = grpSection4;
            y += 82;

            _btnUnlockRemote = CreateButton(" Unlock URL", 16, 32, 115, 28, (s, e) =>
            {
                if (_isRemoteUrlUnlocked)
                {
                    _isRemoteUrlUnlocked = false;
                    UpdateRemoteLockUI();
                }
                else
                {
                    PromptRemoteUnlock();
                }
            });
            _btnUnlockRemote.Image = AppIcons.Unlock;
            _btnUnlockRemote.TextImageRelation = TextImageRelation.ImageBeforeText;

            _lblRemoteUrl = new Label
            {
                Text = "🔒 Remote URL Protected (Click 'Unlock URL')",
                Location = new Point(138, 36),
                Size = new Size(205, 20),
                ForeColor = Gruvbox.OrangeAccent,
                Font = new Font("Consolas", 9.0f, FontStyle.Bold)
            };

            _btnCopyRemote = CreateButton("📋 Copy", 348, 32, 68, 28, (s, e) =>
            {
                if (!_isRemoteUrlUnlocked) { PromptRemoteUnlock(); return; }
                try
                {
                    if (_webRemoteServer != null)
                    {
                        string u = _webRemoteServer.GetDisplayUrl();
                        Clipboard.SetText(u);
                        MessageBox.Show(this, "Copied Web Remote URL to clipboard:\r\n\r\n" + u, "Remote URL Copied", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                catch { }
            });
            _btnCopyRemote.Visible = false;

            _btnOpenRemote = CreateButton("🌐 Open", 420, 32, 68, 28, (s, e) =>
            {
                if (!_isRemoteUrlUnlocked) { PromptRemoteUnlock(); return; }
                try
                {
                    if (_webRemoteServer != null)
                    {
                        Process.Start(_webRemoteServer.GetDisplayUrl());
                    }
                }
                catch { }
            });
            _btnOpenRemote.Visible = false;

            _btnChangePassword = CreateButton("🔑 Pass", 492, 32, 70, 28, (s, e) =>
            {
                if (!_isRemoteUrlUnlocked) { PromptRemoteUnlock(); return; }
                PromptChangePassword();
            });
            _btnChangePassword.Visible = false;

            var btnOpenProof = CreateButton(" As-Run", 568, 32, 85, 28, (s, e) =>
            {
                OpenWindowsExplorerSafe(AdProofOfPlayLogger.ProofDirectory);
            });
            btnOpenProof.Image = AppIcons.Folder;
            btnOpenProof.TextImageRelation = TextImageRelation.ImageBeforeText;
            _toolTip.SetToolTip(btnOpenProof, "Open Broadcast As-Run Proof-of-Play CSV logs folder");

            var btnOpenLogs = CreateButton(" Logs", 658, 32, 78, 28, (s, e) =>
            {
                OpenWindowsExplorerSafe(Logger.LogDirectory);
            });
            btnOpenLogs.Image = AppIcons.Folder;
            btnOpenLogs.TextImageRelation = TextImageRelation.ImageBeforeText;
            _toolTip.SetToolTip(btnOpenLogs, "Open Application Diagnostic Logs folder");

            _btnToggleAutoStartup = CreateButton(WindowsAutoStartupHelper.IsEnabled() ? " Auto-Launch: ON" : " Auto-Launch: OFF", 742, 32, 168, 28, (s, e) =>
            {
                bool nowEnabled = !WindowsAutoStartupHelper.IsEnabled();
                WindowsAutoStartupHelper.SetEnabled(nowEnabled);
                _config.AutoLaunchOnStartup = nowEnabled;
                SaveCurrentStateDebounced();
                _btnToggleAutoStartup.Text = nowEnabled ? " Auto-Launch: ON" : " Auto-Launch: OFF";
                _btnToggleAutoStartup.BackColor = nowEnabled ? Gruvbox.Green : Gruvbox.Bg3;
                _btnToggleAutoStartup.ForeColor = nowEnabled ? Color.FromArgb(20, 22, 23) : Gruvbox.FgMuted;
            });
            _btnToggleAutoStartup.BackColor = WindowsAutoStartupHelper.IsEnabled() ? Gruvbox.Green : Gruvbox.Bg3;
            _btnToggleAutoStartup.Image = AppIcons.Bolt;
            _btnToggleAutoStartup.TextImageRelation = TextImageRelation.ImageBeforeText;
            _btnToggleAutoStartup.ForeColor = WindowsAutoStartupHelper.IsEnabled() ? Color.FromArgb(20, 22, 23) : Gruvbox.FgMuted;

            var btnManageLic = CreateButton(" License", 916, 32, 88, 28, (s, e) =>
            {
                HardwareLicenseManager.PromptActivationDialog(this);
                UpdateLicenseBadgeState();
            });
            btnManageLic.Image = AppIcons.Key;
            btnManageLic.TextImageRelation = TextImageRelation.ImageBeforeText;

            // These two text labels are removed from screen per user request (kept in memory for code safety)
            _lblStatusStrip = new Label { Visible = false };
            _lblSection4License = new Label { Visible = false };

            grpSection4.Controls.AddRange(new Control[] {
                _btnUnlockRemote, _lblRemoteUrl, _btnCopyRemote, _btnOpenRemote, _btnChangePassword,
                btnOpenProof, btnOpenLogs, _btnToggleAutoStartup, btnManageLic
            });
            UpdateRemoteLockUI();

            mainContainer.Controls.Add(grpVideo);
            mainContainer.Controls.Add(grpSwf);
            mainContainer.Controls.Add(grpAds);
            mainContainer.Controls.Add(grpSection4);

            SetupCollapsibleSection(grpVideo, "Media Playout", 186, Gruvbox.PanelBg, Gruvbox.OrangeAccent);
            SetupCollapsibleSection(grpSwf, "Overlay", 244, Gruvbox.PanelBg, Gruvbox.OrangeAccent);
            SetupCollapsibleSection(grpAds, "Commercials Ads Playout Scheduling", 154, Gruvbox.PanelBg, Gruvbox.OrangeAccent);
            SetupCollapsibleSection(grpSection4, "As-Run Proof Logs & Remote Web Automation", 74, Gruvbox.PanelBg, Gruvbox.OrangeAccent);
            RelayoutSections();
            UpdateLicenseBadgeState();

            Controls.Add(mainContainer);
            Controls.Add(headerPanel);
            if (_layoutTopRightHeader != null) _layoutTopRightHeader();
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

            var chkEnable = new ModernToggleSwitch
            {
                Checked = initialEnabled,
                Location = new Point(16, rowY + 1),
                Size = new Size(38, 20)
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

            var lblTitle = new Label
            {
                Text = title,
                Location = new Point(60, rowY + 2),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                ForeColor = Gruvbox.IvoryText,
                Cursor = Cursors.Hand
            };
            lblTitle.Click += (s, e) => { chkEnable.Checked = !chkEnable.Checked; };

            var txtPath = new TextBox
            {
                Location = new Point(156, rowY),
                Width = 688,
                Height = 26,
                BackColor = Color.FromArgb(20, 20, 20),
                ForeColor = Gruvbox.IvoryText,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.0f),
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
                    binding.LblStatus.ForeColor = Gruvbox.WarningReset;
                }
                else
                {
                    slot.Unload();
                    controller.SetFolder(string.Empty);
                    binding.LblStatus.Text = "No folder configured";
                    binding.LblStatus.ForeColor = Gruvbox.SecondaryText;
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

            var btnBrowse = CreateButton("", 854, rowY, 34, 26, (s, e) =>
            {
                OpenWindowsExplorerSafe(txtPath.Text);
            });
            btnBrowse.Image = AppIcons.Folder;
            btnBrowse.ImageAlign = ContentAlignment.MiddleCenter;
            if (_toolTip != null) _toolTip.SetToolTip(btnBrowse, "Browse Folder");

            var btnRefresh = CreateButton("", 894, rowY, 34, 26, (s, e) =>
            {
                controller.RefreshPlaylist(false);
            });
            btnRefresh.Image = AppIcons.Refresh;
            btnRefresh.ImageAlign = ContentAlignment.MiddleCenter;
            if (_toolTip != null) _toolTip.SetToolTip(btnRefresh, "Refresh Files");

            var btnReset = CreateButton("", 934, rowY, 34, 26, (s, e) =>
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
            btnReset.Image = CreateRedResetIcon();
            btnReset.ImageAlign = ContentAlignment.MiddleCenter;
            if (_toolTip != null) _toolTip.SetToolTip(btnReset, "Reset Position & Scale to Default");

            var lblStatus = new Label
            {
                Text = "Active 1/1: Waiting for folder...",
                Location = new Point(156, rowY + 26),
                Width = 688,
                Height = 16,
                ForeColor = Gruvbox.SecondaryText,
                Font = new Font("Segoe UI", 8.5f)
            };

            binding.ChkEnable = chkEnable;
            binding.TxtPath = txtPath;
            binding.BtnBrowse = btnBrowse;
            binding.BtnRefresh = btnRefresh;
            binding.BtnReset = btnReset;
            binding.LblStatus = lblStatus;

            parent.Controls.AddRange(new Control[]
            {
                chkEnable, lblTitle, txtPath, btnBrowse, btnRefresh, btnReset, lblStatus
            });

            return binding;
        }

        private void UpdatePlayPauseButtonState()
        {
            if (_btnPlayPause == null || _videoEngine == null) return;
            bool isPlaying = _videoEngine.IsPlaying;
            _btnPlayPause.Image = isPlaying ? AppIcons.Pause : AppIcons.Play;
            _btnPlayPause.Text = "";
            _btnPlayPause.ImageAlign = ContentAlignment.MiddleCenter;
            _btnPlayPause.Invalidate();
            if (_toolTip != null)
            {
                _toolTip.SetToolTip(_btnPlayPause, isPlaying ? "Pause Playout" : "Start Playout");
            }
            if (_lblOnAirTitle != null)
            {
                _lblOnAirTitle.ForeColor = isPlaying ? Gruvbox.OrangeAccent : Gruvbox.IvoryText;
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

                        private void UpdateAdsTimerButtonState()
        {
            if (_btnStartTimer == null) return;
            if (_isTimerRunning)
            {
                _btnStartTimer.Image = null;
                _btnStartTimer.Text = "❚❚ Pause";
                _btnStartTimer.BackColor = Gruvbox.Orange;
                _btnStartTimer.ForeColor = Color.FromArgb(20, 22, 23);
                _btnStartTimer.FlatAppearance.BorderColor = Gruvbox.Orange;
            }
            else
            {
                _btnStartTimer.Image = null;
                _btnStartTimer.Text = "▶ Start";
                _btnStartTimer.BackColor = Gruvbox.Green;
                _btnStartTimer.ForeColor = Color.FromArgb(20, 22, 23);
                _btnStartTimer.FlatAppearance.BorderColor = Gruvbox.Green;
            }
            _btnStartTimer.TextAlign = ContentAlignment.MiddleCenter;
            _btnStartTimer.Font = new Font("Segoe UI", 9.0f, FontStyle.Bold);
        }

        private void UpdateAdPlayPauseButtonState(bool isPlaying)
        {
            if (_btnAdPlayPause == null) return;
            _btnAdPlayPause.Image = isPlaying ? AppIcons.Pause : AppIcons.Play;
            _btnAdPlayPause.Text = "";
            _btnAdPlayPause.Invalidate();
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
            if (_chkNowPlayingEnabled != null && _nowPlayingSlot != null)
                _chkNowPlayingEnabled.Checked = _nowPlayingSlot.Enabled;
            if (_lblNowPlayingStatus != null && _nowPlayingSlot != null)
            {
                _lblNowPlayingStatus.Text = string.Format("Pos: ({0}, {1}) | Scale: {2:F0}% | Drag in Edit Mode",
                    _nowPlayingSlot.CustomX, _nowPlayingSlot.CustomY, _nowPlayingSlot.ScalePercent);
            }

            if (_outputForm != null && _outputForm.OverlayForm != null)
            {
                _suppressEditorBarEvents = true;
                try
                {
                    if (_radLayoutEditMode != null && _radCleanBroadcastMode != null)
                    {
                        _radLayoutEditMode.Checked = _outputForm.LayoutEditMode;
                        _radCleanBroadcastMode.Checked = !_outputForm.LayoutEditMode;
                        if (_swLayoutMode != null) _swLayoutMode.Checked = _outputForm.LayoutEditMode;
                        if (_swCleanMode != null) _swCleanMode.Checked = !_outputForm.LayoutEditMode;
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

            // 9. Initialize and launch Web Remote Server (Feature #10)
            try
            {
                _webRemoteServer = new WebRemoteServer(
                    GetWebRemoteStatus,
                    HandleWebRemoteAction,
                    () => (_outputForm != null ? _outputForm.CaptureOutputSnapshotJpeg(640) : null),
                    () => _config.WebRemoteUsername ?? string.Empty,
                    () => _config.WebRemotePassword ?? Guid.NewGuid().ToString("N"),
                    () => _config.WebRemoteAuthRequired,
                    ChangeWebRemoteCredentials,
                    GetWebPlaylistSnapshot,
                    GetWebAdsPlaylistSnapshot,
                    () => _config.MediaFolderPath,
                    () => _config.AdsFolderPath,
                    8080);
                if (_webRemoteServer.Start())
                {
                    UpdateRemoteLockUI();
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("WEB-REMOTE", "Could not start Web Remote Server: " + ex.Message);
            }

            // 10. Launch 24/7 Watchdog Guardian (Feature #14)
            if (!_autoTestMode)
            {
                WatchdogGuardian.EnsureGuardianRunning();
            }

            // 11. Ensure Windows Auto-Startup matches saved preference
            if (_config.AutoLaunchOnStartup && !WindowsAutoStartupHelper.IsEnabled())
            {
                WindowsAutoStartupHelper.SetEnabled(true);
            }
        }

        private void CheckAndExecuteCrashRecovery()
        {
            try
            {
                AdRecoveryManager.Clear();
            }
            catch { }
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

            // Now Playing Slot Position & Scale
            int npX = _config.NowPlayingCustomX > 0 ? _config.NowPlayingCustomX : 60;
            int npY = _config.NowPlayingCustomY > 0 ? _config.NowPlayingCustomY : 80;
            float npScale = _config.NowPlayingScalePercent > 0 ? _config.NowPlayingScalePercent : 100.0f;
            _nowPlayingSlot.SetCustomPositionAndScale(npX, npY, npScale, cw, ch);
            _nowPlayingSlot.Enabled = _config.NowPlayingEnabled;
            _nowPlayingSlot.UpdateActualRenderRect(cw, ch);
            _outputForm.ConfigureNowPlaying(
                _config.NowPlayingEnabled,
                _config.NowPlayingIntervalMinutes,
                _config.NowPlayingDurationSeconds,
                _config.NowPlayingTextPercent > 0 ? _config.NowPlayingTextPercent : 100);
        }

        private void StartPlayoutSources()
        {
            // Media Playout Source
            _mediaController.IsEnabled = _config.MediaEnabled;
            _mediaController.IsShuffleEnabled = _config.MediaShuffleEnabled;
            string savedMediaFolder = NormalizeDirectoryPath(_config.MediaFolderPath);
            if (!string.IsNullOrEmpty(savedMediaFolder))
            {
                _txtMediaFolder.Text = savedMediaFolder;
                if (Directory.Exists(savedMediaFolder))
                {
                    _mediaController.SetFolder(savedMediaFolder, _config.MediaAutoPlay && _config.MediaEnabled, _config.LastPlayedMediaFile, _config.MediaCurrentIndex);
                    if (!_config.MediaEnabled && _lblMediaStatus != null)
                    {
                        _lblMediaStatus.Text = "Media Playout Disabled (Toggle Switch OFF)";
                        _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
                    }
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
                _txtMediaFolder.Text = string.Empty;
                _mediaController.SetFolder(string.Empty, false);
                if (_lblMediaStatus != null)
                {
                    _lblMediaStatus.Text = "No folder configured";
                    _lblMediaStatus.ForeColor = Gruvbox.SecondaryText;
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
                _txtAdsFolder.Text = string.Empty;
                _adsController.SetFolder(string.Empty, false);
                if (_lblAdCurrentInfo != null)
                {
                    _lblAdCurrentInfo.Text = "No folder configured";
                    _lblAdCurrentInfo.ForeColor = Gruvbox.SecondaryText;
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
            _config.MediaShuffleEnabled = _chkMediaShuffle != null && _chkMediaShuffle.Checked;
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

            // Now Playing
            if (_nowPlayingSlot != null)
            {
                _config.NowPlayingEnabled = _chkNowPlayingEnabled != null ? _chkNowPlayingEnabled.Checked : _nowPlayingSlot.Enabled;
                _config.NowPlayingIntervalMinutes = _numNowPlayingInterval != null ? (int)_numNowPlayingInterval.Value : _config.NowPlayingIntervalMinutes;
                _config.NowPlayingDurationSeconds = _numNowPlayingDuration != null ? (int)_numNowPlayingDuration.Value : _config.NowPlayingDurationSeconds;
                _config.NowPlayingTextPercent = _numNowPlayingTextPercent != null ? (int)_numNowPlayingTextPercent.Value : _config.NowPlayingTextPercent;
                _config.NowPlayingCustomX = _nowPlayingSlot.CustomX;
                _config.NowPlayingCustomY = _nowPlayingSlot.CustomY;
                _config.NowPlayingScalePercent = _nowPlayingSlot.ScalePercent;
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
            if (enabled)
            {
                if (_radLayoutEditMode != null) _radLayoutEditMode.Checked = true;
                if (_swLayoutMode != null) _swLayoutMode.Checked = true;
            }
            else
            {
                if (_radCleanBroadcastMode != null) _radCleanBroadcastMode.Checked = true;
                if (_swCleanMode != null) _swCleanMode.Checked = true;
            }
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

                // Up Next badge trigger: 30s before current track finishes
                if (!_isAdBreakActive && _config.NowPlayingEnabled && !_hasTriggeredUpNextForCurrentTrack
                    && _videoEngine != null && _videoEngine.IsPlaying && _mediaController != null && _mediaController.ItemCount > 1)
                {
                    long totalMs = _videoEngine.GetLengthMs();
                    long curMs = _videoEngine.GetTimeMs();
                    if (totalMs > 45000)
                    {
                        long remainMs = totalMs - curMs;
                        if (remainMs <= 30000 && remainMs > 10000)
                        {
                            _hasTriggeredUpNextForCurrentTrack = true;
                            string nextFile = _mediaController.GetNextFilePath();
                            if (!string.IsNullOrEmpty(nextFile))
                            {
                                string nextTitle = Path.GetFileNameWithoutExtension(nextFile);
                                _outputForm.TriggerUpNextDisplay(nextTitle, _config.NowPlayingDurationSeconds);
                                Logger.Info("PLAYOUT-MEDIA", "Triggered Up Next on-air preview: " + nextTitle);
                            }
                        }
                    }
                }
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
            _latestCpuPercent = cpuPercent;
            _latestWorkingSetMb = workingSetMb;

            _lblPerfMetrics.Text = string.Format("CPU: {0:F1}% | RAM: {1:0} MB", cpuPercent, workingSetMb);
            if (_layoutTopRightHeader != null) _layoutTopRightHeader();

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
            if (IsDisposed || _lblStatusStrip == null || _lblStatusStrip.IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string>(AppendLogLineThreadSafe), line); } catch { }
                return;
            }
            _lblStatusStrip.Text = line;
            if (line.Contains("[ERROR]") || line.Contains("[WARN]"))
            {
                _lastAlertMessage = line;
            }
        }

                private void UpdateRemoteLockUI()
        {
            if (_btnUnlockRemote == null || _lblRemoteUrl == null) return;

            if (_isRemoteUrlUnlocked)
            {
                _btnUnlockRemote.Image = AppIcons.Unlock;
                _btnUnlockRemote.TextImageRelation = TextImageRelation.ImageBeforeText;
                _btnUnlockRemote.Text = " Lock URL";
                _btnUnlockRemote.Size = new Size(115, 28);
                _btnUnlockRemote.BackColor = Gruvbox.Bg3;
                _btnUnlockRemote.ForeColor = Gruvbox.Fg0;

                _lblRemoteUrl.Location = new Point(135, 40);
                _lblRemoteUrl.Size = new Size(210, 20);
                _lblRemoteUrl.Text = (_webRemoteServer != null ? _webRemoteServer.GetDisplayUrl() : string.Empty);
                _lblRemoteUrl.ForeColor = Gruvbox.Aqua;

                if (_btnCopyRemote != null)
                {
                    _btnCopyRemote.Location = new Point(350, 36);
                    _btnCopyRemote.Size = new Size(68, 28);
                    _btnCopyRemote.Text = "📋 Copy";
                    _btnCopyRemote.Visible = true;
                    _btnCopyRemote.Enabled = true;
                }

                if (_btnOpenRemote != null)
                {
                    _btnOpenRemote.Location = new Point(424, 36);
                    _btnOpenRemote.Size = new Size(68, 28);
                    _btnOpenRemote.Text = "🌐 Open";
                    _btnOpenRemote.Visible = true;
                    _btnOpenRemote.Enabled = true;
                }

                if (_btnChangePassword != null)
                {
                    _btnChangePassword.Location = new Point(498, 36);
                    _btnChangePassword.Size = new Size(72, 28);
                    _btnChangePassword.Text = "🔑 Pass";
                    _btnChangePassword.Visible = true;
                    _btnChangePassword.Enabled = true;
                }
            }
            else
            {
                _btnUnlockRemote.Image = AppIcons.Unlock;
                _btnUnlockRemote.TextImageRelation = TextImageRelation.ImageBeforeText;
                _btnUnlockRemote.Text = " Unlock URL";
                _btnUnlockRemote.Size = new Size(115, 28);
                _btnUnlockRemote.BackColor = Gruvbox.Bg3;
                _btnUnlockRemote.ForeColor = Gruvbox.Fg0;

                _lblRemoteUrl.Location = new Point(135, 40);
                _lblRemoteUrl.Size = new Size(420, 20);
                _lblRemoteUrl.Text = "🔒 Remote URL Protected (Click 'Unlock URL')";
                _lblRemoteUrl.ForeColor = Gruvbox.Orange;

                if (_btnCopyRemote != null) { _btnCopyRemote.Visible = false; _btnCopyRemote.Enabled = false; }
                if (_btnOpenRemote != null) { _btnOpenRemote.Visible = false; _btnOpenRemote.Enabled = false; }
                if (_btnChangePassword != null) { _btnChangePassword.Visible = false; _btnChangePassword.Enabled = false; }
                        }
        }

                private void UpdateLicenseBadgeState()
        {
            var lic = HardwareLicenseManager.GetCurrentLicenseStatus();
            string topText;
            Color topColor;
            string sec4Text;

            if (lic.IsValid)
            {
                if (lic.IsLifetime)
                {
                    topText = "🛡️ License: Lifetime Active";
                    topColor = Gruvbox.Green;
                    sec4Text = string.Format("🛡️ ID: {0} (Lifetime Active)", HardwareLicenseManager.GetMachineId());
                }
                else if (lic.ExpiryDateUtc.HasValue)
                {
                    TimeSpan rem = lic.ExpiryDateUtc.Value - DateTime.UtcNow;
                    int days = Math.Max(0, (int)rem.TotalDays);
                    string durStr = days >= 365 
                        ? string.Format("{0:0.#} Years Left", (double)days / 365.25)
                        : (days >= 30 ? string.Format("{0:0.#} Months Left", (double)days / 30.0) : string.Format("{0} Days Left", days));
                    
                    topText = string.Format("🛡️ License: {0} (Exp: {1:yyyy-MM-dd})", durStr, lic.ExpiryDateUtc.Value);
                    topColor = (days < 14) ? Gruvbox.Orange : Gruvbox.Green;
                    sec4Text = string.Format("🛡️ ID: {0} ({1})", HardwareLicenseManager.GetMachineId(), durStr);
                }
                else
                {
                    topText = "🛡️ License: Lifetime Active";
                    topColor = Gruvbox.Green;
                    sec4Text = string.Format("🛡️ ID: {0} (Lifetime Active)", HardwareLicenseManager.GetMachineId());
                }
            }
            else
            {
                topText = "🛡️ License: Unlicensed / Expired";
                topColor = Gruvbox.Red;
                sec4Text = string.Format("🛡️ ID: {0} (Unlicensed)", HardwareLicenseManager.GetMachineId());
            }

            if (_lblTopLicense != null)
            {
                _lblTopLicense.Text = topText;
                _lblTopLicense.ForeColor = topColor;
                if (_layoutTopRightHeader != null) _layoutTopRightHeader();
            }
            if (_lblSection4License != null)
            {
                _lblSection4License.Text = sec4Text;
                _lblSection4License.ForeColor = lic.IsValid ? Gruvbox.Green : Gruvbox.Red;
            }
        }

        private void PromptChangePassword()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "Change Web Remote Credentials";
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.ClientSize = new Size(380, 240);
                dlg.BackColor = Color.FromArgb(22, 27, 34);
                dlg.ForeColor = Color.FromArgb(201, 209, 217);
                dlg.Font = new Font("Segoe UI", 9f);

                var lblHeader = new Label
                {
                    Text = "🔑 Update Web Remote Administrator Credentials:",
                    Location = new Point(20, 15),
                    Size = new Size(340, 25),
                    ForeColor = Color.FromArgb(88, 166, 255),
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
                };

                var lblCurPass = new Label { Text = "Current Pass:", Location = new Point(20, 48), Size = new Size(95, 20) };
                var txtCurPass = new TextBox { Location = new Point(125, 45), Size = new Size(225, 24), BackColor = Color.FromArgb(13, 17, 23), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = true };

                var lblUser = new Label { Text = "New Username:", Location = new Point(20, 82), Size = new Size(95, 20) };
                var txtUser = new TextBox { Location = new Point(125, 79), Size = new Size(225, 24), BackColor = Color.FromArgb(13, 17, 23), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Text = _config != null ? (_config.WebRemoteUsername ?? string.Empty) : string.Empty };

                var lblPass = new Label { Text = "New Password:", Location = new Point(20, 116), Size = new Size(95, 20) };
                var txtPass = new TextBox { Location = new Point(125, 113), Size = new Size(225, 24), BackColor = Color.FromArgb(13, 17, 23), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = true };

                var lblConfirm = new Label { Text = "Confirm Pass:", Location = new Point(20, 150), Size = new Size(95, 20) };
                var txtConfirm = new TextBox { Location = new Point(125, 147), Size = new Size(225, 24), BackColor = Color.FromArgb(13, 17, 23), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = true };

                var btnSave = new Button
                {
                    Text = "💾 Save Password",
                    Location = new Point(125, 190),
                    Size = new Size(130, 32),
                    BackColor = Color.FromArgb(35, 134, 54),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    DialogResult = DialogResult.OK
                };
                btnSave.FlatAppearance.BorderSize = 0;

                var btnCancel = new Button
                {
                    Text = "Cancel",
                    Location = new Point(265, 190),
                    Size = new Size(85, 32),
                    BackColor = Color.FromArgb(48, 54, 61),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    DialogResult = DialogResult.Cancel
                };
                btnCancel.FlatAppearance.BorderSize = 0;

                dlg.Controls.AddRange(new Control[] { lblHeader, lblCurPass, txtCurPass, lblUser, txtUser, lblPass, txtPass, lblConfirm, txtConfirm, btnSave, btnCancel });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    string expPass = _config != null ? (_config.WebRemotePassword ?? Guid.NewGuid().ToString("N")) : Guid.NewGuid().ToString("N");
                    if (!string.Equals(txtCurPass.Text, expPass, StringComparison.Ordinal))
                    {
                        MessageBox.Show(this, "Current password is incorrect. Credentials not changed.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    if (string.IsNullOrEmpty(txtPass.Text))
                    {
                        MessageBox.Show(this, "New password cannot be empty.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    if (!string.Equals(txtPass.Text, txtConfirm.Text, StringComparison.Ordinal))
                    {
                        MessageBox.Show(this, "New password and Confirm Password do not match.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    ChangeWebRemoteCredentials(txtUser.Text.Trim(), txtPass.Text);
                    MessageBox.Show(this, "Web Remote credentials changed and saved successfully!", "Credentials Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

                private List<WebPlaylistItem> GetWebAdsPlaylistSnapshot()
        {
            var result = new List<WebPlaylistItem>();
            if (_adsController == null) return result;
            var list = _adsController.GetPlaylistSnapshot();
            int cur = _adsController.CurrentIndex;
            for (int i = 0; i < list.Count; i++)
            {
                string p = list[i];
                double mb = 0.0;
                try { if (File.Exists(p)) mb = Math.Round(new FileInfo(p).Length / (1024.0 * 1024.0), 1); } catch { }
                result.Add(new WebPlaylistItem
                {
                    Index = i,
                    Name = Path.GetFileName(p),
                    IsPlaying = (_isAdBreakActive && i == cur),
                    SizeMb = mb
                });
            }
            return result;
        }

        private List<WebPlaylistItem> GetWebPlaylistSnapshot()
        {
            var result = new List<WebPlaylistItem>();
            if (_mediaController == null) return result;
            var list = _mediaController.GetPlaylistSnapshot();
            int cur = _mediaController.CurrentIndex;
            for (int i = 0; i < list.Count; i++)
            {
                string p = list[i];
                double mb = 0.0;
                try { if (File.Exists(p)) mb = Math.Round(new FileInfo(p).Length / (1024.0 * 1024.0), 1); } catch { }
                result.Add(new WebPlaylistItem
                {
                    Index = i,
                    Name = Path.GetFileName(p),
                    IsPlaying = (i == cur),
                    SizeMb = mb
                });
            }
            return result;
        }

        private void ChangeWebRemoteCredentials(string newUser, string newPass)
        {
            if (InvokeRequired)
            {
                try { Invoke(new Action<string, string>(ChangeWebRemoteCredentials), newUser, newPass); } catch { }
                return;
            }

            if (!string.IsNullOrEmpty(newUser))
            {
                _config.WebRemoteUsername = newUser.Trim();
            }
            if (!string.IsNullOrEmpty(newPass))
            {
                _config.WebRemotePassword = newPass;
            }
            _config.Save();
            Logger.Info("WEB-REMOTE", "Credentials updated and persisted to configuration successfully.");
        }

        private void PromptRemoteUnlock()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "Web Remote URL Security";
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.ClientSize = new Size(360, 190);
                dlg.BackColor = Color.FromArgb(22, 27, 34);
                dlg.ForeColor = Color.FromArgb(201, 209, 217);
                dlg.Font = new Font("Segoe UI", 9f);

                var lblHeader = new Label
                {
                    Text = "🔒 Enter credentials to unlock and view the Web Remote URL:",
                    Location = new Point(20, 15),
                    Size = new Size(320, 32),
                    ForeColor = Color.FromArgb(88, 166, 255),
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold)
                };

                var lblUser = new Label { Text = "Username:", Location = new Point(20, 56), Size = new Size(80, 20) };
                var txtUser = new TextBox { Location = new Point(105, 53), Size = new Size(225, 24), BackColor = Color.FromArgb(13, 17, 23), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };

                var lblPass = new Label { Text = "Password:", Location = new Point(20, 92), Size = new Size(80, 20) };
                var txtPass = new TextBox { Location = new Point(105, 89), Size = new Size(225, 24), BackColor = Color.FromArgb(13, 17, 23), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = true };

                var btnOk = new Button
                {
                    Text = "Unlock URL",
                    Location = new Point(135, 135),
                    Size = new Size(100, 32),
                    BackColor = Color.FromArgb(35, 134, 54),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    DialogResult = DialogResult.OK
                };
                btnOk.FlatAppearance.BorderSize = 0;

                var btnCancel = new Button
                {
                    Text = "Cancel",
                    Location = new Point(245, 135),
                    Size = new Size(85, 32),
                    BackColor = Color.FromArgb(48, 54, 61),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    DialogResult = DialogResult.Cancel
                };
                btnCancel.FlatAppearance.BorderSize = 0;

                dlg.Controls.AddRange(new Control[] { lblHeader, lblUser, txtUser, lblPass, txtPass, btnOk, btnCancel });
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    string expUser = _config != null ? (_config.WebRemoteUsername ?? string.Empty) : string.Empty;
                    string expPass = _config != null ? (_config.WebRemotePassword ?? Guid.NewGuid().ToString("N")) : Guid.NewGuid().ToString("N");

                    if (string.Equals(txtUser.Text.Trim(), expUser, StringComparison.Ordinal) &&
                        string.Equals(txtPass.Text, expPass, StringComparison.Ordinal))
                    {
                        _isRemoteUrlUnlocked = true;
                        UpdateRemoteLockUI();
                    }
                    else
                    {
                        MessageBox.Show(this, "Incorrect administrator username or password.\nWeb Remote URL remains locked.", "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
        }

        private WebRemoteStatus GetWebRemoteStatus()
        {
            var s = new WebRemoteStatus();
            try
            {
                s.IsPlaying = _videoEngine != null && _videoEngine.IsPlaying;
                s.CurrentMediaTitle = (_videoEngine != null && !string.IsNullOrEmpty(_videoEngine.CurrentFilePath))
                    ? Path.GetFileName(_videoEngine.CurrentFilePath)
                    : (_mediaController != null ? Path.GetFileName(_mediaController.CurrentFilePath) : "No Media");
                s.MediaElapsedMs = _videoEngine != null ? _videoEngine.GetTimeMs() : 0;
                s.MediaTotalMs = _videoEngine != null ? _videoEngine.GetLengthMs() : 0;
                s.MediaVolume = _videoEngine != null ? _videoEngine.Volume : _config.MediaVolumePercent;
                s.ShuffleEnabled = _config.MediaShuffleEnabled;

                s.IsAdBreakActive = _isAdBreakActive;
                s.CurrentAdTitle = (_adVideoEngine != null && !string.IsNullOrEmpty(_adVideoEngine.CurrentFilePath))
                    ? Path.GetFileName(_adVideoEngine.CurrentFilePath)
                    : (_adsController != null ? Path.GetFileName(_adsController.CurrentFilePath) : "");
                s.AdElapsedMs = _adVideoEngine != null ? _adVideoEngine.GetTimeMs() : 0;
                s.AdTotalMs = _adVideoEngine != null ? _adVideoEngine.GetLengthMs() : 0;
                s.AdVolume = _adVideoEngine != null ? _adVideoEngine.Volume : _config.AdsVolumePercent;

                s.LogoEnabled = _logoSlot != null && _logoSlot.Enabled;
                s.TickerEnabled = _tickerSlot != null && _tickerSlot.Enabled;
                s.GraphicEnabled = _graphicSlot != null && _graphicSlot.Enabled;
                s.NowPlayingEnabled = _config.NowPlayingEnabled;
                s.NowPlayingInterval = _config.NowPlayingIntervalMinutes;
                s.NowPlayingDuration = _config.NowPlayingDurationSeconds;
                s.NowPlayingTextPercent = _config.NowPlayingTextPercent;

                s.AdsEnabled = _config.AdsEnabled;
                s.VideoAspectIndex = _config.VideoAspectIndex;

                s.MediaActiveText = _lblMediaStatus != null ? _lblMediaStatus.Text : "";
                s.AdsActiveText = _lblAdCurrentInfo != null ? _lblAdCurrentInfo.Text : "";
                s.LogoActiveText = (_logoBinding != null && _logoBinding.LblStatus != null) ? _logoBinding.LblStatus.Text : "";
                s.TickerActiveText = (_tickerBinding != null && _tickerBinding.LblStatus != null) ? _tickerBinding.LblStatus.Text : "";
                s.GraphicActiveText = (_graphicBinding != null && _graphicBinding.LblStatus != null) ? _graphicBinding.LblStatus.Text : "";

                s.AutoBreaksEnabled = _chkAutoBreaks != null && _chkAutoBreaks.Checked;
                s.AutoBreaksInterval = _numIntervalMin != null ? (int)_numIntervalMin.Value : _config.AdsIntervalMinutes;
                s.AdsPerBreak = _numAdsPerBreak != null ? (int)_numAdsPerBreak.Value : _config.AdsPerBreak;
                s.AdsTimerRunning = _isTimerRunning;
                s.AdsCountdownText = _lblCountdown != null ? _lblCountdown.Text : "";
                s.AdsTimerStateText = _lblTimerState != null ? _lblTimerState.Text : "";
                s.AutoLaunchEnabled = WindowsAutoStartupHelper.IsEnabled();

                var licInfo = HardwareLicenseManager.GetCurrentLicenseStatus();
                s.MachineId = HardwareLicenseManager.GetMachineId();
                s.IsLicensed = licInfo.IsValid;
                s.LicenseStatusText = licInfo.StatusMessage;

                s.DisplayIndex = _cmbDisplays != null ? _cmbDisplays.SelectedIndex : _config.OutputDisplayIndex;
                s.DisplayCount = Screen.AllScreens.Length;
                s.CurrentDisplayInfo = string.Format("Display {0} ({1})", s.DisplayIndex + 1, s.DisplayIndex == 0 ? "Primary" : "HDMI");
                s.FullscreenHdmi = _chkFullscreen != null ? _chkFullscreen.Checked : _config.FullscreenHdmi;
                s.CanvasResolutionIndex = _cmbOutputResolution != null ? _cmbOutputResolution.SelectedIndex : _config.CanvasResolutionIndex;

                s.CpuPercent = (float)_latestCpuPercent;
                s.RamMb = (float)_latestWorkingSetMb;
                s.OnAirStatus = _isAdBreakActive ? "AD BREAK ACTIVE" : (s.IsPlaying ? "ON AIR (PLAYING)" : "PAUSED");
                s.LastAlert = _lastAlertMessage;
            }
            catch { }
            return s;
        }

        private void HandleWebRemoteAction(string cmd, string val)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                try { Invoke(new Action<string, string>(HandleWebRemoteAction), cmd, val); } catch { }
                return;
            }

            try
            {
                switch ((cmd ?? "").ToLowerInvariant())
                {
                    case "play_pause":
                        if (_isAdBreakActive)
                        {
                            if (_btnAdPlayPause != null) _btnAdPlayPause.PerformClick();
                        }
                        else
                        {
                            if (_btnPlayPause != null) _btnPlayPause.PerformClick();
                        }
                        break;

                    case "next":
                        if (_isAdBreakActive)
                        {
                            if (_btnAdNext != null) _btnAdNext.PerformClick();
                        }
                        else
                        {
                            if (_btnNext != null) _btnNext.PerformClick();
                        }
                        break;

                    case "prev":
                        if (_isAdBreakActive)
                        {
                            if (_btnAdPrev != null) _btnAdPrev.PerformClick();
                        }
                        else
                        {
                            if (_btnPrevious != null) _btnPrevious.PerformClick();
                        }
                        break;

                    case "set_volume":
                        int v;
                        if (int.TryParse(val, out v))
                        {
                            v = Math.Max(0, Math.Min(100, v));
                            if (_trackVolume != null) _trackVolume.Value = v;
                            _config.MediaVolumePercent = v;
                            if (_videoEngine != null && !_isAdBreakActive) _videoEngine.Volume = v;
                            if (_lblVolumePercent != null) _lblVolumePercent.Text = v + "%";
                            SaveCurrentStateDebounced();
                        }
                        break;

                    case "set_ad_volume":
                        int av;
                        if (int.TryParse(val, out av))
                        {
                            av = Math.Max(0, Math.Min(100, av));
                            if (_trackAdVolume != null) _trackAdVolume.Value = av;
                            _config.AdsVolumePercent = av;
                            if (_adVideoEngine != null && _isAdBreakActive) _adVideoEngine.Volume = av;
                            if (_lblAdVolumePercent != null) _lblAdVolumePercent.Text = av + "%";
                            SaveCurrentStateDebounced();
                        }
                        break;

                    case "toggle_shuffle":
                        if (_chkMediaShuffle != null)
                        {
                            _chkMediaShuffle.Checked = !_chkMediaShuffle.Checked;
                        }
                        break;

                    case "trigger_ad":
                        StartAdBreak(1);
                        break;

                    case "stop_ad":
                        StopAdAction();
                        break;

                    case "toggle_logo":
                        if (_logoSlot != null)
                        {
                            _logoSlot.Enabled = !_logoSlot.Enabled;
                            SyncAllSlotControlsFromState();
                            SaveCurrentStateDebounced();
                        }
                        break;

                    case "toggle_ticker":
                        if (_tickerSlot != null)
                        {
                            _tickerSlot.Enabled = !_tickerSlot.Enabled;
                            SyncAllSlotControlsFromState();
                            SaveCurrentStateDebounced();
                        }
                        break;

                    case "toggle_graphic":
                        if (_graphicSlot != null)
                        {
                            _graphicSlot.Enabled = !_graphicSlot.Enabled;
                            SyncAllSlotControlsFromState();
                            SaveCurrentStateDebounced();
                        }
                        break;

                    case "toggle_now_playing":
                        if (_chkNowPlayingEnabled != null) _chkNowPlayingEnabled.Checked = !_chkNowPlayingEnabled.Checked;
                        break;

                    case "trigger_now_playing":
                        if (_btnPreviewNowPlaying != null) _btnPreviewNowPlaying.PerformClick();
                        break;

                    case "trigger_up_next":
                        if (_btnPreviewUpNext != null) _btnPreviewUpNext.PerformClick();
                        break;

                    case "seek_media":
                        float f;
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                        {
                            f = Math.Max(0.0f, Math.Min(1.0f, f));
                            _pendingResumeTimeMs = 0;
                            _pendingResumeFilePath = null;
                            if (_videoEngine != null) _videoEngine.SetPosition(f);
                            UpdatePlaybackProgressUi();
                        }
                        break;

                    case "seek_ad":
                        float af;
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out af))
                        {
                            af = Math.Max(0.0f, Math.Min(1.0f, af));
                            if (_adVideoEngine != null && _isAdBreakActive) _adVideoEngine.SetPosition(af);
                            UpdateAdPlaybackProgressUi();
                        }
                        break;

                    case "toggle_media_enabled":
                        if (_chkAutoMedia != null)
                        {
                            _chkAutoMedia.Checked = !_chkAutoMedia.Checked;
                        }
                        break;

                    case "toggle_ads_enabled":
                        if (_chkAdsEnabled != null)
                        {
                            _chkAdsEnabled.Checked = !_chkAdsEnabled.Checked;
                        }
                        break;

                    case "set_aspect":
                        int asp;
                        if (int.TryParse(val, out asp))
                        {
                            if (_cmbVideoAspect != null && asp >= 0 && asp < _cmbVideoAspect.Items.Count)
                            {
                                _cmbVideoAspect.SelectedIndex = asp;
                            }
                        }
                        break;

                    case "set_np_interval":
                        int npInt;
                        if (int.TryParse(val, out npInt))
                        {
                            if (_numNowPlayingInterval != null)
                            {
                                _numNowPlayingInterval.Value = Math.Max(_numNowPlayingInterval.Minimum, Math.Min(_numNowPlayingInterval.Maximum, npInt));
                            }
                        }
                        break;

                    case "set_np_duration":
                        int npDur;
                        if (int.TryParse(val, out npDur))
                        {
                            if (_numNowPlayingDuration != null)
                            {
                                _numNowPlayingDuration.Value = Math.Max(_numNowPlayingDuration.Minimum, Math.Min(_numNowPlayingDuration.Maximum, npDur));
                            }
                        }
                        break;

                    case "set_np_text_percent":
                        int npPct;
                        if (int.TryParse(val, out npPct))
                        {
                            if (_numNowPlayingTextPercent != null)
                            {
                                _numNowPlayingTextPercent.Value = Math.Max(_numNowPlayingTextPercent.Minimum, Math.Min(_numNowPlayingTextPercent.Maximum, npPct));
                            }
                        }
                        break;

                    case "toggle_auto_breaks":
                        if (_chkAutoBreaks != null) _chkAutoBreaks.Checked = !_chkAutoBreaks.Checked;
                        break;

                    case "set_ad_interval":
                        int adInt;
                        if (int.TryParse(val, out adInt) && _numIntervalMin != null)
                        {
                            _numIntervalMin.Value = Math.Max(_numIntervalMin.Minimum, Math.Min(_numIntervalMin.Maximum, adInt));
                        }
                        break;

                    case "set_ads_per_break":
                        int apb;
                        if (int.TryParse(val, out apb) && _numAdsPerBreak != null)
                        {
                            _numAdsPerBreak.Value = Math.Max(_numAdsPerBreak.Minimum, Math.Min(_numAdsPerBreak.Maximum, apb));
                        }
                        break;

                    case "toggle_ad_timer":
                        if (_btnStartTimer != null) _btnStartTimer.PerformClick();
                        break;

                    case "toggle_auto_launch":
                        bool curAutostart = WindowsAutoStartupHelper.IsEnabled();
                        bool targetAutostart = !curAutostart;
                        WindowsAutoStartupHelper.SetEnabled(targetAutostart);
                        _config.AutoLaunchOnStartup = targetAutostart;
                        SaveCurrentStateDebounced();
                        if (_btnToggleAutoStartup != null)
                        {
                            _btnToggleAutoStartup.Text = targetAutostart ? "🚀 Auto-Launch: ON" : "🚀 Auto-Launch: OFF";
                            _btnToggleAutoStartup.BackColor = targetAutostart ? Color.FromArgb(20, 60, 35) : Color.FromArgb(40, 45, 60);
                        }
                        break;

                    case "restart_app":
                        Logger.Info("WEB-REMOTE", "Restart application requested via remote");
                        ThreadPool.QueueUserWorkItem(_ =>
                        {
                            Thread.Sleep(500); // Flush HTTP 200 response to browser
                            try
                            {
                                // Signal clean exit so the Watchdog supervisor doesn't spawn a conflicting 2nd instance
                                WatchdogGuardian.SignalCleanExit();
                            }
                            catch { }

                            try
                            {
                                SaveCurrentStateDebounced();
                                if (_config != null) _config.FlushPendingSave();
                            }
                            catch { }

                            try
                            {
                                GlobalTunnelManager.StopTunnel();
                            }
                            catch { }

                            try
                            {
                                if (_webRemoteServer != null)
                                {
                                    try { _webRemoteServer.Dispose(); } catch { }
                                    _webRemoteServer = null;
                                }
                            }
                            catch { }

                            Thread.Sleep(300);

                            try
                            {
                                string currentExe = Application.ExecutablePath;
                                string appDir = AppDomain.CurrentDomain.BaseDirectory;
                                var psi = new ProcessStartInfo
                                {
                                    FileName = currentExe,
                                    WorkingDirectory = appDir,
                                    UseShellExecute = true
                                };
                                Process.Start(psi);
                            }
                            catch (Exception ex)
                            {
                                Logger.Error("RESTART", "Failed to start restarted instance: " + ex.Message);
                            }

                            Environment.Exit(0);
                        });
                        break;

                                        case "play_ad_index":
                        int adIdx;
                        if (int.TryParse(val, out adIdx) && _adsController != null)
                        {
                            _adsController.SelectIndex(adIdx);
                            if (!string.IsNullOrEmpty(_adsController.CurrentFilePath))
                            {
                                if (!_isAdBreakActive)
                                {
                                    StartAdBreak(1);
                                }
                                else
                                {
                                    PlayAdFileInBreak(_adsController.CurrentFilePath);
                                }
                            }
                        }
                        break;

                    case "delete_ad_file":
                        int delAdIdx;
                        if (int.TryParse(val, out delAdIdx) && _adsController != null)
                        {
                            var list = _adsController.GetPlaylistSnapshot();
                            if (delAdIdx >= 0 && delAdIdx < list.Count)
                            {
                                string delPath = list[delAdIdx];
                                try
                                {
                                    if (File.Exists(delPath))
                                    {
                                        File.Delete(delPath);
                                        _adsController.RefreshPlaylist();
                                    }
                                }
                                catch (Exception ex)
                                {
                                    Logger.Warn("WEB-REMOTE", "Could not delete ad file: " + ex.Message);
                                }
                            }
                        }
                        break;

                    case "play_media_index":
                        int pIdx;
                        if (int.TryParse(val, out pIdx) && _mediaController != null)
                        {
                            _mediaController.SelectIndex(pIdx);
                            if (!string.IsNullOrEmpty(_mediaController.CurrentFilePath))
                            {
                                PlayMediaFileSafe(_mediaController.CurrentFilePath);
                            }
                        }
                        break;

                    case "delete_media_file":
                        int delIdx;
                        if (int.TryParse(val, out delIdx) && _mediaController != null)
                        {
                            var list = _mediaController.GetPlaylistSnapshot();
                            if (delIdx >= 0 && delIdx < list.Count)
                            {
                                string delPath = list[delIdx];
                                try
                                {
                                    if (File.Exists(delPath))
                                    {
                                        File.Delete(delPath);
                                        _mediaController.RefreshPlaylist();
                                    }
                                }
                                catch (Exception ex)
                                {
                                    Logger.Warn("WEB-REMOTE", "Could not delete media file: " + ex.Message);
                                }
                            }
                        }
                        break;

                    case "refresh_media":
                        if (_mediaController != null) _mediaController.RefreshPlaylist();
                        if (_adsController != null) _adsController.RefreshPlaylist();
                        break;

                    case "toggle_fullscreen":
                        if (_chkFullscreen != null)
                        {
                            _chkFullscreen.Checked = !_chkFullscreen.Checked;
                        }
                        break;

                    case "set_display":
                        int d;
                        if (int.TryParse(val, out d) && _cmbDisplays != null && d >= 0 && d < _cmbDisplays.Items.Count)
                        {
                            _cmbDisplays.SelectedIndex = d;
                        }
                        break;

                    case "set_resolution":
                        int res;
                        if (int.TryParse(val, out res) && _cmbOutputResolution != null && res >= 0 && res < _cmbOutputResolution.Items.Count)
                        {
                            _cmbOutputResolution.SelectedIndex = res;
                        }
                        break;

                    case "close_app":
                        Logger.Info("WEB-REMOTE", "Close application requested via remote");
                        ThreadPool.QueueUserWorkItem(_ =>
                        {
                            Thread.Sleep(300); // Flush HTTP response to browser
                            WatchdogGuardian.SignalCleanExit();
                            try
                            {
                                if (_webRemoteServer != null)
                                {
                                    try { _webRemoteServer.Dispose(); } catch { }
                                }
                            }
                            catch { }
                            try
                            {
                                Process.GetCurrentProcess().Kill();
                            }
                            catch
                            {
                                Environment.Exit(0);
                            }
                        });
                        break;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("WEB-REMOTE", "Error executing action " + cmd + ": " + ex.Message);
            }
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

                private void SetupCollapsibleSection(GroupBox box, string title, int expandedHeight, Color headerBg, Color accentColor)
        {
            var info = new CollapsibleSectionInfo
            {
                Box = box,
                Title = title,
                ExpandedHeight = expandedHeight,
                IsExpanded = true,
                TargetHeight = expandedHeight
            };

            foreach (Control ctrl in box.Controls)
            {
                info.Children.Add(ctrl);
            }

            EventHandler clickToggle = (s, e) => ToggleSectionCollapse(info, accentColor);
            box.Click += (s, e) =>
            {
                Point pt = box.PointToClient(Cursor.Position);
                // Top header click toggles collapse
                if (pt.Y <= 30 && (pt.X >= box.Width - 40 || pt.X <= 180))
                {
                    clickToggle(s, e);
                }
            };

            _collapsibleSections.Add(info);
        }

        private void ToggleSectionCollapse(CollapsibleSectionInfo info, Color accentColor)
        {
            info.IsExpanded = !info.IsExpanded;
            info.Box.Height = info.IsExpanded ? info.ExpandedHeight : 32;
            foreach (Control child in info.Children)
            {
                if (!info.IsExpanded)
                {
                    child.Visible = false;
                }
                else
                {
                    if (child == _btnCopyRemote || child == _btnOpenRemote || child == _btnChangePassword)
                    {
                        child.Visible = _isRemoteUrlUnlocked;
                    }
                    else if (child == _lblStatusStrip || child == _lblSection4License)
                    {
                        child.Visible = false;
                    }
                    else
                    {
                        child.Visible = true;
                    }
                }
            }
            RelayoutSections();
        }

        private void RelayoutSections()
        {
            int curY = 10;
            foreach (var s in _collapsibleSections)
            {
                s.Box.Location = new Point(10, curY);
                curY += s.Box.Height + 8;
            }
        }

        private static Image _redResetIcon;
        private static Image CreateRedResetIcon()
        {
            if (_redResetIcon != null) return _redResetIcon;
            var bmp = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var pen = new Pen(Gruvbox.WarningReset, 2.0f))
                {
                    g.DrawArc(pen, 2, 2, 11, 11, 45, 270);
                }
                using (var brush = new SolidBrush(Gruvbox.WarningReset))
                {
                    PointF[] arrow = new PointF[] { new PointF(1, 4), new PointF(7, 2), new PointF(5, 8) };
                    g.FillPolygon(brush, arrow);
                }
            }
            _redResetIcon = bmp;
            return _redResetIcon;
        }

        private static void StyleDarkComboBox(ComboBox cmb)
        {
            cmb.DrawMode = DrawMode.OwnerDrawFixed;
            cmb.BackColor = Color.FromArgb(20, 20, 20);
            cmb.ForeColor = Gruvbox.IvoryText;
            cmb.ItemHeight = 20;
            cmb.FlatStyle = FlatStyle.Flat;
            cmb.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                Graphics g = e.Graphics;
                bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = isSelected ? Gruvbox.OrangeAccent : Color.FromArgb(24, 24, 24);
                Color fg = isSelected ? Color.Black : Gruvbox.IvoryText;

                using (var brush = new SolidBrush(bg))
                {
                    g.FillRectangle(brush, e.Bounds);
                }

                string text = cmb.Items[e.Index].ToString();
                using (var brush = new SolidBrush(fg))
                {
                    var sf = new StringFormat { LineAlignment = StringAlignment.Center };
                    var textRect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height);
                    g.DrawString(text, cmb.Font, brush, textRect, sf);
                }
            };
        }

        private static GroupBox CreateGroupBox(string title, int x, int y, int w, int h, Color borderColor, int sectionNum = 0, string sectionTitle = "")
        {
            var box = new GroupBox
            {
                Text = "",
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = Gruvbox.PanelBg,
                ForeColor = Gruvbox.IvoryText
            };
            box.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                using (var bgBrush = new SolidBrush(Gruvbox.PanelBg))
                {
                    g.FillRectangle(bgBrush, 0, 0, box.Width, box.Height);
                }

                using (var pen = new Pen(Gruvbox.Border, 1.0f))
                {
                    g.DrawRectangle(pen, 0, 0, box.Width - 1, box.Height - 1);
                }

                if (sectionNum > 0)
                {
                    int badgeD = 20;
                    int badgeX = 14;
                    int badgeY = 10;
                    using (var badgeBrush = new SolidBrush(Gruvbox.OrangeAccent))
                    {
                        g.FillEllipse(badgeBrush, badgeX, badgeY, badgeD, badgeD);
                    }

                    using (var numFont = new Font("Segoe UI", 9.0f, FontStyle.Bold))
                    using (var numBrush = new SolidBrush(Color.FromArgb(18, 18, 18)))
                    {
                        var sf = new StringFormat
                        {
                            Alignment = StringAlignment.Center,
                            LineAlignment = StringAlignment.Center
                        };
                        g.DrawString(sectionNum.ToString(), numFont, numBrush, new RectangleF(badgeX, badgeY, badgeD, badgeD), sf);
                    }

                    if (!string.IsNullOrEmpty(sectionTitle))
                    {
                        using (var titleFont = new Font("Segoe UI", 11.0f, FontStyle.Bold))
                        using (var titleBrush = new SolidBrush(Gruvbox.IvoryText))
                        {
                            g.DrawString(sectionTitle, titleFont, titleBrush, new PointF(badgeX + badgeD + 8, badgeY + 1));
                        }
                    }

                    using (var chevFont = new Font("Segoe UI", 11.0f, FontStyle.Bold))
                    using (var chevBrush = new SolidBrush(Gruvbox.OrangeAccent))
                    {
                        g.DrawString("⌃", chevFont, chevBrush, new PointF(box.Width - 28, badgeY + 1));
                    }
                }
            };
            return box;
        }

        private static Button CreateButton(string text, int x, int y, int w, int h, EventHandler onClick)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = Gruvbox.PanelBg,
                ForeColor = Gruvbox.IvoryText,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Regular),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Gruvbox.Border;
            btn.FlatAppearance.MouseOverBackColor = Gruvbox.BgHover;
            btn.Click += onClick;
            return btn;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            WatchdogGuardian.SignalCleanExit();
            if (_webRemoteServer != null)
            {
                try { _webRemoteServer.Dispose(); } catch { }
                _webRemoteServer = null;
                try { GlobalTunnelManager.StopTunnel(); } catch { }
            }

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

    public static class WindowsAutoStartupHelper
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppKeyName = "GlobalBroadcastAutomation";

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppKeyName);
                    return val != null;
                }
            }
            catch { return false; }
        }

        public static bool SetEnabled(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return false;
                    if (enable)
                    {
                        string exePath = Process.GetCurrentProcess().MainModule.FileName;
                        key.SetValue(AppKeyName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        key.DeleteValue(AppKeyName, false);
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("STARTUP", "Failed to set auto startup: " + ex.Message);
                return false;
            }
        }
    }
}
