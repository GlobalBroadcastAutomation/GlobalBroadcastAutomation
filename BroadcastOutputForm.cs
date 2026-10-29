using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GlobalBroadcastAutomation.Phase0
{
    public enum OutputResolutionMode
    {
        Canvas1920x1080_25Fps,
        Canvas1280x720_25Fps,
        NativeDisplay_25Fps
    }

    public enum VideoAspectMode
    {
        SourceAuto,
        Aspect16_9,
        Aspect4_3,
        Aspect1_1,
        Custom
    }

    public enum VideoScaleMode
    {
        FitContain,
        FillCover,
        Stretch
    }

    public enum OverlayResizeCorner
    {
        None = 0,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
        TopEdge
    }

    public class BroadcastOutputForm : Form
    {
        private readonly Panel _canvasPanel;
        private readonly Panel _videoViewportPanel;
        private readonly Panel _adVideoViewportPanel;
        private readonly SwfOverlayForm _overlayForm;
        private readonly SwfOverlaySlot _logoSlot;
        private readonly SwfOverlaySlot _tickerSlot;
        private readonly SwfOverlaySlot _graphicSlot;
        private readonly SwfOverlaySlot _nowPlayingSlot;
        private bool _isFullscreen;
        private Screen _targetScreen;
        private LibVlcVideoEngine _attachedVideoEngine;
        private LibVlcVideoEngine _attachedAdVideoEngine;

        public LibVlcVideoEngine AttachedVideoEngine { get { return _attachedVideoEngine; } }
        public OutputResolutionMode ResolutionMode { get; private set; }
        public VideoAspectMode AspectMode { get; private set; }
        public VideoScaleMode ScaleMode { get; private set; }
        public float CustomAspectWidth { get; private set; }
        public float CustomAspectHeight { get; private set; }
        public int CanvasWidth { get; private set; }
        public int CanvasHeight { get; private set; }
        public int TargetFps { get { return 25; } }
        public int ReservedTickerHeightAt1080p { get; set; }

        private bool _isAdBreakActive = false;
        public bool IsAdBreakActive
        {
            get { return _isAdBreakActive; }
            set
            {
                if (_isAdBreakActive != value)
                {
                    _isAdBreakActive = value;
                    UpdateVideoViewportLayout(_attachedVideoEngine);
                }
            }
        }

        public int ActiveTickerRegionHeightCanvasPx
        {
            get
            {
                if (_isAdBreakActive || _tickerSlot == null || !_tickerSlot.Enabled || !_tickerSlot.IsLoaded)
                {
                    return 0;
                }
                return Math.Min(Math.Max(1, CanvasHeight), _tickerSlot.TickerHeightCanvasPx);
            }
        }

        public Rectangle VideoRegionCanvasRect
        {
            get
            {
                return new Rectangle(0, 0, Math.Max(1, CanvasWidth), Math.Max(1, CanvasHeight));
            }
        }

        public Rectangle TickerRegionCanvasRect
        {
            get
            {
                int tickerH = ActiveTickerRegionHeightCanvasPx;
                if (tickerH <= 0) return Rectangle.Empty;
                return new Rectangle(0, Math.Max(0, CanvasHeight - tickerH), Math.Max(1, CanvasWidth), tickerH);
            }
        }

        public IntPtr VideoRenderHandle { get { return _videoViewportPanel.Handle; } }
        public IntPtr AdVideoRenderHandle { get { return _adVideoViewportPanel.Handle; } }
        public Panel VideoViewportPanel { get { return _videoViewportPanel; } }
        public Panel AdVideoViewportPanel { get { return _adVideoViewportPanel; } }
        public SwfOverlaySlot NowPlayingSlot { get { return _nowPlayingSlot; } }
        public SwfOverlayForm OverlayForm { get { return _overlayForm; } }
        public bool IsFullscreen { get { return _isFullscreen; } }
        public int PhysicalSurfaceWidth { get { return _canvasPanel.ClientSize.Width; } }
        public int PhysicalSurfaceHeight { get { return _canvasPanel.ClientSize.Height; } }
        public Rectangle VideoViewportBounds { get { return _videoViewportPanel.Bounds; } }

        public bool LayoutEditMode
        {
            get { return _overlayForm != null && _overlayForm.LayoutEditMode; }
            set
            {
                if (_overlayForm != null)
                {
                    _overlayForm.SetLayoutEditMode(value);
                    UpdateWindowTitle();
                }
            }
        }

        public event EventHandler OverlayInteractionUpdated;

        internal void RaiseOverlayInteractionUpdated()
        {
            var handler = OverlayInteractionUpdated;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void UpdateWindowTitle()
        {
            if (LayoutEditMode)
            {
                Text = "Broadcast Output — [LAYOUT EDIT MODE: Click to Select, Drag to Move, Drag Corners to Resize]";
            }
            else
            {
                Text = "Broadcast HDMI Output Feed (Clean Broadcast Output Mode)";
            }
        }

        public void ConfigureNowPlaying(bool enabled, int intervalMin, int durationSec, int textPercent = 100)
        {
            if (_overlayForm != null)
            {
                _overlayForm.ConfigureNowPlaying(enabled, intervalMin, durationSec, textPercent);
            }
        }

        public void TriggerNowPlayingDisplay(int durationSeconds = 0)
        {
            if (_overlayForm != null)
            {
                _overlayForm.TriggerNowPlayingDisplay(durationSeconds);
            }
        }

        public void TriggerUpNextDisplay(string nextTrackTitle, int durationSeconds = 0)
        {
            if (_overlayForm != null)
            {
                _overlayForm.TriggerUpNextDisplay(nextTrackTitle, durationSeconds);
            }
        }

        public BroadcastOutputForm(
            SwfOverlaySlot logoSlot,
            SwfOverlaySlot tickerSlot,
            SwfOverlaySlot graphicSlot,
            SwfOverlaySlot nowPlayingSlot = null)
        {
            _logoSlot = logoSlot;
            _tickerSlot = tickerSlot;
            _graphicSlot = graphicSlot;
            _nowPlayingSlot = nowPlayingSlot;
            ReservedTickerHeightAt1080p = 120;

            Text = "Broadcast HDMI Output Feed (Clean Broadcast Output Mode)";
            BackColor = Color.Black;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowIcon = false;
            KeyPreview = true;

            ResolutionMode = OutputResolutionMode.Canvas1920x1080_25Fps;
            AspectMode = VideoAspectMode.SourceAuto;
            ScaleMode = VideoScaleMode.FitContain;
            CustomAspectWidth = 16.0f;
            CustomAspectHeight = 9.0f;
            CanvasWidth = 1920;
            CanvasHeight = 1080;

            _canvasPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                Margin = Padding.Empty,
                AutoScroll = false
            };

            _videoViewportPanel = new Panel
            {
                Location = Point.Empty,
                Size = new Size(960, 540),
                BackColor = Color.Black,
                Margin = Padding.Empty
            };

            _adVideoViewportPanel = new Panel
            {
                Location = Point.Empty,
                Size = new Size(960, 540),
                BackColor = Color.Black,
                Margin = Padding.Empty,
                Visible = false
            };

            _canvasPanel.Controls.Add(_videoViewportPanel);
            _canvasPanel.Controls.Add(_adVideoViewportPanel);
            Controls.Add(_canvasPanel);
            ClientSize = new Size(960, 540);

            _overlayForm = new SwfOverlayForm(this, logoSlot, tickerSlot, graphicSlot, nowPlayingSlot);

            LocationChanged += (s, e) => SyncOverlayBounds();
            SizeChanged += (s, e) =>
            {
                UpdateVideoViewportLayout(_attachedVideoEngine);
                SyncOverlayBounds();
            };
            _canvasPanel.SizeChanged += (s, e) =>
            {
                UpdateVideoViewportLayout(_attachedVideoEngine);
                SyncOverlayBounds();
            };
            VisibleChanged += (s, e) =>
            {
                if (Visible && !_overlayForm.Visible)
                {
                    _overlayForm.Show(this);
                }
                UpdateVideoViewportLayout(_attachedVideoEngine);
                SyncOverlayBounds();
            };

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && _isFullscreen)
                {
                    SetDisplayMode(_targetScreen ?? Screen.PrimaryScreen, false);
                }
                else if (e.KeyCode == Keys.F11)
                {
                    SetDisplayMode(_targetScreen ?? Screen.PrimaryScreen, !_isFullscreen);
                }
            };
        }

        public void AttachVideoEngine(LibVlcVideoEngine videoEngine)
        {
            _attachedVideoEngine = videoEngine;
            UpdateVideoViewportLayout(_attachedVideoEngine);
        }

        public void AttachAdVideoEngine(LibVlcVideoEngine adVideoEngine)
        {
            _attachedAdVideoEngine = adVideoEngine;
            UpdateVideoViewportLayout(_attachedVideoEngine);
        }

        public void SetDisplayMode(Screen screen, bool fullscreen)
        {
            ConfigureOutputAndVideoLayout(
                screen,
                fullscreen,
                ResolutionMode,
                AspectMode,
                ScaleMode,
                CustomAspectWidth,
                CustomAspectHeight,
                _attachedVideoEngine,
                true);
        }

        public void ConfigureOutputAndVideoLayout(
            Screen screen,
            bool fullscreen,
            OutputResolutionMode resMode,
            VideoAspectMode aspectMode,
            VideoScaleMode scaleMode,
            float customAspectW,
            float customAspectH,
            LibVlcVideoEngine videoEngine,
            bool resizeWindow)
        {
            if (videoEngine != null)
            {
                _attachedVideoEngine = videoEngine;
            }

            _targetScreen = screen ?? Screen.PrimaryScreen;
            _isFullscreen = fullscreen;
            ResolutionMode = resMode;
            AspectMode = aspectMode;
            ScaleMode = scaleMode;
            CustomAspectWidth = Math.Max(0.1f, customAspectW);
            CustomAspectHeight = Math.Max(0.1f, customAspectH);

            switch (resMode)
            {
                case OutputResolutionMode.Canvas1280x720_25Fps:
                    CanvasWidth = 1280;
                    CanvasHeight = 720;
                    break;
                case OutputResolutionMode.Canvas1920x1080_25Fps:
                case OutputResolutionMode.NativeDisplay_25Fps:
                default:
                    CanvasWidth = 1920;
                    CanvasHeight = 1080;
                    break;
            }

            if (resizeWindow)
            {
                if (fullscreen)
                {
                    FormBorderStyle = FormBorderStyle.None;
                    WindowState = FormWindowState.Normal;
                    Bounds = _targetScreen.Bounds;
                    Logger.Info("HDMI-OUTPUT", string.Format(
                        "Output FULLSCREEN on {0}: Physical={1}x{2}, LogicalCanvas={3}x{4} @ 25 FPS",
                        _targetScreen.DeviceName, _targetScreen.Bounds.Width, _targetScreen.Bounds.Height,
                        CanvasWidth, CanvasHeight));
                }
                else
                {
                    FormBorderStyle = FormBorderStyle.Sizable;
                    WindowState = FormWindowState.Normal;

                    float canvasAspect = CanvasWidth / (float)Math.Max(1, CanvasHeight);
                    int maxClientW = Math.Max(320, _targetScreen.WorkingArea.Width - 80);
                    int maxClientH = Math.Max(240, _targetScreen.WorkingArea.Height - 100);

                    // Target 960x540 (exact 16:9 half-HD) or 1280x720 if space permits, strictly preserving canvas aspect ratio
                    int desiredW = (resMode == OutputResolutionMode.Canvas1280x720_25Fps) ? 1280 : 960;
                    desiredW = Math.Min(desiredW, maxClientW);
                    int desiredH = (int)Math.Round(desiredW / canvasAspect);
                    if (desiredH > maxClientH)
                    {
                        desiredH = maxClientH;
                        desiredW = (int)Math.Round(desiredH * canvasAspect);
                    }

                    ClientSize = new Size(Math.Max(320, desiredW), Math.Max(180, desiredH));
                    Location = new Point(
                        Math.Max(_targetScreen.WorkingArea.Left, _targetScreen.WorkingArea.Right - Width - 16),
                        Math.Max(_targetScreen.WorkingArea.Top, _targetScreen.WorkingArea.Top + 16));

                    Logger.Info("HDMI-OUTPUT", string.Format(
                        "Output WINDOWED on {0}: ClientSurface={1}x{2}, LogicalCanvas={3}x{4} @ 25 FPS",
                        _targetScreen.DeviceName, ClientSize.Width, ClientSize.Height,
                        CanvasWidth, CanvasHeight));
                }
            }

            UpdateVideoViewportLayout(_attachedVideoEngine);
            SyncOverlayBounds();
        }

        public void UpdateVideoViewportLayout(LibVlcVideoEngine videoEngine)
        {
            if (_canvasPanel == null || _videoViewportPanel == null) return;
            int cw = Math.Max(1, _canvasPanel.ClientSize.Width);
            int ch = Math.Max(1, _canvasPanel.ClientSize.Height);
            int canvasW = Math.Max(1, CanvasWidth);
            int canvasH = Math.Max(1, CanvasHeight);

            // Compute uniform scale and centering offset from logical canvas to physical client surface
            float scale = Math.Min((float)cw / canvasW, (float)ch / canvasH);
            int surfaceCanvasW = (int)Math.Round(canvasW * scale);
            int surfaceCanvasH = (int)Math.Round(canvasH * scale);
            int offsetX = (cw - surfaceCanvasW) / 2;
            int offsetY = (ch - surfaceCanvasH) / 2;

            if (_isAdBreakActive)
            {
                // Ad break: Ad video occupies the full canvas surface
                _videoViewportPanel.Visible = false;
                if (_adVideoViewportPanel != null)
                {
                    var adBounds = new Rectangle(offsetX, offsetY, surfaceCanvasW, surfaceCanvasH);
                    if (_adVideoViewportPanel.Bounds != adBounds)
                    {
                        _adVideoViewportPanel.Bounds = adBounds;
                    }
                    _adVideoViewportPanel.Visible = true;
                    _adVideoViewportPanel.BringToFront();
                }
                if (_attachedAdVideoEngine != null && _attachedAdVideoEngine.IsInitialized)
                {
                    _attachedAdVideoEngine.SetDisplayAspectRatio(string.Format("{0}:{1}", canvasW, canvasH));
                }
                return;
            }

            // Normal regular media playout
            if (_adVideoViewportPanel != null)
            {
                _adVideoViewportPanel.Visible = false;
            }
            _videoViewportPanel.Visible = true;
            _videoViewportPanel.BringToFront();

            int srcW = 0;
            int srcH = 0;
            if (videoEngine != null)
            {
                videoEngine.TryGetVideoDimensions(out srcW, out srcH);
            }

            // Calculate video bounds in logical canvas coordinates
            int cvx = 0;
            int cvy = 0;
            int cvw = canvasW;
            int cvh = canvasH;

            float targetAspect;
            switch (AspectMode)
            {
                case VideoAspectMode.Aspect16_9:
                    targetAspect = 16.0f / 9.0f;
                    break;
                case VideoAspectMode.Aspect4_3:
                    targetAspect = 4.0f / 3.0f;
                    break;
                case VideoAspectMode.Aspect1_1:
                    targetAspect = 1.0f;
                    break;
                case VideoAspectMode.Custom:
                    targetAspect = CustomAspectWidth / Math.Max(0.1f, CustomAspectHeight);
                    break;
                case VideoAspectMode.SourceAuto:
                default:
                    if (srcW > 0 && srcH > 0)
                    {
                        targetAspect = srcW / (float)srcH;
                    }
                    else
                    {
                        targetAspect = canvasW / (float)canvasH;
                    }
                    break;
            }

            if (float.IsNaN(targetAspect) || float.IsInfinity(targetAspect) || targetAspect <= 0.05f)
            {
                targetAspect = canvasW / (float)canvasH;
            }

            float canvasAspect = canvasW / (float)canvasH;
            if (Math.Abs(targetAspect - canvasAspect) < 0.005f)
            {
                // Exact match with canvas aspect ratio (e.g. 16:9 on 1920x1080 canvas) -> full canvas, zero black bars
                cvx = 0;
                cvy = 0;
                cvw = canvasW;
                cvh = canvasH;
            }
            else if (targetAspect > canvasAspect)
            {
                // Wider than canvas (e.g. 21:9 ultrawide) -> Letterbox within canvas top/bottom
                cvw = canvasW;
                cvh = Math.Max(1, (int)Math.Round(canvasW / targetAspect));
                cvx = 0;
                cvy = (canvasH - cvh) / 2;
            }
            else
            {
                // Narrower than canvas (e.g. 4:3, 1:1, or 9:16 portrait) -> Pillarbox within canvas left/right
                cvh = canvasH;
                cvw = Math.Max(1, (int)Math.Round(canvasH * targetAspect));
                cvx = (canvasW - cvw) / 2;
                cvy = 0;
            }

            // Map logical canvas video rectangle to physical surface using the consistent scale and offset
            int vx = offsetX + (int)Math.Round(cvx * scale);
            int vy = offsetY + (int)Math.Round(cvy * scale);
            int vw = Math.Max(1, (int)Math.Round(cvw * scale));
            int vh = Math.Max(1, (int)Math.Round(cvh * scale));

            var desiredBounds = new Rectangle(vx, vy, vw, vh);
            if (_videoViewportPanel.Bounds != desiredBounds)
            {
                _videoViewportPanel.Bounds = desiredBounds;
            }

            if (videoEngine != null && videoEngine.IsInitialized)
            {
                if (AspectMode == VideoAspectMode.SourceAuto)
                {
                    // In SourceAuto, clear aspect ratio override so LibVLC natively follows the source without stretching
                    videoEngine.SetDisplayAspectRatio(null);
                }
                else
                {
                    videoEngine.SetDisplayAspectRatio(string.Format("{0}:{1}", cvw, cvh));
                }
            }
        }

        public string GetActiveOutputSummary(LibVlcVideoEngine videoEngine)
        {
            int srcW = 0;
            int srcH = 0;
            if (videoEngine != null)
            {
                videoEngine.TryGetVideoDimensions(out srcW, out srcH);
            }

            string srcDesc = (srcW > 0 && srcH > 0)
                ? string.Format("{0}x{1}", srcW, srcH)
                : "Detecting/16:9";

            Rectangle vp = _videoViewportPanel.Bounds;
            Rectangle vr = VideoRegionCanvasRect;
            return string.Format(
                "Canvas: {0}x{1}@{2}fps | VideoRegion: {3}x{4} (TickerBand: {5}px) | VideoPort: {6}x{7}@({8},{9}) [{10}] | Src: {11}",
                CanvasWidth, CanvasHeight, TargetFps,
                vr.Width, vr.Height, ActiveTickerRegionHeightCanvasPx,
                vp.Width, vp.Height, vp.X, vp.Y,
                AspectMode, srcDesc);
        }

        public void SyncOverlayBounds()
        {
            if (_overlayForm == null || _overlayForm.IsDisposed) return;
            if (!Visible || WindowState == FormWindowState.Minimized)
            {
                if (_overlayForm.Visible) _overlayForm.Hide();
                return;
            }
            Point screenPt = _canvasPanel.PointToScreen(Point.Empty);
            Size clientSz = _canvasPanel.ClientSize;
            if (clientSz.Width > 0 && clientSz.Height > 0)
            {
                _overlayForm.UpdateTargetBounds(new Rectangle(screenPt, clientSz));
                if (!_overlayForm.Visible)
                {
                    _overlayForm.Show(this);
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                // Prevent accidental closing of the broadcast HDMI feed by operator
                e.Cancel = true;
                if (_isFullscreen)
                {
                    SetDisplayMode(_targetScreen, false);
                }
                return;
            }
            base.OnFormClosing(e);
        }

        public byte[] CaptureOutputSnapshotJpeg(int targetWidth = 640)
        {
            try
            {
                if (IsDisposed || Width <= 0 || Height <= 0) return null;

                int w = Width;
                int h = Height;
                int scaledH = (int)((double)targetWidth / w * h);
                if (scaledH <= 0) scaledH = 360;

                using (var fullBmp = new Bitmap(w, h))
                {
                    using (var g = Graphics.FromImage(fullBmp))
                    {
                        g.CopyFromScreen(Location, Point.Empty, Size, CopyPixelOperation.SourceCopy);
                    }

                    using (var thumb = new Bitmap(targetWidth, scaledH))
                    using (var gThumb = Graphics.FromImage(thumb))
                    {
                        gThumb.InterpolationMode = InterpolationMode.Bilinear;
                        gThumb.DrawImage(fullBmp, 0, 0, targetWidth, scaledH);

                        using (var ms = new MemoryStream())
                        {
                            var jgpEncoder = GetJpegEncoder();
                            if (jgpEncoder != null)
                            {
                                var encParams = new EncoderParameters(1);
                                encParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 75L);
                                thumb.Save(ms, jgpEncoder, encParams);
                            }
                            else
                            {
                                thumb.Save(ms, ImageFormat.Jpeg);
                            }
                            return ms.ToArray();
                        }
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static ImageCodecInfo GetJpegEncoder()
        {
            var codecs = ImageCodecInfo.GetImageDecoders();
            foreach (var codec in codecs)
            {
                if (codec.FormatID == ImageFormat.Jpeg.Guid) return codec;
            }
            return null;
        }
    }

    /// <summary>
    /// Borderless per-pixel alpha window (WS_EX_LAYERED) that composites the Logo SWF,
    /// Ticker SWF, and Graphic SWF directly above the hardware video surface with zero
    /// per-frame GDI handle allocations. In Clean Broadcast Output Mode, WS_EX_TRANSPARENT
    /// is active (click-through clean feed). In Layout Edit Mode, WS_EX_TRANSPARENT is cleared
    /// so the operator can click, cycle overlaps, drag to move, and drag corner handles to resize.
    /// </summary>
    public class SwfOverlayForm : Form
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int ULW_ALPHA = 0x00000002;
        private const byte AC_SRC_OVER = 0x00;
        private const byte AC_SRC_ALPHA = 0x01;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int cx;
            public int cy;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
        }

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            uint crKey,
            ref BLENDFUNCTION pblend,
            uint dwFlags);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr CreateDIBSection(
            IntPtr hdc,
            ref BITMAPINFO pbmi,
            uint iUsage,
            out IntPtr ppvBits,
            IntPtr hSection,
            uint dwOffset);

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory", ExactSpelling = true)]
        private static extern void CopyMemory(IntPtr dest, IntPtr src, uint count);

        private enum DragAction
        {
            None = 0,
            MoveOverlay,
            ResizeCorner
        }

        private struct AlignmentGuide
        {
            public bool IsVertical;
            public float Coordinate;
        }

        private readonly BroadcastOutputForm _hostForm;
        private readonly SwfOverlaySlot _logoSlot;
        private readonly SwfOverlaySlot _tickerSlot;
        private readonly SwfOverlaySlot _graphicSlot;
        private readonly SwfOverlaySlot _nowPlayingSlot;
        private readonly Timer _renderTimer;
        private readonly List<AlignmentGuide> _activeGuides = new List<AlignmentGuide>();
        private readonly Font _editorBadgeFont = new Font("Segoe UI", 14.0f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _editorRegionFont = new Font("Segoe UI", 13.0f, FontStyle.Bold, GraphicsUnit.Pixel);

        public bool NowPlayingEnabled { get; set; }
        public int NowPlayingIntervalMinutes { get; set; }
        public int NowPlayingDurationSeconds { get; set; }
        private DateTime _nowPlayingVisibleUntilUtc = DateTime.MinValue;
        private DateTime _lastNowPlayingTriggerUtc = DateTime.UtcNow;

        private int _nowPlayingTextPercent = 100;
        public int NowPlayingTextPercent
        {
            get { return _nowPlayingTextPercent; }
            set { _nowPlayingTextPercent = value; }
        }

        public void ConfigureNowPlaying(bool enabled, int intervalMin, int durationSec, int textPercent = 100)
        {
            NowPlayingEnabled = enabled;
            NowPlayingIntervalMinutes = Math.Max(1, intervalMin);
            NowPlayingDurationSeconds = Math.Max(1, Math.Min(10, durationSec));
            NowPlayingTextPercent = Math.Max(10, Math.Min(100, textPercent));
        }

        private string _customBadgeTag = null;
        private string _customBadgeText = null;

        public void TriggerNowPlayingDisplay(int durationSeconds = 0)
        {
            _customBadgeTag = null;
            _customBadgeText = null;
            int dur = durationSeconds > 0 ? durationSeconds : Math.Max(1, Math.Min(10, NowPlayingDurationSeconds));
            _nowPlayingVisibleUntilUtc = DateTime.UtcNow.AddSeconds(dur);
            _lastNowPlayingTriggerUtc = DateTime.UtcNow;
        }

        public void TriggerUpNextDisplay(string nextTrackTitle, int durationSeconds = 0)
        {
            _customBadgeTag = "► UP NEXT";
            _customBadgeText = nextTrackTitle;
            int dur = durationSeconds > 0 ? durationSeconds : Math.Max(1, Math.Min(10, NowPlayingDurationSeconds));
            _nowPlayingVisibleUntilUtc = DateTime.UtcNow.AddSeconds(dur);
            _lastNowPlayingTriggerUtc = DateTime.UtcNow;
        }

        private Bitmap _managedCanvas;
        private Graphics _managedGraphics;
        private IntPtr _memDc = IntPtr.Zero;
        private IntPtr _dibBitmap = IntPtr.Zero;
        private IntPtr _oldBitmap = IntPtr.Zero;
        private IntPtr _dibBits = IntPtr.Zero;
        private int _surfaceWidth;
        private int _surfaceHeight;

        private bool _layoutEditMode;
        private SwfOverlaySlot _selectedSlot;
        private DragAction _activeDragAction = DragAction.None;
        private OverlayResizeCorner _activeResizeCorner = OverlayResizeCorner.None;
        private PointF _mouseDownCanvasPt;
        private PointF _dragMoveOffsetCanvas;
        private RectangleF _dragStartRenderRect;
        private bool _slotNewlySelectedOnMouseDown;
        private bool _didMoveDuringDrag;

        private int _framesRenderedInWindow;
        private DateTime _lastFpsSampleTime = DateTime.UtcNow;
        private readonly System.Diagnostics.Stopwatch _framePacer = System.Diagnostics.Stopwatch.StartNew();
        private double _nextFrameTargetMs = 0;
        public float MeasuredFps { get; private set; }
        public long TotalFramesComposited { get; private set; }

        public bool LayoutEditMode { get { return _layoutEditMode; } }
        public SwfOverlaySlot SelectedSlot
        {
            get { return _selectedSlot; }
            set
            {
                if (_selectedSlot != value)
                {
                    _selectedSlot = value;
                    if (_hostForm != null)
                    {
                        _hostForm.RaiseOverlayInteractionUpdated();
                    }
                }
            }
        }

        public SwfOverlayForm(
            BroadcastOutputForm hostForm,
            SwfOverlaySlot logoSlot,
            SwfOverlaySlot tickerSlot,
            SwfOverlaySlot graphicSlot,
            SwfOverlaySlot nowPlayingSlot = null)
        {
            MeasuredFps = 25.0f;
            _hostForm = hostForm;
            _logoSlot = logoSlot;
            _tickerSlot = tickerSlot;
            _graphicSlot = graphicSlot;
            _nowPlayingSlot = nowPlayingSlot;
            _selectedSlot = logoSlot;
            NowPlayingEnabled = true;
            NowPlayingIntervalMinutes = 5;
            NowPlayingDurationSeconds = 6;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;

            _renderTimer = new Timer { Interval = 20 }; // Exact 40ms pacing with half the timer interrupt frequency
            _renderTimer.Tick += (s, e) =>
            {
                double nowMs = _framePacer.Elapsed.TotalMilliseconds;
                if (nowMs >= _nextFrameTargetMs)
                {
                    _nextFrameTargetMs = Math.Max(_nextFrameTargetMs + 40.0, nowMs);
                    RenderCompositeFrame();
                }
            };
            _renderTimer.Start();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                if (!_layoutEditMode)
                {
                    cp.ExStyle |= WS_EX_TRANSPARENT;
                }
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public void SetLayoutEditMode(bool enabled)
        {
            _layoutEditMode = enabled;
            _activeDragAction = DragAction.None;
            _activeResizeCorner = OverlayResizeCorner.None;
            _activeGuides.Clear();
            _activeGuides.Clear();
            Cursor = Cursors.Default;

            if (IsHandleCreated)
            {
                int exStyle = GetWindowLong32(Handle, GWL_EXSTYLE);
                if (enabled)
                {
                    exStyle &= ~WS_EX_TRANSPARENT;
                }
                else
                {
                    exStyle |= WS_EX_TRANSPARENT;
                }
                SetWindowLong32(Handle, GWL_EXSTYLE, exStyle);
            }

            if (enabled && (_selectedSlot == null || !_selectedSlot.Enabled || !_selectedSlot.IsLoaded))
            {
                if (_logoSlot != null && _logoSlot.Enabled && _logoSlot.IsLoaded) _selectedSlot = _logoSlot;
                else if (_tickerSlot != null && _tickerSlot.Enabled && _tickerSlot.IsLoaded) _selectedSlot = _tickerSlot;
                else if (_graphicSlot != null && _graphicSlot.Enabled && _graphicSlot.IsLoaded) _selectedSlot = _graphicSlot;
                else if (_nowPlayingSlot != null && _nowPlayingSlot.Enabled && _nowPlayingSlot.IsLoaded) _selectedSlot = _nowPlayingSlot;
            }

            if (_hostForm != null)
            {
                _hostForm.RaiseOverlayInteractionUpdated();
            }
        }

        public void SelectSlotByName(string slotName)
        {
            if (string.Equals(slotName, "Logo", StringComparison.OrdinalIgnoreCase))
                SelectedSlot = _logoSlot;
            else if (string.Equals(slotName, "Ticker", StringComparison.OrdinalIgnoreCase))
                SelectedSlot = _tickerSlot;
            else if (string.Equals(slotName, "Graphic", StringComparison.OrdinalIgnoreCase))
                SelectedSlot = _graphicSlot;
            else if (string.Equals(slotName, "NowPlaying", StringComparison.OrdinalIgnoreCase))
                SelectedSlot = _nowPlayingSlot;
        }

        public PointF ClientToCanvas(Point clientPt)
        {
            int cw = Math.Max(1, _hostForm != null ? _hostForm.CanvasWidth : 1920);
            int ch = Math.Max(1, _hostForm != null ? _hostForm.CanvasHeight : 1080);
            int sw = Math.Max(1, Width);
            int sh = Math.Max(1, Height);
            float scale = Math.Min((float)sw / cw, (float)sh / ch);
            float renderW = cw * scale;
            float renderH = ch * scale;
            float offsetX = (sw - renderW) / 2.0f;
            float offsetY = (sh - renderH) / 2.0f;
            return new PointF(
                (clientPt.X - offsetX) / scale,
                (clientPt.Y - offsetY) / scale);
        }

        public static PointF GetCornerHandleCanvasCenter(RectangleF rect, OverlayResizeCorner corner)
        {
            switch (corner)
            {
                case OverlayResizeCorner.TopLeft:
                    return new PointF(rect.Left, rect.Top);
                case OverlayResizeCorner.TopRight:
                    return new PointF(rect.Right, rect.Top);
                case OverlayResizeCorner.BottomLeft:
                    return new PointF(rect.Left, rect.Bottom);
                case OverlayResizeCorner.BottomRight:
                default:
                    return new PointF(rect.Right, rect.Bottom);
            }
        }

        private OverlayResizeCorner HitTestCornerHandle(SwfOverlaySlot slot, PointF canvasPt)
        {
            if (slot == null || !slot.Enabled || !slot.IsLoaded) return OverlayResizeCorner.None;
            slot.UpdateActualRenderRect(_hostForm.CanvasWidth, _hostForm.CanvasHeight);
            RectangleF r = slot.ActualRenderRect;
            if (r.Width <= 0 || r.Height <= 0) return OverlayResizeCorner.None;

            float scaleToCanvasX = Math.Max(1.0f, _hostForm.CanvasWidth / (float)Math.Max(1, Width));
            float hitRadiusCanvas = Math.Max(18.0f, 12.0f * scaleToCanvasX);

            if (slot.IsTickerSlot)
            {
                // Ticker is only resizable vertically by dragging its top edge / top resize handles
                if (Math.Abs(canvasPt.Y - r.Top) <= hitRadiusCanvas && canvasPt.X >= r.Left - hitRadiusCanvas && canvasPt.X <= r.Right + hitRadiusCanvas)
                {
                    return OverlayResizeCorner.TopEdge;
                }
                return OverlayResizeCorner.None;
            }

            OverlayResizeCorner[] corners = new[]
            {
                OverlayResizeCorner.TopLeft,
                OverlayResizeCorner.TopRight,
                OverlayResizeCorner.BottomLeft,
                OverlayResizeCorner.BottomRight
            };

            foreach (var c in corners)
            {
                PointF hc = GetCornerHandleCanvasCenter(r, c);
                float dx = canvasPt.X - hc.X;
                float dy = canvasPt.Y - hc.Y;
                if (dx * dx + dy * dy <= hitRadiusCanvas * hitRadiusCanvas)
                {
                    return c;
                }
            }
            return OverlayResizeCorner.None;
        }

        private System.Collections.Generic.List<SwfOverlaySlot> GetOverlappingSlotsAtCanvasPoint(PointF canvasPt)
        {
            var hits = new System.Collections.Generic.List<SwfOverlaySlot>(4);
            SwfOverlaySlot[] zOrderTopToBottom = new[] { _nowPlayingSlot, _logoSlot, _tickerSlot, _graphicSlot };
            foreach (var slot in zOrderTopToBottom)
            {
                if (slot == null || !slot.Enabled || !slot.IsLoaded) continue;
                slot.UpdateActualRenderRect(_hostForm.CanvasWidth, _hostForm.CanvasHeight);
                RectangleF bounds = slot.ActualRenderRect;
                bounds.Inflate(6.0f, 6.0f);
                if (bounds.Contains(canvasPt))
                {
                    hits.Add(slot);
                }
            }
            return hits;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!_layoutEditMode || e.Button != MouseButtons.Left) return;
            HandleCanvasMouseDown(ClientToCanvas(e.Location));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_layoutEditMode) return;
            PointF canvasPt = ClientToCanvas(e.Location);
            if (e.Button == MouseButtons.Left && _activeDragAction != DragAction.None)
            {
                HandleCanvasMouseMove(canvasPt);
            }
            else
            {
                UpdateHoverCursor(canvasPt);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_layoutEditMode || e.Button != MouseButtons.Left) return;
            HandleCanvasMouseUp(ClientToCanvas(e.Location));
        }

        private void UpdateHoverCursor(PointF canvasPt)
        {
            if (_selectedSlot != null && _selectedSlot.Enabled && _selectedSlot.IsLoaded)
            {
                OverlayResizeCorner corner = HitTestCornerHandle(_selectedSlot, canvasPt);
                if (corner == OverlayResizeCorner.TopEdge)
                {
                    Cursor = Cursors.SizeNS;
                    return;
                }
                if (corner == OverlayResizeCorner.TopLeft || corner == OverlayResizeCorner.BottomRight)
                {
                    Cursor = Cursors.SizeNWSE;
                    return;
                }
                if (corner == OverlayResizeCorner.TopRight || corner == OverlayResizeCorner.BottomLeft)
                {
                    Cursor = Cursors.SizeNESW;
                    return;
                }
            }

            var hits = GetOverlappingSlotsAtCanvasPoint(canvasPt);
            Cursor = hits.Count > 0 ? Cursors.SizeAll : Cursors.Default;
        }

        public void HandleCanvasMouseDown(PointF canvasPt)
        {
            if (!_layoutEditMode || _hostForm == null) return;

            _mouseDownCanvasPt = canvasPt;
            _didMoveDuringDrag = false;
            _slotNewlySelectedOnMouseDown = false;

            // 1. Check if clicking a corner resize handle of the currently selected overlay
            if (_selectedSlot != null && _selectedSlot.Enabled && _selectedSlot.IsLoaded)
            {
                OverlayResizeCorner hitCorner = HitTestCornerHandle(_selectedSlot, canvasPt);
                if (hitCorner != OverlayResizeCorner.None)
                {
                    _activeDragAction = DragAction.ResizeCorner;
                    _activeResizeCorner = hitCorner;
                    _selectedSlot.UpdateActualRenderRect(_hostForm.CanvasWidth, _hostForm.CanvasHeight);
                    _dragStartRenderRect = _selectedSlot.ActualRenderRect;
                    return;
                }
            }

            // 2. Hit-test overlays at the clicked canvas coordinate
            var hits = GetOverlappingSlotsAtCanvasPoint(canvasPt);
            if (hits.Count == 0)
            {
                _activeDragAction = DragAction.None;
                return;
            }

            if (_selectedSlot == null || !hits.Contains(_selectedSlot))
            {
                _selectedSlot = hits[0];
                _slotNewlySelectedOnMouseDown = true;
            }

            _selectedSlot.UpdateActualRenderRect(_hostForm.CanvasWidth, _hostForm.CanvasHeight);
            _dragStartRenderRect = _selectedSlot.ActualRenderRect;
            // Store exact offset from overlay top-left so dragging has zero initial jump
            _dragMoveOffsetCanvas = new PointF(
                canvasPt.X - _dragStartRenderRect.X,
                canvasPt.Y - _dragStartRenderRect.Y);
            _activeDragAction = DragAction.MoveOverlay;

            _hostForm.RaiseOverlayInteractionUpdated();
        }

        public void HandleCanvasMouseMove(PointF canvasPt)
        {
            if (!_layoutEditMode || _hostForm == null || _selectedSlot == null) return;

            float moveDistSq = (canvasPt.X - _mouseDownCanvasPt.X) * (canvasPt.X - _mouseDownCanvasPt.X) +
                               (canvasPt.Y - _mouseDownCanvasPt.Y) * (canvasPt.Y - _mouseDownCanvasPt.Y);
            if (moveDistSq > 9.0f)
            {
                _didMoveDuringDrag = true;
            }

            int canvasW = Math.Max(1, _hostForm.CanvasWidth);
            int canvasH = Math.Max(1, _hostForm.CanvasHeight);

            if (_activeDragAction == DragAction.MoveOverlay)
            {
                if (_selectedSlot.IsTickerSlot)
                {
                    int newH = (int)Math.Round(canvasH - canvasPt.Y);
                    newH = Math.Max(20, Math.Min(canvasH, newH));
                    _selectedSlot.TickerHeightCanvasPx = newH;
                    _selectedSlot.UpdateActualRenderRect(canvasW, canvasH);
                    _hostForm.UpdateVideoViewportLayout(_hostForm.AttachedVideoEngine);
                    _hostForm.RaiseOverlayInteractionUpdated();
                }
                else
                {
                    float rawX = canvasPt.X - _dragMoveOffsetCanvas.X;
                    float rawY = canvasPt.Y - _dragMoveOffsetCanvas.Y;
                    float w = _selectedSlot.ActualRenderRect.Width;
                    float h = _selectedSlot.ActualRenderRect.Height;

                    _activeGuides.Clear();
                    const float SnapThreshold = 10.0f;

                    // Collect vertical snap targets (X coordinates)
                    var xTargets = new List<float> { 0.0f, canvasW / 2.0f, canvasW, 24.0f, canvasW - 24.0f };
                    // Collect horizontal snap targets (Y coordinates)
                    var yTargets = new List<float> { 0.0f, canvasH / 2.0f, canvasH, 24.0f };

                    SwfOverlaySlot[] otherSlots = new[] { _logoSlot, _tickerSlot, _graphicSlot, _nowPlayingSlot };
                    foreach (var other in otherSlots)
                    {
                        if (other == null || other == _selectedSlot || !other.Enabled || !other.IsLoaded) continue;
                        RectangleF ob = other.ActualRenderRect;
                        if (ob.Width <= 0 || ob.Height <= 0) continue;

                        xTargets.Add(ob.Left);
                        xTargets.Add(ob.Right);
                        xTargets.Add(ob.Left + ob.Width / 2.0f);

                        yTargets.Add(ob.Top);
                        yTargets.Add(ob.Bottom);
                        yTargets.Add(ob.Top + ob.Height / 2.0f);
                    }

                    // Test X snapping (Left, Center, Right of dragged overlay)
                    float bestSnapDeltaX = float.MaxValue;
                    float snappedGuideX = 0;
                    bool hasSnapX = false;

                    float[] xPoints = new[] { rawX, rawX + w / 2.0f, rawX + w };
                    foreach (float targetX in xTargets)
                    {
                        foreach (float xp in xPoints)
                        {
                            float delta = targetX - xp;
                            if (Math.Abs(delta) <= SnapThreshold && Math.Abs(delta) < Math.Abs(bestSnapDeltaX))
                            {
                                bestSnapDeltaX = delta;
                                snappedGuideX = targetX;
                                hasSnapX = true;
                            }
                        }
                    }

                    float finalX = hasSnapX ? (rawX + bestSnapDeltaX) : rawX;
                    if (hasSnapX)
                    {
                        _activeGuides.Add(new AlignmentGuide { IsVertical = true, Coordinate = snappedGuideX });
                    }

                    // Test Y snapping (Top, Center, Bottom of dragged overlay)
                    float bestSnapDeltaY = float.MaxValue;
                    float snappedGuideY = 0;
                    bool hasSnapY = false;

                    float[] yPoints = new[] { rawY, rawY + h / 2.0f, rawY + h };
                    foreach (float targetY in yTargets)
                    {
                        foreach (float yp in yPoints)
                        {
                            float delta = targetY - yp;
                            if (Math.Abs(delta) <= SnapThreshold && Math.Abs(delta) < Math.Abs(bestSnapDeltaY))
                            {
                                bestSnapDeltaY = delta;
                                snappedGuideY = targetY;
                                hasSnapY = true;
                            }
                        }
                    }

                    float finalY = hasSnapY ? (rawY + bestSnapDeltaY) : rawY;
                    if (hasSnapY)
                    {
                        _activeGuides.Add(new AlignmentGuide { IsVertical = false, Coordinate = snappedGuideY });
                    }

                    _selectedSlot.SetCustomPosition((int)Math.Round(finalX), (int)Math.Round(finalY));
                    _selectedSlot.UpdateActualRenderRect(canvasW, canvasH);
                    _hostForm.RaiseOverlayInteractionUpdated();
                }
            }
            else if (_activeDragAction == DragAction.ResizeCorner && _activeResizeCorner != OverlayResizeCorner.None)
            {
                if (_selectedSlot.IsTickerSlot || _activeResizeCorner == OverlayResizeCorner.TopEdge)
                {
                    int newH = (int)Math.Round(canvasH - canvasPt.Y);
                    newH = Math.Max(20, Math.Min(canvasH, newH));
                    _selectedSlot.TickerHeightCanvasPx = newH;
                    _selectedSlot.UpdateActualRenderRect(canvasW, canvasH);
                    _hostForm.UpdateVideoViewportLayout(_hostForm.AttachedVideoEngine);
                    _hostForm.RaiseOverlayInteractionUpdated();
                    return;
                }

                float stageW = _selectedSlot.Document != null ? Math.Max(1.0f, _selectedSlot.Document.StageBounds.Width) : (_selectedSlot.CustomBaseWidth > 0 ? _selectedSlot.CustomBaseWidth : 200.0f);
                float stageH = _selectedSlot.Document != null ? Math.Max(1.0f, _selectedSlot.Document.StageBounds.Height) : (_selectedSlot.CustomBaseHeight > 0 ? _selectedSlot.CustomBaseHeight : 100.0f);

                float anchorX;
                float anchorY;
                float rawW;
                float rawH;

                switch (_activeResizeCorner)
                {
                    case OverlayResizeCorner.TopLeft:
                        anchorX = _dragStartRenderRect.Right;
                        anchorY = _dragStartRenderRect.Bottom;
                        rawW = Math.Max(1.0f, anchorX - canvasPt.X);
                        rawH = Math.Max(1.0f, anchorY - canvasPt.Y);
                        break;
                    case OverlayResizeCorner.TopRight:
                        anchorX = _dragStartRenderRect.Left;
                        anchorY = _dragStartRenderRect.Bottom;
                        rawW = Math.Max(1.0f, canvasPt.X - anchorX);
                        rawH = Math.Max(1.0f, anchorY - canvasPt.Y);
                        break;
                    case OverlayResizeCorner.BottomLeft:
                        anchorX = _dragStartRenderRect.Right;
                        anchorY = _dragStartRenderRect.Top;
                        rawW = Math.Max(1.0f, anchorX - canvasPt.X);
                        rawH = Math.Max(1.0f, canvasPt.Y - anchorY);
                        break;
                    case OverlayResizeCorner.BottomRight:
                    default:
                        anchorX = _dragStartRenderRect.Left;
                        anchorY = _dragStartRenderRect.Top;
                        rawW = Math.Max(1.0f, canvasPt.X - anchorX);
                        rawH = Math.Max(1.0f, canvasPt.Y - anchorY);
                        break;
                }

                // Project onto stage diagonal so aspect ratio is strictly preserved and initial scale has zero jump
                float diagSq = stageW * stageW + stageH * stageH;
                float rawScalePct = ((rawW * stageW + rawH * stageH) / Math.Max(1.0f, diagSq)) * 100.0f;
                float clampedScalePct = SwfOverlaySlot.ValidateScalePercent((float)Math.Round(rawScalePct, 1));

                float newDrawW = stageW * (clampedScalePct / 100.0f);
                float newDrawH = stageH * (clampedScalePct / 100.0f);

                float newX;
                float newY;
                switch (_activeResizeCorner)
                {
                    case OverlayResizeCorner.TopLeft:
                        newX = anchorX - newDrawW;
                        newY = anchorY - newDrawH;
                        break;
                    case OverlayResizeCorner.TopRight:
                        newX = anchorX;
                        newY = anchorY - newDrawH;
                        break;
                    case OverlayResizeCorner.BottomLeft:
                        newX = anchorX - newDrawW;
                        newY = anchorY;
                        break;
                    case OverlayResizeCorner.BottomRight:
                    default:
                        newX = anchorX;
                        newY = anchorY;
                        break;
                }

                _selectedSlot.SetCustomPositionAndScale(
                    (int)Math.Round(newX),
                    (int)Math.Round(newY),
                    clampedScalePct,
                    canvasW,
                    canvasH);
                _hostForm.RaiseOverlayInteractionUpdated();
            }
        }

        public void HandleCanvasMouseUp(PointF canvasPt)
        {
            if (!_layoutEditMode || _hostForm == null) return;

            // If user clicked and released without dragging at a point where multiple overlays overlap,
            // cycle selection to the next overlapping overlay!
            if (_activeDragAction == DragAction.MoveOverlay && !_didMoveDuringDrag && !_slotNewlySelectedOnMouseDown)
            {
                var hits = GetOverlappingSlotsAtCanvasPoint(canvasPt);
                if (hits.Count > 1 && _selectedSlot != null)
                {
                    int idx = hits.IndexOf(_selectedSlot);
                    int nextIdx = (idx + 1) % hits.Count;
                    _selectedSlot = hits[nextIdx];
                    _hostForm.RaiseOverlayInteractionUpdated();
                }
            }

            _activeDragAction = DragAction.None;
            _activeResizeCorner = OverlayResizeCorner.None;
            _activeGuides.Clear();
        }

        public void UpdateTargetBounds(Rectangle screenBounds)
        {
            if (screenBounds.Width <= 0 || screenBounds.Height <= 0) return;
            if (Bounds != screenBounds)
            {
                Bounds = screenBounds;
            }
            EnsureSurfaceAllocated(screenBounds.Width, screenBounds.Height);
        }

        private void EnsureSurfaceAllocated(int width, int height)
        {
            if (_surfaceWidth == width && _surfaceHeight == height && _managedCanvas != null && _dibBitmap != IntPtr.Zero)
            {
                return;
            }

            ReleaseNativeSurface();

            _surfaceWidth = width;
            _surfaceHeight = height;

            _managedCanvas = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            _managedGraphics = Graphics.FromImage(_managedCanvas);
            _managedGraphics.SmoothingMode = SmoothingMode.AntiAlias;
            _managedGraphics.InterpolationMode = InterpolationMode.Bilinear;
            _managedGraphics.CompositingMode = CompositingMode.SourceOver;

            IntPtr screenDc = GetDC(IntPtr.Zero);
            try
            {
                _memDc = CreateCompatibleDC(screenDc);
                var bmi = new BITMAPINFO();
                bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = width;
                bmi.bmiHeader.biHeight = -height; // Top-down DIB
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = 0; // BI_RGB

                _dibBitmap = CreateDIBSection(_memDc, ref bmi, 0, out _dibBits, IntPtr.Zero, 0);
                _oldBitmap = SelectObject(_memDc, _dibBitmap);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private bool _wasCompositorIdleLastFrame = false;

        private void RenderCompositeFrame()
        {
            if (!Visible || _hostForm == null || !_hostForm.Visible || _surfaceWidth <= 0 || _surfaceHeight <= 0)
            {
                return;
            }

            // Idle throttle: if in Clean Broadcast Mode, no SWF loaded/enabled, and badge is not showing, skip blitting
            if (!_layoutEditMode)
            {
                bool hasActiveSwf = (_logoSlot != null && _logoSlot.Enabled && _logoSlot.IsLoaded)
                    || (_tickerSlot != null && _tickerSlot.Enabled && _tickerSlot.IsLoaded)
                    || (_graphicSlot != null && _graphicSlot.Enabled && _graphicSlot.IsLoaded);
                bool hasActiveBadge = _nowPlayingSlot != null && _nowPlayingSlot.Enabled && DateTime.UtcNow < _nowPlayingVisibleUntilUtc.AddSeconds(1.0);

                if (!hasActiveSwf && !hasActiveBadge)
                {
                    if (_wasCompositorIdleLastFrame)
                    {
                        return;
                    }
                    _wasCompositorIdleLastFrame = true;
                }
                else
                {
                    _wasCompositorIdleLastFrame = false;
                }
            }
            else
            {
                _wasCompositorIdleLastFrame = false;
            }

            if (_managedCanvas == null || _dibBitmap == IntPtr.Zero || _dibBits == IntPtr.Zero)
            {
                EnsureSurfaceAllocated(Width, Height);
                if (_managedCanvas == null) return;
            }

            try
            {
                // 1. Clear 32-bit ARGB canvas:
                //    - Clean Broadcast Output Mode: alpha=0 (100% transparent & click-through)
                //    - Layout Edit Mode: alpha=1 (visually 99.6% transparent, enables full-canvas Win32 mouse hit-testing)
                _managedGraphics.ResetTransform();
                _managedGraphics.Clear(_layoutEditMode ? Color.FromArgb(1, 0, 0, 0) : Color.FromArgb(0, 0, 0, 0));

                // 2. Consistent scaling transform: map logical canvas (1920x1080) to physical surface
                int canvasW = Math.Max(1, _hostForm.CanvasWidth);
                int canvasH = Math.Max(1, _hostForm.CanvasHeight);
                float scale = Math.Min((float)_surfaceWidth / canvasW, (float)_surfaceHeight / canvasH);
                int surfaceCanvasW = (int)Math.Round(canvasW * scale);
                int surfaceCanvasH = (int)Math.Round(canvasH * scale);
                float offsetX = (_surfaceWidth - surfaceCanvasW) / 2.0f;
                float offsetY = (_surfaceHeight - surfaceCanvasH) / 2.0f;

                _managedGraphics.TranslateTransform(offsetX, offsetY);
                _managedGraphics.ScaleTransform(scale, scale);

                // 3. Render active SWF overlays directly inside the main broadcast container:
                //    Ticker is anchored to the bottom at full container width and locked height above the video.
                Rectangle tickerRegion = _hostForm.TickerRegionCanvasRect;
                RectangleF? tickerClip = (tickerRegion.Width > 0 && tickerRegion.Height > 0)
                    ? (RectangleF?)new RectangleF(0, tickerRegion.Y, canvasW, tickerRegion.Height)
                    : null;

                bool suppressTickerAndGraphic = _hostForm != null && _hostForm.IsAdBreakActive && !_layoutEditMode;
                if (!suppressTickerAndGraphic)
                {
                    _graphicSlot.AdvanceAndRender(_managedGraphics, canvasW, canvasH, null);
                    _tickerSlot.AdvanceAndRender(_managedGraphics, canvasW, canvasH, tickerClip);
                }
                _logoSlot.AdvanceAndRender(_managedGraphics, canvasW, canvasH, null);

                // 3b. Render Now Playing overlay badge
                RenderNowPlayingOverlay(_managedGraphics, canvasW, canvasH);

                // 4. In Layout Edit Mode ONLY, draw selection outline and 4 corner resize handles for Logo/Graphic
                if (_layoutEditMode)
                {
                    DrawLayoutEditorChrome(_managedGraphics, canvasW, canvasH);
                }

                // 6. Copy pre-multiplied 32-bit ARGB pixels to persistent DIB section without allocating any GDI handles
                var rect = new Rectangle(0, 0, _surfaceWidth, _surfaceHeight);
                BitmapData bmpData = _managedCanvas.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    uint byteCount = (uint)(Math.Abs(bmpData.Stride) * _surfaceHeight);
                    CopyMemory(_dibBits, bmpData.Scan0, byteCount);
                }
                finally
                {
                    _managedCanvas.UnlockBits(bmpData);
                }

                // 7. Push per-pixel alpha surface to Windows compositor via UpdateLayeredWindow
                IntPtr screenDc = GetDC(IntPtr.Zero);
                try
                {
                    var dstPt = new POINT { x = Left, y = Top };
                    var size = new SIZE { cx = _surfaceWidth, cy = _surfaceHeight };
                    var srcPt = new POINT { x = 0, y = 0 };
                    var blend = new BLENDFUNCTION
                    {
                        BlendOp = AC_SRC_OVER,
                        BlendFlags = 0,
                        SourceConstantAlpha = 255,
                        AlphaFormat = AC_SRC_ALPHA
                    };

                    UpdateLayeredWindow(Handle, screenDc, ref dstPt, ref size, _memDc, ref srcPt, 0, ref blend, ULW_ALPHA);
                }
                finally
                {
                    ReleaseDC(IntPtr.Zero, screenDc);
                }

                TotalFramesComposited++;
                _framesRenderedInWindow++;
                DateTime now = DateTime.UtcNow;
                double elapsedSec = (now - _lastFpsSampleTime).TotalSeconds;
                if (elapsedSec >= 1.0)
                {
                    MeasuredFps = (float)(_framesRenderedInWindow / elapsedSec);
                    _framesRenderedInWindow = 0;
                    _lastFpsSampleTime = now;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("COMPOSITOR", "Error during SWF overlay frame composition.", ex);
            }
        }

        private void DrawLayoutEditorChrome(Graphics g, int canvasW, int canvasH)
        {
            // Draw snapping alignment guides (thin, bright, professional guides)
            if (_activeGuides.Count > 0)
            {
                using (var guidePen = new Pen(Color.FromArgb(240, 0, 240, 255), 1.5f))
                {
                    guidePen.DashStyle = DashStyle.Dash;
                    foreach (var guide in _activeGuides)
                    {
                        if (guide.IsVertical)
                        {
                            g.DrawLine(guidePen, guide.Coordinate, 0, guide.Coordinate, canvasH);
                        }
                        else
                        {
                            g.DrawLine(guidePen, 0, guide.Coordinate, canvasW, guide.Coordinate);
                        }
                    }
                }
            }

            // Draw subtle dotted outlines for unselected overlays
            SwfOverlaySlot[] slots = new[] { _graphicSlot, _tickerSlot, _logoSlot, _nowPlayingSlot };
            using (var unselectedPen = new Pen(Color.FromArgb(140, 160, 200, 240), 1.5f))
            {
                unselectedPen.DashStyle = DashStyle.Dot;
                foreach (var s in slots)
                {
                    if (s == null || !s.Enabled || !s.IsLoaded || s == _selectedSlot) continue;
                    RectangleF r = s.ActualRenderRect;
                    if (r.Width > 0 && r.Height > 0)
                    {
                        g.DrawRectangle(unselectedPen, r.X, r.Y, r.Width, r.Height);
                    }
                }
            }

            if (_selectedSlot == null || !_selectedSlot.Enabled || !_selectedSlot.IsLoaded)
                return;

            RectangleF sel = _selectedSlot.ActualRenderRect;
            if (sel.Width <= 0 || sel.Height <= 0) return;

            using (var shadowPen = new Pen(Color.FromArgb(220, 0, 0, 0), 4.0f))
            using (var selPen = new Pen(Color.FromArgb(255, 0, 230, 255), 2.5f))
            using (var handleFill = new SolidBrush(Color.FromArgb(255, 0, 230, 255)))
            using (var handleBorder = new Pen(Color.FromArgb(255, 10, 15, 25), 2.0f))
            using (var badgeBg = new SolidBrush(Color.FromArgb(230, 8, 24, 38)))
            using (var badgeBorder = new Pen(Color.FromArgb(255, 0, 230, 255), 1.5f))
            using (var badgeFg = new SolidBrush(Color.White))
            {
                if (_selectedSlot.IsTickerSlot)
                {
                    // Ticker: Full-width bottom outline and top vertical-resize handles
                    g.DrawRectangle(shadowPen, 0, sel.Y, canvasW, sel.Height);
                    g.DrawRectangle(selPen, 0, sel.Y, canvasW, sel.Height);

                    const float hs = 14.0f;
                    PointF[] topHandles = new[]
                    {
                        new PointF(24.0f, sel.Top),
                        new PointF(canvasW / 2.0f, sel.Top),
                        new PointF(canvasW - 24.0f, sel.Top)
                    };
                    foreach (var pt in topHandles)
                    {
                        var hr = new RectangleF(pt.X - hs / 2.0f, pt.Y - hs / 2.0f, hs, hs);
                        g.FillRectangle(handleFill, hr);
                        g.DrawRectangle(handleBorder, hr.X, hr.Y, hr.Width, hr.Height);
                    }

                    string info = string.Format("[Ticker] Height: {0} px | Drag Top Edge to Resize (Full-Width Bottom Overlay)",
                        _selectedSlot.TickerHeightCanvasPx);

                    float bx = Math.Max(8.0f, Math.Min(canvasW - 530.0f, 24.0f));
                    float by = sel.Y >= 36.0f ? sel.Y - 32.0f : Math.Min(canvasH - 32.0f, sel.Bottom + 6.0f);
                    var badgeRect = new RectangleF(bx, by, 520.0f, 26.0f);
                    g.FillRectangle(badgeBg, badgeRect);
                    g.DrawRectangle(badgeBorder, badgeRect.X, badgeRect.Y, badgeRect.Width, badgeRect.Height);
                    g.DrawString(info, _editorBadgeFont, badgeFg, badgeRect.X + 8.0f, badgeRect.Y + 3.0f);
                }
                else
                {
                    // Logo or Graphic: 4 corner handles
                    g.DrawRectangle(shadowPen, sel.X, sel.Y, sel.Width, sel.Height);
                    g.DrawRectangle(selPen, sel.X, sel.Y, sel.Width, sel.Height);

                    const float hs = 14.0f;
                    OverlayResizeCorner[] corners = new[]
                    {
                        OverlayResizeCorner.TopLeft,
                        OverlayResizeCorner.TopRight,
                        OverlayResizeCorner.BottomLeft,
                        OverlayResizeCorner.BottomRight
                    };
                    foreach (var c in corners)
                    {
                        PointF pt = GetCornerHandleCanvasCenter(sel, c);
                        var hr = new RectangleF(pt.X - hs / 2.0f, pt.Y - hs / 2.0f, hs, hs);
                        g.FillRectangle(handleFill, hr);
                        g.DrawRectangle(handleBorder, hr.X, hr.Y, hr.Width, hr.Height);
                    }

                    string info = string.Format("[{0}] X: {1} px, Y: {2} px | Scale: {3:F1}% ({4:F0}x{5:F0} px)",
                        _selectedSlot.SlotName,
                        _selectedSlot.CustomX,
                        _selectedSlot.CustomY,
                        _selectedSlot.ScalePercent,
                        sel.Width,
                        sel.Height);

                    float bx = Math.Max(8.0f, Math.Min(canvasW - 440.0f, sel.X));
                    float by = sel.Y >= 36.0f ? sel.Y - 32.0f : Math.Min(canvasH - 32.0f, sel.Bottom + 6.0f);
                    var badgeRect = new RectangleF(bx, by, 430.0f, 26.0f);
                    g.FillRectangle(badgeBg, badgeRect);
                    g.DrawRectangle(badgeBorder, badgeRect.X, badgeRect.Y, badgeRect.Width, badgeRect.Height);
                    g.DrawString(info, _editorBadgeFont, badgeFg, badgeRect.X + 8.0f, badgeRect.Y + 3.0f);
                }
            }
        }

        private void RenderNowPlayingOverlay(Graphics g, int canvasW, int canvasH)
        {
            if (_nowPlayingSlot == null) return;

            bool isVisible = false;
            float alpha = 1.0f;
            DateTime now = DateTime.UtcNow;

            if (_layoutEditMode)
            {
                // In Layout Edit Mode, always visible so user can position and align it
                isVisible = true;
                alpha = 1.0f;
            }
            else if (NowPlayingEnabled && _nowPlayingSlot.Enabled &&
                     _hostForm != null && !_hostForm.IsAdBreakActive &&
                     _hostForm.AttachedVideoEngine != null && _hostForm.AttachedVideoEngine.IsPlaying)
            {
                if (now < _nowPlayingVisibleUntilUtc)
                {
                    isVisible = true;
                    double remainingSec = (_nowPlayingVisibleUntilUtc - now).TotalSeconds;
                    int totalDur = Math.Max(1, Math.Min(10, NowPlayingDurationSeconds));
                    double elapsedSec = totalDur - remainingSec;

                    if (elapsedSec < 0.4)
                    {
                        alpha = (float)Math.Max(0.0, Math.Min(1.0, elapsedSec / 0.4));
                    }
                    else if (remainingSec < 0.5)
                    {
                        alpha = (float)Math.Max(0.0, Math.Min(1.0, remainingSec / 0.5));
                    }
                    else
                    {
                        alpha = 1.0f;
                    }
                }
                else
                {
                    double minutesSince = (now - _lastNowPlayingTriggerUtc).TotalMinutes;
                    if (minutesSince >= Math.Max(1, NowPlayingIntervalMinutes))
                    {
                        TriggerNowPlayingDisplay();
                        isVisible = true;
                        alpha = 0.1f;
                    }
                }
            }

            if (!isVisible) return;

            string curVideo = _hostForm != null && _hostForm.AttachedVideoEngine != null
                ? _hostForm.AttachedVideoEngine.CurrentFilePath
                : null;

            DrawNowPlayingBadge(g, canvasW, canvasH, _nowPlayingSlot, curVideo, alpha);
        }

        private void DrawNowPlayingBadge(Graphics g, int canvasW, int canvasH, SwfOverlaySlot slot, string curVideo, float alpha)
        {
            slot.UpdateActualRenderRect(canvasW, canvasH);
            RectangleF r = slot.ActualRenderRect;
            if (r.Width < 20 || r.Height < 15) return;

            int bgAlpha = Math.Max(0, Math.Min(255, (int)Math.Round(185 * alpha)));
            int borderAlpha = Math.Max(0, Math.Min(255, (int)Math.Round(215 * alpha)));
            int textAlpha = Math.Max(0, Math.Min(255, (int)Math.Round(255 * alpha)));
            int shadowAlpha = Math.Max(0, Math.Min(255, (int)Math.Round(210 * alpha)));

            if (bgAlpha <= 0) return;

            bool isUpNext = !string.IsNullOrEmpty(_customBadgeTag) && _customBadgeTag.Contains("UP NEXT");
            string headerText = !string.IsNullOrEmpty(_customBadgeTag) ? _customBadgeTag : "► NOW PLAYING";
            string rawName = !string.IsNullOrEmpty(_customBadgeText)
                ? _customBadgeText
                : (!string.IsNullOrEmpty(curVideo) ? Path.GetFileNameWithoutExtension(curVideo) : "Sample Media Track");

            // User-configured percentage of file name to show (10% to 100%)
            string title = rawName;
            int textPct = Math.Max(10, Math.Min(100, NowPlayingTextPercent));
            if (textPct < 100 && rawName.Length > 0)
            {
                int charCount = Math.Max(1, (int)Math.Round(rawName.Length * (textPct / 100.0f)));
                if (charCount < rawName.Length)
                {
                    title = rawName.Substring(0, charCount).TrimEnd() + "...";
                }
            }

            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                float cornerRadius = Math.Min(12.0f, r.Height * 0.18f);
                Color borderColor = isUpNext
                    ? Color.FromArgb(borderAlpha, 255, 195, 30)
                    : Color.FromArgb(borderAlpha, 0, 210, 255);

                using (var path = GetRoundedRectanglePath(r, cornerRadius))
                using (var bgBrush = new SolidBrush(Color.FromArgb(bgAlpha, 14, 20, 32)))
                using (var borderPen = new Pen(borderColor, Math.Max(1.2f, 1.5f * (r.Height / 70.0f))))
                {
                    g.FillPath(bgBrush, path);
                    g.DrawPath(borderPen, path);
                }

                // Left vertical neon accent bar
                float accentW = Math.Max(4.0f, 6.0f * (r.Width / 420.0f));
                var accentRect = new RectangleF(r.X + 3.0f, r.Y + 4.0f, accentW, r.Height - 8.0f);
                Color accentTop = isUpNext ? Color.FromArgb(textAlpha, 255, 210, 30) : Color.FromArgb(textAlpha, 0, 225, 255);
                Color accentBottom = isUpNext ? Color.FromArgb(textAlpha, 255, 110, 20) : Color.FromArgb(textAlpha, 130, 80, 255);
                using (var accentBrush = new LinearGradientBrush(accentRect, accentTop, accentBottom, LinearGradientMode.Vertical))
                {
                    g.FillRectangle(accentBrush, accentRect);
                }

                // Text fonts scaled to badge height
                float headerFontSize = Math.Max(7.5f, 9.5f * (r.Height / 70.0f));
                float titleFontSize = Math.Max(10.0f, 13.5f * (r.Height / 70.0f));
                Color headerColor = isUpNext ? Color.FromArgb(textAlpha, 255, 215, 50) : Color.FromArgb(textAlpha, 0, 235, 255);

                using (var headerFont = new Font("Segoe UI", headerFontSize, FontStyle.Bold))
                using (var titleFont = new Font("Segoe UI", titleFontSize, FontStyle.Bold))
                using (var headerBrush = new SolidBrush(headerColor))
                using (var titleBrush = new SolidBrush(Color.FromArgb(textAlpha, 255, 255, 255)))
                using (var shadowBrush = new SolidBrush(Color.FromArgb(shadowAlpha, 0, 0, 0)))
                {
                    float textLeft = r.X + accentW + 10.0f;
                    float textW = Math.Max(10.0f, r.Right - textLeft - 8.0f);

                    // Header
                    float headerY = r.Y + Math.Max(4.0f, 8.0f * (r.Height / 70.0f));
                    g.DrawString(headerText, headerFont, shadowBrush, textLeft + 1.0f, headerY + 1.0f);
                    g.DrawString(headerText, headerFont, headerBrush, textLeft, headerY);
                    // Title
                    float titleY = r.Y + Math.Max(18.0f, 28.0f * (r.Height / 70.0f));
                    float titleH = Math.Max(14.0f, r.Height - (titleY - r.Y) - 4.0f);
                    var titleRect = new RectangleF(textLeft, titleY, textW, titleH);

                    using (var sf = new StringFormat
                    {
                        Trimming = StringTrimming.EllipsisCharacter,
                        FormatFlags = StringFormatFlags.NoWrap,
                        LineAlignment = StringAlignment.Center,
                        Alignment = StringAlignment.Near
                    })
                    {
                        var shadowRect = titleRect;
                        shadowRect.Offset(1.2f, 1.2f);
                        g.DrawString(title, titleFont, shadowBrush, shadowRect, sf);
                        g.DrawString(title, titleFont, titleBrush, titleRect, sf);
                    }
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        private static GraphicsPath GetRoundedRectanglePath(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2.0f;
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;

            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void ReleaseNativeSurface()
        {
            if (_managedGraphics != null)
            {
                _managedGraphics.Dispose();
                _managedGraphics = null;
            }
            if (_managedCanvas != null)
            {
                _managedCanvas.Dispose();
                _managedCanvas = null;
            }
            if (_memDc != IntPtr.Zero)
            {
                if (_oldBitmap != IntPtr.Zero)
                {
                    SelectObject(_memDc, _oldBitmap);
                    _oldBitmap = IntPtr.Zero;
                }
                if (_dibBitmap != IntPtr.Zero)
                {
                    DeleteObject(_dibBitmap);
                    _dibBitmap = IntPtr.Zero;
                }
                DeleteDC(_memDc);
                _memDc = IntPtr.Zero;
            }
            _dibBits = IntPtr.Zero;
        }


        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_renderTimer != null)
                {
                    _renderTimer.Stop();
                    _renderTimer.Dispose();
                }
                if (_editorBadgeFont != null) _editorBadgeFont.Dispose();
                if (_editorRegionFont != null) _editorRegionFont.Dispose();
            }
            ReleaseNativeSurface();
            base.Dispose(disposing);
        }
    }
}
