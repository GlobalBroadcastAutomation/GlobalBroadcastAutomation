using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace GlobalBroadcastAutomation.Phase0
{
    public class LibVlcVideoEngine : IDisposable
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr libvlc_new(int argc, IntPtr[] argv);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_release(IntPtr instance);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr libvlc_media_new_path(IntPtr instance, IntPtr pathUtf8);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_add_option(IntPtr media, IntPtr optionsUtf8);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_release(IntPtr media);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr libvlc_media_player_new(IntPtr instance);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_player_release(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_player_set_media(IntPtr player, IntPtr media);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_player_set_hwnd(IntPtr player, IntPtr drawable);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int libvlc_media_player_play(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_player_pause(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_player_set_pause(IntPtr player, int do_pause);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_player_stop(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int libvlc_media_player_get_state(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern long libvlc_media_player_get_time(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern long libvlc_media_player_get_length(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int libvlc_audio_set_volume(IntPtr player, int volume);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int libvlc_audio_get_volume(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_audio_set_mute(IntPtr player, int status);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int libvlc_audio_get_mute(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int libvlc_video_get_size(IntPtr player, uint num, out uint px, out uint py);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_video_set_aspect_ratio(IntPtr player, IntPtr psz_aspect);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_video_set_scale(IntPtr player, float f_factor);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int libvlc_video_take_snapshot(IntPtr player, uint num, IntPtr filepathUtf8, uint iWidth, uint iHeight);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int libvlc_media_player_is_playing(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern float libvlc_media_player_get_position(IntPtr player);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_player_set_position(IntPtr player, float pos);

        [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void libvlc_media_player_set_time(IntPtr player, long time);

        private IntPtr _instance;
        private IntPtr _player;
        private IntPtr _currentMedia;
        private string _currentFilePath;
        private bool _isInitialized;
        private string _lastAppliedAspectRatio;
        private int _sourceWidth;
        private int _sourceHeight;
        private DateTime _lastMediaEndedUtc = DateTime.MinValue;

        public event EventHandler MediaEnded;

        public bool IsInitialized { get { return _isInitialized; } }
        public string CurrentFilePath { get { return _currentFilePath; } }
        public string VlcDirectory { get; private set; }
        public int SourceVideoWidth { get { return _sourceWidth; } }
        public int SourceVideoHeight { get { return _sourceHeight; } }

        public bool Initialize(IntPtr renderHwnd)
        {
            try
            {
                string[] candidateDirs = new[]
                {
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "libvlc"),
                    AppDomain.CurrentDomain.BaseDirectory,
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoLAN", "VLC"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoLAN", "VLC")
                };

                foreach (string dir in candidateDirs)
                {
                    if (File.Exists(Path.Combine(dir, "libvlc.dll")))
                    {
                        VlcDirectory = dir;
                        SetDllDirectory(dir);
                        break;
                    }
                }

                if (string.IsNullOrEmpty(VlcDirectory))
                {
                    Logger.Error("VIDEO-ENGINE", "libvlc.dll was not found in Program Files or application directory.");
                    return false;
                }

                string pluginsPath = Path.Combine(VlcDirectory, "plugins");
                Environment.SetEnvironmentVariable("VLC_PLUGIN_PATH", pluginsPath);

                string[] args = new[]
                {
                    "--no-video-title-show",
                    "--no-osd",
                    "--no-snapshot-preview",
                    "--no-sub-autodetect-file",
                    "--aout=directsound",
                    "--file-caching=200",
                    "--network-caching=1000",
                    "--no-audio-time-stretch",
                    "--clock-jitter=0",
                    "--clock-synchro=0",
                    "--quiet"
                };

                IntPtr[] argPtrs = new IntPtr[args.Length];
                for (int i = 0; i < args.Length; i++)
                {
                    argPtrs[i] = ToUtf8Ptr(args[i]);
                }

                try
                {
                    _instance = libvlc_new(argPtrs.Length, argPtrs);
                }
                finally
                {
                    for (int i = 0; i < argPtrs.Length; i++)
                    {
                        Marshal.FreeHGlobal(argPtrs[i]);
                    }
                }

                if (_instance == IntPtr.Zero)
                {
                    Logger.Error("VIDEO-ENGINE", "libvlc_new returned NULL.");
                    return false;
                }

                _player = libvlc_media_player_new(_instance);
                if (_player == IntPtr.Zero)
                {
                    Logger.Error("VIDEO-ENGINE", "libvlc_media_player_new returned NULL.");
                    return false;
                }

                if (renderHwnd != IntPtr.Zero)
                {
                    libvlc_media_player_set_hwnd(_player, renderHwnd);
                }

                _isInitialized = true;
                Logger.Info("VIDEO-ENGINE", "Initialized LibVLC successfully from: " + VlcDirectory);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error("VIDEO-ENGINE", "Failed to initialize LibVLC video engine.", ex);
                return false;
            }
        }

        public void SetOutputWindow(IntPtr hwnd)
        {
            if (_isInitialized && _player != IntPtr.Zero && hwnd != IntPtr.Zero)
            {
                libvlc_media_player_set_hwnd(_player, hwnd);
            }
        }

        public bool LoadAndPlay(string filePath, bool loopContinuously = true)
        {
            if (!_isInitialized || _player == IntPtr.Zero)
            {
                Logger.Warn("VIDEO-ENGINE", "Cannot play media because LibVLC is not initialized.");
                return false;
            }

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                Logger.Error("VIDEO-ENGINE", "Media file does not exist: " + filePath);
                return false;
            }

            IntPtr pathPtr = IntPtr.Zero;
            IntPtr repeatOptPtr = IntPtr.Zero;
            try
            {
                pathPtr = ToUtf8Ptr(filePath);
                IntPtr media = libvlc_media_new_path(_instance, pathPtr);
                if (media == IntPtr.Zero)
                {
                    Logger.Error("VIDEO-ENGINE", "libvlc_media_new_path failed for: " + filePath);
                    return false;
                }

                if (loopContinuously)
                {
                    repeatOptPtr = ToUtf8Ptr(":input-repeat=65535");
                    libvlc_media_add_option(media, repeatOptPtr);
                }

                if (_currentMedia != IntPtr.Zero)
                {
                    libvlc_media_release(_currentMedia);
                }

                _currentMedia = media;
                _currentFilePath = filePath;

                int parsedW, parsedH;
                if (VideoMetadataReader.TryGetVideoDimensions(filePath, out parsedW, out parsedH) && parsedW > 0 && parsedH > 0)
                {
                    _sourceWidth = parsedW;
                    _sourceHeight = parsedH;
                }
                else
                {
                    _sourceWidth = 0;
                    _sourceHeight = 0;
                }

                libvlc_media_player_set_media(_player, _currentMedia);
                int res = libvlc_media_player_play(_player);
                if (res != 0)
                {
                    Logger.Error("VIDEO-ENGINE", "libvlc_media_player_play returned error code: " + res);
                    return false;
                }

                _volumeNeedsSync = true;
                try { libvlc_audio_set_mute(_player, 0); } catch { }
                if (libvlc_audio_set_volume(_player, _currentVolume) == 0)
                {
                    _volumeNeedsSync = false;
                }

                // Rapid startup volume sync: retry every 25ms up to 500ms to catch the audio output as soon as it initializes
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    for (int i = 0; i < 20; i++)
                    {
                        if (_player == IntPtr.Zero || !_volumeNeedsSync) break;
                        try
                        {
                            libvlc_audio_set_mute(_player, 0);
                            if (libvlc_audio_set_volume(_player, _currentVolume) == 0)
                            {
                                _volumeNeedsSync = false;
                                break;
                            }
                        }
                        catch { }
                        Thread.Sleep(25);
                    }
                });

                Logger.Info("VIDEO-ENGINE", "Started continuous playback: " + filePath);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error("VIDEO-ENGINE", "Error starting playback for: " + filePath, ex);
                return false;
            }
            finally
            {
                if (pathPtr != IntPtr.Zero) Marshal.FreeHGlobal(pathPtr);
                if (repeatOptPtr != IntPtr.Zero) Marshal.FreeHGlobal(repeatOptPtr);
            }
        }

        public void TogglePause()
        {
            if (_isInitialized && _player != IntPtr.Zero)
            {
                libvlc_media_player_pause(_player);
                Logger.Info("VIDEO-ENGINE", "Toggled play/pause state.");
            }
        }

        public void Pause()
        {
            if (_isInitialized && _player != IntPtr.Zero)
            {
                try
                {
                    libvlc_media_player_set_pause(_player, 1);
                }
                catch
                {
                    if (IsPlaying) libvlc_media_player_pause(_player);
                }
                Logger.Info("VIDEO-ENGINE", "Paused playback.");
            }
        }

        public void Resume()
        {
            if (_isInitialized && _player != IntPtr.Zero)
            {
                try
                {
                    libvlc_media_player_set_pause(_player, 0);
                }
                catch
                {
                    if (!IsPlaying) libvlc_media_player_play(_player);
                }
                Logger.Info("VIDEO-ENGINE", "Resumed playback.");
            }
        }

        public bool IsPlaying
        {
            get
            {
                if (!_isInitialized || _player == IntPtr.Zero) return false;
                try { return libvlc_media_player_is_playing(_player) == 1; } catch { return false; }
            }
        }

        public long GetTimeMs()
        {
            if (!_isInitialized || _player == IntPtr.Zero) return 0;
            try { return Math.Max(0, libvlc_media_player_get_time(_player)); } catch { return 0; }
        }

        public long GetLengthMs()
        {
            if (!_isInitialized || _player == IntPtr.Zero) return 0;
            try { return Math.Max(0, libvlc_media_player_get_length(_player)); } catch { return 0; }
        }

        public float GetPosition()
        {
            if (!_isInitialized || _player == IntPtr.Zero) return 0.0f;
            try { return Math.Max(0.0f, Math.Min(1.0f, libvlc_media_player_get_position(_player))); } catch { return 0.0f; }
        }

        public void SetPosition(float positionFraction)
        {
            if (!_isInitialized || _player == IntPtr.Zero) return;
            try
            {
                float clamped = Math.Max(0.0f, Math.Min(1.0f, positionFraction));
                libvlc_media_player_set_position(_player, clamped);
            }
            catch (Exception ex)
            {
                Logger.Warn("VIDEO-ENGINE", "Error setting playback position: " + ex.Message);
            }
        }

        public void SetTimeMs(long timeMs)
        {
            if (!_isInitialized || _player == IntPtr.Zero) return;
            try
            {
                long clamped = Math.Max(0, timeMs);
                libvlc_media_player_set_time(_player, clamped);
            }
            catch (Exception ex)
            {
                Logger.Warn("VIDEO-ENGINE", "Error setting playback time: " + ex.Message);
            }
        }

        public void Stop()
        {
            if (_isInitialized && _player != IntPtr.Zero)
            {
                libvlc_media_player_stop(_player);
                _currentFilePath = null;
                Logger.Info("VIDEO-ENGINE", "Stopped playback.");
            }
        }

        private volatile bool _volumeNeedsSync = false;
        private int _currentVolume = 100;
        public int Volume
        {
            get { return _currentVolume; }
            set
            {
                _currentVolume = Math.Max(0, Math.Min(100, value));
                SetVolume(_currentVolume);
            }
        }

        public void SetVolume(int volume)
        {
            _currentVolume = Math.Max(0, Math.Min(100, volume));
            if (_isInitialized && _player != IntPtr.Zero)
            {
                try
                {
                    if (_currentVolume > 0)
                    {
                        libvlc_audio_set_mute(_player, 0);
                    }
                    int res = libvlc_audio_set_volume(_player, _currentVolume);
                    _volumeNeedsSync = (res != 0 && _currentVolume > 0);
                }
                catch { }
            }
        }

        public void Mute()
        {
            if (_isInitialized && _player != IntPtr.Zero)
            {
                try
                {
                    _volumeNeedsSync = false;
                    libvlc_audio_set_volume(_player, 0);
                    libvlc_audio_set_mute(_player, 1);
                }
                catch { }
            }
        }

        public void Unmute()
        {
            if (_isInitialized && _player != IntPtr.Zero)
            {
                try
                {
                    libvlc_audio_set_mute(_player, 0);
                    int res = libvlc_audio_set_volume(_player, _currentVolume);
                    _volumeNeedsSync = (res != 0 && _currentVolume > 0);
                }
                catch { }
            }
        }

        public bool TryGetVideoDimensions(out int width, out int height)
        {
            if (_isInitialized && _player != IntPtr.Zero)
            {
                try
                {
                    uint px = 0;
                    uint py = 0;
                    if (libvlc_video_get_size(_player, 0, out px, out py) == 0 && px > 0 && py > 0 && px <= 16384 && py <= 16384)
                    {
                        // Check if metadata reader detected rotation where display orientation is portrait
                        if (_sourceWidth > 0 && _sourceHeight > 0 && _sourceWidth < _sourceHeight && px > py)
                        {
                            _sourceWidth = (int)py;
                            _sourceHeight = (int)px;
                        }
                        else
                        {
                            _sourceWidth = (int)px;
                            _sourceHeight = (int)py;
                        }
                    }
                }
                catch { }
            }

            width = _sourceWidth;
            height = _sourceHeight;
            return width > 0 && height > 0;
        }

        public void SetDisplayAspectRatio(string aspectRatio, bool forceApply = false)
        {
            if (!_isInitialized || _player == IntPtr.Zero) return;
            string normalized = string.IsNullOrEmpty(aspectRatio) ? null : aspectRatio.Trim();
            if (!forceApply && string.Equals(_lastAppliedAspectRatio, normalized, StringComparison.Ordinal)) return;

            IntPtr ptr = IntPtr.Zero;
            try
            {
                libvlc_video_set_scale(_player, 0.0f);
                if (!string.IsNullOrEmpty(normalized))
                {
                    ptr = ToUtf8Ptr(normalized);
                }
                libvlc_video_set_aspect_ratio(_player, ptr);
                _lastAppliedAspectRatio = normalized;
            }
            catch (Exception ex)
            {
                Logger.Warn("VIDEO-ENGINE", "Failed to apply video aspect ratio '" + (normalized ?? "Auto") + "': " + ex.Message);
            }
            finally
            {
                if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr);
            }
        }

        public bool TakeSnapshot(string filePath, int width, int height)
        {
            if (!_isInitialized || _player == IntPtr.Zero || string.IsNullOrEmpty(filePath)) return false;
            IntPtr ptr = IntPtr.Zero;
            try
            {
                ptr = ToUtf8Ptr(filePath);
                return libvlc_video_take_snapshot(_player, 0, ptr, (uint)Math.Max(0, width), (uint)Math.Max(0, height)) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr);
            }
        }

        /// <summary>
        /// Checks playback state; if media ended or encountered a transient EOF, restarts seamlessly.
        /// Returns human-readable playback status + time string.
        /// </summary>
        public string CheckWatchdogAndGetStatus()
        {
            if (!_isInitialized || _player == IntPtr.Zero)
                return "Engine Offline";

            try
            {
                int w, h;
                TryGetVideoDimensions(out w, out h);

                int state = libvlc_media_player_get_state(_player);
                if (_volumeNeedsSync && _player != IntPtr.Zero && (state == 2 || state == 3 || state == 4))
                {
                    try
                    {
                        libvlc_audio_set_mute(_player, 0);
                        if (libvlc_audio_set_volume(_player, _currentVolume) == 0)
                        {
                            _volumeNeedsSync = false;
                        }
                    }
                    catch { }
                }
                // 6 = Ended, 7 = Error
                if (state == 6 || state == 7)
                {
                    if ((DateTime.UtcNow - _lastMediaEndedUtc).TotalMilliseconds > 600)
                    {
                        _lastMediaEndedUtc = DateTime.UtcNow;
                        var handler = MediaEnded;
                        if (handler != null)
                        {
                            try { handler(this, EventArgs.Empty); } catch { }
                        }
                        else if (!string.IsNullOrEmpty(_currentFilePath))
                        {
                            Logger.Info("VIDEO-ENGINE", "Media reached EOF; looping seamlessly.");
                            LoadAndPlay(_currentFilePath, true);
                            if (!string.IsNullOrEmpty(_lastAppliedAspectRatio))
                            {
                                SetDisplayAspectRatio(_lastAppliedAspectRatio, true);
                            }
                        }
                    }
                }

                long timeMs = libvlc_media_player_get_time(_player);
                long lenMs = libvlc_media_player_get_length(_player);
                TimeSpan cur = TimeSpan.FromMilliseconds(Math.Max(0, timeMs));
                TimeSpan tot = TimeSpan.FromMilliseconds(Math.Max(0, lenMs));

                string stateStr;
                switch (state)
                {
                    case 1: stateStr = "OPENING"; break;
                    case 2: stateStr = "BUFFERING"; break;
                    case 3: stateStr = "ON AIR (PLAYING)"; break;
                    case 4: stateStr = "PAUSED"; break;
                    case 5: stateStr = "STOPPED"; break;
                    case 6: stateStr = "LOOPING"; break;
                    case 7: stateStr = "ERROR"; break;
                    default: stateStr = "IDLE"; break;
                }

                return string.Format("{0} | {1:mm\\:ss} / {2:mm\\:ss}", stateStr, cur, tot);
            }
            catch
            {
                return "STATUS UNKNOWN";
            }
        }

        private static IntPtr ToUtf8Ptr(string str)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(str + "\0");
            IntPtr ptr = Marshal.AllocHGlobal(bytes.Length);
            Marshal.Copy(bytes, 0, ptr, bytes.Length);
            return ptr;
        }

        public void Dispose()
        {
            try
            {
                if (_player != IntPtr.Zero)
                {
                    libvlc_media_player_stop(_player);
                    libvlc_media_player_release(_player);
                    _player = IntPtr.Zero;
                }
                if (_currentMedia != IntPtr.Zero)
                {
                    libvlc_media_release(_currentMedia);
                    _currentMedia = IntPtr.Zero;
                }
                if (_instance != IntPtr.Zero)
                {
                    libvlc_release(_instance);
                    _instance = IntPtr.Zero;
                }
            }
            catch
            {
            }
            _isInitialized = false;
        }
    }

    /// <summary>
    /// Fast header parser for MP4/MOV container files to immediately discover dimensions
    /// and display rotation metadata without waiting for the video decoder.
    /// </summary>
    public static class VideoMetadataReader
    {
        public static bool TryGetVideoDimensions(string filePath, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;

            string ext = Path.GetExtension(filePath);
            if (string.Equals(ext, ".mp4", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ext, ".mov", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ext, ".m4v", StringComparison.OrdinalIgnoreCase))
            {
                return TryParseMp4Dimensions(filePath, out width, out height);
            }
            return false;
        }

        private static bool TryParseMp4Dimensions(string filePath, out int width, out int height)
        {
            width = 0;
            height = 0;
            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var br = new BinaryReader(fs))
                {
                    return ScanMp4Boxes(br, fs.Length, out width, out height);
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool ScanMp4Boxes(BinaryReader br, long endPos, out int width, out int height)
        {
            width = 0;
            height = 0;
            while (br.BaseStream.Position < endPos - 8)
            {
                long pos = br.BaseStream.Position;
                byte[] sizeBytes = br.ReadBytes(4);
                if (sizeBytes.Length < 4) break;
                uint size = (uint)((sizeBytes[0] << 24) | (sizeBytes[1] << 16) | (sizeBytes[2] << 8) | sizeBytes[3]);
                byte[] typeBytes = br.ReadBytes(4);
                if (typeBytes.Length < 4) break;
                string type = System.Text.Encoding.ASCII.GetString(typeBytes);

                long boxEnd;
                if (size == 1)
                {
                    boxEnd = pos + (long)ReadUInt64BE(br);
                }
                else if (size == 0)
                {
                    boxEnd = endPos;
                }
                else
                {
                    boxEnd = pos + size;
                }

                if (boxEnd <= pos || boxEnd > endPos) break;

                if (type == "moov" || type == "trak")
                {
                    if (ScanMp4Boxes(br, boxEnd, out width, out height)) return true;
                }
                else if (type == "tkhd")
                {
                    byte version = br.ReadByte();
                    br.ReadBytes(3); // flags
                    if (version == 1)
                        br.ReadBytes(32); // 8(creation)+8(modification)+4(id)+4(reserved)+8(duration)
                    else
                        br.ReadBytes(20); // 4(creation)+4(modification)+4(id)+4(reserved)+4(duration)

                    br.ReadBytes(8); // reserved
                    br.ReadBytes(8); // layer(2), alt(2), vol(2), res(2)

                    // Matrix structure (36 bytes: 9 x int32)
                    int a = ReadInt32BE(br);
                    int b = ReadInt32BE(br);
                    br.ReadBytes(4);
                    int c = ReadInt32BE(br);
                    int d = ReadInt32BE(br);
                    br.ReadBytes(4);
                    br.ReadBytes(12);

                    uint wRaw = ReadUInt32BE(br) >> 16;
                    uint hRaw = ReadUInt32BE(br) >> 16;

                    if (wRaw > 0 && hRaw > 0 && wRaw <= 16384 && hRaw <= 16384)
                    {
                        // Check for 90 or 270 degree rotation
                        if (b != 0 || c != 0)
                        {
                            width = (int)hRaw;
                            height = (int)wRaw;
                        }
                        else
                        {
                            width = (int)wRaw;
                            height = (int)hRaw;
                        }
                        return true;
                    }
                }

                br.BaseStream.Position = boxEnd;
            }
            return false;
        }

        private static uint ReadUInt32BE(BinaryReader br)
        {
            byte[] b = br.ReadBytes(4);
            return (uint)((b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3]);
        }

        private static int ReadInt32BE(BinaryReader br)
        {
            return (int)ReadUInt32BE(br);
        }

        private static ulong ReadUInt64BE(BinaryReader br)
        {
            byte[] b = br.ReadBytes(8);
            return ((ulong)b[0] << 56) | ((ulong)b[1] << 48) | ((ulong)b[2] << 40) | ((ulong)b[3] << 32)
                 | ((ulong)b[4] << 24) | ((ulong)b[5] << 16) | ((ulong)b[6] << 8) | (ulong)b[7];
        }
    }
}
