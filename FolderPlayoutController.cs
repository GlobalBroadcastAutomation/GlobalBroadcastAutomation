using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace GlobalBroadcastAutomation.Phase0
{
    public class NaturalStringComparer : IComparer<string>
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int StrCmpLogicalW(string psz1, string psz2);

        public int Compare(string x, string y)
        {
            if (x == null && y == null) return 0;
            if (x == null) return -1;
            if (y == null) return 1;
            return StrCmpLogicalW(x, y);
        }
    }

    /// <summary>
    /// Autonomous folder-based playlist controller supporting natural sorting,
    /// non-blocking debounced filesystem monitoring, file-readiness validation,
    /// and continuous loop playback with seamless recovery.
    /// </summary>
    public class FolderPlayoutController : IDisposable
    {
        private readonly SynchronizationContext _syncContext;
        private readonly NaturalStringComparer _comparer = new NaturalStringComparer();
        private readonly System.Threading.Timer _debounceTimer;
        private readonly System.Threading.Timer _reconcileTimer;
        private FileSystemWatcher _watcher;
        private readonly object _lock = new object();

        private string _folderPath;
        private string _preferredInitialFile;
        private int _preferredInitialIndex = -1;
        private bool _isEnabled = true;
        private readonly List<string> _playlist = new List<string>();
        private int _currentIndex = -1;
        private string _currentFilePath;
        private string _status = "Not Initialized";
        private DateTime _lastAdvancementUtc = DateTime.MinValue;
        private int _isScanning;
        private int _scanPending;

        private bool _isShuffleEnabled;
        private readonly List<int> _shuffleDeck = new List<int>();
        private int _shufflePointer = -1;
        private int _lastShufflePlayedIndex = -1;
        private readonly Random _rand = new Random();

        public bool IsShuffleEnabled
        {
            get { return _isShuffleEnabled; }
            set
            {
                lock (_lock)
                {
                    if (_isShuffleEnabled != value)
                    {
                        _isShuffleEnabled = value;
                        _shuffleDeck.Clear();
                        _shufflePointer = -1;
                    }
                }
            }
        }

        public string SourceName { get; private set; }
        public string[] SupportedExtensions { get; private set; }

        public event Action<string> PlayItemRequested;
        public event Action ClearRequested;
        public event Action<string> StatusChanged;
        public event Action<List<string>, int> PlaylistUpdated;

        public bool IsEnabled
        {
            get { return _isEnabled; }
            set
            {
                if (_isEnabled != value)
                {
                    _isEnabled = value;
                    if (_isEnabled && _currentIndex < 0 && _playlist.Count > 0 && SourceName != "ads")
                    {
                        PlayNext();
                    }
                }
            }
        }

        public string FolderPath { get { return _folderPath; } }
        public int ItemCount { get { lock (_lock) { return _playlist.Count; } } }
        public int CurrentIndex { get { lock (_lock) { return _currentIndex; } } }
        public string CurrentFilePath { get { lock (_lock) { return _currentFilePath; } } }
        public string Status { get { return _status; } }

        public List<string> GetPlaylistSnapshot()
        {
            lock (_lock)
            {
                return new List<string>(_playlist);
            }
        }

        public FolderPlayoutController(string sourceName, string[] supportedExtensions)
        {
            SourceName = sourceName;
            SupportedExtensions = supportedExtensions ?? new string[0];
            _syncContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            _debounceTimer = new System.Threading.Timer(OnDebounceTimerElapsed, null, Timeout.Infinite, Timeout.Infinite);
            _reconcileTimer = new System.Threading.Timer(OnReconcileTimerElapsed, null, 2500, 2500);
        }

        public void SetFolder(string folderPath, bool autoPlay = true, string preferredStartingFile = null, int preferredStartingIndex = -1)
        {
            string trimmed = (folderPath ?? string.Empty).Trim();
            bool folderChanged;
            bool needsWatcher;

            lock (_lock)
            {
                folderChanged = !string.Equals(_folderPath, trimmed, StringComparison.OrdinalIgnoreCase);
                needsWatcher = _watcher == null && !string.IsNullOrEmpty(trimmed);
                _folderPath = trimmed;
                _preferredInitialFile = preferredStartingFile;
                _preferredInitialIndex = preferredStartingIndex;

                if (folderChanged || string.IsNullOrEmpty(trimmed))
                {
                    _currentIndex = -1;
                    _currentFilePath = null;
                    _playlist.Clear();
                    _shuffleDeck.Clear();
                }
            }

            if (string.IsNullOrEmpty(trimmed))
            {
                TeardownWatcher();
                UpdateStatus("No folder configured");
                var onUpdated = PlaylistUpdated;
                if (onUpdated != null) { try { onUpdated(new List<string>(), -1); } catch { } }
                var onCleared = ClearRequested;
                if (onCleared != null) { try { onCleared(); } catch { } }
                return;
            }

            if (folderChanged || needsWatcher)
            {
                SetupWatcher();
                ScanFolder(autoPlay);
            }
            else
            {
                RefreshPlaylist(false);
            }
        }

        public void TeardownWatcher()
        {
            lock (_lock)
            {
                TeardownWatcherLocked();
            }
        }

        public void RefreshPlaylist(bool autoPlayIfIdle = false)
        {
            ScanFolder(autoPlayIfIdle);
        }

        public void RefreshFolder(bool autoPlayIfIdle = false)
        {
            ScanFolder(autoPlayIfIdle);
        }

        private void RebuildShuffleDeckLocked()
        {
            _shuffleDeck.Clear();
            int total = _playlist.Count;
            if (total == 0) return;

            for (int i = 0; i < total; i++)
            {
                _shuffleDeck.Add(i);
            }

            // Fisher-Yates non-repeating shuffle
            for (int i = total - 1; i > 0; i--)
            {
                int j = _rand.Next(i + 1);
                int temp = _shuffleDeck[i];
                _shuffleDeck[i] = _shuffleDeck[j];
                _shuffleDeck[j] = temp;
            }

            // Guarantee non-repeating across rounds: if first item matches last played, swap it
            if (total > 1 && _shuffleDeck[0] == _lastShufflePlayedIndex)
            {
                int swapIdx = total - 1;
                int temp = _shuffleDeck[0];
                _shuffleDeck[0] = _shuffleDeck[swapIdx];
                _shuffleDeck[swapIdx] = temp;
            }

            _shufflePointer = 0;
        }

        public string GetNextFilePath()
        {
            lock (_lock)
            {
                if (_playlist.Count == 0) return null;
                if (_isShuffleEnabled)
                {
                    if (_shuffleDeck.Count != _playlist.Count || _shufflePointer < 0 || _shufflePointer >= _shuffleDeck.Count)
                    {
                        RebuildShuffleDeckLocked();
                    }
                    if (_shufflePointer < _shuffleDeck.Count)
                    {
                        int candidateIdx = _shuffleDeck[_shufflePointer];
                        if (candidateIdx >= 0 && candidateIdx < _playlist.Count)
                        {
                            return _playlist[candidateIdx];
                        }
                    }
                }
                int nextIdx = (_currentIndex + 1) % _playlist.Count;
                return _playlist[nextIdx];
            }
        }

        public void PlayNext()
        {
            // Debounce advancement by at least 300ms to prevent duplicate triggers
            if ((DateTime.UtcNow - _lastAdvancementUtc).TotalMilliseconds < 300)
            {
                return;
            }
            _lastAdvancementUtc = DateTime.UtcNow;

            string fileToPlay = null;
            int nextIdx = -1;
            int total = 0;

            lock (_lock)
            {
                if (!_isEnabled || _playlist.Count == 0)
                {
                    UpdateStatusLocked("Playout paused or folder empty");
                    return;
                }

                total = _playlist.Count;
                int attempts = 0;

                if (_isShuffleEnabled)
                {
                    while (attempts < total)
                    {
                        if (_shuffleDeck.Count != total || _shufflePointer < 0 || _shufflePointer >= _shuffleDeck.Count)
                        {
                            RebuildShuffleDeckLocked();
                        }

                        int candIdx = _shuffleDeck[_shufflePointer++];
                        if (candIdx >= 0 && candIdx < total)
                        {
                            string candidate = _playlist[candIdx];
                            if (File.Exists(candidate) && IsFileReady(candidate))
                            {
                                fileToPlay = candidate;
                                _currentFilePath = candidate;
                                _currentIndex = candIdx;
                                _lastShufflePlayedIndex = candIdx;
                                nextIdx = _currentIndex;
                                break;
                            }
                        }
                        attempts++;
                    }
                }
                else
                {
                    while (attempts < total)
                    {
                        _currentIndex = (_currentIndex + 1) % total;
                        string candidate = _playlist[_currentIndex];
                        if (File.Exists(candidate) && IsFileReady(candidate))
                        {
                            fileToPlay = candidate;
                            _currentFilePath = candidate;
                            _lastShufflePlayedIndex = _currentIndex;
                            nextIdx = _currentIndex;
                            break;
                        }
                        attempts++;
                    }
                }
            }

            if (fileToPlay != null)
            {
                string fileName = Path.GetFileName(fileToPlay);
                UpdateStatus(string.Format("Playing {0}/{1}: {2}", nextIdx + 1, total, fileName));
                Logger.Info("PLAYOUT-" + SourceName.ToUpperInvariant(),
                    string.Format("Advancing to item {0}/{1}: {2}", nextIdx + 1, total, fileName));

                DispatchPlayItem(fileToPlay);
            }
            else
            {
                UpdateStatus("No ready playable files found");
                Logger.Warn("PLAYOUT-" + SourceName.ToUpperInvariant(), "No accessible files ready to play in folder: " + _folderPath);
            }
        }

        public void PlayPrevious()
        {
            // Debounce advancement by at least 300ms to prevent duplicate triggers
            if ((DateTime.UtcNow - _lastAdvancementUtc).TotalMilliseconds < 300)
            {
                return;
            }
            _lastAdvancementUtc = DateTime.UtcNow;

            string fileToPlay = null;
            int prevIdx = -1;
            int total = 0;

            lock (_lock)
            {
                if (!_isEnabled || _playlist.Count == 0)
                {
                    UpdateStatusLocked("Playout paused or folder empty");
                    return;
                }

                total = _playlist.Count;
                int attempts = 0;

                if (_isShuffleEnabled && _shuffleDeck.Count == total && _shufflePointer > 1)
                {
                    _shufflePointer = Math.Max(0, _shufflePointer - 2);
                    int candIdx = _shuffleDeck[_shufflePointer++];
                    if (candIdx >= 0 && candIdx < total)
                    {
                        string candidate = _playlist[candIdx];
                        if (File.Exists(candidate) && IsFileReady(candidate))
                        {
                            fileToPlay = candidate;
                            _currentFilePath = candidate;
                            _currentIndex = candIdx;
                            _lastShufflePlayedIndex = candIdx;
                            prevIdx = _currentIndex;
                        }
                    }
                }

                if (fileToPlay == null)
                {
                    while (attempts < total)
                    {
                        _currentIndex = (_currentIndex - 1 + total) % total;
                        string candidate = _playlist[_currentIndex];
                        if (File.Exists(candidate) && IsFileReady(candidate))
                        {
                            fileToPlay = candidate;
                            _currentFilePath = candidate;
                            prevIdx = _currentIndex;
                            break;
                        }
                        attempts++;
                    }
                }
            }

            if (fileToPlay != null)
            {
                string fileName = Path.GetFileName(fileToPlay);
                UpdateStatus(string.Format("Playing {0}/{1}: {2}", prevIdx + 1, total, fileName));
                Logger.Info("PLAYOUT-" + SourceName.ToUpperInvariant(),
                    string.Format("Advancing to previous item {0}/{1}: {2}", prevIdx + 1, total, fileName));

                DispatchPlayItem(fileToPlay);
            }
            else
            {
                UpdateStatus("No ready playable files found");
                Logger.Warn("PLAYOUT-" + SourceName.ToUpperInvariant(), "No accessible files ready to play in folder: " + _folderPath);
            }
        }

        public void SelectNext()
        {
            lock (_lock)
            {
                if (_playlist.Count == 0) return;
                _currentIndex = (_currentIndex + 1) % _playlist.Count;
                _currentFilePath = _playlist[_currentIndex];
                string fileName = Path.GetFileName(_currentFilePath);
                UpdateStatusLocked(string.Format("Selected {0}/{1}: {2}", _currentIndex + 1, _playlist.Count, fileName));
            }
        }

        public void SelectPrevious()
        {
            lock (_lock)
            {
                if (_playlist.Count == 0) return;
                _currentIndex = (_currentIndex - 1 + _playlist.Count) % _playlist.Count;
                _currentFilePath = _playlist[_currentIndex];
                string fileName = Path.GetFileName(_currentFilePath);
                UpdateStatusLocked(string.Format("Selected {0}/{1}: {2}", _currentIndex + 1, _playlist.Count, fileName));
            }
        }

        public void SelectFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return;
            lock (_lock)
            {
                if (_playlist.Count == 0) return;
                for (int i = 0; i < _playlist.Count; i++)
                {
                    if (string.Equals(_playlist[i], filePath, StringComparison.OrdinalIgnoreCase))
                    {
                        _currentIndex = i;
                        _currentFilePath = _playlist[i];
                        string fileName = Path.GetFileName(_currentFilePath);
                        UpdateStatusLocked(string.Format("Selected {0}/{1}: {2}", _currentIndex + 1, _playlist.Count, fileName));
                        return;
                    }
                }
            }
        }

        public void SelectIndex(int index)
        {
            lock (_lock)
            {
                if (_playlist.Count == 0) return;
                if (index >= 0 && index < _playlist.Count)
                {
                    _currentIndex = index;
                    _currentFilePath = _playlist[index];
                    string fileName = Path.GetFileName(_currentFilePath);
                    UpdateStatusLocked(string.Format("Selected {0}/{1}: {2}", _currentIndex + 1, _playlist.Count, fileName));
                }
            }
        }

        private void TeardownWatcherLocked()
        {
            if (_watcher != null)
            {
                try
                {
                    _watcher.EnableRaisingEvents = false;
                    _watcher.Created -= OnFileSystemEvent;
                    _watcher.Deleted -= OnFileSystemEvent;
                    _watcher.Renamed -= OnFileSystemRenamed;
                    _watcher.Changed -= OnFileSystemEvent;
                    _watcher.Error -= OnWatcherError;
                    _watcher.Dispose();
                }
                catch { }
                _watcher = null;
            }
        }

        private void SetupWatcher()
        {
            lock (_lock)
            {
                TeardownWatcherLocked();

                if (string.IsNullOrEmpty(_folderPath) || !Directory.Exists(_folderPath))
                {
                    Logger.Warn("WATCHER-" + SourceName.ToUpperInvariant(), "Cannot watch path because folder does not exist: " + (_folderPath ?? "null"));
                    return;
                }

                try
                {
                    _watcher = new FileSystemWatcher(_folderPath)
                    {
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite,
                        IncludeSubdirectories = false,
                        InternalBufferSize = 65536,
                        EnableRaisingEvents = true
                    };

                    _watcher.Created += OnFileSystemEvent;
                    _watcher.Deleted += OnFileSystemEvent;
                    _watcher.Renamed += OnFileSystemRenamed;
                    _watcher.Changed += OnFileSystemEvent;
                    _watcher.Error += OnWatcherError;

                    Logger.Info("WATCHER-" + SourceName.ToUpperInvariant(), string.Format(
                        "Initialized and active on: '{0}' (EnableRaisingEvents: {1}, BufferSize: {2})",
                        _folderPath, _watcher.EnableRaisingEvents, _watcher.InternalBufferSize));
                }
                catch (Exception ex)
                {
                    Logger.Error("WATCHER-" + SourceName.ToUpperInvariant(), "Could not initialize FileSystemWatcher for '" + _folderPath + "': " + ex.Message, ex);
                }
            }
        }

        private void OnFileSystemEvent(object sender, FileSystemEventArgs e)
        {
            Logger.Info("WATCHER-" + SourceName.ToUpperInvariant(), string.Format(
                "Filesystem event: {0} on '{1}' in '{2}'", e.ChangeType, e.Name, _folderPath));
            ScheduleDebouncedScan(400);
        }

        private void OnFileSystemRenamed(object sender, RenamedEventArgs e)
        {
            Logger.Info("WATCHER-" + SourceName.ToUpperInvariant(), string.Format(
                "Filesystem event: Renamed '{0}' -> '{1}' in '{2}'", e.OldName, e.Name, _folderPath));
            ScheduleDebouncedScan(400);
        }

        private void OnWatcherError(object sender, ErrorEventArgs e)
        {
            Exception ex = e.GetException();
            Logger.Warn("WATCHER-" + SourceName.ToUpperInvariant(), "Error: " + (ex != null ? ex.Message : "buffer overflow"));
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { Thread.CurrentThread.Priority = ThreadPriority.Lowest; } catch { }
                Thread.Sleep(1000);
                lock (_lock)
                {
                    if (!string.IsNullOrEmpty(_folderPath) && Directory.Exists(_folderPath))
                    {
                        Logger.Info("WATCHER-" + SourceName.ToUpperInvariant(), "Recovering watcher on: " + _folderPath);
                        SetupWatcher();
                    }
                }
                ScheduleDebouncedScan(400);
            });
        }

        private void ScheduleDebouncedScan(int delayMs = 400)
        {
            try
            {
                _debounceTimer.Change(delayMs, Timeout.Infinite);
            }
            catch { }
        }

        private void OnDebounceTimerElapsed(object state)
        {
            // Non-disruptive background rescan: Never auto-play or interrupt an active item!
            ScanFolder(false);
        }

        private void ScanFolder(bool autoPlayIfIdle)
        {
            string path;
            lock (_lock) { path = _folderPath; }

            if (string.IsNullOrEmpty(path))
            {
                lock (_lock)
                {
                    _playlist.Clear();
                    _shuffleDeck.Clear();
                    _currentIndex = -1;
                    _currentFilePath = null;
                }
                TeardownWatcher();
                UpdateStatus("No folder configured");
                var onUpdated = PlaylistUpdated;
                if (onUpdated != null) { try { onUpdated(new List<string>(), -1); } catch { } }
                var onCleared = ClearRequested;
                if (onCleared != null) { try { onCleared(); } catch { } }
                return;
            }

            if (!Directory.Exists(path))
            {
                UpdateStatus("Folder not accessible: " + path);
                Logger.Warn("PLAYOUT-" + SourceName.ToUpperInvariant(), "Folder does not exist or access denied: " + path);
                return;
            }

            // Avoid queuing overlapping scans; record pending scan if currently busy
            if (Interlocked.CompareExchange(ref _isScanning, 1, 0) != 0)
            {
                Interlocked.Exchange(ref _scanPending, 1);
                return;
            }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { Thread.CurrentThread.Priority = ThreadPriority.Lowest; } catch { }
                try
                {
                    int pendingIncompleteCount = 0;
                    var foundFiles = new List<string>();
                    foreach (string file in Directory.EnumerateFiles(path))
                    {
                        string fileName = Path.GetFileName(file);
                        if (string.IsNullOrEmpty(fileName)) continue;

                        // Filter temporary, downloading, or hidden lock files
                        if (fileName.StartsWith(".") || fileName.StartsWith("~") ||
                            fileName.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
                            fileName.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase) ||
                            fileName.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ||
                            fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        string ext = Path.GetExtension(file);
                        bool isSupported = false;
                        for (int i = 0; i < SupportedExtensions.Length; i++)
                        {
                            if (string.Equals(ext, SupportedExtensions[i], StringComparison.OrdinalIgnoreCase))
                            {
                                isSupported = true;
                                break;
                            }
                        }

                        if (!isSupported) continue;

                        if (IsFileReady(file))
                        {
                            foundFiles.Add(Path.GetFullPath(file));
                        }
                        else
                        {
                            pendingIncompleteCount++;
                        }
                    }

                    // If some files were found to be still incomplete/locked, schedule a retry scan
                    if (pendingIncompleteCount > 0)
                    {
                        ScheduleDebouncedScan(800);
                    }

                    foundFiles.Sort(_comparer);

                    bool shouldStartPlaying = false;
                    string fileToStart = null;
                    int curIdx = -1;
                    int count = 0;

                    lock (_lock)
                    {
                        string prevFile = _currentFilePath;
                        string normalizedPrev = !string.IsNullOrEmpty(prevFile) ? Path.GetFullPath(prevFile) : null;
                        int prevCount = _playlist.Count;

                        // Check if file list is different from current playlist
                        bool playlistChanged = (foundFiles.Count != _playlist.Count);
                        if (!playlistChanged)
                        {
                            for (int i = 0; i < foundFiles.Count; i++)
                            {
                                if (!string.Equals(foundFiles[i], _playlist[i], StringComparison.OrdinalIgnoreCase))
                                {
                                    playlistChanged = true;
                                    break;
                                }
                            }
                        }

                        // If files are unchanged, playlist already loaded, and active item still exists on disk: no-op
                        if (!playlistChanged && prevCount > 0 && !string.IsNullOrEmpty(normalizedPrev) && File.Exists(normalizedPrev))
                        {
                            return;
                        }

                        // Update cached playlist in memory
                        _playlist.Clear();
                        _playlist.AddRange(foundFiles);
                        _shuffleDeck.Clear();
                        _shufflePointer = -1;
                        count = _playlist.Count;

                        if (count == 0)
                        {
                            _currentIndex = -1;
                            _currentFilePath = null;
                            UpdateStatusLocked("Folder is empty (no supported files)");
                            Logger.Info("WATCHER-" + SourceName.ToUpperInvariant(), string.Format(
                                "Folder is empty: '{0}'. Playlist cleared (was {1} items, active item was: '{2}', exists on disk: {3}). Raising PlaylistUpdated and ClearRequested.",
                                path, prevCount, prevFile ?? "None", !string.IsNullOrEmpty(prevFile) && File.Exists(prevFile)));
                            RaisePlaylistUpdatedLocked();
                            RaiseClearRequestedLocked();
                            return;
                        }

                        // Case 1: An item was already active/playing
                        if (!string.IsNullOrEmpty(normalizedPrev))
                        {
                            int matchIdx = -1;
                            for (int i = 0; i < _playlist.Count; i++)
                            {
                                if (string.Equals(_playlist[i], normalizedPrev, StringComparison.OrdinalIgnoreCase))
                                {
                                    matchIdx = i;
                                    break;
                                }
                            }
                            if (matchIdx < 0)
                            {
                                string targetName = Path.GetFileName(normalizedPrev);
                                for (int i = 0; i < _playlist.Count; i++)
                                {
                                    if (string.Equals(Path.GetFileName(_playlist[i]), targetName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchIdx = i;
                                        break;
                                    }
                                }
                            }

                            if (matchIdx >= 0)
                            {
                                // The active file STILL exists in the folder and playlist!
                                // Update index to match its position (in case earlier files were added/removed)
                                _currentIndex = matchIdx;
                                _currentFilePath = _playlist[matchIdx];
                                curIdx = _currentIndex;
                                string name = Path.GetFileName(_currentFilePath);
                                UpdateStatusLocked(string.Format("Playing {0}/{1}: {2}", curIdx + 1, count, name));

                                // CRITICAL: NEVER RESTART ACTIVE PLAYBACK!
                                Logger.Info("WATCHER-" + SourceName.ToUpperInvariant(),
                                    string.Format("Playlist refreshed: {0} files (active item {1}/{0}: {2})", count, curIdx + 1, name));
                                RaisePlaylistUpdatedLocked();
                                return;
                            }
                            else
                            {
                                // The currently playing file was deleted/removed from disk!
                                // Transition safely to fallback item at current index or 0
                                int fallbackIdx = Math.Min(Math.Max(0, _currentIndex), _playlist.Count - 1);
                                _currentIndex = fallbackIdx;
                                _currentFilePath = _playlist[fallbackIdx];
                                curIdx = _currentIndex;
                                fileToStart = _currentFilePath;
                                shouldStartPlaying = true;
                                Logger.Warn("WATCHER-" + SourceName.ToUpperInvariant(),
                                    string.Format("Active file deleted; safely advancing to fallback {0}/{1}: {2}", curIdx + 1, count, Path.GetFileName(fileToStart)));
                                RaisePlaylistUpdatedLocked();
                            }
                        }
                        else
                        {
                            // Case 2: Startup / idle state (no item currently active)
                            string preferred = _preferredInitialFile;
                            int preferredIdx = _preferredInitialIndex;
                            _preferredInitialFile = null;
                            _preferredInitialIndex = -1;

                            int matchIdx = -1;
                            if (!string.IsNullOrEmpty(preferred))
                            {
                                for (int i = 0; i < _playlist.Count; i++)
                                {
                                    if (string.Equals(_playlist[i], preferred, StringComparison.OrdinalIgnoreCase) ||
                                        string.Equals(Path.GetFileName(_playlist[i]), Path.GetFileName(preferred), StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchIdx = i;
                                        break;
                                    }
                                }
                            }

                            if (matchIdx >= 0)
                            {
                                _currentIndex = matchIdx;
                            }
                            else if (preferredIdx >= 0 && preferredIdx < _playlist.Count)
                            {
                                _currentIndex = preferredIdx;
                            }
                            else
                            {
                                _currentIndex = 0;
                            }

                            curIdx = _currentIndex;
                            _currentFilePath = _playlist[curIdx];
                            fileToStart = _currentFilePath;
                            if (autoPlayIfIdle && _isEnabled && SourceName != "ads")
                            {
                                shouldStartPlaying = true;
                            }

                            string name = Path.GetFileName(_currentFilePath);
                            UpdateStatusLocked(string.Format("{0} {1}/{2}: {3}",
                                shouldStartPlaying ? "Playing" : "Loaded", curIdx + 1, count, name));

                            Logger.Info("WATCHER-" + SourceName.ToUpperInvariant(),
                                string.Format("Playlist refreshed: {0} files (selected item {1}/{0}: {2})", count, curIdx + 1, name));
                            RaisePlaylistUpdatedLocked();
                        }
                    }

                    if (shouldStartPlaying && fileToStart != null)
                    {
                        DispatchPlayItem(fileToStart);
                    }
                }
                catch (Exception ex)
                {
                    UpdateStatus("Error scanning folder: " + ex.Message);
                    Logger.Error("WATCHER-" + SourceName.ToUpperInvariant(), "Error scanning folder: " + path, ex);
                }
                finally
                {
                    lock (_lock)
                    {
                        if (_watcher != null && !_watcher.EnableRaisingEvents)
                        {
                            try { _watcher.EnableRaisingEvents = true; } catch { }
                        }
                    }
                    Interlocked.Exchange(ref _isScanning, 0);
                    if (Interlocked.Exchange(ref _scanPending, 0) == 1)
                    {
                        ScheduleDebouncedScan(200);
                    }
                }
            });
        }

        private void OnReconcileTimerElapsed(object state)
        {
            try
            {
                string path;
                lock (_lock) { path = _folderPath; }
                if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;

                lock (_lock)
                {
                    if (_watcher != null && !_watcher.EnableRaisingEvents)
                    {
                        try { _watcher.EnableRaisingEvents = true; } catch { }
                    }
                }

                ScanFolder(false);
            }
            catch { }
        }

        private void RaiseClearRequestedLocked()
        {
            _syncContext.Post(_ =>
            {
                var handler = ClearRequested;
                if (handler != null)
                {
                    try { handler(); } catch { }
                }
            }, null);
        }

        private void RaisePlaylistUpdatedLocked()
        {
            var snapshot = new List<string>(_playlist);
            int idx = _currentIndex;
            _syncContext.Post(_ =>
            {
                var handler = PlaylistUpdated;
                if (handler != null)
                {
                    try { handler(snapshot, idx); } catch { }
                }
            }, null);
        }

        private static bool IsFileReady(string filePath)
        {
            try
            {
                var fi = new FileInfo(filePath);
                if (!fi.Exists || fi.Length == 0) return false;
                using (var fs = fi.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Length == 0) return false;
                    byte[] buf = new byte[1];
                    int r = fs.Read(buf, 0, 1);
                    return r >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private void DispatchPlayItem(string filePath)
        {
            _syncContext.Post(_ =>
            {
                try
                {
                    var handler = PlayItemRequested;
                    if (handler != null)
                    {
                        handler(filePath);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error("PLAYOUT-" + SourceName.ToUpperInvariant(), "Error dispatching play item: " + filePath, ex);
                }
            }, null);
        }

        private void UpdateStatus(string message)
        {
            lock (_lock)
            {
                UpdateStatusLocked(message);
            }
        }

        private void UpdateStatusLocked(string message)
        {
            _status = message;
            _syncContext.Post(_ =>
            {
                var handler = StatusChanged;
                if (handler != null)
                {
                    handler(message);
                }
            }, null);
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_debounceTimer != null)
                {
                    try { _debounceTimer.Dispose(); } catch { }
                }
                if (_reconcileTimer != null)
                {
                    try { _reconcileTimer.Dispose(); } catch { }
                }
                TeardownWatcherLocked();
            }
        }
    }
}
