using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace FeitianDesktop
{
    /// <summary>
    /// Native multi-monitor Windows Desktop Wallpaper gallery & slideshow controller:
    /// - Recursively scans all added folders for PNG/JPG/JPEG/WebP/BMP images automatically
    /// - Uses Windows native IDesktopWallpaper COM API so ALL monitors (primary + secondary!)
    ///   genuinely update in SyncAll / Independent (per-monitor distinct images) / SpanAcross / PrimaryOnly
    /// - Automatically transcodes .webp images to cached .png so Windows Explorer displays them reliably
    /// - Keeps the Godot 2.5D overlay 100% transparent so all desktop icons and the Feitian fairy remain fully visible
    /// </summary>
    public partial class WallpaperManager : Node
    {
        public event Action OnGalleryStateChanged;

        private static readonly HashSet<string> SupportedExts = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".webp", ".bmp"
        };

        private AppConfig _cfg;
        private Win32DesktopBridge _desktopBridge;

        private readonly List<string> _galleryImages = new();
        private readonly List<int> _history = new();
        private int _currentIndex = -1;
        private int _requestVersion;
        private float _countdownRemaining;
        private float _uiTickTimer;
        private string _cacheDir;

        private static readonly EnumerationOptions SafeEnumOpts = new()
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint
        };

        public int TotalCount => _galleryImages.Count;
        public int CurrentDisplayNumber => (_currentIndex >= 0 && _currentIndex < _galleryImages.Count) ? _currentIndex + 1 : 0;
        public string CurrentImagePath => (_currentIndex >= 0 && _currentIndex < _galleryImages.Count) ? _galleryImages[_currentIndex] : "";
        public float CountdownSeconds => Mathf.Max(0f, _countdownRemaining);

        public override void _Ready()
        {
            _cacheDir = ProjectSettings.GlobalizePath("user://wallpaper_cache");
            try { Directory.CreateDirectory(_cacheDir); } catch { }
        }

        public void BindBridge(Win32DesktopBridge bridge) => _desktopBridge = bridge;

        public void ApplyConfig(AppConfig cfg, bool rescanFolders = false)
        {
            _requestVersion++;
            _cfg = cfg;
            if (rescanFolders || _galleryImages.Count == 0)
                RescanAllSources(notify: false);

            ResetCountdown();

            if (!_cfg.CustomWallpaperEnabled || _galleryImages.Count == 0)
            {
                OnGalleryStateChanged?.Invoke();
                return;
            }

            if (_currentIndex < 0 || _currentIndex >= _galleryImages.Count)
                _currentIndex = _cfg.WallpaperRandomOrder ? (int)(GD.Randi() % _galleryImages.Count) : 0;

            ApplyCurrentToDesktop();
            OnGalleryStateChanged?.Invoke();
        }

        /// <summary>
        /// Non-blocking startup scan: enumerates all wallpaper folders on a background thread
        /// so hundreds of wallpaper files NEVER delay application startup!
        /// </summary>
        public void ApplyConfigAsync(AppConfig cfg, bool applyToDesktop = true)
        {
            int ver = ++_requestVersion;
            _cfg = cfg;
            var foldersCopy = cfg?.WallpaperFolders != null ? new List<string>(cfg.WallpaperFolders) : new List<string>();
            var filesCopy = cfg?.WallpaperPaths != null ? new List<string>(cfg.WallpaperPaths) : new List<string>();
            string prevPath = CurrentImagePath;

            System.Threading.Tasks.Task.Run(() =>
            {
                var found = new List<string>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var folder in foldersCopy)
                {
                    if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(folder, "*.*", SafeEnumOpts))
                        {
                            if (SupportedExts.Contains(Path.GetExtension(file)) && seen.Add(file))
                                found.Add(file);
                        }
                    }
                    catch { }
                }

                foreach (var file in filesCopy)
                {
                    if (!string.IsNullOrWhiteSpace(file) && File.Exists(file) &&
                        SupportedExts.Contains(Path.GetExtension(file)) && seen.Add(file))
                        found.Add(file);
                }

                found.Sort(StringComparer.OrdinalIgnoreCase);

                Callable.From(() =>
                {
                    if (ver != _requestVersion || !IsInstanceValid(this)) return;
                    _galleryImages.Clear();
                    _history.Clear();
                    _galleryImages.AddRange(found);
                    _currentIndex = !string.IsNullOrEmpty(prevPath)
                        ? _galleryImages.FindIndex(p => p.Equals(prevPath, StringComparison.OrdinalIgnoreCase))
                        : -1;
                    if (_galleryImages.Count > 0 && _currentIndex < 0)
                        _currentIndex = _cfg != null && _cfg.WallpaperRandomOrder ? (int)(GD.Randi() % _galleryImages.Count) : 0;
                    ResetCountdown();
                    if (applyToDesktop && _cfg != null && _cfg.CustomWallpaperEnabled && _galleryImages.Count > 0)
                        ApplyCurrentToDesktop();
                    OnGalleryStateChanged?.Invoke();
                }).CallDeferred();
            });
        }

        public void ClearGallery()
        {
            _requestVersion++;
            _galleryImages.Clear();
            _history.Clear();
            _currentIndex = -1;
            _countdownRemaining = 0f;
            OnGalleryStateChanged?.Invoke();
        }

        public int RescanAllSources(bool notify = true)
        {
            string prevPath = CurrentImagePath;
            _galleryImages.Clear();
            _history.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (_cfg?.WallpaperFolders != null)
            {
                foreach (var folder in _cfg.WallpaperFolders)
                {
                    if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(folder, "*.*", SafeEnumOpts))
                        {
                            string ext = Path.GetExtension(file);
                            if (SupportedExts.Contains(ext) && seen.Add(file))
                                _galleryImages.Add(file);
                        }
                    }
                    catch (Exception ex)
                    {
                        GD.PrintErr($"[WallpaperManager] Scan folder error ({folder}): {ex.Message}");
                    }
                }
            }

            if (_cfg?.WallpaperPaths != null)
            {
                foreach (var file in _cfg.WallpaperPaths)
                {
                    if (!string.IsNullOrWhiteSpace(file) && File.Exists(file) &&
                        SupportedExts.Contains(Path.GetExtension(file)) && seen.Add(file))
                    {
                        _galleryImages.Add(file);
                    }
                }
            }

            _galleryImages.Sort(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(prevPath))
                _currentIndex = _galleryImages.FindIndex(p => p.Equals(prevPath, StringComparison.OrdinalIgnoreCase));

            if (_galleryImages.Count > 0 && _currentIndex < 0)
                _currentIndex = 0;
            else if (_galleryImages.Count == 0)
                _currentIndex = -1;

            if (notify)
            {
                if (_cfg != null && _cfg.CustomWallpaperEnabled && _galleryImages.Count > 0)
                    ApplyCurrentToDesktop();
                OnGalleryStateChanged?.Invoke();
            }

            return _galleryImages.Count;
        }

        public void NextImage()
        {
            if (_galleryImages.Count == 0) return;
            if (_currentIndex >= 0) _history.Add(_currentIndex);
            if (_history.Count > 50) _history.RemoveAt(0);

            if (_cfg != null && _cfg.WallpaperRandomOrder && _galleryImages.Count > 1)
                _currentIndex = PickDifferentIndex(_currentIndex);
            else
                _currentIndex = (_currentIndex + 1) % _galleryImages.Count;

            if (_cfg != null) { _cfg.CustomWallpaperEnabled = true; _cfg.Save(); }
            ResetCountdown();
            ApplyCurrentToDesktop();
            OnGalleryStateChanged?.Invoke();
        }

        public void PreviousImage()
        {
            if (_galleryImages.Count == 0) return;
            bool popped = false;
            while (_history.Count > 0)
            {
                int prev = _history[^1];
                _history.RemoveAt(_history.Count - 1);
                if (prev >= 0 && prev < _galleryImages.Count)
                {
                    _currentIndex = prev;
                    popped = true;
                    break;
                }
            }
            if (!popped)
                _currentIndex = (_currentIndex - 1 + _galleryImages.Count) % _galleryImages.Count;

            if (_cfg != null) { _cfg.CustomWallpaperEnabled = true; _cfg.Save(); }
            ResetCountdown();
            ApplyCurrentToDesktop();
            OnGalleryStateChanged?.Invoke();
        }

        public void RandomImage()
        {
            if (_galleryImages.Count == 0) return;
            if (_currentIndex >= 0)
            {
                _history.Add(_currentIndex);
                if (_history.Count > 50) _history.RemoveAt(0);
            }
            _currentIndex = _galleryImages.Count > 1 ? PickDifferentIndex(_currentIndex) : 0;

            if (_cfg != null) { _cfg.CustomWallpaperEnabled = true; _cfg.Save(); }
            ResetCountdown();
            ApplyCurrentToDesktop();
            OnGalleryStateChanged?.Invoke();
        }

        private int PickDifferentIndex(int excludeIdx)
        {
            int idx = excludeIdx;
            for (int tries = 0; tries < 8 && idx == excludeIdx; tries++)
                idx = (int)(GD.Randi() % _galleryImages.Count);
            return idx;
        }

        public string GetCountdownFormatted()
        {
            if (_cfg == null || !_cfg.CustomWallpaperEnabled || !_cfg.WallpaperAutoSlide || _galleryImages.Count < 2)
                return "--:--";
            int sec = Mathf.CeilToInt(CountdownSeconds);
            int m = sec / 60;
            int s = sec % 60;
            return $"{m:D2}:{s:D2}";
        }

        private void ResetCountdown()
        {
            _countdownRemaining = Mathf.Max(10, _cfg?.SlideshowIntervalSec ?? 60);
        }

        public override void _Process(double delta)
        {
            if (_cfg == null || !_cfg.CustomWallpaperEnabled || !_cfg.WallpaperAutoSlide || _galleryImages.Count < 2)
                return;

            float dt = (float)delta;
            _countdownRemaining -= dt;
            _uiTickTimer += dt;

            if (_countdownRemaining <= 0f)
            {
                NextImage();
                _uiTickTimer = 0f;
            }
            else if (_uiTickTimer >= 1.0f)
            {
                _uiTickTimer = 0f;
                OnGalleryStateChanged?.Invoke();
            }
        }

        private void ApplyCurrentToDesktop()
        {
            if (_desktopBridge == null || _cfg == null || _galleryImages.Count == 0 || _currentIndex < 0 || _currentIndex >= _galleryImages.Count)
                return;

            var usedIndices = new HashSet<int> { _currentIndex };
            _desktopBridge.ApplyMultiMonitorWallpaper(_cfg.WallpaperMultiScreen, _cfg.WallpaperFit, slot =>
            {
                int imgIdx;
                if (slot == 0)
                {
                    imgIdx = _currentIndex;
                }
                else if (_cfg.WallpaperRandomOrder && _galleryImages.Count > usedIndices.Count)
                {
                    imgIdx = (int)(GD.Randi() % _galleryImages.Count);
                    int guard = 0;
                    while (usedIndices.Contains(imgIdx) && guard++ < 12)
                        imgIdx = (int)(GD.Randi() % _galleryImages.Count);
                    usedIndices.Add(imgIdx);
                }
                else
                {
                    imgIdx = (_currentIndex + slot) % _galleryImages.Count;
                }

                return PrepareWindowsWallpaperFile(_galleryImages[imgIdx], slot);
            });
        }

        /// <summary>
        /// Windows IDesktopWallpaper natively accepts JPG/PNG/BMP; transparently transcodes .webp to cached .png.
        /// </summary>
        private string PrepareWindowsWallpaperFile(string srcPath, int monitorSlot)
        {
            if (string.IsNullOrEmpty(srcPath) || !File.Exists(srcPath)) return "";
            string ext = Path.GetExtension(srcPath);
            if (!ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(srcPath);

            try
            {
                var fi = new FileInfo(srcPath);
                uint hash = (uint)(srcPath.ToLowerInvariant().GetHashCode() ^ fi.LastWriteTimeUtc.Ticks.GetHashCode());
                string outPng = Path.Combine(_cacheDir, $"monitor_{monitorSlot}_{hash:X8}.png");
                if (File.Exists(outPng)) return outPng;

                var img = new Image();
                if (img.Load(srcPath) != Error.Ok) return "";
                string tmpPng = outPng + ".tmp.png";
                if (img.SavePng(tmpPng) == Error.Ok)
                {
                    File.Move(tmpPng, outPng, overwrite: true);
                    // Prune old transcoded files for this monitor slot
                    try
                    {
                        foreach (var old in Directory.EnumerateFiles(_cacheDir, $"monitor_{monitorSlot}_*.png"))
                        {
                            if (!old.Equals(outPng, StringComparison.OrdinalIgnoreCase))
                                try { File.Delete(old); } catch { }
                        }
                    }
                    catch { }
                    return outPng;
                }
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[WallpaperManager] WebP transcode failed ({srcPath}): {ex.Message}");
            }
            return "";
        }
    }
}
