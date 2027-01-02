using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace FeitianDesktop
{
    public readonly struct ConsoleThemePalette
    {
        public string Id { get; init; }
        public string Name { get; init; }
        public bool IsDark { get; init; }
        public Color BgCanvas { get; init; }
        public Color BgCard { get; init; }
        public Color BgSubtle { get; init; }
        public Color BorderCard { get; init; }
        public Color BorderControl { get; init; }
        public Color Accent { get; init; }
        public Color AccentHover { get; init; }
        public Color AccentPressed { get; init; }
        public Color AccentSoft { get; init; }
        public Color PillNeutral { get; init; }
        public Color PillNeutralHover { get; init; }
        public Color PillNeutralPressed { get; init; }
        public Color TextPrimary { get; init; }
        public Color TextMuted { get; init; }
        public Color BannerBg { get; init; }
        public Color BannerBorder { get; init; }
        public Color BannerText { get; init; }
        public Color Divider { get; init; }
    }

    /// <summary>
    /// 5 套高对比度主题的独立控制台窗口与 Windows 系统托盘图标管理器：
    /// - 顶部敦煌飞天圆形头像 Hero 卡片、分段式导航与懒加载页签（大幅缩短启动耗时）；
    /// - 自绘抗锯齿圆角矢量复选框、双向同步的有状态操作按钮（暂停/隐藏/播放/捡回）与顶部即时反馈提示条；
    /// - 所有界面状态显式覆写高对比度配色，确保任意浅色/暗夜主题下文字清晰可读。
    /// </summary>
    public partial class TrayConsoleWindow : Node
    {
        public event Action<string> OnActionRequested;
        public event Action<int> OnMonitorSelected;
        public event Action<string> OnSkinSelected;
        public event Action<string> OnFairySizePresetSelected;
        public event Action OnSkinsRefreshRequested;
        public event Action<bool> OnWallpaperConfigChanged;
        public event Action OnWallpaperPrevRequested;
        public event Action OnWallpaperNextRequested;
        public event Action OnWallpaperRandomRequested;
        public event Action OnWallpaperClearRequested;
        public event Action<string> OnMp3ImportRequested;
        public event Action<bool> OnMusicPlayToggled;
        public event Action OnMusicPauseToggled;
        public event Action<float> OnMusicVolumeChanged;
        public event Action<bool> OnMusicLoopChanged;
        public event Action<string, HotkeyBinding> OnHotkeyRebound;
        public event Action OnSafeQuitRequested;

        private static readonly ConsoleThemePalette[] Themes =
        {
            new()
            {
                Id = "dunhuang_jade", Name = "敦煌青绿", IsDark = false,
                BgCanvas = new("#EFF5F2"), BgCard = new("#FFFFFF"), BgSubtle = new("#E4EFE9"),
                BorderCard = new("#CFE0D7"), BorderControl = new("#BDD3C8"),
                Accent = new("#1F8374"), AccentHover = new("#186E61"), AccentPressed = new("#12574D"), AccentSoft = new("#DFF2EE"),
                PillNeutral = new("#EEF4F1"), PillNeutralHover = new("#DFECE6"), PillNeutralPressed = new("#CDE0D7"),
                TextPrimary = new("#172623"), TextMuted = new("#4C635D"),
                BannerBg = new("#FBF4E4"), BannerBorder = new("#D9A64C"), BannerText = new("#7C530D"),
                Divider = new("#DCE9E2")
            },
            new()
            {
                Id = "cloud_blue", Name = "晴空蔚蓝", IsDark = false,
                BgCanvas = new("#EFF4FA"), BgCard = new("#FFFFFF"), BgSubtle = new("#E4ECF6"),
                BorderCard = new("#D0DDEB"), BorderControl = new("#BCCCE0"),
                Accent = new("#1277E1"), AccentHover = new("#0D62BD"), AccentPressed = new("#094E99"), AccentSoft = new("#E1EFFD"),
                PillNeutral = new("#EDF2F8"), PillNeutralHover = new("#DFE8F4"), PillNeutralPressed = new("#CCDBEE"),
                TextPrimary = new("#18222F"), TextMuted = new("#506073"),
                BannerBg = new("#E7F7EE"), BannerBorder = new("#46B277"), BannerText = new("#146E42"),
                Divider = new("#E1EAF3")
            },
            new()
            {
                Id = "sakura_pink", Name = "樱花淡粉", IsDark = false,
                BgCanvas = new("#FBF3F6"), BgCard = new("#FFFFFF"), BgSubtle = new("#F4E4EB"),
                BorderCard = new("#EAD0DB"), BorderControl = new("#DDBBC9"),
                Accent = new("#D14B7B"), AccentHover = new("#B53865"), AccentPressed = new("#942A50"), AccentSoft = new("#FCE6EE"),
                PillNeutral = new("#F8ECF1"), PillNeutralHover = new("#F0DCE4"), PillNeutralPressed = new("#E4C8D4"),
                TextPrimary = new("#2E1A22"), TextMuted = new("#6E505C"),
                BannerBg = new("#FFF1F6"), BannerBorder = new("#DD7DA0"), BannerText = new("#9A2550"),
                Divider = new("#F1DFE6")
            },
            new()
            {
                Id = "violet_mist", Name = "暮紫星云", IsDark = false,
                BgCanvas = new("#F3F1FA"), BgCard = new("#FFFFFF"), BgSubtle = new("#E8E3F6"),
                BorderCard = new("#D7CFF0"), BorderControl = new("#C3B7E6"),
                Accent = new("#6F4ED9"), AccentHover = new("#5A3AC0"), AccentPressed = new("#472BA1"), AccentSoft = new("#ECE6FC"),
                PillNeutral = new("#EFEBF9"), PillNeutralHover = new("#E3DCF5"), PillNeutralPressed = new("#D3C8EE"),
                TextPrimary = new("#201933"), TextMuted = new("#5A5172"),
                BannerBg = new("#EFEBFD"), BannerBorder = new("#947CE6"), BannerText = new("#4B2CA8"),
                Divider = new("#E4DFF3")
            },
            new()
            {
                Id = "obsidian_dark", Name = "曜石暗夜", IsDark = true,
                BgCanvas = new("#11161E"), BgCard = new("#1A222E"), BgSubtle = new("#151C26"),
                BorderCard = new("#2C384A"), BorderControl = new("#3A4960"),
                Accent = new("#3A9BFF"), AccentHover = new("#2384EA"), AccentPressed = new("#176AC4"), AccentSoft = new("#1B324B"),
                PillNeutral = new("#242E3E"), PillNeutralHover = new("#303D52"), PillNeutralPressed = new("#3C4C66"),
                TextPrimary = new("#F0F4F8"), TextMuted = new("#9CABB9"),
                BannerBg = new("#153026"), BannerBorder = new("#2F8A5E"), BannerText = new("#7CEAB3"),
                Divider = new("#263244")
            }
        };

        private static readonly Color PauseAmber = new("#D98218");
        private static readonly Color PauseAmberHover = new("#BE6F10");
        private static readonly Color PauseAmberPressed = new("#9E5B0B");

        private static readonly Color HideIndigo = new("#6957D8");
        private static readonly Color HideIndigoHover = new("#5544BE");
        private static readonly Color HideIndigoPressed = new("#43349F");

        private static readonly Color PickupGold = new("#C97A16");
        private static readonly Color PickupGoldHover = new("#B0670E");
        private static readonly Color PickupGoldPressed = new("#915308");

        private ConsoleThemePalette _theme;
        private StatusIndicator _trayIcon;
        private Window _trayMenuWin;
        private PanelContainer _trayMenuRoot;
        private float _trayMenuOpenGuardTimer;
        private bool _suppressTrayMenuHide;
        private Window _consoleWin;
        private PanelContainer _rootBgPanel;

        private TextureRect _heroAvatar;
        private Panel _heroStatusDot;
        private Label _heroStatusText;
        private PanelContainer _bannerPanel;
        private Label _bannerLabel;
        private Label _fairyStatusLabel;
        private Label _musicStatusLabel;
        private Label _wallpaperCountLabel;
        private Label _wallpaperCountdownLabel;
        private Label _folderHeaderLabel;
        private Label _volPercentLabel;
        private VBoxContainer _folderListBox;
        private CheckBox _cbWallpaperEnabled;
        private CheckBox _cbAutoSlide;
        private CheckBox _cbRandomOrder;

        // Stateful buttons for unmistakable visual feedback
        private Button _btnSweep;
        private Button _btnRestore;
        private Button _btnPause;
        private Button _btnHide;
        private Button _btnMusicPlay;
        private Button _btnMusicStop;

        private OptionButton _skinDropdown;
        private OptionButton _monitorDropdown;

        private readonly Dictionary<int, Button> _tabButtons = new();
        private readonly Dictionary<int, Control> _tabPages = new();
        private readonly Dictionary<int, Button> _intervalButtons = new();
        private readonly Dictionary<string, Button> _sizePresetButtons = new();
        private readonly Dictionary<WallpaperFitMode, Button> _fitButtons = new();
        private readonly Dictionary<WallpaperMultiScreenMode, Button> _multiScreenButtons = new();
        private readonly Dictionary<string, Button> _hotkeyButtons = new();
        private readonly Dictionary<Button, int> _flashTokens = new();
        private FileDialog _activeFileDialog;

        // Live mirrored states
        private bool _statePaused;
        private bool _stateHidden;
        private bool _stateSleeping;
        private bool _stateWhipping;
        private bool _statePickingUp;
        private int _stateFallenCount;
        private int _stateBatchLimit = 5;
        private string _statePhaseLabel = "凌空悬停";
        private bool _stateMusicPlaying;

        private string _rebindingAction;
        private string _rebindingPrevText;
        private string _lastFairyStatus = "状态：就绪";
        private string _lastMusicStatus = "当前未加载音乐";
        private string _bannerOverrideNotice = "";
        private string _desktopWarningNotice = "";
        private string _toastText = "";
        private float _toastTimer;
        private int _activeTab = 0;

        private ImageTexture _cachedAvatarTex;
        private string _cachedAvatarSkinId = "";
        private Image _preloadedAvatarSrc;
        private string _preloadedAvatarSkinId = "";
        private TextureRect _bingHeroPreview;
        private Label _bingHeroCaption;
        private Label _bingHeroSub;
        private string _bingPreviewPath = "";
        private int _bingPreviewGen;
        private bool _consolePinned;
        private bool _suppressFocusHide;
        private float _consoleOpenGuardTimer = 0.65f;
        private bool _isDraggingConsole;
        private Vector2I _dragStartMouse;
        private Vector2I _dragStartWinPos;
        private bool _hasCustomConsolePos;
        private Vector2I _customConsolePos;
        private Button _btnPinConsole;
        private VBoxContainer _contentHost;

        public void SetPreloadedAvatarSource(Image idleImg, string skinId)
        {
            _preloadedAvatarSrc = idleImg;
            _preloadedAvatarSkinId = skinId ?? "";
            _cachedAvatarTex = null;
            if (_heroAvatar != null && IsInstanceValid(_heroAvatar)) _heroAvatar.Texture = LoadHeroAvatarTexture();
            RefreshBingHeroPreview(force: true);
        }

        private AppConfig _cfg;
        private GlobalHotkeyManager _hotkeyMgr;
        private SkinManager _skinMgr;
        private WallpaperManager _wallpaperMgr;

        public long ConsoleNativeWindowId =>
            (_consoleWin != null && _consoleWin.Visible && _consoleWin.GetWindowId() != 0)
                ? DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, _consoleWin.GetWindowId())
                : 0;
        public bool IsConsoleVisible => _consoleWin != null && _consoleWin.Visible;
        public bool IsRebinding => _rebindingAction != null;

        public void Initialize(AppConfig cfg, GlobalHotkeyManager hotkeyMgr, SkinManager skinMgr, WallpaperManager wallpaperMgr)
        {
            _cfg = cfg;
            _hotkeyMgr = hotkeyMgr;
            _skinMgr = skinMgr;
            _wallpaperMgr = wallpaperMgr;
            _theme = FindTheme(_cfg.UiThemeId);
            _stateBatchLimit = Math.Clamp(_cfg.AutoRestoreThreshold, 1, AppConfig.MaxAutoRestoreThreshold);
            _lastMusicStatus = string.IsNullOrEmpty(_cfg.MusicFilePath) ? "当前未加载音乐" : Path.GetFileName(_cfg.MusicFilePath);

            BuildSystemTray();
            CreateConsoleWindowHost();
            RebuildConsoleContents();
        }

        private static ConsoleThemePalette FindTheme(string id)
        {
            foreach (var t in Themes)
                if (t.Id == id) return t;
            return Themes[0];
        }

        private void ApplyTheme(string themeId)
        {
            _cfg.UiThemeId = themeId;
            _cfg.Save();
            _theme = FindTheme(themeId);
            RebuildConsoleContents();
            ShowToast($"🎨 已切换界面配色：{_theme.Name}");
        }

        public void ShowToast(string message, float durationSec = 2.6f)
        {
            _toastText = message ?? "";
            _toastTimer = durationSec;
            RefreshBannerAppearance();
        }

        public void SyncFairyState(bool isPaused, bool isHidden, bool isSleeping, int fallenCount, int batchLimit, string phaseLabel, bool isWhipping, bool isPickingUp)
        {
            _statePaused = isPaused;
            _stateHidden = isHidden;
            _stateSleeping = isSleeping;
            _stateFallenCount = fallenCount;
            _stateBatchLimit = Mathf.Max(1, batchLimit);
            _statePhaseLabel = string.IsNullOrEmpty(phaseLabel) ? "运行中" : phaseLabel;
            _stateWhipping = isWhipping;
            _statePickingUp = isPickingUp;
            RefreshStatefulButtons();
            RefreshHeroHeader();
        }

        public void SyncMusicPlaying(bool isPlaying)
        {
            _stateMusicPlaying = isPlaying;
            RefreshMusicButtons();
            if (_trayMenuWin != null && IsInstanceValid(_trayMenuWin) && _trayMenuWin.Visible)
                RebuildTrayContextMenuContents();
        }

        private string GetTrayMusicMenuLabel() => _stateMusicPlaying ? "⏸  暂停音乐" : "▶  继续 / 播放音乐";

        private void BuildSystemTray()
        {
            // Do NOT bind StatusIndicator.Menu on Windows: Godot 4.4's NativeMenuWindows::popup()
            // uses the main overlay HWND (which has WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | HWND_BOTTOM),
            // causing Windows TrackPopupMenuEx to fail focus/clicks on right-click.
            // Leaving Menu unset routes BOTH Left and Right clicks cleanly to Pressed!
            _trayIcon = new StatusIndicator
            {
                Name = "FeitianTrayIcon",
                Tooltip = "敦煌飞天桌面精灵（左键控制台 / 右键快捷菜单）",
                Icon = CreateGoldenLotusTrayIcon()
            };
            _trayIcon.Pressed += (btn, pos) =>
            {
                if (btn == (int)MouseButton.Left)
                {
                    HideTrayContextMenu();
                    ToggleConsole();
                }
                else if (btn == (int)MouseButton.Right)
                {
                    Vector2I clickPos = (pos.X == 0 && pos.Y == 0) ? DisplayServer.MouseGetPosition() : pos;
                    ShowTrayContextMenu(clickPos);
                }
            };
            AddChild(_trayIcon);

            EnsureTrayMenuWindowHost();
        }

        private void EnsureTrayMenuWindowHost()
        {
            if (_trayMenuWin != null && IsInstanceValid(_trayMenuWin)) return;
            _trayMenuWin = new Window
            {
                Name = "FeitianTrayMenuWindow",
                Title = "FeitianTrayMenu",
                Size = new Vector2I(228, 320),
                Visible = false,
                Borderless = true,
                Transient = false,
                Unresizable = true,
                AlwaysOnTop = true
            };
            _trayMenuWin.CloseRequested += HideTrayContextMenu;
            _trayMenuWin.FocusExited += () =>
            {
                if (!_suppressTrayMenuHide && _trayMenuOpenGuardTimer <= 0f)
                    HideTrayContextMenu();
            };
            AddChild(_trayMenuWin);
        }

        public static Vector2I ComputeTrayMenuPosition(Vector2I clickPos, Vector2I menuSize, Rect2I screenBounds)
        {
            int margin = 8;
            int minX = screenBounds.Position.X + margin;
            int maxX = Math.Max(minX, screenBounds.End.X - menuSize.X - margin);
            int minY = screenBounds.Position.Y + margin;
            int maxY = Math.Max(minY, screenBounds.End.Y - menuSize.Y - margin);

            int targetX = clickPos.X - menuSize.X / 2;
            // Open above cursor near bottom taskbar, or below cursor if clicked near top edge
            int targetY = (clickPos.Y - menuSize.Y - margin >= minY)
                ? clickPos.Y - menuSize.Y - margin
                : clickPos.Y + margin;

            return new Vector2I(Math.Clamp(targetX, minX, maxX), Math.Clamp(targetY, minY, maxY));
        }

        private void ShowTrayContextMenu(Vector2I clickPos)
        {
            EnsureTrayMenuWindowHost();
            RebuildTrayContextMenuContents();

            Vector2I menuSize = new(228, 316);
            _trayMenuWin.Size = menuSize;

            // Find the monitor containing clickPos (fallback to primary)
            int scrIdx = DisplayServer.GetPrimaryScreen();
            int scrCount = DisplayServer.GetScreenCount();
            for (int i = 0; i < scrCount; i++)
            {
                Rect2I r = new(DisplayServer.ScreenGetPosition(i), DisplayServer.ScreenGetSize(i));
                if (r.HasPoint(clickPos)) { scrIdx = i; break; }
            }
            Rect2I usable = DisplayServer.ScreenGetUsableRect(scrIdx);
            Rect2I bounds = (usable.Size.X > 200 && usable.Size.Y > 200)
                ? usable
                : new Rect2I(DisplayServer.ScreenGetPosition(scrIdx), DisplayServer.ScreenGetSize(scrIdx));

            _trayMenuOpenGuardTimer = 0.28f;
            _trayMenuWin.Position = ComputeTrayMenuPosition(clickPos, menuSize, bounds);
            _trayMenuWin.AlwaysOnTop = true;
            _trayMenuWin.Visible = true;
            CallDeferred(nameof(ActivateTrayContextMenuWindow));
        }

        private void ActivateTrayContextMenuWindow()
        {
            if (_trayMenuWin == null || !IsInstanceValid(_trayMenuWin) || !_trayMenuWin.Visible || _trayMenuWin.GetWindowId() == 0)
                return;
            _suppressTrayMenuHide = true;
            try
            {
                long hwnd = DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, _trayMenuWin.GetWindowId());
                Win32DesktopBridge.BringPopupWindowToForeground(hwnd);
                _trayMenuWin.GrabFocus();
            }
            finally
            {
                _suppressTrayMenuHide = false;
            }
        }

        private void HideTrayContextMenu()
        {
            if (_trayMenuWin != null && IsInstanceValid(_trayMenuWin))
                _trayMenuWin.Visible = false;
        }

        private void RebuildTrayContextMenuContents()
        {
            if (_trayMenuWin == null || !IsInstanceValid(_trayMenuWin)) return;
            if (_trayMenuRoot != null && IsInstanceValid(_trayMenuRoot))
            {
                _trayMenuWin.RemoveChild(_trayMenuRoot);
                _trayMenuRoot.QueueFree();
            }
            _trayMenuRoot = null;

            _trayMenuRoot = new PanelContainer { Theme = BuildGodotTheme() };
            _trayMenuRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _trayMenuRoot.AddThemeStyleboxOverride("panel", MakeBox(_theme.BgCard, _theme.BorderControl, 1, 10, 8, 8, 8, 8, shadow: true));
            _trayMenuWin.AddChild(_trayMenuRoot);

            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 3);
            _trayMenuRoot.AddChild(vbox);

            void AddMenuBtn(string label, Action onClick, bool isDanger = false)
            {
                var btn = new Button
                {
                    Text = label,
                    Alignment = HorizontalAlignment.Left,
                    CustomMinimumSize = new Vector2(0, 30),
                    MouseDefaultCursorShape = Control.CursorShape.PointingHand
                };
                btn.AddThemeFontSizeOverride("font_size", 13);
                Color fg = isDanger ? new Color("#D94242") : _theme.TextPrimary;
                Color hvBg = isDanger ? new Color("#D94242") : _theme.Accent;
                SetAllButtonFontColors(btn, fg, Colors.White);
                btn.AddThemeStyleboxOverride("normal", MakeBox(Colors.Transparent, Colors.Transparent, 0, 7, 10, 4, 10, 4));
                btn.AddThemeStyleboxOverride("hover", MakeBox(hvBg, Colors.Transparent, 0, 7, 10, 4, 10, 4));
                btn.AddThemeStyleboxOverride("pressed", MakeBox(hvBg.Darkened(0.12f), Colors.Transparent, 0, 7, 10, 4, 10, 4));
                btn.Pressed += () =>
                {
                    HideTrayContextMenu();
                    onClick?.Invoke();
                };
                vbox.AddChild(btn);
            }

            void AddDivider()
            {
                var sep = new ColorRect { Color = _theme.Divider, CustomMinimumSize = new Vector2(0, 1) };
                vbox.AddChild(sep);
            }

            AddMenuBtn("🖥  打开控制台", ShowConsole);
            AddDivider();
            AddMenuBtn(_statePaused ? "▶  继续精灵" : "⏸  暂停精灵", () => OnActionRequested?.Invoke("TogglePause"));
            AddMenuBtn("✨  立即触发互动", () => OnActionRequested?.Invoke("TriggerSweep"));
            AddMenuBtn("🤲  立即恢复桌面图标", () => OnActionRequested?.Invoke("TriggerRestore"));
            AddMenuBtn(_stateHidden ? "👁  显示精灵" : "👁  隐藏精灵", () => OnActionRequested?.Invoke("ToggleVisibility"));
            AddDivider();
            AddMenuBtn("🖼  下一张壁纸", () => OnWallpaperNextRequested?.Invoke());
            AddMenuBtn(GetTrayMusicMenuLabel(), () => OnMusicPauseToggled?.Invoke());
            AddDivider();
            AddMenuBtn("⏻  安全退出（恢复桌面）", () => OnSafeQuitRequested?.Invoke(), isDanger: true);
        }

        /// <summary>
        /// Re-registers the Windows system tray StatusIndicator after explorer.exe restarts
        /// (Godot's StatusIndicator does not automatically re-add itself on TaskbarCreated).
        /// </summary>
        public void RecreateSystemTray()
        {
            HideTrayContextMenu();
            if (_trayIcon != null && IsInstanceValid(_trayIcon))
            {
                RemoveChild(_trayIcon);
                _trayIcon.QueueFree();
            }
            _trayIcon = null;

            BuildSystemTray();
        }

        private Vector2I ComputeTrayPopoverSizeAndPos(out Vector2I winPos)
        {
            int primary = DisplayServer.GetPrimaryScreen();
            Rect2I usable = DisplayServer.ScreenGetUsableRect(primary);
            Vector2I scrPos = usable.Size.X > 200 ? usable.Position : DisplayServer.ScreenGetPosition(primary);
            Vector2I scrSize = usable.Size.X > 200 ? usable.Size : DisplayServer.ScreenGetSize(primary);
            int targetW = Math.Clamp(scrSize.X - 28, 376, 424);
            int targetH = Math.Clamp(scrSize.Y - 32, 500, 680);
            Vector2I winSize = new(targetW, targetH);
            // Bing Wallpaper 同款：紧贴主屏右下角系统托盘上方弹出（留 12px 呼吸间距）
            winPos = new Vector2I(
                scrPos.X + Math.Max(12, scrSize.X - winSize.X - 12),
                scrPos.Y + Math.Max(12, scrSize.Y - winSize.Y - 12)
            );
            return winSize;
        }

        private void CreateConsoleWindowHost()
        {
            Vector2I winSize = ComputeTrayPopoverSizeAndPos(out Vector2I trayPos);

            _consoleWin = new Window
            {
                Name = "FeitianConsoleWindow",
                Title = "敦煌飞天桌面精灵 — 控制台",
                Size = winSize,
                MinSize = new Vector2I(368, 480),
                Position = trayPos,
                Visible = true,
                Borderless = true,
                Transient = false,
                Unresizable = true,
                AlwaysOnTop = true
            };
            _consoleWin.CloseRequested += () =>
            {
                CancelRebinding(silent: true);
                _consoleWin.Visible = false;
            };
            // Bing Wallpaper 同款失焦自动收起（刚打开保护期、已固定、正在拖动、打开文件选择器或隐藏任务栏切换期间绝不误关！）
            _consoleWin.FocusExited += () =>
            {
                CancelRebinding(silent: true);
                if (!_suppressFocusHide && _consoleOpenGuardTimer <= 0f && !_consolePinned &&
                    !_isDraggingConsole && _activeFileDialog == null && _consoleWin != null && _consoleWin.Visible)
                    _consoleWin.Visible = false;
            };
            AddChild(_consoleWin);
            _consoleOpenGuardTimer = 0.65f;
            CallDeferred(nameof(ApplyConsoleTaskbarHidden));
        }

        private void ApplyConsoleTaskbarHidden()
        {
            if (_consoleWin != null && _consoleWin.Visible && _consoleWin.GetWindowId() != 0)
            {
                _suppressFocusHide = true;
                try
                {
                    long hwnd = DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, _consoleWin.GetWindowId());
                    Win32DesktopBridge.HideWindowFromTaskbar(hwnd, activateAfter: true);
                    Win32DesktopBridge.BringPopupWindowToForeground(hwnd);
                    _consoleWin.GrabFocus();
                }
                finally
                {
                    _suppressFocusHide = false;
                }
            }
        }

        /// <summary>
        /// Builds a complete high-contrast Godot Theme with custom crisp anti-aliased vector CheckBox icons
        /// and explicit colors for every state so controls look polished across all 5 light/dark themes.
        /// </summary>
        private Theme BuildGodotTheme()
        {
            var th = new Theme();
            var emptyFocus = new StyleBoxEmpty();

            th.SetColor("font_color", "Label", _theme.TextPrimary);

            // Buttons
            th.SetColor("font_color", "Button", _theme.TextPrimary);
            th.SetColor("font_hover_color", "Button", _theme.Accent);
            th.SetColor("font_pressed_color", "Button", _theme.AccentPressed);
            th.SetColor("font_focus_color", "Button", _theme.TextPrimary);
            th.SetColor("font_hover_pressed_color", "Button", _theme.AccentPressed);
            th.SetColor("font_disabled_color", "Button", _theme.TextMuted);
            th.SetStylebox("focus", "Button", emptyFocus);

            // Custom anti-aliased CheckBox vector icons (replaces clunky default grey Godot boxes!)
            var checkedIcon = CreateCheckIcon(isChecked: true);
            var uncheckedIcon = CreateCheckIcon(isChecked: false);
            th.SetIcon("checked", "CheckBox", checkedIcon);
            th.SetIcon("checked_disabled", "CheckBox", checkedIcon);
            th.SetIcon("unchecked", "CheckBox", uncheckedIcon);
            th.SetIcon("unchecked_disabled", "CheckBox", uncheckedIcon);
            th.SetConstant("h_separation", "CheckBox", 7);

            th.SetColor("font_color", "CheckBox", _theme.TextPrimary);
            th.SetColor("font_hover_color", "CheckBox", _theme.Accent);
            th.SetColor("font_pressed_color", "CheckBox", _theme.TextPrimary);
            th.SetColor("font_focus_color", "CheckBox", _theme.TextPrimary);
            th.SetColor("font_hover_pressed_color", "CheckBox", _theme.Accent);
            th.SetColor("font_disabled_color", "CheckBox", _theme.TextMuted);
            th.SetStylebox("focus", "CheckBox", emptyFocus);
            th.SetStylebox("normal", "CheckBox", emptyFocus);
            th.SetStylebox("hover", "CheckBox", emptyFocus);
            th.SetStylebox("pressed", "CheckBox", emptyFocus);
            th.SetStylebox("hover_pressed", "CheckBox", emptyFocus);

            // OptionButton
            th.SetColor("font_color", "OptionButton", _theme.TextPrimary);
            th.SetColor("font_hover_color", "OptionButton", _theme.TextPrimary);
            th.SetColor("font_pressed_color", "OptionButton", _theme.TextPrimary);
            th.SetColor("font_focus_color", "OptionButton", _theme.TextPrimary);
            th.SetColor("font_hover_pressed_color", "OptionButton", _theme.TextPrimary);
            th.SetColor("arrow_color", "OptionButton", _theme.TextMuted);
            th.SetStylebox("focus", "OptionButton", emptyFocus);

            // PopupMenu
            th.SetStylebox("panel", "PopupMenu", MakeBox(_theme.BgCard, _theme.BorderCard, 1, 10, 6, 6, 6, 6, shadow: true));
            th.SetStylebox("hover", "PopupMenu", MakeBox(_theme.Accent, Colors.Transparent, 0, 7, 10, 5, 10, 5));
            th.SetColor("font_color", "PopupMenu", _theme.TextPrimary);
            th.SetColor("font_hover_color", "PopupMenu", Colors.White);
            th.SetColor("font_disabled_color", "PopupMenu", _theme.TextMuted);

            // LineEdit (SpinBox input)
            th.SetStylebox("normal", "LineEdit", MakeBox(_theme.BgCanvas, _theme.BorderControl, 1, 8, 8, 4, 8, 4));
            th.SetStylebox("focus", "LineEdit", MakeBox(_theme.BgCard, _theme.Accent, 2, 8, 8, 4, 8, 4));
            th.SetColor("font_color", "LineEdit", _theme.TextPrimary);
            th.SetColor("font_uneditable_color", "LineEdit", _theme.TextMuted);
            th.SetColor("font_selected_color", "LineEdit", Colors.White);
            th.SetColor("selection_color", "LineEdit", _theme.Accent);
            th.SetColor("caret_color", "LineEdit", _theme.Accent);

            // HSlider
            th.SetStylebox("slider", "HSlider", MakeBox(_theme.BgSubtle, _theme.BorderCard, 1, 5, 0, 4, 0, 4));
            th.SetStylebox("grabber_area", "HSlider", MakeBox(_theme.Accent, Colors.Transparent, 0, 5, 0, 4, 0, 4));
            th.SetStylebox("grabber_area_highlight", "HSlider", MakeBox(_theme.AccentHover, Colors.Transparent, 0, 5, 0, 4, 0, 4));

            // VScrollBar
            th.SetStylebox("scroll", "VScrollBar", MakeBox(Colors.Transparent, Colors.Transparent, 0, 4, 2, 0, 2, 0));
            th.SetStylebox("grabber", "VScrollBar", MakeBox(_theme.BorderControl, Colors.Transparent, 0, 4, 0, 0, 0, 0));
            th.SetStylebox("grabber_highlight", "VScrollBar", MakeBox(_theme.TextMuted, Colors.Transparent, 0, 4, 0, 0, 0, 0));

            return th;
        }

        /// <summary>
        /// 绘制 Win11 Fluent / Bing 壁纸同款圆角滑动开关（36x20 抗锯齿胶囊 Toggle Switch）。
        /// </summary>
        private ImageTexture CreateCheckIcon(bool isChecked)
        {
            const int w = 36, h = 20;
            byte[] rgba = new byte[w * h * 4];
            Color trackFill = isChecked ? _theme.Accent : _theme.BgSubtle;
            Color trackBorder = isChecked ? _theme.Accent : _theme.BorderControl;
            Color thumbCol = isChecked ? Colors.White : _theme.TextMuted;
            float thumbCx = isChecked ? 26f : 10f;
            const float thumbCy = 9.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Capsule SDF
                    float cx = Math.Clamp((float)x, 9.5f, w - 10.5f);
                    float dx = x - cx, dy = y - 9.5f;
                    float dTrack = MathF.Sqrt(dx * dx + dy * dy);
                    if (dTrack > 9.4f) continue;

                    float aaTrack = Math.Clamp(9.4f - dTrack, 0f, 1f);
                    Color c = (!isChecked && dTrack > 7.7f) ? trackBorder : trackFill;

                    float tdx = x - thumbCx, tdy = y - thumbCy;
                    float dThumb = MathF.Sqrt(tdx * tdx + tdy * tdy);
                    if (dThumb < 6.4f)
                    {
                        float aaThumb = Math.Clamp(6.4f - dThumb, 0f, 1f);
                        c = c.Lerp(thumbCol, aaThumb);
                    }

                    int idx = (y * w + x) * 4;
                    rgba[idx] = (byte)(c.R * 255f);
                    rgba[idx + 1] = (byte)(c.G * 255f);
                    rgba[idx + 2] = (byte)(c.B * 255f);
                    rgba[idx + 3] = (byte)(aaTrack * 255f);
                }
            }
            return ImageTexture.CreateFromImage(Image.CreateFromData(w, h, false, Image.Format.Rgba8, rgba));
        }

        private ImageTexture LoadHeroAvatarTexture()
        {
            string activeId = _cfg?.ActiveSkinId ?? "";
            if (_cachedAvatarTex != null && _cachedAvatarSkinId == activeId)
                return _cachedAvatarTex;

            _cachedAvatarSkinId = activeId;
            try
            {
                Image src = (_preloadedAvatarSrc != null && _preloadedAvatarSkinId == activeId) ? _preloadedAvatarSrc : null;
                if (src == null)
                {
                    var skin = _skinMgr?.FindById(activeId);
                    string imgPath = skin != null && !string.IsNullOrEmpty(skin.FolderPath)
                        ? Path.Combine(skin.FolderPath, "pose_idle.png")
                        : null;
                    if (!string.IsNullOrEmpty(imgPath) && File.Exists(imgPath))
                    {
                        var tmp = new Image();
                        if (tmp.Load(imgPath) == Error.Ok) src = tmp;
                    }
                }
                if (src != null)
                {
                    int sw = src.GetWidth(), sh = src.GetHeight();
                    int cropSize, cx, cy;
                    if (activeId == "santa_reindeer")
                    {
                        // Center circular avatar cleanly on Santa's smiling face!
                        cropSize = Math.Min(sw, sh) * 34 / 100;
                        cx = Math.Clamp(sw * 54 / 100, 0, Math.Max(0, sw - cropSize));
                        cy = Math.Clamp(sh * 22 / 100, 0, Math.Max(0, sh - cropSize));
                    }
                    else
                    {
                        cropSize = Math.Min(sw, sh) * 44 / 100;
                        cx = Math.Max(0, (sw - cropSize) / 2);
                        cy = Math.Max(0, sh * 7 / 100);
                    }
                    cropSize = Math.Min(cropSize, Math.Min(sw - cx, sh - cy));
                    var crop = src.GetRegion(new Rect2I(cx, cy, cropSize, cropSize));
                    crop.Resize(64, 64, Image.Interpolation.Bilinear);
                    if (crop.GetFormat() != Image.Format.Rgba8) crop.Convert(Image.Format.Rgba8);

                    byte[] fgData = crop.GetData();
                    byte[] outData = new byte[64 * 64 * 4];
                    Color bgA = _theme.AccentSoft;
                    Color bgB = _theme.BgCard;
                    for (int y = 0; y < 64; y++)
                    {
                        Color bg = bgA.Lerp(bgB, y / 64f);
                        for (int x = 0; x < 64; x++)
                        {
                            float dist = MathF.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
                            if (dist > 31f) continue;
                            float edgeAa = Math.Clamp(31f - dist, 0f, 1f);
                            int idx = (y * 64 + x) * 4;
                            float a = fgData[idx + 3] / 255f;
                            float invA = 1f - a;
                            outData[idx] = (byte)((bg.R * 255f * invA) + (fgData[idx] * a));
                            outData[idx + 1] = (byte)((bg.G * 255f * invA) + (fgData[idx + 1] * a));
                            outData[idx + 2] = (byte)((bg.B * 255f * invA) + (fgData[idx + 2] * a));
                            outData[idx + 3] = (byte)(edgeAa * 255f);
                        }
                    }
                    _cachedAvatarTex = ImageTexture.CreateFromImage(Image.CreateFromData(64, 64, false, Image.Format.Rgba8, outData));
                    return _cachedAvatarTex;
                }
            }
            catch { }

            _cachedAvatarTex = CreateGoldenLotusTrayIcon();
            return _cachedAvatarTex;
        }

        private void RebuildConsoleContents()
        {
            CancelRebinding(silent: true);
            if (_rootBgPanel != null)
            {
                _consoleWin.RemoveChild(_rootBgPanel);
                _rootBgPanel.QueueFree();
                _rootBgPanel = null;
            }

            // CRITICAL: Clear ALL direct Control references so lazy-built inactive tabs NEVER touch freed nodes!
            _heroAvatar = null;
            _heroStatusDot = null;
            _heroStatusText = null;
            _bingHeroPreview = null;
            _bingHeroCaption = null;
            _bingHeroSub = null;
            _bingPreviewPath = "";
            _btnPinConsole = null;
            _bannerPanel = null;
            _bannerLabel = null;
            _fairyStatusLabel = null;
            _musicStatusLabel = null;
            _wallpaperCountLabel = null;
            _wallpaperCountdownLabel = null;
            _folderHeaderLabel = null;
            _volPercentLabel = null;
            _folderListBox = null;
            _cbWallpaperEnabled = null;
            _cbAutoSlide = null;
            _cbRandomOrder = null;
            _btnSweep = null;
            _btnRestore = null;
            _btnPause = null;
            _btnHide = null;
            _btnMusicPlay = null;
            _btnMusicStop = null;
            _skinDropdown = null;
            _monitorDropdown = null;
            _contentHost = null;

            _tabButtons.Clear();
            _tabPages.Clear();
            _intervalButtons.Clear();
            _sizePresetButtons.Clear();
            _fitButtons.Clear();
            _multiScreenButtons.Clear();
            _hotkeyButtons.Clear();
            _flashTokens.Clear();
            _cachedAvatarTex = null;

            _rootBgPanel = new PanelContainer { Theme = BuildGodotTheme() };
            _rootBgPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _rootBgPanel.AddThemeStyleboxOverride("panel", MakeBox(_theme.BgCanvas, _theme.BorderControl, 1, 12, 12, 10, 12, 12));
            _consoleWin.AddChild(_rootBgPanel);

            var rootVBox = new VBoxContainer();
            rootVBox.AddThemeConstantOverride("separation", 10);
            _rootBgPanel.AddChild(rootVBox);

            // 1. Bing Wallpaper 风格极简顶栏（按住标题区可自由拖动，双击复位右下角 + 5 色主题点 + 图钉固定 + 关闭）
            var topBar = new HBoxContainer();
            topBar.AddThemeConstantOverride("separation", 8);
            rootVBox.AddChild(topBar);

            var dragArea = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Stop,
                MouseDefaultCursorShape = Control.CursorShape.Move,
                TooltipText = "按住左键可自由拖动控制台；双击可复位回右下角"
            };
            dragArea.AddThemeConstantOverride("separation", 8);
            dragArea.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
                {
                    if (mb.Pressed)
                    {
                        if (mb.DoubleClick)
                        {
                            _isDraggingConsole = false;
                            _hasCustomConsolePos = false;
                            Vector2I sz = ComputeTrayPopoverSizeAndPos(out Vector2I pos);
                            _consoleWin.Size = sz;
                            _consoleWin.Position = pos;
                            ShowToast("📍 控制台已复位至屏幕右下角");
                        }
                        else
                        {
                            _isDraggingConsole = true;
                            _dragStartMouse = DisplayServer.MouseGetPosition();
                            _dragStartWinPos = _consoleWin.Position;
                        }
                    }
                    else
                    {
                        _isDraggingConsole = false;
                    }
                }
            };
            topBar.AddChild(dragArea);

            var avatarFrame = new PanelContainer
            {
                CustomMinimumSize = new Vector2(32, 32),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            avatarFrame.AddThemeStyleboxOverride("panel", MakeBox(_theme.AccentSoft, _theme.Accent, 1, 16, 1, 1, 1, 1));
            dragArea.AddChild(avatarFrame);

            _heroAvatar = new TextureRect
            {
                Texture = LoadHeroAvatarTexture(),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(28, 28),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            avatarFrame.AddChild(_heroAvatar);

            var titleCol = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                Alignment = BoxContainer.AlignmentMode.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            titleCol.AddThemeConstantOverride("separation", 1);
            dragArea.AddChild(titleCol);

            var titleLbl = MakeLabel("敦煌飞天 · 桌面精灵", 14, _theme.TextPrimary);
            titleLbl.MouseFilter = Control.MouseFilterEnum.Ignore;
            titleCol.AddChild(titleLbl);

            var liveRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            liveRow.AddThemeConstantOverride("separation", 5);
            titleCol.AddChild(liveRow);
            _heroStatusDot = new Panel
            {
                CustomMinimumSize = new Vector2(8, 8),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            liveRow.AddChild(_heroStatusDot);
            _heroStatusText = MakeLabel("凌空悬停", 11, _theme.TextMuted);
            _heroStatusText.MouseFilter = Control.MouseFilterEnum.Ignore;
            liveRow.AddChild(_heroStatusText);

            // Compact 5-color theme dots
            var swatchRow = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            swatchRow.AddThemeConstantOverride("separation", 4);
            topBar.AddChild(swatchRow);
            foreach (var t in Themes)
            {
                string capturedId = t.Id;
                bool active = t.Id == _theme.Id;
                var dot = new Button
                {
                    CustomMinimumSize = new Vector2(16, 16),
                    TooltipText = $"切换主题：{t.Name}",
                    FocusMode = Control.FocusModeEnum.None,
                    MouseDefaultCursorShape = Control.CursorShape.PointingHand
                };
                Color swatchColor = t.IsDark ? new Color("#1D2634") : t.Accent;
                Color border = active ? _theme.TextPrimary : _theme.BgCard;
                int bw = active ? 2 : 1;
                dot.AddThemeStyleboxOverride("normal", MakeBox(swatchColor, border, bw, 8, 0, 0, 0, 0));
                dot.AddThemeStyleboxOverride("hover", MakeBox(swatchColor.Lightened(0.12f), _theme.TextPrimary, 2, 8, 0, 0, 0, 0));
                dot.AddThemeStyleboxOverride("pressed", MakeBox(swatchColor.Darkened(0.12f), _theme.TextPrimary, 2, 8, 0, 0, 0, 0));
                dot.Pressed += () => ApplyTheme(capturedId);
                swatchRow.AddChild(dot);
            }

            _btnPinConsole = new Button
            {
                Text = "📌",
                CustomMinimumSize = new Vector2(26, 26),
                TooltipText = "固定控制台（点亮后点击桌面其他地方不会自动收起）",
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            _btnPinConsole.AddThemeFontSizeOverride("font_size", 12);
            StylePinButton();
            _btnPinConsole.Pressed += () =>
            {
                _consolePinned = !_consolePinned;
                StylePinButton();
                ShowToast(_consolePinned ? "📌 已固定控制台（失焦不会自动收起）" : "✓ 已取消固定（失焦自动收起至托盘）");
            };
            topBar.AddChild(_btnPinConsole);

            var btnClose = new Button
            {
                Text = "×",
                CustomMinimumSize = new Vector2(26, 26),
                TooltipText = "收起至系统托盘",
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            btnClose.AddThemeFontSizeOverride("font_size", 15);
            SetAllButtonFontColors(btnClose, _theme.TextMuted, _theme.TextPrimary);
            btnClose.AddThemeStyleboxOverride("normal", MakeBox(Colors.Transparent, Colors.Transparent, 0, 8, 0, 0, 0, 0));
            btnClose.AddThemeStyleboxOverride("hover", MakeBox(_theme.PillNeutralHover, Colors.Transparent, 0, 8, 0, 0, 0, 0));
            btnClose.AddThemeStyleboxOverride("pressed", MakeBox(_theme.PillNeutralPressed, Colors.Transparent, 0, 8, 0, 0, 0, 0));
            btnClose.Pressed += () => { CancelRebinding(silent: true); _consoleWin.Visible = false; };
            topBar.AddChild(btnClose);

            // 1.5 Bing Wallpaper 同款顶部 16:9 大图预览横幅（含悬浮 ◀ / ▶ / 🎲 快捷切图）
            var heroPreviewCard = new PanelContainer { CustomMinimumSize = new Vector2(0, 148), ClipContents = true };
            heroPreviewCard.AddThemeStyleboxOverride("panel", MakeBox(new Color("#161D2A"), _theme.BorderCard, 1, 12, 0, 0, 0, 0, shadow: true));
            rootVBox.AddChild(heroPreviewCard);

            var previewOverlay = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            heroPreviewCard.AddChild(previewOverlay);

            _bingHeroPreview = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
            };
            _bingHeroPreview.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            previewOverlay.AddChild(_bingHeroPreview);

            // Subtle dark bottom scrim for crisp white Bing-style caption & floating arrow buttons
            var scrim = new PanelContainer();
            scrim.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
            scrim.OffsetTop = -56;
            scrim.AddThemeStyleboxOverride("panel", MakeBox(new Color(0.05f, 0.08f, 0.14f, 0.72f), Colors.Transparent, 0, 0, 12, 7, 10, 7));
            previewOverlay.AddChild(scrim);

            var scrimRow = new HBoxContainer();
            scrimRow.AddThemeConstantOverride("separation", 6);
            scrim.AddChild(scrimRow);

            var capCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            capCol.AddThemeConstantOverride("separation", 1);
            scrimRow.AddChild(capCol);

            _bingHeroCaption = MakeLabel("敦煌飞天 · 桌面精灵", 13, Colors.White);
            _bingHeroCaption.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            capCol.AddChild(_bingHeroCaption);

            _bingHeroSub = MakeLabel("点击「壁纸」添加目录，或直接与仙女互动", 11, new Color(0.84f, 0.89f, 0.96f));
            _bingHeroSub.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            capCol.AddChild(_bingHeroSub);

            Button MakeGlassIconBtn(string glyph, string tip, Action onClick)
            {
                var gb = new Button
                {
                    Text = glyph,
                    CustomMinimumSize = new Vector2(30, 30),
                    TooltipText = tip,
                    FocusMode = Control.FocusModeEnum.None,
                    MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
                };
                gb.AddThemeFontSizeOverride("font_size", 13);
                SetAllButtonFontColors(gb, Colors.White);
                gb.AddThemeStyleboxOverride("normal", MakeBox(new Color(1, 1, 1, 0.18f), new Color(1, 1, 1, 0.28f), 1, 15, 0, 0, 0, 0));
                gb.AddThemeStyleboxOverride("hover", MakeBox(new Color(1, 1, 1, 0.32f), new Color(1, 1, 1, 0.45f), 1, 15, 0, 0, 0, 0));
                gb.AddThemeStyleboxOverride("pressed", MakeBox(_theme.Accent, _theme.Accent, 1, 15, 0, 0, 0, 0));
                gb.Pressed += onClick;
                return gb;
            }

            scrimRow.AddChild(MakeGlassIconBtn("◀", "上一张壁纸", () => OnWallpaperPrevRequested?.Invoke()));
            scrimRow.AddChild(MakeGlassIconBtn("▶", "下一张壁纸", () => OnWallpaperNextRequested?.Invoke()));
            scrimRow.AddChild(MakeGlassIconBtn("🎲", "随机壁纸", () => OnWallpaperRandomRequested?.Invoke()));

            // 2. Segmented Pill Navigation Bar
            var segContainer = new PanelContainer();
            segContainer.AddThemeStyleboxOverride("panel", MakeBox(_theme.BgSubtle, _theme.BorderCard, 1, 10, 3, 3, 3, 3));
            rootVBox.AddChild(segContainer);

            var navRow = new HBoxContainer();
            navRow.AddThemeConstantOverride("separation", 4);
            segContainer.AddChild(navRow);

            AddTabButton(navRow, 0, "仙女与音乐");
            AddTabButton(navRow, 1, "壁纸轮播");
            AddTabButton(navRow, 2, "设置与热键");

            // 3. Live Feedback Toast / Status Banner
            _bannerPanel = new PanelContainer();
            _bannerPanel.AddThemeStyleboxOverride("panel", MakeBox(_theme.BannerBg, _theme.BannerBorder, 1, 9, 12, 6, 12, 6));
            rootVBox.AddChild(_bannerPanel);

            _bannerLabel = MakeLabel("壁纸图库已就绪：共 0 张", 12, _theme.BannerText);
            _bannerLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _bannerPanel.AddChild(_bannerLabel);

            // 4. Scrollable Page Body
            var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            rootVBox.AddChild(scroll);

            _contentHost = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            _contentHost.AddThemeConstantOverride("separation", 10);
            scroll.AddChild(_contentHost);

            // Lazy-build only the active tab at startup (Tab 1 & Tab 2 build on first click in < 6ms!)
            SwitchTab(_activeTab);
            RefreshWallpaperUI();
            RefreshStatefulButtons();
            RefreshMusicButtons();
            RefreshHeroHeader();
            RefreshBingHeroPreview(force: true);
            if (_fairyStatusLabel != null && IsInstanceValid(_fairyStatusLabel)) _fairyStatusLabel.Text = _lastFairyStatus;
            if (_musicStatusLabel != null && IsInstanceValid(_musicStatusLabel)) _musicStatusLabel.Text = _lastMusicStatus;
        }

        private void RefreshBingHeroPreview(bool force = false)
        {
            if (_bingHeroPreview == null || !IsInstanceValid(_bingHeroPreview)) return;

            string wpPath = (_cfg != null && _cfg.CustomWallpaperEnabled && _wallpaperMgr != null)
                ? _wallpaperMgr.CurrentImagePath
                : "";
            bool hasWp = !string.IsNullOrEmpty(wpPath) && File.Exists(wpPath);

            if (hasWp)
            {
                if (_bingHeroCaption != null && IsInstanceValid(_bingHeroCaption))
                    _bingHeroCaption.Text = Path.GetFileNameWithoutExtension(wpPath);
                if (_bingHeroSub != null && IsInstanceValid(_bingHeroSub))
                    _bingHeroSub.Text = $"壁纸 {_wallpaperMgr.CurrentDisplayNumber}/{_wallpaperMgr.TotalCount} · 下次切换 {_wallpaperMgr.GetCountdownFormatted()}";

                if (!force && wpPath.Equals(_bingPreviewPath, StringComparison.OrdinalIgnoreCase)) return;
                _bingPreviewPath = wpPath;
                int gen = ++_bingPreviewGen;

                System.Threading.Tasks.Task.Run(() =>
                {
                    Image thumb = null;
                    try
                    {
                        var img = new Image();
                        if (img.Load(wpPath) == Error.Ok)
                        {
                            int w = img.GetWidth(), h = img.GetHeight();
                            if (w > 460)
                            {
                                int nh = Math.Max(1, (int)Math.Round(h * (460.0 / w)));
                                img.Resize(460, nh, Image.Interpolation.Bilinear);
                            }
                            thumb = img;
                        }
                    }
                    catch { }
                    Callable.From(() =>
                    {
                        if (gen != _bingPreviewGen || !IsInstanceValid(this) || _bingHeroPreview == null || !IsInstanceValid(_bingHeroPreview)) return;
                        if (thumb != null)
                        {
                            _bingHeroPreview.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
                            _bingHeroPreview.Texture = ImageTexture.CreateFromImage(thumb);
                        }
                    }).CallDeferred();
                });
            }
            else
            {
                var skin = _skinMgr?.FindById(_cfg?.ActiveSkinId);
                if (_bingHeroCaption != null && IsInstanceValid(_bingHeroCaption))
                    _bingHeroCaption.Text = skin?.DisplayName ?? "敦煌飞天桌面精灵";
                if (_bingHeroSub != null && IsInstanceValid(_bingHeroSub))
                    _bingHeroSub.Text = _wallpaperMgr != null && _wallpaperMgr.TotalCount > 0
                        ? $"图库共 {_wallpaperMgr.TotalCount} 张壁纸（点击右侧按钮立即切图）"
                        : "点击「壁纸轮播」添加图片目录，即可体验 Bing 同款壁纸预览";

                string fallbackKey = "SKIN:" + (_cfg?.ActiveSkinId ?? "");
                if (!force && fallbackKey == _bingPreviewPath) return;
                _bingPreviewPath = fallbackKey;
                if (_preloadedAvatarSrc != null)
                {
                    _bingHeroPreview.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                    _bingHeroPreview.Texture = ImageTexture.CreateFromImage(_preloadedAvatarSrc);
                }
            }
        }

        private void EnsureTabBuilt(int idx)
        {
            if (_tabPages.ContainsKey(idx) || _contentHost == null) return;
            Control page = idx switch
            {
                0 => BuildFairyAndMusicPage(_skinMgr),
                1 => BuildWallpaperPage(),
                2 => BuildSettingsPage(),
                _ => null
            };
            if (page == null) return;
            page.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _contentHost.AddChild(page);
            _tabPages[idx] = page;
            if (idx == 0) { RefreshStatefulButtons(); RefreshMusicButtons(); }
            else if (idx == 1) { RefreshWallpaperUI(); }
        }

        private void AddTabButton(HBoxContainer parent, int idx, string title)
        {
            var btn = new Button
            {
                Text = title,
                CustomMinimumSize = new Vector2(0, 34),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            btn.AddThemeFontSizeOverride("font_size", 14);
            btn.Pressed += () => SwitchTab(idx);
            parent.AddChild(btn);
            _tabButtons[idx] = btn;
        }

        private void SwitchTab(int idx)
        {
            _activeTab = idx;
            EnsureTabBuilt(idx);
            foreach (var kv in _tabPages) kv.Value.Visible = (kv.Key == idx);
            foreach (var kv in _tabButtons) StyleNavTabButton(kv.Value, kv.Key == idx);
        }

        private void RefreshHeroHeader()
        {
            if (_heroStatusDot == null || _heroStatusText == null) return;
            Color dotCol;
            string summary;
            if (_stateHidden)
            {
                dotCol = HideIndigo;
                summary = "已隐藏（点下方按钮可随时恢复显示）";
            }
            else if (_statePaused)
            {
                dotCol = PauseAmber;
                summary = "已暂停（当前保持静止）";
            }
            else if (_stateSleeping)
            {
                dotCol = new Color("#8A99AA");
                summary = "应用全屏遮挡 · 自动低耗休眠中";
            }
            else
            {
                dotCol = new Color("#27AE60");
                summary = $"{_statePhaseLabel} · 掉落 {_stateFallenCount}/{_stateBatchLimit}";
            }
            _heroStatusDot.AddThemeStyleboxOverride("panel", MakeBox(dotCol, Colors.Transparent, 0, 5, 0, 0, 0, 0));
            _heroStatusText.Text = summary;
        }

        // =====================================================================
        // TAB 0: 人偶与音乐
        // =====================================================================
        private Control BuildFairyAndMusicPage(SkinManager skinMgr)
        {
            var page = new VBoxContainer();
            page.AddThemeConstantOverride("separation", 12);

            CreateCard(page, "飞天仙女控制与换装", out var fairyBox);

            // Clean 2x2 Action Grid with unmistakable visual state feedback!
            var row1 = new HBoxContainer();
            row1.AddThemeConstantOverride("separation", 10);
            fairyBox.AddChild(row1);

            _btnSweep = MakeActionButton("✨ 飘带扫落图标", height: 38);
            _btnSweep.Pressed += () =>
            {
                if (_cfg != null && _cfg.VisualOnlyMode)
                {
                    ShowToast("ℹ 当前为纯观赏模式，已跳过桌面图标扫落（可在设置页关闭）");
                    return;
                }
                ShowToast("✨ 已触发飘带扫落，正在飞往随机桌面图标...");
                OnActionRequested?.Invoke("TriggerSweep");
            };
            row1.AddChild(_btnSweep);

            _btnRestore = MakeActionButton("🤲 亲手捡回 (0)", height: 38);
            _btnRestore.Pressed += () =>
            {
                ShowToast(_stateFallenCount > 0 ? $"🤲 正在亲手捡回 {_stateFallenCount} 个掉落图标..." : "ℹ 当前桌面没有掉落的图标");
                OnActionRequested?.Invoke("TriggerRestore");
            };
            row1.AddChild(_btnRestore);

            var row2 = new HBoxContainer();
            row2.AddThemeConstantOverride("separation", 10);
            fairyBox.AddChild(row2);

            _btnPause = MakeActionButton("⏸ 暂停仙女", height: 36);
            _btnPause.Pressed += () =>
            {
                OnActionRequested?.Invoke("TogglePause");
                ShowToast(_statePaused ? "⏸ 仙女已暂停动作" : "▶ 仙女已恢复灵动巡飞");
            };
            row2.AddChild(_btnPause);

            _btnHide = MakeActionButton("👁 隐藏仙女", height: 36);
            _btnHide.Pressed += () =>
            {
                OnActionRequested?.Invoke("ToggleVisibility");
                ShowToast(_stateHidden ? "👁 已隐藏仙女（点击可随时显示）" : "✨ 飞天仙女已重新显示");
            };
            row2.AddChild(_btnHide);

            // Subtle runtime info box
            var statusPill = new PanelContainer();
            statusPill.AddThemeStyleboxOverride("panel", MakeBox(_theme.BgCanvas, _theme.Divider, 1, 8, 10, 7, 10, 7));
            fairyBox.AddChild(statusPill);
            _fairyStatusLabel = MakeLabel(_lastFairyStatus, 12, _theme.TextMuted);
            _fairyStatusLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            statusPill.AddChild(_fairyStatusLabel);

            fairyBox.AddChild(new ColorRect { CustomMinimumSize = new Vector2(0, 1), Color = _theme.Divider });

            // Skin picker row
            var skinRow = new HBoxContainer();
            skinRow.AddThemeConstantOverride("separation", 8);
            fairyBox.AddChild(skinRow);
            skinRow.AddChild(MakeLabel("人物皮肤", 13, _theme.TextMuted, 68));
            _skinDropdown = new OptionButton
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 34),
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            StyleDropdown(_skinDropdown);
            PopulateSkins(skinMgr);
            _skinDropdown.ItemSelected += idx =>
            {
                string id = _skinDropdown.GetItemMetadata((int)idx).AsString();
                string label = _skinDropdown.GetItemText((int)idx);
                OnSkinSelected?.Invoke(id);
                _cachedAvatarTex = null;
                if (_heroAvatar != null) _heroAvatar.Texture = LoadHeroAvatarTexture();
                ShowToast($"👗 已切换人物皮肤：{label}");
            };
            skinRow.AddChild(_skinDropdown);

            var btnRefreshSkins = MakePillButton("刷新", false, 58);
            btnRefreshSkins.Pressed += () =>
            {
                OnSkinsRefreshRequested?.Invoke();
                FlashButtonSuccess(btnRefreshSkins, "刷新", "✓ 已刷新");
                ShowToast("🔄 已重新扫描 skins 皮肤目录");
            };
            skinRow.AddChild(btnRefreshSkins);

            var btnOpenSkins = MakePillButton("皮肤目录", false, 78);
            btnOpenSkins.TooltipText = "打开 skins 文件夹，放入新写实皮肤子目录后点刷新即可换装";
            btnOpenSkins.Pressed += () =>
            {
                OS.ShellOpen(SkinManager.GetSkinsRootDir());
                ShowToast("📂 已打开皮肤目录 skins\\");
            };
            skinRow.AddChild(btnOpenSkins);

            // Fairy size preset row (小号 / 中号 / 大号) with strict screen-edge adaptation
            var sizeRow = new HBoxContainer();
            sizeRow.AddThemeConstantOverride("separation", 8);
            fairyBox.AddChild(sizeRow);
            sizeRow.AddChild(MakeLabel("人物大小", 13, _theme.TextMuted, 68));
            var sizePresets = new (string key, string label)[]
            {
                ("small", "小号"),
                ("medium", "中号（推荐）"),
                ("large", "大号")
            };
            foreach (var (sKey, sLabel) in sizePresets)
            {
                string capturedKey = sKey;
                string capturedLabel = sLabel;
                bool active = (_cfg?.FairySizePreset ?? "medium") == capturedKey;
                var btn = MakePillButton(capturedLabel, active, 78);
                btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                btn.Pressed += () =>
                {
                    foreach (var kv in _sizePresetButtons)
                        StylePillButton(kv.Value, kv.Key == capturedKey);
                    OnFairySizePresetSelected?.Invoke(capturedKey);
                    ShowToast($"📐 已切换人物大小：{capturedLabel}（自动适配当前屏幕边界）");
                };
                sizeRow.AddChild(btn);
                _sizePresetButtons[capturedKey] = btn;
            }

            // Monitor selector row
            var monRow = new HBoxContainer();
            monRow.AddThemeConstantOverride("separation", 8);
            fairyBox.AddChild(monRow);
            monRow.AddChild(MakeLabel("显示屏幕", 13, _theme.TextMuted, 68));
            _monitorDropdown = new OptionButton
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 34),
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            StyleDropdown(_monitorDropdown);
            _monitorDropdown.AddItem("主屏幕（严格单屏显示）", -1);
            int screenCount = DisplayServer.GetScreenCount();
            for (int i = 0; i < screenCount; i++)
            {
                var sz = DisplayServer.ScreenGetSize(i);
                string tag = i == DisplayServer.GetPrimaryScreen() ? " [主屏]" : "";
                _monitorDropdown.AddItem($"显示器 {i + 1} ({sz.X}x{sz.Y}){tag}", i);
            }
            for (int k = 0; k < _monitorDropdown.ItemCount; k++)
                if (_monitorDropdown.GetItemId(k) == _cfg.TargetScreenIndex) { _monitorDropdown.Selected = k; break; }
            _monitorDropdown.ItemSelected += idx =>
            {
                OnMonitorSelected?.Invoke(_monitorDropdown.GetItemId((int)idx));
                ShowToast($"🖥 已将仙女切换至：{_monitorDropdown.GetItemText((int)idx)}");
            };
            monRow.AddChild(_monitorDropdown);

            // Behavior toggles row
            var batchRow = new HBoxContainer();
            batchRow.AddThemeConstantOverride("separation", 10);
            fairyBox.AddChild(batchRow);
            var cbPatrol = MakeCheckBox("自动巡飞扫落", _cfg.AutoPatrolEnabled);
            cbPatrol.Toggled += on =>
            {
                _cfg.AutoPatrolEnabled = on;
                _cfg.Save();
                ShowToast(on ? "✓ 已开启自动巡飞扫落" : "⏸ 已关闭自动巡飞（可手动触发）");
            };
            batchRow.AddChild(cbPatrol);

            batchRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            batchRow.AddChild(MakeLabel("打落几个后捡回(最多8)：", 13, _theme.TextMuted));
            var spinBatch = new SpinBox
            {
                MinValue = 1, MaxValue = AppConfig.MaxAutoRestoreThreshold, Step = 1,
                Value = Mathf.Clamp(_cfg.AutoRestoreThreshold, 1, AppConfig.MaxAutoRestoreThreshold),
                TooltipText = "单轮最多打落 8 个桌面图标；若桌面不足此数量，将有几个打落几个后立即拾取恢复",
                CustomMinimumSize = new Vector2(74, 30)
            };
            spinBatch.ValueChanged += v =>
            {
                int val = Math.Clamp((int)v, 1, AppConfig.MaxAutoRestoreThreshold);
                _cfg.AutoRestoreThreshold = val;
                _stateBatchLimit = val;
                _cfg.Save();
                RefreshHeroHeader();
                ShowToast($"✓ 已设置单轮最多打落 {val} 个（不足则全部打落后立即拾取恢复）");
            };
            batchRow.AddChild(spinBatch);

            var cbParticles = MakeCheckBox("开启飘带金色流光星尘特效", _cfg.EnableParticles);
            cbParticles.Toggled += on =>
            {
                _cfg.EnableParticles = on;
                _cfg.Save();
                OnActionRequested?.Invoke("RefreshParticles");
                ShowToast(on ? "✨ 已开启飘带流光星尘特效" : "✓ 已关闭流光星尘特效");
            };
            fairyBox.AddChild(cbParticles);

            // --- Background Music Card ---
            CreateCard(page, "背景音乐（无大小限制 MP3）", out var musicBox, rightActionText: "+ 导入 MP3", onRightAction: () =>
            {
                OpenFilePicker(new[] { "*.mp3 ; MP3 音频文件" }, false, paths =>
                {
                    if (paths.Length > 0)
                        OnMp3ImportRequested?.Invoke(paths[0]);
                });
            });

            var musicFilePill = new PanelContainer();
            musicFilePill.AddThemeStyleboxOverride("panel", MakeBox(_theme.BgCanvas, _theme.Divider, 1, 8, 10, 6, 10, 6));
            musicBox.AddChild(musicFilePill);
            _musicStatusLabel = MakeLabel(_lastMusicStatus, 12, _theme.TextMuted);
            musicFilePill.AddChild(_musicStatusLabel);

            var mCtrlRow = new HBoxContainer();
            mCtrlRow.AddThemeConstantOverride("separation", 8);
            musicBox.AddChild(mCtrlRow);

            _btnMusicPlay = MakePillButton("▶ 播放", false, 92);
            _btnMusicPlay.Pressed += () =>
            {
                OnMusicPlayToggled?.Invoke(true);
                ShowToast(_stateMusicPlaying ? "🎵 正在播放背景音乐" : "ℹ 请先点击右上角「+ 导入 MP3」");
            };
            mCtrlRow.AddChild(_btnMusicPlay);

            _btnMusicStop = MakePillButton("■ 停止", false, 92);
            _btnMusicStop.Pressed += () =>
            {
                OnMusicPlayToggled?.Invoke(false);
                ShowToast("■ 已停止背景音乐");
            };
            mCtrlRow.AddChild(_btnMusicStop);

            mCtrlRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

            var cbLoop = MakeCheckBox("单曲循环", _cfg.MusicLoop);
            cbLoop.Toggled += on =>
            {
                _cfg.MusicLoop = on;
                _cfg.Save();
                OnMusicLoopChanged?.Invoke(on);
                ShowToast(on ? "🔁 已开启单曲循环" : "✓ 已关闭单曲循环");
            };
            mCtrlRow.AddChild(cbLoop);

            var volRow = new HBoxContainer();
            volRow.AddThemeConstantOverride("separation", 10);
            musicBox.AddChild(volRow);
            volRow.AddChild(MakeLabel("音量", 13, _theme.TextMuted, 36));
            var slider = new HSlider
            {
                MinValue = 0.0, MaxValue = 1.0, Step = 0.02,
                Value = _cfg.MusicVolumeLinear,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            _volPercentLabel = MakeLabel($"{Mathf.RoundToInt(_cfg.MusicVolumeLinear * 100)}%", 12, _theme.TextMuted, 38);
            _volPercentLabel.HorizontalAlignment = HorizontalAlignment.Right;
            slider.ValueChanged += v =>
            {
                _cfg.MusicVolumeLinear = (float)v;
                if (_volPercentLabel != null && IsInstanceValid(_volPercentLabel))
                    _volPercentLabel.Text = $"{Mathf.RoundToInt((float)v * 100)}%";
                OnMusicVolumeChanged?.Invoke((float)v);
            };
            slider.DragEnded += changed => { if (changed) _cfg.Save(); };
            volRow.AddChild(slider);
            volRow.AddChild(_volPercentLabel);

            return page;
        }

        // =====================================================================
        // TAB 1: 壁纸轮播
        // =====================================================================
        private Control BuildWallpaperPage()
        {
            var page = new VBoxContainer();
            page.AddThemeConstantOverride("separation", 12);

            CreateCard(page, "壁纸与多屏轮播", out var box, rightActionText: "+ 添加壁纸目录", onRightAction: OpenFolderPicker);

            var navRow = new HBoxContainer();
            navRow.AddThemeConstantOverride("separation", 8);
            box.AddChild(navRow);

            var btnPrev = MakePillButton("◀ 上一张", false, 92);
            btnPrev.Pressed += () =>
            {
                OnWallpaperPrevRequested?.Invoke();
                FlashButtonAccent(btnPrev);
                ShowToast(_wallpaperMgr?.TotalCount > 0 ? $"🖼 已切至上一张壁纸 ({_wallpaperMgr.CurrentDisplayNumber}/{_wallpaperMgr.TotalCount})" : "ℹ 请先添加壁纸目录");
            };
            navRow.AddChild(btnPrev);

            var btnNext = MakePillButton("下一张 ▶", false, 92);
            btnNext.Pressed += () =>
            {
                OnWallpaperNextRequested?.Invoke();
                FlashButtonAccent(btnNext);
                ShowToast(_wallpaperMgr?.TotalCount > 0 ? $"🖼 已切至下一张壁纸 ({_wallpaperMgr.CurrentDisplayNumber}/{_wallpaperMgr.TotalCount})" : "ℹ 请先添加壁纸目录");
            };
            navRow.AddChild(btnNext);

            var btnRand = MakePillButton("🎲 随机", false, 74);
            btnRand.Pressed += () =>
            {
                OnWallpaperRandomRequested?.Invoke();
                FlashButtonAccent(btnRand);
                ShowToast(_wallpaperMgr?.TotalCount > 0 ? $"🎲 已随机切换壁纸 ({_wallpaperMgr.CurrentDisplayNumber}/{_wallpaperMgr.TotalCount})" : "ℹ 请先添加壁纸目录");
            };
            navRow.AddChild(btnRand);

            navRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

            _wallpaperCountLabel = MakeLabel("0 / 0 (共 0 张)", 13, _theme.TextMuted);
            navRow.AddChild(_wallpaperCountLabel);

            var optRow = new HFlowContainer();
            optRow.AddThemeConstantOverride("h_separation", 10);
            optRow.AddThemeConstantOverride("v_separation", 6);
            box.AddChild(optRow);

            _cbWallpaperEnabled = MakeCheckBox("启用自定义壁纸", _cfg.CustomWallpaperEnabled);
            _cbWallpaperEnabled.Toggled += on =>
            {
                _cfg.CustomWallpaperEnabled = on;
                _cfg.Save();
                OnWallpaperConfigChanged?.Invoke(false);
                ShowToast(on ? "✓ 已启用自定义壁纸" : "✓ 已暂停自定义壁纸");
            };
            optRow.AddChild(_cbWallpaperEnabled);

            _cbAutoSlide = MakeCheckBox("自动轮播", _cfg.WallpaperAutoSlide);
            _cbAutoSlide.Toggled += on =>
            {
                _cfg.WallpaperAutoSlide = on;
                _cfg.Save();
                OnWallpaperConfigChanged?.Invoke(false);
                ShowToast(on ? "✓ 已开启壁纸自动轮播" : "✓ 已关闭自动轮播");
            };
            optRow.AddChild(_cbAutoSlide);

            _cbRandomOrder = MakeCheckBox("随机顺序", _cfg.WallpaperRandomOrder);
            _cbRandomOrder.Toggled += on =>
            {
                _cfg.WallpaperRandomOrder = on;
                _cfg.Save();
                OnWallpaperConfigChanged?.Invoke(false);
                ShowToast(on ? "✓ 已切换为随机轮播顺序" : "✓ 已切换为顺序轮播");
            };
            optRow.AddChild(_cbRandomOrder);

            optRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

            _wallpaperCountdownLabel = MakeLabel("下次 --:--", 13, _theme.BannerText);
            optRow.AddChild(_wallpaperCountdownLabel);

            box.AddChild(new ColorRect { CustomMinimumSize = new Vector2(0, 1), Color = _theme.Divider });

            var intRow = new HFlowContainer();
            intRow.AddThemeConstantOverride("h_separation", 6);
            intRow.AddThemeConstantOverride("v_separation", 6);
            box.AddChild(intRow);
            intRow.AddChild(MakeLabel("切换间隔", 13, _theme.TextMuted, 66));
            var intervals = new (string label, int sec)[] { ("30s", 30), ("1m", 60), ("5m", 300), ("15m", 900), ("30m", 1800), ("1h", 3600) };
            foreach (var (lbl, sec) in intervals)
            {
                int captured = sec;
                string capturedLbl = lbl;
                var b = MakeSegmentPill(lbl, _cfg.SlideshowIntervalSec == captured);
                b.Pressed += () =>
                {
                    _cfg.SlideshowIntervalSec = captured;
                    _cfg.Save();
                    UpdateSegmentGroups();
                    OnWallpaperConfigChanged?.Invoke(false);
                    ShowToast($"⏱ 轮播间隔已设为：{capturedLbl}");
                };
                intRow.AddChild(b);
                _intervalButtons[captured] = b;
            }

            var fitRow = new HFlowContainer();
            fitRow.AddThemeConstantOverride("h_separation", 6);
            fitRow.AddThemeConstantOverride("v_separation", 6);
            box.AddChild(fitRow);
            fitRow.AddChild(MakeLabel("缩放模式", 13, _theme.TextMuted, 66));
            var fits = new (string label, WallpaperFitMode mode)[]
            {
                ("填充", WallpaperFitMode.Cover),
                ("适应", WallpaperFitMode.Contain),
                ("拉伸", WallpaperFitMode.Stretch),
                ("居中", WallpaperFitMode.Center),
                ("跨区", WallpaperFitMode.Span)
            };
            foreach (var (lbl, mode) in fits)
            {
                var captured = mode;
                string capturedLbl = lbl;
                var b = MakeSegmentPill(lbl, _cfg.WallpaperFit == captured);
                b.Pressed += () =>
                {
                    _cfg.WallpaperFit = captured;
                    _cfg.Save();
                    UpdateSegmentGroups();
                    OnWallpaperConfigChanged?.Invoke(false);
                    ShowToast($"🖼 缩放模式已设为：{capturedLbl}");
                };
                fitRow.AddChild(b);
                _fitButtons[captured] = b;
            }

            var msRow = new HFlowContainer();
            msRow.AddThemeConstantOverride("h_separation", 6);
            msRow.AddThemeConstantOverride("v_separation", 6);
            box.AddChild(msRow);
            msRow.AddChild(MakeLabel("多屏显示", 13, _theme.TextMuted, 66));
            var msModes = new (string label, WallpaperMultiScreenMode mode)[]
            {
                ("全部同步", WallpaperMultiScreenMode.SyncAll),
                ("每屏独立", WallpaperMultiScreenMode.Independent),
                ("跨屏拼接", WallpaperMultiScreenMode.SpanAcross),
                ("仅主屏", WallpaperMultiScreenMode.PrimaryOnly)
            };
            foreach (var (lbl, mode) in msModes)
            {
                var captured = mode;
                string capturedLbl = lbl;
                var b = MakeSegmentPill(lbl, _cfg.WallpaperMultiScreen == captured);
                b.Pressed += () =>
                {
                    _cfg.WallpaperMultiScreen = captured;
                    _cfg.Save();
                    UpdateSegmentGroups();
                    OnWallpaperConfigChanged?.Invoke(false);
                    ShowToast($"🖥 多屏模式已设为：{capturedLbl}");
                };
                msRow.AddChild(b);
                _multiScreenButtons[captured] = b;
            }

            box.AddChild(new ColorRect { CustomMinimumSize = new Vector2(0, 1), Color = _theme.Divider });

            var dirHeader = new HBoxContainer();
            dirHeader.AddThemeConstantOverride("separation", 8);
            box.AddChild(dirHeader);
            _folderHeaderLabel = MakeLabel("壁纸目录 (0)", 13, _theme.TextMuted);
            _folderHeaderLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            dirHeader.AddChild(_folderHeaderLabel);

            var btnClearAll = MakeDangerPillButton("清空清零", 82);
            btnClearAll.TooltipText = "清空全部已导入的壁纸目录与图片";
            btnClearAll.Pressed += () =>
            {
                _bannerOverrideNotice = "壁纸图库已清空归零（共 0 张）";
                _cfg.ClearAllWallpapers();
                OnWallpaperClearRequested?.Invoke();
                ShowToast("🗑 壁纸目录与图库已全部清空归零");
            };
            dirHeader.AddChild(btnClearAll);

            var btnRefreshDirs = MakePillButton("刷新", false, 62);
            btnRefreshDirs.Pressed += () =>
            {
                _bannerOverrideNotice = "";
                OnWallpaperConfigChanged?.Invoke(true);
                FlashButtonSuccess(btnRefreshDirs, "刷新", "✓ 已刷新");
                ShowToast("🔄 已重新扫描所有壁纸目录");
            };
            dirHeader.AddChild(btnRefreshDirs);

            _folderListBox = new VBoxContainer();
            _folderListBox.AddThemeConstantOverride("separation", 6);
            box.AddChild(_folderListBox);

            RebuildFolderListUI();
            return page;
        }

        // =====================================================================
        // TAB 2: 快捷键与设置
        // =====================================================================
        private Control BuildSettingsPage()
        {
            var page = new VBoxContainer();
            page.AddThemeConstantOverride("separation", 12);

            CreateCard(page, "控制台主题配色", out var themeBox);
            var themeRow = new HBoxContainer();
            themeRow.AddThemeConstantOverride("separation", 8);
            themeBox.AddChild(themeRow);
            foreach (var t in Themes)
            {
                string capturedId = t.Id;
                var btn = MakeSegmentPill(t.Name, t.Id == _theme.Id);
                btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                btn.Pressed += () => ApplyTheme(capturedId);
                themeRow.AddChild(btn);
            }

            CreateCard(page, "全局快捷键（点「执行」立刻触发，点键位可改键）", out var hkBox);
            AddHotkeyRow(hkBox, "暂停 / 继续仙女", "TogglePause", _cfg.TogglePause);
            AddHotkeyRow(hkBox, "飘带扫落图标", "TriggerSweep", _cfg.TriggerSweep);
            AddHotkeyRow(hkBox, "亲手捡回所有图标", "TriggerRestore", _cfg.TriggerRestore);
            AddHotkeyRow(hkBox, "隐藏 / 显示仙女", "ToggleVisibility", _cfg.ToggleVisibility);
            AddHotkeyRow(hkBox, "打开 / 隐藏控制台", "ToggleConsole", _cfg.ToggleConsole);

            CreateCard(page, "低占用与工作防打扰", out var perfBox);
            var cbSleep = MakeCheckBox("全屏/最大化应用遮挡时自动休眠（工作零打扰）", _cfg.AutoSleepWhenOccluded);
            cbSleep.Toggled += on =>
            {
                _cfg.AutoSleepWhenOccluded = on;
                _cfg.Save();
                ShowToast(on ? "✓ 已开启全屏遮挡自动休眠" : "✓ 已关闭遮挡自动休眠");
            };
            perfBox.AddChild(cbSleep);

            var cbMute = MakeCheckBox("被工作/游戏窗口遮挡时自动静音背景音乐", _cfg.AutoMuteWhenOccluded);
            cbMute.Toggled += on =>
            {
                _cfg.AutoMuteWhenOccluded = on;
                _cfg.Save();
                ShowToast(on ? "✓ 已开启遮挡自动静音" : "✓ 已关闭遮挡自动静音");
            };
            perfBox.AddChild(cbMute);

            var cbVisualOnly = MakeCheckBox("纯观赏模式（不移动真实桌面图标，兼容第三方桌面整理）", _cfg.VisualOnlyMode);
            cbVisualOnly.Toggled += on =>
            {
                _cfg.VisualOnlyMode = on;
                _cfg.Save();
                OnActionRequested?.Invoke("VisualOnlyChanged");
                ShowToast(on ? "✨ 已切换纯观赏模式（不触碰桌面图标）" : "✓ 已恢复真实桌面图标互动模式");
            };
            perfBox.AddChild(cbVisualOnly);

            var diagRow = new HBoxContainer();
            diagRow.AddThemeConstantOverride("separation", 8);
            perfBox.AddChild(diagRow);
            var btnLogs = MakePillButton("📂 打开运行日志目录", false, 150);
            btnLogs.TooltipText = "查看运行诊断日志（user://logs/app.log）";
            btnLogs.Pressed += () =>
            {
                OS.ShellOpen(AppLogger.GetLogDir());
                ShowToast("📂 已打开运行日志目录");
            };
            diagRow.AddChild(btnLogs);

            var btnQuit = new Button
            {
                Text = "安全退出并还原所有桌面图标",
                CustomMinimumSize = new Vector2(0, 40),
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            btnQuit.AddThemeFontSizeOverride("font_size", 13);
            SetAllButtonFontColors(btnQuit, Colors.White);
            btnQuit.AddThemeStyleboxOverride("normal", MakeBox(new Color("#D64545"), new Color("#B93535"), 1, 10, 14, 6, 14, 6));
            btnQuit.AddThemeStyleboxOverride("hover", MakeBox(new Color("#BE3636"), new Color("#9F2828"), 1, 10, 14, 6, 14, 6));
            btnQuit.AddThemeStyleboxOverride("pressed", MakeBox(new Color("#9E2929"), new Color("#7E1E1E"), 1, 10, 14, 7, 14, 5));
            btnQuit.Pressed += () => OnSafeQuitRequested?.Invoke();
            perfBox.AddChild(btnQuit);

            return page;
        }

        private void RefreshStatefulButtons()
        {
            if (_btnSweep != null && IsInstanceValid(_btnSweep))
            {
                _btnSweep.Text = _stateWhipping ? "✨ 正在扫落中..." : "✨ 飘带扫落图标";
                StyleSolidActionButton(_btnSweep, _theme.Accent, _theme.AccentHover, _theme.AccentPressed);
            }

            if (_btnRestore != null && IsInstanceValid(_btnRestore))
            {
                if (_statePickingUp)
                {
                    _btnRestore.Text = "✨ 正在亲手捡回...";
                    StyleSolidActionButton(_btnRestore, _theme.Accent, _theme.AccentHover, _theme.AccentPressed);
                }
                else if (_stateFallenCount > 0)
                {
                    _btnRestore.Text = $"🤲 亲手捡回 ({_stateFallenCount})";
                    StyleSolidActionButton(_btnRestore, PickupGold, PickupGoldHover, PickupGoldPressed);
                }
                else
                {
                    _btnRestore.Text = "🤲 亲手捡回 (0)";
                    StyleNeutralActionButton(_btnRestore);
                }
            }

            if (_btnPause != null && IsInstanceValid(_btnPause))
            {
                if (_statePaused)
                {
                    _btnPause.Text = "▶ 已暂停 · 点此继续";
                    StyleSolidActionButton(_btnPause, PauseAmber, PauseAmberHover, PauseAmberPressed);
                }
                else
                {
                    _btnPause.Text = "⏸ 暂停仙女";
                    StyleNeutralActionButton(_btnPause);
                }
            }

            if (_btnHide != null && IsInstanceValid(_btnHide))
            {
                if (_stateHidden)
                {
                    _btnHide.Text = "👁 已隐藏 · 点此显示";
                    StyleSolidActionButton(_btnHide, HideIndigo, HideIndigoHover, HideIndigoPressed);
                }
                else
                {
                    _btnHide.Text = "👁 隐藏仙女";
                    StyleNeutralActionButton(_btnHide);
                }
            }
        }

        private void RefreshMusicButtons()
        {
            if (_btnMusicPlay != null && IsInstanceValid(_btnMusicPlay))
            {
                _btnMusicPlay.Text = _stateMusicPlaying ? "▶ 播放中" : "▶ 播放";
                StylePillButton(_btnMusicPlay, _stateMusicPlaying);
            }
            if (_btnMusicStop != null && IsInstanceValid(_btnMusicStop))
            {
                bool hasTrack = !string.IsNullOrEmpty(_cfg?.MusicFilePath);
                _btnMusicStop.Text = (!_stateMusicPlaying && hasTrack) ? "■ 已停止" : "■ 停止";
                StylePillButton(_btnMusicStop, false, highlightBorder: !_stateMusicPlaying && hasTrack);
            }
        }

        private async void FlashButtonSuccess(Button btn, string originalText, string flashText)
        {
            if (btn == null || !IsInstanceValid(btn) || !IsInsideTree()) return;
            int token = (_flashTokens.TryGetValue(btn, out int prev) ? prev : 0) + 1;
            _flashTokens[btn] = token;
            btn.Text = flashText;
            StylePillButton(btn, true);
            try
            {
                var tree = GetTree();
                if (tree == null) return;
                await ToSignal(tree.CreateTimer(0.85), SceneTreeTimer.SignalName.Timeout);
                if (IsInstanceValid(this) && IsInstanceValid(btn) &&
                    _flashTokens.TryGetValue(btn, out int cur) && cur == token)
                {
                    btn.Text = originalText;
                    StylePillButton(btn, false);
                }
            }
            catch { }
        }

        private async void FlashButtonAccent(Button btn)
        {
            if (btn == null || !IsInstanceValid(btn) || !IsInsideTree()) return;
            int token = (_flashTokens.TryGetValue(btn, out int prev) ? prev : 0) + 1;
            _flashTokens[btn] = token;
            StylePillButton(btn, true);
            try
            {
                var tree = GetTree();
                if (tree == null) return;
                await ToSignal(tree.CreateTimer(0.32), SceneTreeTimer.SignalName.Timeout);
                if (IsInstanceValid(this) && IsInstanceValid(btn) &&
                    _flashTokens.TryGetValue(btn, out int cur) && cur == token &&
                    (_rebindingAction == null || !_hotkeyButtons.TryGetValue(_rebindingAction, out var rb) || rb != btn))
                {
                    StylePillButton(btn, false);
                }
            }
            catch { }
        }

        public void SetDesktopWarning(string warning)
        {
            _desktopWarningNotice = warning ?? "";
            RefreshBannerAppearance();
        }

        private void RefreshBannerAppearance()
        {
            if (_bannerLabel == null || _bannerPanel == null) return;

            if (!string.IsNullOrEmpty(_desktopWarningNotice))
            {
                _bannerLabel.Text = "⚠ " + _desktopWarningNotice;
                _bannerLabel.AddThemeColorOverride("font_color", _theme.IsDark ? new Color("#FFD27D") : new Color("#9A4D00"));
                _bannerPanel.AddThemeStyleboxOverride("panel", MakeBox(
                    _theme.IsDark ? new Color("#3D2B14") : new Color("#FFF6E5"),
                    new Color("#E0942B"), 1, 10, 14, 8, 14, 8));
                return;
            }

            if (_toastTimer > 0f && !string.IsNullOrEmpty(_toastText))
            {
                _bannerLabel.Text = _toastText;
                _bannerLabel.AddThemeColorOverride("font_color", _theme.IsDark ? Colors.White : _theme.Accent);
                _bannerPanel.AddThemeStyleboxOverride("panel", MakeBox(_theme.AccentSoft, _theme.Accent, 1, 10, 14, 8, 14, 8));
                return;
            }

            int total = _wallpaperMgr?.TotalCount ?? 0;
            _bannerLabel.AddThemeColorOverride("font_color", _theme.BannerText);
            _bannerPanel.AddThemeStyleboxOverride("panel", MakeBox(_theme.BannerBg, _theme.BannerBorder, 1, 10, 14, 8, 14, 8));
            if (!string.IsNullOrEmpty(_bannerOverrideNotice))
                _bannerLabel.Text = _bannerOverrideNotice;
            else
                _bannerLabel.Text = total > 0
                    ? $"✓ 壁纸图库已就绪：共 {total} 张"
                    : "壁纸图库未添加目录：共 0 张（可在「壁纸轮播」页点击右上角添加目录）";
        }

        public void RefreshWallpaperUI()
        {
            if (_wallpaperMgr == null || _bannerLabel == null || !IsInstanceValid(_bannerLabel)) return;
            int total = _wallpaperMgr.TotalCount;
            int cur = _wallpaperMgr.CurrentDisplayNumber;

            RefreshBannerAppearance();

            if (_wallpaperCountLabel != null && IsInstanceValid(_wallpaperCountLabel))
                _wallpaperCountLabel.Text = total > 0 ? $"{cur} / {total} (共 {total} 张)" : "0 / 0 (未添加)";

            if (_wallpaperCountdownLabel != null && IsInstanceValid(_wallpaperCountdownLabel))
                _wallpaperCountdownLabel.Text = $"下次 {_wallpaperMgr.GetCountdownFormatted()}";

            if (_cbWallpaperEnabled != null && IsInstanceValid(_cbWallpaperEnabled) && _cbWallpaperEnabled.ButtonPressed != _cfg.CustomWallpaperEnabled)
                _cbWallpaperEnabled.SetPressedNoSignal(_cfg.CustomWallpaperEnabled);

            UpdateSegmentGroups();
            RebuildFolderListUI();
            RefreshBingHeroPreview();
        }

        private void UpdateSegmentGroups()
        {
            foreach (var kv in _intervalButtons) if (IsInstanceValid(kv.Value)) StyleSegmentButton(kv.Value, kv.Key == _cfg.SlideshowIntervalSec);
            foreach (var kv in _fitButtons) if (IsInstanceValid(kv.Value)) StyleSegmentButton(kv.Value, kv.Key == _cfg.WallpaperFit);
            foreach (var kv in _multiScreenButtons) if (IsInstanceValid(kv.Value)) StyleSegmentButton(kv.Value, kv.Key == _cfg.WallpaperMultiScreen);
        }

        private void RebuildFolderListUI()
        {
            if (_folderListBox == null || !IsInstanceValid(_folderListBox)) return;
            foreach (Node child in _folderListBox.GetChildren()) child.QueueFree();

            int count = _cfg.WallpaperFolders.Count;
            if (_folderHeaderLabel != null && IsInstanceValid(_folderHeaderLabel))
                _folderHeaderLabel.Text = $"壁纸目录 ({count})";

            if (count == 0)
            {
                _folderListBox.AddChild(MakeLabel("尚未添加壁纸文件夹，点击右上角「+ 添加壁纸目录」即可自动导入目录内全部图片", 12, _theme.TextMuted));
                return;
            }

            for (int i = 0; i < count; i++)
            {
                string folderPath = _cfg.WallpaperFolders[i];
                string folderName = Path.GetFileName(folderPath.TrimEnd('\\', '/'));
                if (string.IsNullOrEmpty(folderName)) folderName = folderPath;

                var itemPanel = new PanelContainer();
                itemPanel.AddThemeStyleboxOverride("panel", MakeBox(_theme.BgCanvas, _theme.Divider, 1, 8, 10, 5, 8, 5));
                _folderListBox.AddChild(itemPanel);

                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                itemPanel.AddChild(row);

                var lbl = MakeLabel("📁 " + folderName, 13, _theme.TextPrimary);
                lbl.TooltipText = folderPath;
                lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                row.AddChild(lbl);

                var btnDel = new Button
                {
                    Text = "×",
                    CustomMinimumSize = new Vector2(26, 26),
                    TooltipText = "移除该壁纸目录",
                    FocusMode = Control.FocusModeEnum.None,
                    MouseDefaultCursorShape = Control.CursorShape.PointingHand
                };
                btnDel.AddThemeFontSizeOverride("font_size", 14);
                SetAllButtonFontColors(btnDel, _theme.TextMuted, new Color("#C83535"));
                btnDel.AddThemeStyleboxOverride("normal", MakeBox(_theme.PillNeutral, _theme.BorderControl, 1, 13, 0, 0, 0, 0));
                btnDel.AddThemeStyleboxOverride("hover", MakeBox(_theme.IsDark ? new Color("#55262B") : new Color("#F9D6D6"), new Color("#D64545"), 1, 13, 0, 0, 0, 0));
                btnDel.AddThemeStyleboxOverride("pressed", MakeBox(_theme.IsDark ? new Color("#6B2F35") : new Color("#F2BCBC"), new Color("#B82B2B"), 1, 13, 0, 1, 0, 0));
                string capturedPath = folderPath;
                string capturedName = folderName;
                btnDel.Pressed += () =>
                {
                    _bannerOverrideNotice = "";
                    _cfg.WallpaperFolders.Remove(capturedPath);
                    if (_cfg.WallpaperFolders.Count == 0 && _cfg.WallpaperPaths.Count == 0)
                        _cfg.CustomWallpaperEnabled = false;
                    _cfg.Save();
                    OnWallpaperConfigChanged?.Invoke(true);
                    ShowToast($"🗑 已移除壁纸目录：{capturedName}");
                };
                row.AddChild(btnDel);
            }
        }

        private void OpenFolderPicker()
        {
            if (_activeFileDialog != null && IsInstanceValid(_activeFileDialog))
            {
                _activeFileDialog.GrabFocus();
                return;
            }
            _consoleWin.AlwaysOnTop = false;
            var fd = new FileDialog
            {
                Access = FileDialog.AccessEnum.Filesystem,
                FileMode = FileDialog.FileModeEnum.OpenDir,
                UseNativeDialog = true,
                Title = "选择壁纸图片文件夹（自动去重并导入目录内全部图片）",
                Size = new Vector2I(660, 440)
            };
            _activeFileDialog = fd;
            void CloseDialog()
            {
                if (_activeFileDialog == fd) _activeFileDialog = null;
                if (IsInstanceValid(fd)) fd.QueueFree();
                if (_consoleWin != null && IsInstanceValid(_consoleWin) && _consoleWin.Visible)
                {
                    _consoleWin.AlwaysOnTop = true;
                    _consoleWin.GrabFocus();
                }
            }
            fd.DirSelected += dir =>
            {
                if (IsInstanceValid(this))
                {
                    bool added = _cfg.TryAddWallpaperFolder(dir);
                    if (!added)
                    {
                        _bannerOverrideNotice = $"该壁纸目录已存在，已自动跳过重复导入（共 {_wallpaperMgr?.TotalCount ?? 0} 张）";
                        RefreshWallpaperUI();
                        ShowToast("ℹ 该壁纸目录已存在，已自动跳过重复导入");
                    }
                    else
                    {
                        _bannerOverrideNotice = "";
                        _cfg.CustomWallpaperEnabled = true;
                        _cfg.Save();
                        OnWallpaperConfigChanged?.Invoke(true);
                        ShowToast($"✓ 已导入壁纸目录：{Path.GetFileName(dir.TrimEnd('\\', '/'))}");
                    }
                }
                CloseDialog();
            };
            fd.Canceled += CloseDialog;
            fd.CloseRequested += CloseDialog;
            _consoleWin.AddChild(fd);
            fd.PopupCentered();
        }

        private void OpenFilePicker(string[] filters, bool multi, Action<string[]> onSelected)
        {
            if (_activeFileDialog != null && IsInstanceValid(_activeFileDialog))
            {
                _activeFileDialog.GrabFocus();
                return;
            }
            _consoleWin.AlwaysOnTop = false;
            var fd = new FileDialog
            {
                Access = FileDialog.AccessEnum.Filesystem,
                FileMode = multi ? FileDialog.FileModeEnum.OpenFiles : FileDialog.FileModeEnum.OpenFile,
                Filters = filters,
                UseNativeDialog = true,
                Size = new Vector2I(640, 420)
            };
            _activeFileDialog = fd;
            void CloseDialog()
            {
                if (_activeFileDialog == fd) _activeFileDialog = null;
                if (IsInstanceValid(fd)) fd.QueueFree();
                if (_consoleWin != null && IsInstanceValid(_consoleWin) && _consoleWin.Visible)
                {
                    _consoleWin.AlwaysOnTop = true;
                    _consoleWin.GrabFocus();
                }
            }
            fd.FileSelected += path => { if (IsInstanceValid(this)) onSelected?.Invoke(new[] { path }); CloseDialog(); };
            fd.FilesSelected += paths => { if (IsInstanceValid(this)) onSelected?.Invoke(paths); CloseDialog(); };
            fd.Canceled += CloseDialog;
            fd.CloseRequested += CloseDialog;
            _consoleWin.AddChild(fd);
            fd.PopupCentered();
        }

        public void PopulateSkins(SkinManager skinMgr)
        {
            if (_skinDropdown == null || !IsInstanceValid(_skinDropdown) || skinMgr == null) return;
            _skinDropdown.Clear();
            int sel = 0;
            for (int i = 0; i < skinMgr.AvailableSkins.Count; i++)
            {
                var s = skinMgr.AvailableSkins[i];
                _skinDropdown.AddItem(s.DisplayName, i);
                _skinDropdown.SetItemMetadata(i, s.Id);
                if (s.Id == _cfg.ActiveSkinId) sel = i;
            }
            if (_skinDropdown.ItemCount > 0) _skinDropdown.Selected = sel;
        }

        private void AddHotkeyRow(VBoxContainer parent, string title, string key, HotkeyBinding b)
        {
            var rowPanel = new PanelContainer();
            rowPanel.AddThemeStyleboxOverride("panel", MakeBox(_theme.BgCanvas, _theme.Divider, 1, 9, 12, 6, 8, 6));
            parent.AddChild(rowPanel);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            rowPanel.AddChild(row);

            var lbl = MakeLabel(title, 13, _theme.TextPrimary);
            lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(lbl);

            var btnRun = MakePillButton("执行", false, 64);
            btnRun.TooltipText = $"立刻执行：{title}";
            btnRun.Pressed += () =>
            {
                OnActionRequested?.Invoke(key);
                FlashButtonSuccess(btnRun, "执行", "✓ 已执行");
                ShowToast($"✓ 已执行：{title}");
            };
            row.AddChild(btnRun);

            var btn = MakePillButton(b.ToDisplayString(), false, 150);
            btn.TooltipText = "点击修改快捷键，再次点击或按 Esc 取消";
            btn.Pressed += () =>
            {
                if (_rebindingAction == key)
                {
                    btn.Text = _rebindingPrevText ?? b.ToDisplayString();
                    StylePillButton(btn, false);
                    _rebindingAction = null;
                    ShowToast("ℹ 已取消改键");
                    return;
                }
                if (_rebindingAction != null && _hotkeyButtons.TryGetValue(_rebindingAction, out var prevBtn))
                {
                    prevBtn.Text = _rebindingPrevText ?? prevBtn.Text;
                    StylePillButton(prevBtn, false);
                }
                _rebindingAction = key;
                _rebindingPrevText = btn.Text;
                btn.Text = "⌨ 请按组合键(Esc)";
                StyleSolidActionButton(btn, PauseAmber, PauseAmberHover, PauseAmberPressed);
                ShowToast($"⌨ 请按下「{title}」的新组合键（按 Esc 取消）", 5f);
            };
            _hotkeyButtons[key] = btn;
            row.AddChild(btn);
        }

        // =====================================================================
        // Refined Card & Tactile High-Contrast Control Styling Helpers
        // =====================================================================
        private PanelContainer CreateCard(VBoxContainer parent, string title, out VBoxContainer bodyBox, string rightActionText = null, Action onRightAction = null)
        {
            var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", MakeBox(_theme.BgCard, _theme.BorderCard, 1, 14, 16, 14, 16, 14, shadow: true));
            parent.AddChild(card);

            bodyBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            bodyBox.AddThemeConstantOverride("separation", 10);
            card.AddChild(bodyBox);

            var header = new HBoxContainer();
            header.AddThemeConstantOverride("separation", 8);
            bodyBox.AddChild(header);

            var accentBar = new Panel { CustomMinimumSize = new Vector2(4, 16), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            accentBar.AddThemeStyleboxOverride("panel", MakeBox(_theme.Accent, Colors.Transparent, 0, 2, 0, 0, 0, 0));
            header.AddChild(accentBar);

            var titleLbl = MakeLabel(title, 15, _theme.TextPrimary);
            titleLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            header.AddChild(titleLbl);

            if (!string.IsNullOrEmpty(rightActionText))
            {
                var btn = MakePillButton(rightActionText, true, 0);
                btn.Pressed += () => onRightAction?.Invoke();
                header.AddChild(btn);
            }

            return card;
        }

        private static Label MakeLabel(string text, int fontSize, Color color, int minWidth = 0)
        {
            var l = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
            l.AddThemeFontSizeOverride("font_size", fontSize);
            l.AddThemeColorOverride("font_color", color);
            if (minWidth > 0) l.CustomMinimumSize = new Vector2(minWidth, 0);
            return l;
        }

        private CheckBox MakeCheckBox(string text, bool pressed)
        {
            var cb = new CheckBox
            {
                Text = text,
                ButtonPressed = pressed,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            cb.AddThemeFontSizeOverride("font_size", 13);
            cb.AddThemeColorOverride("font_color", _theme.TextPrimary);
            cb.AddThemeColorOverride("font_pressed_color", _theme.TextPrimary);
            cb.AddThemeColorOverride("font_focus_color", _theme.TextPrimary);
            cb.AddThemeColorOverride("font_hover_color", _theme.Accent);
            cb.AddThemeColorOverride("font_hover_pressed_color", _theme.Accent);
            return cb;
        }

        private Button MakeActionButton(string text, int height)
        {
            var b = new Button
            {
                Text = text,
                CustomMinimumSize = new Vector2(0, height),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            b.AddThemeFontSizeOverride("font_size", 14);
            StyleNeutralActionButton(b);
            return b;
        }

        private Button MakePillButton(string text, bool primary, int minWidth)
        {
            var b = new Button
            {
                Text = text,
                CustomMinimumSize = new Vector2(minWidth, 32),
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            b.AddThemeFontSizeOverride("font_size", 13);
            StylePillButton(b, primary);
            return b;
        }

        private Button MakeDangerPillButton(string text, int minWidth)
        {
            var b = new Button
            {
                Text = text,
                CustomMinimumSize = new Vector2(minWidth, 32),
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            b.AddThemeFontSizeOverride("font_size", 13);
            Color bg = _theme.IsDark ? new Color("#472226") : new Color("#FDECEC");
            Color hover = _theme.IsDark ? new Color("#5E2B30") : new Color("#FAD4D4");
            Color pressed = _theme.IsDark ? new Color("#753339") : new Color("#F4BABA");
            Color border = _theme.IsDark ? new Color("#7F3840") : new Color("#EEB8B8");
            Color fg = _theme.IsDark ? new Color("#FF9B9B") : new Color("#B82B2B");
            SetAllButtonFontColors(b, fg);
            b.AddThemeStyleboxOverride("normal", MakeBox(bg, border, 1, 10, 10, 4, 10, 4));
            b.AddThemeStyleboxOverride("hover", MakeBox(hover, new Color("#D64545"), 1, 10, 10, 4, 10, 4));
            b.AddThemeStyleboxOverride("pressed", MakeBox(pressed, new Color("#B82B2B"), 1, 10, 10, 5, 10, 3));
            return b;
        }

        private Button MakeSegmentPill(string text, bool active)
        {
            var b = new Button
            {
                Text = text,
                CustomMinimumSize = new Vector2(0, 30),
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            b.AddThemeFontSizeOverride("font_size", 13);
            StyleSegmentButton(b, active);
            return b;
        }

        private static void SetAllButtonFontColors(BaseButton btn, Color normalCol, Color? hoverCol = null)
        {
            Color hv = hoverCol ?? normalCol;
            btn.AddThemeColorOverride("font_color", normalCol);
            btn.AddThemeColorOverride("font_hover_color", hv);
            btn.AddThemeColorOverride("font_pressed_color", hv);
            btn.AddThemeColorOverride("font_focus_color", normalCol);
            btn.AddThemeColorOverride("font_hover_pressed_color", hv);
        }

        private void StyleNavTabButton(Button b, bool active)
        {
            if (active)
            {
                SetAllButtonFontColors(b, Colors.White);
                b.AddThemeStyleboxOverride("normal", MakeBox(_theme.Accent, _theme.Accent, 1, 9, 12, 5, 12, 5, shadow: true));
                b.AddThemeStyleboxOverride("hover", MakeBox(_theme.AccentHover, _theme.AccentHover, 1, 9, 12, 5, 12, 5, shadow: true));
                b.AddThemeStyleboxOverride("pressed", MakeBox(_theme.AccentPressed, _theme.AccentPressed, 1, 9, 12, 6, 12, 4));
            }
            else
            {
                SetAllButtonFontColors(b, _theme.TextMuted, _theme.TextPrimary);
                b.AddThemeStyleboxOverride("normal", MakeBox(Colors.Transparent, Colors.Transparent, 0, 9, 12, 5, 12, 5));
                b.AddThemeStyleboxOverride("hover", MakeBox(_theme.BgCard.Lerp(_theme.BgSubtle, 0.35f), _theme.BorderCard, 1, 9, 12, 5, 12, 5));
                b.AddThemeStyleboxOverride("pressed", MakeBox(_theme.PillNeutralPressed, _theme.BorderControl, 1, 9, 12, 6, 12, 4));
            }
        }

        private void StyleSolidActionButton(Button b, Color bg, Color hover, Color pressed)
        {
            SetAllButtonFontColors(b, Colors.White);
            b.AddThemeStyleboxOverride("normal", MakeBox(bg, bg.Darkened(0.08f), 1, 10, 14, 5, 14, 5, shadow: true));
            b.AddThemeStyleboxOverride("hover", MakeBox(hover, hover.Darkened(0.10f), 1, 10, 14, 5, 14, 5, shadow: true));
            b.AddThemeStyleboxOverride("pressed", MakeBox(pressed, pressed.Darkened(0.12f), 2, 10, 14, 6, 14, 4));
        }

        private void StyleNeutralActionButton(Button b)
        {
            SetAllButtonFontColors(b, _theme.TextPrimary, _theme.Accent);
            b.AddThemeStyleboxOverride("normal", MakeBox(_theme.PillNeutral, _theme.BorderControl, 1, 10, 14, 5, 14, 5));
            b.AddThemeStyleboxOverride("hover", MakeBox(_theme.AccentSoft, _theme.Accent, 1, 10, 14, 5, 14, 5));
            b.AddThemeStyleboxOverride("pressed", MakeBox(_theme.PillNeutralPressed, _theme.Accent, 2, 10, 14, 6, 14, 4));
        }

        private void StylePillButton(Button b, bool active, bool highlightBorder = false)
        {
            if (active)
            {
                SetAllButtonFontColors(b, Colors.White);
                b.AddThemeStyleboxOverride("normal", MakeBox(_theme.Accent, _theme.AccentHover, 1, 10, 12, 4, 12, 4));
                b.AddThemeStyleboxOverride("hover", MakeBox(_theme.AccentHover, _theme.AccentPressed, 1, 10, 12, 4, 12, 4));
                b.AddThemeStyleboxOverride("pressed", MakeBox(_theme.AccentPressed, _theme.AccentPressed, 2, 10, 12, 5, 12, 3));
            }
            else
            {
                Color bg = highlightBorder ? _theme.AccentSoft : _theme.PillNeutral;
                Color border = highlightBorder ? _theme.Accent : _theme.BorderControl;
                Color fg = highlightBorder ? (_theme.IsDark ? Colors.White : _theme.Accent) : _theme.TextPrimary;
                SetAllButtonFontColors(b, fg, _theme.Accent);
                b.AddThemeStyleboxOverride("normal", MakeBox(bg, border, 1, 10, 12, 4, 12, 4));
                b.AddThemeStyleboxOverride("hover", MakeBox(_theme.AccentSoft, _theme.Accent, 1, 10, 12, 4, 12, 4));
                b.AddThemeStyleboxOverride("pressed", MakeBox(_theme.PillNeutralPressed, _theme.Accent, 2, 10, 12, 5, 12, 3));
            }
        }

        private void StyleSegmentButton(Button b, bool active)
        {
            if (active)
            {
                SetAllButtonFontColors(b, Colors.White);
                b.AddThemeStyleboxOverride("normal", MakeBox(_theme.Accent, _theme.AccentHover, 1, 9, 10, 4, 10, 4));
                b.AddThemeStyleboxOverride("hover", MakeBox(_theme.AccentHover, _theme.AccentPressed, 1, 9, 10, 4, 10, 4));
                b.AddThemeStyleboxOverride("pressed", MakeBox(_theme.AccentPressed, _theme.AccentPressed, 1, 9, 10, 5, 10, 3));
            }
            else
            {
                SetAllButtonFontColors(b, _theme.TextPrimary, _theme.Accent);
                b.AddThemeStyleboxOverride("normal", MakeBox(_theme.PillNeutral, _theme.Divider, 1, 9, 10, 4, 10, 4));
                b.AddThemeStyleboxOverride("hover", MakeBox(_theme.AccentSoft, _theme.Accent, 1, 9, 10, 4, 10, 4));
                b.AddThemeStyleboxOverride("pressed", MakeBox(_theme.PillNeutralPressed, _theme.Accent, 1, 9, 10, 5, 10, 3));
            }
        }

        private void StyleDropdown(OptionButton ob)
        {
            ob.AddThemeFontSizeOverride("font_size", 13);
            SetAllButtonFontColors(ob, _theme.TextPrimary);
            ob.AddThemeStyleboxOverride("normal", MakeBox(_theme.BgCanvas, _theme.BorderControl, 1, 9, 10, 4, 10, 4));
            ob.AddThemeStyleboxOverride("hover", MakeBox(_theme.AccentSoft, _theme.Accent, 1, 9, 10, 4, 10, 4));
            ob.AddThemeStyleboxOverride("pressed", MakeBox(_theme.PillNeutralPressed, _theme.Accent, 1, 9, 10, 5, 10, 3));
        }

        private StyleBoxFlat MakeBox(Color bg, Color border, int borderW, int radius, int padL, int padT, int padR, int padB, bool shadow = false)
        {
            var sb = new StyleBoxFlat
            {
                BgColor = bg,
                BorderColor = border,
                BorderWidthLeft = borderW,
                BorderWidthTop = borderW,
                BorderWidthRight = borderW,
                BorderWidthBottom = borderW,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
                ContentMarginLeft = padL,
                ContentMarginTop = padT,
                ContentMarginRight = padR,
                ContentMarginBottom = padB
            };
            if (shadow)
            {
                sb.ShadowSize = 6;
                sb.ShadowOffset = new Vector2(0, 2);
                sb.ShadowColor = _theme.IsDark ? new Color(0, 0, 0, 0.30f) : new Color(0.08f, 0.14f, 0.24f, 0.07f);
            }
            return sb;
        }

        private void CancelRebinding(bool silent = false)
        {
            if (_rebindingAction == null) return;
            if (_hotkeyButtons.TryGetValue(_rebindingAction, out var b) && IsInstanceValid(b))
            {
                b.Text = _rebindingPrevText ?? b.Text;
                StylePillButton(b, false);
            }
            _rebindingAction = null;
            if (!silent) ShowToast("ℹ 已取消快捷键修改");
        }

        private void StylePinButton()
        {
            if (_btnPinConsole == null || !IsInstanceValid(_btnPinConsole)) return;
            if (_consolePinned)
            {
                SetAllButtonFontColors(_btnPinConsole, Colors.White);
                _btnPinConsole.AddThemeStyleboxOverride("normal", MakeBox(_theme.Accent, _theme.AccentHover, 1, 8, 0, 0, 0, 0));
                _btnPinConsole.AddThemeStyleboxOverride("hover", MakeBox(_theme.AccentHover, _theme.AccentPressed, 1, 8, 0, 0, 0, 0));
                _btnPinConsole.AddThemeStyleboxOverride("pressed", MakeBox(_theme.AccentPressed, _theme.AccentPressed, 1, 8, 0, 0, 0, 0));
            }
            else
            {
                SetAllButtonFontColors(_btnPinConsole, _theme.TextMuted, _theme.TextPrimary);
                _btnPinConsole.AddThemeStyleboxOverride("normal", MakeBox(Colors.Transparent, Colors.Transparent, 0, 8, 0, 0, 0, 0));
                _btnPinConsole.AddThemeStyleboxOverride("hover", MakeBox(_theme.PillNeutralHover, Colors.Transparent, 0, 8, 0, 0, 0, 0));
                _btnPinConsole.AddThemeStyleboxOverride("pressed", MakeBox(_theme.PillNeutralPressed, Colors.Transparent, 0, 8, 0, 0, 0, 0));
            }
        }

        public override void _Process(double delta)
        {
            if (_consoleOpenGuardTimer > 0f)
                _consoleOpenGuardTimer = MathF.Max(0f, _consoleOpenGuardTimer - (float)delta);
            if (_trayMenuOpenGuardTimer > 0f)
                _trayMenuOpenGuardTimer = MathF.Max(0f, _trayMenuOpenGuardTimer - (float)delta);
            if (_trayMenuWin != null && IsInstanceValid(_trayMenuWin) && _trayMenuWin.Visible && Input.IsKeyPressed(Key.Escape))
                HideTrayContextMenu();

            if (_isDraggingConsole)
            {
                if (_consoleWin == null || !_consoleWin.Visible || !Input.IsMouseButtonPressed(MouseButton.Left))
                {
                    _isDraggingConsole = false;
                }
                else
                {
                    Vector2I cur = DisplayServer.MouseGetPosition();
                    Vector2I nextPos = _dragStartWinPos + (cur - _dragStartMouse);
                    _consoleWin.Position = nextPos;
                    _customConsolePos = nextPos;
                    _hasCustomConsolePos = true;
                }
            }

            if (_toastTimer > 0f)
            {
                _toastTimer -= (float)delta;
                if (_toastTimer <= 0f)
                {
                    _toastText = "";
                    RefreshBannerAppearance();
                }
            }

            if (_rebindingAction == null) return;
            if (_consoleWin == null || !_consoleWin.Visible || !_consoleWin.HasFocus())
            {
                CancelRebinding(silent: true);
                return;
            }
            if (Input.IsKeyPressed(Key.Escape))
            {
                CancelRebinding(silent: false);
                return;
            }
            var cap = _hotkeyMgr.TryCaptureRebind();
            if (cap != null)
            {
                string act = _rebindingAction;
                _rebindingAction = null;
                if (_hotkeyButtons.TryGetValue(act, out var btn) && IsInstanceValid(btn))
                {
                    btn.Text = cap.ToDisplayString();
                    StylePillButton(btn, false);
                    FlashButtonAccent(btn);
                }
                OnHotkeyRebound?.Invoke(act, cap);
                ShowToast($"✓ 快捷键已更新为：{cap.ToDisplayString()}");
            }
        }

        public void ShowConsole()
        {
            _consoleOpenGuardTimer = 0.55f;
            Vector2I sz = ComputeTrayPopoverSizeAndPos(out Vector2I defaultPos);
            _consoleWin.Size = sz;
            _consoleWin.Position = _hasCustomConsolePos ? _customConsolePos : defaultPos;
            _consoleWin.AlwaysOnTop = true;
            _consoleWin.Visible = true;
            RefreshBingHeroPreview();
            CallDeferred(nameof(ApplyConsoleTaskbarHidden));
            _consoleWin.GrabFocus();
        }

        public void ToggleConsole()
        {
            if (!_consoleWin.Visible)
            {
                ShowConsole();
            }
            else
            {
                _consoleWin.Visible = false;
                CancelRebinding(silent: true);
            }
        }

        public void SetStatus(string text) { _lastFairyStatus = text; if (_fairyStatusLabel != null && IsInstanceValid(_fairyStatusLabel)) _fairyStatusLabel.Text = text; }
        public void SetMusicStatus(string text) { _lastMusicStatus = text; if (_musicStatusLabel != null && IsInstanceValid(_musicStatusLabel)) _musicStatusLabel.Text = text; }

        private static ImageTexture CreateGoldenLotusTrayIcon()
        {
            byte[] rgba = new byte[32 * 32 * 4];
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float dx = (x - 15.5f) / 14f, dy = (y - 15.5f) / 14f;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d > 0.95f) continue;
                    int idx = (y * 32 + x) * 4;
                    if (d >= 0.72f) { rgba[idx] = 245; rgba[idx + 1] = 199; rgba[idx + 2] = 77; rgba[idx + 3] = 255; }
                    else { rgba[idx] = 61; rgba[idx + 1] = 158; rgba[idx + 2] = 148; rgba[idx + 3] = 255; }
                }
            }
            return ImageTexture.CreateFromImage(Image.CreateFromData(32, 32, false, Image.Format.Rgba8, rgba));
        }
    }
}
