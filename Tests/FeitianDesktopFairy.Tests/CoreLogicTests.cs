using System.Collections.Generic;
using Xunit;
using FeitianDesktop;

namespace FeitianDesktopFairy.Tests
{
    public class CoreLogicTests
    {
        [Fact]
        public void AppConfig_NormalizePath_TrimsTrailingSlashesAndWhitespace()
        {
            string p1 = AppConfig.NormalizePath(@"  C:\Wallpapers\Nature\  ");
            string p2 = AppConfig.NormalizePath(@"C:\Wallpapers\Nature");
            Assert.Equal(p2, p1);
            Assert.Equal("", AppConfig.NormalizePath("   "));
        }

        [Fact]
        public void AppConfig_TryAddWallpaperFolder_DeduplicatesCaseInsensitively()
        {
            var cfg = new AppConfig();
            Assert.True(cfg.TryAddWallpaperFolder(@"C:\Wallpapers\Dunhuang\"));
            Assert.False(cfg.TryAddWallpaperFolder(@"c:\wallpapers\dunhuang"));
            Assert.Single(cfg.WallpaperFolders);
        }

        [Fact]
        public void AppConfig_Sanitize_ClampsInvalidNumbersAndRepairsNullHotkeys()
        {
            var cfg = new AppConfig
            {
                TogglePause = null,
                TriggerSweep = null,
                SlideshowIntervalSec = 2,
                AutoRestoreThreshold = 999,
                RestoreWaitSeconds = float.NaN,
                MusicVolumeLinear = 4.5f,
                UiThemeId = "   ",
                WallpaperFolders = new List<string> { @"C:\A\", @"c:\a", "" }
            };

            cfg.Sanitize();

            Assert.NotNull(cfg.TogglePause);
            Assert.NotNull(cfg.TriggerSweep);
            Assert.Equal(60, cfg.SlideshowIntervalSec);
            Assert.Equal(AppConfig.MaxAutoRestoreThreshold, cfg.AutoRestoreThreshold);
            Assert.Equal(3.5f, cfg.RestoreWaitSeconds);
            Assert.Equal(1.0f, cfg.MusicVolumeLinear);
            Assert.Equal("cloud_blue", cfg.UiThemeId);
            Assert.Single(cfg.WallpaperFolders);
        }

        [Theory]
        [InlineData(true, true, false, 0x50, "Ctrl + Alt + P")]
        [InlineData(false, false, true, 0x70, "Shift + F1")]
        [InlineData(false, false, false, 0x20, "Space")]
        [InlineData(false, false, false, 0x1B, "Esc")]
        public void HotkeyBinding_ToDisplayString_FormatsAccurately(bool ctrl, bool alt, bool shift, int vk, string expected)
        {
            var hk = new HotkeyBinding { Ctrl = ctrl, Alt = alt, Shift = shift, VirtualKey = vk };
            Assert.Equal(expected, hk.ToDisplayString());
        }

        [Fact]
        public void MusicManager_LooksLikeMp3_ValidatesId3AndMpegSyncHeaders()
        {
            Assert.True(MusicManager.LooksLikeMp3(new byte[] { (byte)'I', (byte)'D', (byte)'3', 0x03 }));
            Assert.True(MusicManager.LooksLikeMp3(new byte[] { 0xFF, 0xFB, 0x90, 0x00 }));
            Assert.False(MusicManager.LooksLikeMp3(new byte[] { 0x89, 0x50, 0x4E, 0x47 })); // PNG header
            Assert.False(MusicManager.LooksLikeMp3(new byte[] { 0x00, 0x01 }));
            Assert.False(MusicManager.LooksLikeMp3(null));
        }

        [Fact]
        public void AppConfig_SchemaVersion_UpgradesFromV0ToCurrent()
        {
            var cfg = new AppConfig { SchemaVersion = 0, VisualOnlyMode = true };
            cfg.Sanitize();
            Assert.Equal(AppConfig.CurrentSchemaVersion, cfg.SchemaVersion);
            Assert.True(cfg.VisualOnlyMode);
        }

        [Fact]
        public void RecoveryLedger_ParseJson_SupportsBothV0ArrayAndV1Wrapper()
        {
            string v0 = "[{\"Label\":\"Notes\",\"FilePath\":\"C:\\\\Notes.txt\",\"ScreenX\":100,\"ScreenY\":200}]";
            var list0 = Win32DesktopBridge.ParseRecoveryLedgerJson(v0);
            Assert.Single(list0);
            Assert.Equal("Notes", list0[0].Label);

            string v1 = "{\"SchemaVersion\":1,\"Entries\":[{\"Label\":\"Docs\",\"FilePath\":\"C:\\\\Docs\",\"ScreenX\":300,\"ScreenY\":400}]}";
            var list1 = Win32DesktopBridge.ParseRecoveryLedgerJson(v1);
            Assert.Single(list1);
            Assert.Equal("Docs", list1[0].Label);
        }

        [Fact]
        public void RecoveryLedger_MakeLedgerKey_DisambiguatesDuplicateLabelsByPath()
        {
            string k1 = Win32DesktopBridge.MakeLedgerKey("Report", @"C:\Users\A\Desktop\Report.pdf", 1);
            string k2 = Win32DesktopBridge.MakeLedgerKey("Report", @"C:\Users\Public\Desktop\Report.docx", 2);
            Assert.NotEqual(k1, k2);
        }

        [Fact]
        public void RecoveryLedger_ClampToVirtualWorkArea_ClampsDisconnectedMonitorCoords()
        {
            var (x, y) = Win32DesktopBridge.ClampToVirtualWorkArea(5200, -400, 0, 0, 1920, 1080);
            Assert.InRange(x, 16, 1840);
            Assert.InRange(y, 16, 980);
        }

        [Fact]
        public void AppLogger_WriteEntry_RotatesLogsWhenExceedingMaxBytes()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "FeitianLoggerTest_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                AppLogger.WriteEntry("INFO", new string('A', 120), dir, maxBytes: 80);
                AppLogger.WriteEntry("WARN", new string('B', 120), dir, maxBytes: 80);
                AppLogger.WriteEntry("ERROR", new string('C', 120), dir, maxBytes: 80);
                Assert.True(System.IO.File.Exists(System.IO.Path.Combine(dir, "app.log")));
                Assert.True(System.IO.File.Exists(System.IO.Path.Combine(dir, "app.log.1")));
                Assert.True(System.IO.File.Exists(System.IO.Path.Combine(dir, "app.log.2")));
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        [Theory]
        [InlineData(1280f, 720f)]
        [InlineData(1366f, 768f)]
        [InlineData(1920f, 1080f)]
        [InlineData(2560f, 1600f)]
        [InlineData(3440f, 1440f)]
        public void PhotorealFairy2D_ComputeDisplaySizeForScreen_FitsSmallLaptopsAndLargeDisplays(float w, float h)
        {
            float small = PhotorealFairy2D.ComputeDisplaySizeForScreen(new Godot.Vector2(w, h), "small");
            float medium = PhotorealFairy2D.ComputeDisplaySizeForScreen(new Godot.Vector2(w, h), "medium");
            float large = PhotorealFairy2D.ComputeDisplaySizeForScreen(new Godot.Vector2(w, h), "large");

            Assert.True(small < medium, $"Expected small ({small}) < medium ({medium}) on {w}x{h}");
            Assert.True(medium <= large, $"Expected medium ({medium}) <= large ({large}) on {w}x{h}");

            foreach (float size in new[] { small, medium, large })
            {
                Assert.InRange(size, 140f, 520f);
                float safeHalfW = size * 0.54f + 16f;
                float safeHalfH = size * 0.54f + 18f;
                // Fairy full bounding box (even on "large") must stay strictly under 49% of screen width & height
                Assert.True(safeHalfW * 2f <= w * 0.49f, $"Width {safeHalfW * 2f} too wide for {w}x{h}");
                Assert.True(safeHalfH * 2f <= h * 0.49f, $"Height {safeHalfH * 2f} too tall for {w}x{h}");
            }
        }

        [Fact]
        public void AppConfig_FairySizePreset_SanitizesUnknownValuesToMedium()
        {
            var cfg = new AppConfig { FairySizePreset = "giant" };
            cfg.Sanitize();
            Assert.Equal("medium", cfg.FairySizePreset);

            cfg.FairySizePreset = "large";
            cfg.Sanitize();
            Assert.Equal("large", cfg.FairySizePreset);
        }

        [Fact]
        public void Win32DesktopBridge_DetectTaskbarRestart_TracksExplorerRestartAcrossMissingWindow()
        {
            long hwnd = 0;
            uint pid = 0;

            // Initial capture does not trigger restart
            Assert.False(Win32DesktopBridge.DetectTaskbarRestart(ref hwnd, ref pid, 1001, 5000));
            Assert.Equal(1001, hwnd);
            Assert.Equal(5000u, pid);

            // Stable taskbar
            Assert.False(Win32DesktopBridge.DetectTaskbarRestart(ref hwnd, ref pid, 1001, 5000));

            // Explorer momentarily gone (hwnd=0) must NOT clobber tracked identity
            Assert.False(Win32DesktopBridge.DetectTaskbarRestart(ref hwnd, ref pid, 0, 0));
            Assert.Equal(1001, hwnd);
            Assert.Equal(5000u, pid);

            // Explorer returns with new hwnd & pid -> detected!
            Assert.True(Win32DesktopBridge.DetectTaskbarRestart(ref hwnd, ref pid, 2002, 6000));
            Assert.Equal(2002, hwnd);
            Assert.Equal(6000u, pid);

            // Even if Windows reuses hwnd, a new pid still triggers restart
            Assert.True(Win32DesktopBridge.DetectTaskbarRestart(ref hwnd, ref pid, 2002, 7000));
            Assert.Equal(7000u, pid);
        }

        [Fact]
        public void Win32DesktopBridge_IsOutsideVirtualDesktop_RejectsSecondaryMonitorCoords()
        {
            // Dual-monitor virtual desktop: DISPLAY1 (3440x1440) + DISPLAY2 (2160x3840) => 0..5600 x 0..3840
            Assert.False(Win32DesktopBridge.IsOutsideVirtualDesktop(5500, 3700, 0, 0, 5600, 3840));
            Assert.False(Win32DesktopBridge.IsOutsideVirtualDesktop(3500, 200, 0, 0, 5600, 3840));
            Assert.True(Win32DesktopBridge.IsOutsideVirtualDesktop(8000, 6240, 0, 0, 5600, 3840));
            Assert.True(Win32DesktopBridge.IsOutsideVirtualDesktop(-4000, -4000, 0, 0, 5600, 3840));
        }

        [Fact]
        public void SkinDefinition_IsJadeRabbitMode_DistinguishesBehaviorModes()
        {
            var defaultSkin = new SkinDefinition { Id = "dunhuang_feitian_photoreal" };
            var changeSkin = new SkinDefinition { Id = "change_yutu", BehaviorMode = "jade_rabbit" };

            Assert.False(defaultSkin.IsJadeRabbitMode);
            Assert.True(changeSkin.IsJadeRabbitMode);
        }

        [Fact]
        public void PhotorealFairy2D_ComputeParabolicLeap_PeaksAtMidpointAndLandsOnTarget()
        {
            var start = new Godot.Vector2(1000f, 500f);
            var end = new Godot.Vector2(400f, 500f);

            var p0 = PhotorealFairy2D.ComputeParabolicLeap(start, end, 0f, 120f);
            var pMid = PhotorealFairy2D.ComputeParabolicLeap(start, end, 0.5f, 120f);
            var p1 = PhotorealFairy2D.ComputeParabolicLeap(start, end, 1f, 120f);

            Assert.Equal(start.X, p0.X, 1);
            Assert.Equal(start.Y, p0.Y, 1);
            Assert.Equal(700f, pMid.X, 1);
            Assert.Equal(380f, pMid.Y, 1);
            Assert.Equal(end.X, p1.X, 1);
            Assert.Equal(end.Y, p1.Y, 1);
        }

        [Fact]
        public void PhotorealFairy2D_OrderIndicesByNearestNeighbor_BuildsContinuousSpreeRoute()
        {
            var pts = new[]
            {
                new Godot.Vector2(800f, 400f), // idx 0 (far)
                new Godot.Vector2(150f, 120f), // idx 1 (closest to start)
                new Godot.Vector2(240f, 200f), // idx 2 (next closest)
                new Godot.Vector2(360f, 260f), // idx 3 (third)
            };

            var route = PhotorealFairy2D.OrderIndicesByNearestNeighbor(new Godot.Vector2(100f, 100f), pts, 3);
            Assert.Equal(new[] { 1, 2, 3 }, route);
        }

        [Fact]
        public void AppConfig_ComputeEffectiveBatchLimit_CapsAtEightAndUsesAvailableWhenFewer()
        {
            Assert.Equal(8, AppConfig.ComputeEffectiveBatchLimit(99, 25));
            Assert.Equal(8, AppConfig.ComputeEffectiveBatchLimit(8, 12));
            Assert.Equal(3, AppConfig.ComputeEffectiveBatchLimit(8, 3));
            Assert.Equal(1, AppConfig.ComputeEffectiveBatchLimit(0, 5));
            Assert.Equal(8, AppConfig.ComputeEffectiveBatchLimit(8, 0));
        }

        [Fact]
        public void SantaSleigh_ModeAndVanishCount_EnsuresAtLeastEightOrAllAvailable()
        {
            var santaSkin = new SkinDefinition { Id = "santa_reindeer", BehaviorMode = "santa_sleigh" };
            Assert.True(santaSkin.IsSantaSleighMode);
            Assert.False(santaSkin.IsJadeRabbitMode);

            Assert.Equal(8, MainDesktopOverlay.ComputeSantaVanishCount(3, 20));
            Assert.Equal(8, MainDesktopOverlay.ComputeSantaVanishCount(8, 12));
            Assert.Equal(5, MainDesktopOverlay.ComputeSantaVanishCount(8, 5));
            Assert.Equal(0, MainDesktopOverlay.ComputeSantaVanishCount(8, 0));
        }

        [Fact]
        public void TrayConsoleWindow_ComputeTrayMenuPosition_ClampsAboveBottomTaskbarAndInsideScreen()
        {
            var bounds = new Godot.Rect2I(0, 0, 3440, 1392);
            var menuSz = new Godot.Vector2I(228, 316);

            // Right-clicking near bottom-right system tray (3380, 1410) must open cleanly above taskbar & inside bounds
            var pos = TrayConsoleWindow.ComputeTrayMenuPosition(new Godot.Vector2I(3380, 1410), menuSz, bounds);
            Assert.InRange(pos.X, 8, 3440 - 228 - 8);
            Assert.InRange(pos.Y, 8, 1392 - 316 - 8);

            // Right-clicking near top edge (500, 10) opens cleanly below cursor inside bounds
            var topPos = TrayConsoleWindow.ComputeTrayMenuPosition(new Godot.Vector2I(500, 10), menuSz, bounds);
            Assert.InRange(topPos.X, 8, 3440 - 228 - 8);
            Assert.Equal(18, topPos.Y);
        }

        [Fact]
        public void PhotorealFairy2D_ComputeDisplaySizeForScreen_NeverThrowsOnZeroStartupViewport()
        {
            float normal = PhotorealFairy2D.ComputeDisplaySizeForScreen(Godot.Vector2.Zero, "medium", isWideSleigh: false);
            float santa = PhotorealFairy2D.ComputeDisplaySizeForScreen(Godot.Vector2.Zero, "medium", isWideSleigh: true);
            float tinySanta = PhotorealFairy2D.ComputeDisplaySizeForScreen(new Godot.Vector2(300f, 300f), "large", isWideSleigh: true);

            Assert.InRange(normal, 140f, 520f);
            Assert.InRange(santa, 260f, 680f);
            Assert.InRange(tinySanta, 260f, 680f);
        }
    }
}
