using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace FeitianDesktop
{
    /// <summary>
    /// 壁纸缩放模式（映射至 Windows IDesktopWallpaper 布局枚举）。
    /// </summary>
    public enum WallpaperFitMode
    {
        Cover = 0,   // 填充
        Contain = 1, // 适应
        Stretch = 2, // 拉伸
        Center = 3,  // 居中
        Span = 4     // 跨区
    }

    /// <summary>
    /// 多显示器壁纸分发模式。
    /// </summary>
    public enum WallpaperMultiScreenMode
    {
        SyncAll = 0,     // 全部同步
        Independent = 1, // 每屏独立
        SpanAcross = 2,  // 跨屏拼接
        PrimaryOnly = 3  // 仅主屏
    }

    /// <summary>
    /// 全局用户配置模型（持久化至 user://app_config.json，采用原子临时文件写盘与损坏自动备份）。
    /// </summary>
    public class AppConfig
    {
        /// <summary>当前配置数据结构版本号，用于后续平滑迁移。</summary>
        public const int CurrentSchemaVersion = 1;
        /// <summary>单轮最多允许打落的桌面图标数量上限（桌面不足时按实际数量打落并立即拾取恢复）。</summary>
        public const int MaxAutoRestoreThreshold = 8;
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        // ===== 全局快捷键配置 =====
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
        public bool VisualOnlyMode { get; set; } = false; // Skip explorer.exe IPC for 3rd-party desktop organizers / strict AV

        // Skin & UI Theme
        public string ActiveSkinId { get; set; } = "dunhuang_feitian_photoreal";
        public string FairySizePreset { get; set; } = "medium"; // small, medium, large
        public string UiThemeId { get; set; } = "cloud_blue"; // cloud_blue, dunhuang_jade, sakura_pink, violet_mist, obsidian_dark

        // ===== 壁纸轮播与多屏显示配置 =====
        public bool CustomWallpaperEnabled { get; set; } = false;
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

        /// <summary>
        /// 清洗并修复反序列化后的配置字段（补齐空快捷键、裁剪越界数值与 NaN、升级版本号、去重壁纸路径）。
        /// </summary>
        public void Sanitize()
        {
            if (SchemaVersion < CurrentSchemaVersion)
                SchemaVersion = CurrentSchemaVersion;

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
            if (FairySizePreset != "small" && FairySizePreset != "medium" && FairySizePreset != "large")
                FairySizePreset = "medium";
            if (SlideshowIntervalSec < 10) SlideshowIntervalSec = 60;
            AutoRestoreThreshold = Math.Clamp(AutoRestoreThreshold, 1, MaxAutoRestoreThreshold);
            if (float.IsNaN(RestoreWaitSeconds) || float.IsInfinity(RestoreWaitSeconds)) RestoreWaitSeconds = 3.5f;
            RestoreWaitSeconds = Math.Clamp(RestoreWaitSeconds, 1.0f, 30.0f);
            if (float.IsNaN(MusicVolumeLinear) || float.IsInfinity(MusicVolumeLinear)) MusicVolumeLinear = 0.65f;
            MusicVolumeLinear = Math.Clamp(MusicVolumeLinear, 0.0f, 1.0f);
        }

        /// <summary>
        /// 从磁盘加载用户配置；若 JSON 损坏则自动备份为 .bak 并重建默认配置。
        /// </summary>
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

        /// <summary>
        /// 计算本轮实际需要打落的图标数量：严格受限于最多 8 个；若桌面可用图标不足，则有几个打落几个。
        /// </summary>
        public static int ComputeEffectiveBatchLimit(int configuredThreshold, int totalAvailableIcons)
        {
            int capped = Math.Clamp(configuredThreshold, 1, MaxAutoRestoreThreshold);
            if (totalAvailableIcons <= 0) return capped;
            return Math.Min(capped, totalAvailableIcons);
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

        /// <summary>
        /// 原子写盘保存配置（先写入 .tmp 并强制刷盘，再原子替换目标文件，避免断电截断）。
        /// </summary>
        public void Save()
        {
            try
            {
                string absPath = ProjectSettings.GlobalizePath(ConfigPath);
                string dir = System.IO.Path.GetDirectoryName(absPath);
                if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
                string tmp = absPath + ".tmp";
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                using (var fs = new System.IO.FileStream(tmp, System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.None))
                using (var sw = new System.IO.StreamWriter(fs, new System.Text.UTF8Encoding(false)))
                {
                    sw.Write(json);
                    sw.Flush();
                    fs.Flush(flushToDisk: true);
                }
                System.IO.File.Move(tmp, absPath, overwrite: true);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[AppConfig] Save error: {ex.Message}");
            }
        }
    }
}
