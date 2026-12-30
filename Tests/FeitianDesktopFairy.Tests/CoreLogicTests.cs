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
            Assert.Equal(20, cfg.AutoRestoreThreshold);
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
    }
}
