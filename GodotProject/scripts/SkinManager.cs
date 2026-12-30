using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace FeitianDesktop
{
    public class SkinDefinition
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string FolderPath { get; set; }
        public string ParticleHex { get; set; } = "#FFE08C";
        public string RibbonTopHex { get; set; } = "#E08F61";
        public string RibbonMidHex { get; set; } = "#6BAEA3";
        public string RibbonBotHex { get; set; } = "#E69966";
        public bool IsPhotoreal2D { get; set; } = true;
    }

    /// <summary>
    /// Discovers photorealistic multi-pose 2.5D character skins under skins/<folder>/.
    /// Every folder containing pose_idle.png (plus optional pose_whip.png, pose_pickup.png, skin.json)
    /// is automatically registered and selectable in the Console Window.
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
