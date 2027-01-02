using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace FeitianDesktop
{
    /// <summary>
    /// 皮肤元数据定义（对应 skins/&lt;目录名&gt;/skin.json）。
    /// </summary>
    public class SkinDefinition
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string FolderPath { get; set; }
        public string BehaviorMode { get; set; } = "ribbon_whip";
        public string ParticleHex { get; set; } = "#FFE08C";
        public string RibbonTopHex { get; set; } = "#E08F61";
        public string RibbonMidHex { get; set; } = "#6BAEA3";
        public string RibbonBotHex { get; set; } = "#E69966";
        public bool IsPhotoreal2D { get; set; } = true;

        public bool IsJadeRabbitMode =>
            string.Equals(BehaviorMode, "jade_rabbit", StringComparison.OrdinalIgnoreCase);

        public bool IsSantaSleighMode =>
            string.Equals(BehaviorMode, "santa_sleigh", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 外部写实 2.5D 皮肤扫描器：自动发现 skins/&lt;子目录&gt;/ 下包含 pose_idle.png 的皮肤包。
    /// 独立发布运行模式下优先读取与 .exe 同级的可写 skins/ 目录，支持用户热插拔换肤。
    /// </summary>
    public class SkinManager
    {
        public List<SkinDefinition> AvailableSkins { get; } = new();

        public static string GetSkinsRootDir()
        {
            // When running as a standalone exported .exe, prefer the writable "skins" folder right next to the executable!
            string exeDir = Path.GetDirectoryName(OS.GetExecutablePath()) ?? "";
            if (!string.IsNullOrEmpty(exeDir))
            {
                string portableSkins = Path.Combine(exeDir, "skins");
                if (Directory.Exists(portableSkins))
                    return portableSkins;
            }
            string projectSkins = ProjectSettings.GlobalizePath("res://skins");
            if (Directory.Exists(projectSkins))
                return projectSkins;
            // Fallback: create portable skins folder beside exe so user can drop in new skins
            if (!string.IsNullOrEmpty(exeDir))
            {
                string portableSkins = Path.Combine(exeDir, "skins");
                try { Directory.CreateDirectory(portableSkins); } catch { }
                return portableSkins;
            }
            return projectSkins;
        }

        public void RefreshSkins()
        {
            AvailableSkins.Clear();
            string skinsDir = GetSkinsRootDir();
            if (!Directory.Exists(skinsDir)) return;

            string[] dirs;
            try { dirs = Directory.GetDirectories(skinsDir); }
            catch { return; }

            foreach (var dir in dirs)
            {
                string idlePng = Path.Combine(dir, "pose_idle.png");
                if (!File.Exists(idlePng)) continue;

                string id = Path.GetFileName(dir);
                var skin = new SkinDefinition
                {
                    Id = id,
                    DisplayName = id,
                    FolderPath = dir,
                    IsPhotoreal2D = true
                };

                string meta = Path.Combine(dir, "skin.json");
                if (File.Exists(meta))
                {
                    try
                    {
                        var fi = new FileInfo(meta);
                        if (fi.Length > 0 && fi.Length <= 65536)
                        {
                            var loaded = JsonSerializer.Deserialize<SkinDefinition>(File.ReadAllText(meta));
                            if (loaded != null)
                            {
                                if (!string.IsNullOrWhiteSpace(loaded.DisplayName)) skin.DisplayName = loaded.DisplayName.Trim();
                                if (!string.IsNullOrWhiteSpace(loaded.BehaviorMode)) skin.BehaviorMode = loaded.BehaviorMode.Trim().ToLowerInvariant();
                                if (!string.IsNullOrWhiteSpace(loaded.ParticleHex) && Color.HtmlIsValid(loaded.ParticleHex)) skin.ParticleHex = loaded.ParticleHex;
                                if (!string.IsNullOrWhiteSpace(loaded.RibbonTopHex) && Color.HtmlIsValid(loaded.RibbonTopHex)) skin.RibbonTopHex = loaded.RibbonTopHex;
                                if (!string.IsNullOrWhiteSpace(loaded.RibbonMidHex) && Color.HtmlIsValid(loaded.RibbonMidHex)) skin.RibbonMidHex = loaded.RibbonMidHex;
                                if (!string.IsNullOrWhiteSpace(loaded.RibbonBotHex) && Color.HtmlIsValid(loaded.RibbonBotHex)) skin.RibbonBotHex = loaded.RibbonBotHex;
                            }
                        }
                    }
                    catch { }
                }

                AvailableSkins.Add(skin);
            }
        }

        public SkinDefinition FindById(string id)
        {
            foreach (var s in AvailableSkins)
                if (s.Id == id) return s;
            return AvailableSkins.Count > 0 ? AvailableSkins[0] : null;
        }
    }
}
