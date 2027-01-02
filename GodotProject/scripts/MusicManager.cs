using System;
using System.IO;
using Godot;

namespace FeitianDesktop
{
    /// <summary>
    /// MP3 背景音乐管理器：支持异步后台读取、4 字节文件头校验、100 MB 防 OOM 安全上限、
    /// 单曲循环、音量调节以及全屏工作窗口遮挡自动静音。
    /// </summary>
    public partial class MusicManager : Node
    {
        private const long MaxSafeMp3Bytes = 100L * 1024L * 1024L; // 100 MB OOM safety guard
        private AudioStreamPlayer _player;
        private bool _mutedByOcclusion;
        private float _volumeLinear = 0.65f;
        private int _loadVersion;

        public string CurrentFileName { get; private set; } = "未加载音乐";
        public bool HasStream => _player != null && _player.Stream != null;
        public bool IsPlaying => _player != null && _player.Playing && !_player.StreamPaused;

        public override void _Ready()
        {
            _player = new AudioStreamPlayer { Name = "FeitianMusicPlayer" };
            AddChild(_player);
        }

        public (bool ok, string message) LoadMp3File(string absPath, bool loop, float volumeLinear, bool autoPlay = true)
        {
            _loadVersion++;
            if (_player == null) return (false, "音频播放器尚未初始化");
            if (string.IsNullOrWhiteSpace(absPath) || !File.Exists(absPath))
                return (false, "文件不存在");

            if (!absPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                return (false, "仅支持 .mp3 格式音乐文件");

            try
            {
                var info = new FileInfo(absPath);
                if (info.Length <= 0) return (false, "MP3 文件为空");
                if (info.Length > MaxSafeMp3Bytes) return (false, "MP3 文件过大（超过 100 MB 安全上限）");

                byte[] head = new byte[4];
                using (var fs = File.OpenRead(absPath))
                {
                    if (fs.Read(head, 0, 4) < 4 || !LooksLikeMp3(head))
                        return (false, "文件头校验失败，不是有效的 MP3 音频");
                }

                byte[] data = File.ReadAllBytes(absPath);
                var stream = new AudioStreamMP3 { Data = data, Loop = loop };
                _player.StreamPaused = false;
                _player.Stop();
                _player.Stream = stream;
                SetVolumeLinear(volumeLinear);
                string sizeStr = info.Length >= 1048576
                    ? $"{info.Length / 1048576.0:F2} MB"
                    : $"{info.Length / 1024.0:F0} KB";
                CurrentFileName = $"{info.Name} ({sizeStr})";

                if (autoPlay && !_mutedByOcclusion)
                    _player.Play();

                return (true, $"已加载：{CurrentFileName}");
            }
            catch (Exception ex)
            {
                return (false, $"音乐读取失败：{ex.Message}");
            }
        }

        /// <summary>
        /// Reads MP3 file bytes on a background thread so multi-megabyte music files NEVER stall startup!
        /// </summary>
        public void LoadMp3FileAsync(string absPath, bool loop, float volumeLinear, bool autoPlay, Action<bool, string> onDone)
        {
            int ver = ++_loadVersion;
            if (string.IsNullOrWhiteSpace(absPath) || !File.Exists(absPath))
            {
                onDone?.Invoke(false, "文件不存在");
                return;
            }
            if (!absPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
            {
                onDone?.Invoke(false, "仅支持 .mp3 格式音乐文件");
                return;
            }

            System.Threading.Tasks.Task.Run(() =>
            {
                byte[] data = null;
                string sizeStr = "";
                string fileName = Path.GetFileName(absPath);
                string err = null;
                try
                {
                    var info = new FileInfo(absPath);
                    if (info.Length <= 0) err = "MP3 文件为空";
                    else if (info.Length > MaxSafeMp3Bytes) err = "MP3 文件过大（超过 100 MB 安全上限）";
                    else
                    {
                        byte[] head = new byte[4];
                        using (var fs = File.OpenRead(absPath))
                        {
                            if (fs.Read(head, 0, 4) < 4 || !LooksLikeMp3(head))
                                err = "文件头校验失败，不是有效的 MP3 音频";
                        }
                        if (err == null)
                        {
                            data = File.ReadAllBytes(absPath);
                            sizeStr = info.Length >= 1048576 ? $"{info.Length / 1048576.0:F2} MB" : $"{info.Length / 1024.0:F0} KB";
                        }
                    }
                }
                catch (Exception ex) { err = ex.Message; }

                Callable.From(() =>
                {
                    if (ver != _loadVersion || !IsInstanceValid(this) || _player == null) return;
                    if (data == null)
                    {
                        onDone?.Invoke(false, err ?? "音乐加载失败");
                        return;
                    }
                    var stream = new AudioStreamMP3 { Data = data, Loop = loop };
                    _player.StreamPaused = false;
                    _player.Stop();
                    _player.Stream = stream;
                    SetVolumeLinear(volumeLinear);
                    CurrentFileName = $"{fileName} ({sizeStr})";
                    if (autoPlay && !_mutedByOcclusion) _player.Play();
                    onDone?.Invoke(true, $"已加载：{CurrentFileName}");
                }).CallDeferred();
            });
        }

        public void SetPlaying(bool play)
        {
            if (_player == null || _player.Stream == null) return;
            if (play)
            {
                if (_player.StreamPaused) _player.StreamPaused = false;
                else if (!_player.Playing) _player.Play();
            }
            else
            {
                _player.StreamPaused = false;
                _player.Stop();
            }
        }

        public bool TogglePause()
        {
            if (_player == null || _player.Stream == null) return false;
            if (_player.Playing && !_player.StreamPaused)
            {
                _player.StreamPaused = true;
                return false;
            }
            if (_player.StreamPaused)
            {
                _player.StreamPaused = false;
                return true;
            }
            _player.StreamPaused = false;
            _player.Play();
            return _player.Playing;
        }

        public void SetLoop(bool loop)
        {
            if (_player?.Stream is AudioStreamMP3 mp3)
                mp3.Loop = loop;
        }

        public void SetVolumeLinear(float linear)
        {
            _volumeLinear = Mathf.Clamp(linear, 0.0001f, 1.0f);
            ApplyEffectiveVolume();
        }

        public void SetOccludedMute(bool muted)
        {
            if (_mutedByOcclusion == muted) return;
            _mutedByOcclusion = muted;
            ApplyEffectiveVolume();
        }

        private void ApplyEffectiveVolume()
        {
            if (_player == null) return;
            _player.VolumeDb = _mutedByOcclusion ? -80f : Mathf.LinearToDb(_volumeLinear);
        }

        public static bool LooksLikeMp3(byte[] b)
        {
            if (b == null || b.Length < 4) return false;
            // ID3v2 tag header ("ID3") or MPEG audio frame sync (11 set bits: 0xFF 0xE0)
            if (b[0] == (byte)'I' && b[1] == (byte)'D' && b[2] == (byte)'3') return true;
            if (b[0] == 0xFF && (b[1] & 0xE0) == 0xE0) return true;
            return false;
        }
    }
}
