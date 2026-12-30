using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace FeitianDesktop
{
    public enum WallpaperMode
    {
        TransparentDesktop = 0,
        DunhuangGradient = 1,
        SingleImage = 2,
        Slideshow = 3
    }

    public enum WallpaperFitMode
    {
        Cover = 0,   // 填充
        Contain = 1, // 适应
        Stretch = 2, // 拉伸
        Center = 3,  // 居中
        Span = 4     // 跨区
    }

    public enum WallpaperMultiScreenMode
    {
        SyncAll = 0,     // 全部同步
        Independent = 1, // 每屏独立
        SpanAcross = 2,  // 跨屏拼接
        PrimaryOnly = 3  // 仅主屏
    }

    public class AppConfig
    {
        // Global Hotkeys
        public HotkeyBinding TogglePause { get; set; } = new() { Ctrl = true, Alt = true, VirtualKey = 0x50 };      // Ctrl+Alt+P
        public HotkeyBinding TriggerSweep { get; set; } = new() { Ctrl = true, Alt = true, VirtualKey = 0x46 };     // Ctrl+Alt+F
        public HotkeyBinding TriggerRestore { get; set; } = new() { Ctrl = true, Alt = true, VirtualKey = 0x52 };   // Ctrl+Alt+R
        public HotkeyBinding ToggleVisibility { get; set; } = new() { Ctrl = true, Alt = true, VirtualKey = 0x48 }; // Ctrl+Alt+H
        public HotkeyBinding ToggleConsole { get; set; } = new() { Ctrl = true, Alt = true, VirtualKey = 0x53 };    // Ctrl+Alt+S

        // Display & Performance (Strictly single monitor for the desktop fairy)
        public int TargetScreenIndex { get; set; } = -1; // -1 = Primary monitor
        public bool AutoSleepWhenOccluded { get; set; } = true;
        public bool AutoPatrolEnabled { get; set; } = true;
        public int AutoRestoreThreshold { get; set; } = 5;
        public float RestoreWaitSeconds { get; set; } = 3.5f;
        public bool EnableParticles { get; set; } = true;

        // Skin & UI Theme
        public string ActiveSkinId { get; set; } = "dunhuang_feitian_photoreal";
        public string UiThemeId { get; set; } = "cloud_blue"; // cloud_blue, dunhuang_jade, sakura_pink, violet_mist, obsidian_dark

        // Wallpaper Gallery (Folder-based auto-scan + slideshow + fit + multi-screen)
        public bool CustomWallpaperEnabled { get; set; } = false;
        public WallpaperMode WallpaperMode { get; set; } = WallpaperMode.TransparentDesktop;
        public WallpaperFitMode WallpaperFit { get; set; } = WallpaperFitMode.Contain;
        public WallpaperMultiScreenMode WallpaperMultiScreen { get; set; } = WallpaperMultiScreenMode.PrimaryOnly;
        public List<string> WallpaperFolders { get; set; } = new();
        public List<string> WallpaperPaths { get; set; } = new(); // Legacy single files still supported
        public bool WallpaperAutoSlide { get; set; } = true;
        public bool WallpaperRandomOrder { get; set; } = true;
        public int SlideshowIntervalSec { get; set; } = 60; // 30, 60, 300, 900, 1800, 3600

        // Audio (MP3 background music)
        public string MusicFilePath { get; set; } = "";
        public float MusicVolumeLinear { get; set; } = 0.65f;
        public bool MusicLoop { get; set; } = true;
        public bool AutoMuteWhenOccluded { get; set; } = true;

        private const string ConfigPath = "user://app_config.json";

        public void Sanitize()
        {
            TogglePause ??= new HotkeyBinding { Ctrl = true, Alt = true, VirtualKey = 0x50 };
            TriggerSweep ??= new HotkeyBinding { Ctrl = true, Alt = true, VirtualKey = 0x46 };
            TriggerRestore ??= new HotkeyBinding { Ctrl = true, Alt = true, VirtualKey = 0x52 };
            ToggleVisibility ??= new HotkeyBinding { Ctrl = true, Alt = true, VirtualKey = 0x48 };
            ToggleConsole ??= new HotkeyBinding { Ctrl = true, Alt = true, VirtualKey = 0x53 };

            WallpaperFolders ??= new List<string>();
            WallpaperPaths ??= new List<string>();
            DeduplicateWallpaperSources();

            if (string.IsNullOrWhiteSpace(UiThemeId)) UiThemeId = "cloud_blue";
            if (string.IsNullOrWhiteSpace(ActiveSkinId)) ActiveSkinId = "dunhuang_feitian_photoreal";
            if (SlideshowIntervalSec < 10) SlideshowIntervalSec = 60;
            AutoRestoreThreshold = Math.Clamp(AutoRestoreThreshold, 1, 20);
            if (float.IsNaN(RestoreWaitSeconds) || float.IsInfinity(RestoreWaitSeconds)) RestoreWaitSeconds = 3.5f;
            RestoreWaitSeconds = Math.Clamp(RestoreWaitSeconds, 1.0f, 30.0f);
            if (float.IsNaN(MusicVolumeLinear) || float.IsInfinity(MusicVolumeLinear)) MusicVolumeLinear = 0.65f;
            MusicVolumeLinear = Math.Clamp(MusicVolumeLinear, 0.0f, 1.0f);
        }

        public static AppConfig Load()
        {
            string absPath = ProjectSettings.GlobalizePath(ConfigPath);
            if (System.IO.File.Exists(absPath))
            {
                try
                {
                    string raw = System.IO.File.ReadAllText(absPath);
                    var cfg = JsonSerializer.Deserialize<AppConfig>(raw);
                    if (cfg != null)
                    {
                        cfg.Sanitize();
                        return cfg;
                    }
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"[AppConfig] Load error (backing up corrupt file): {ex.Message}");
                    try { System.IO.File.Copy(absPath, absPath + ".bak", overwrite: true); } catch { }
                }
            }
            var def = new AppConfig();
            def.Sanitize();
            def.Save();
            return def;
        }

        public static string NormalizePath(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return "";
            try { return System.IO.Path.GetFullPath(p.Trim()).TrimEnd('\\', '/'); }
            catch { return p.Trim().TrimEnd('\\', '/'); }
        }

        public bool TryAddWallpaperFolder(string dir)
        {
            string norm = NormalizePath(dir);
            if (string.IsNullOrEmpty(norm)) return false;
            foreach (var existing in WallpaperFolders)
            {
                if (NormalizePath(existing).Equals(norm, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            WallpaperFolders.Add(norm);
            return true;
        }

        public void DeduplicateWallpaperSources()
        {
            var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var cleanDirs = new List<string>();
            foreach (var d in WallpaperFolders)
            {
                string n = NormalizePath(d);
                if (!string.IsNullOrEmpty(n) && seenDirs.Add(n)) cleanDirs.Add(n);
            }
            WallpaperFolders = cleanDirs;

            var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var cleanFiles = new List<string>();
            foreach (var f in WallpaperPaths)
            {
                string n = NormalizePath(f);
                if (!string.IsNullOrEmpty(n) && seenFiles.Add(n)) cleanFiles.Add(n);
            }
            WallpaperPaths = cleanFiles;
        }

        public void ClearAllWallpapers()
        {
            WallpaperFolders.Clear();
            WallpaperPaths.Clear();
            CustomWallpaperEnabled = false;
            Save();
        }

        public void Save()
        {
            try
            {
                string absPath = ProjectSettings.GlobalizePath(ConfigPath);
                string dir = System.IO.Path.GetDirectoryName(absPath);
                if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
                string tmp = absPath + ".tmp";
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                System.IO.File.WriteAllText(tmp, json);
                System.IO.File.Move(tmp, absPath, overwrite: true);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[AppConfig] Save error: {ex.Message}");
            }
        }
    }
}
