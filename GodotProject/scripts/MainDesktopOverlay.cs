using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace FeitianDesktop
{
    public enum ChoreoPhase
    {
        IdleHover,
        WhipPositioning,
        WhipExtend,
        WhipRetract,
        WhipOopsReaction,
        PickupFlyToIcon,
        PickupGrabPause,
        PickupCarryToSlot,
        PickupPlacePause,
        SantaVanish,
        SantaArrive,
        SantaWaveOpen,
        SantaDeliver,
        SantaDepart
    }

    /// <summary>
    /// 桌面互动精灵主控编排器（挂接于 Main.tscn 根节点）：
    /// - 启动阶段负责单实例互斥、CLI --restore-icons 紧急恢复、崩溃账本还原及全异步 I/O 加速启动；
    /// - 驱动仙女编舞状态机（凌空悬停 → 甩飘带扫落 → 哎呀微惊表情 → 飞往地面亲手拾取并送回原位）；
    /// - 协调多显示器单屏锁定、任务栏避让、非重叠空位滚动、Explorer 重启自愈与全屏遮挡休眠。
    /// </summary>
    public partial class MainDesktopOverlay : Node
    {
        private AppConfig _cfg;
        private readonly Win32DesktopBridge _desktop = new();
        private readonly GlobalHotkeyManager _hotkeys = new();
        private readonly SkinManager _skins = new();
        private readonly List<RealDesktopIcon> _realIcons = new();
        private readonly List<DesktopIconBody> _fallenBodies = new();

        private PhotorealFairy2D _fairy2D;
        private Node2D _iconsLayer;
        private WallpaperManager _wallpaper;
        private MusicManager _music;
        private TrayConsoleWindow _trayConsole;

        private Rect2I _fullMonitorRect;
        private Rect2I _monitorRect;
        private float _dpiScale = 1.0f;
        private float _safeMaxFloorY = 900f;
        private bool _hasBottomTaskbar;
        private int _bottomBarPx;

        private DesktopIconBody _draggedBody;
        private RealDesktopIcon _whipTargetIcon;
        private DesktopIconBody _pickupTargetBody;

        private ChoreoPhase _phase = ChoreoPhase.IdleHover;
        private float _phaseTimer;
        private bool _whipImpactFired;
        private bool _isPaused;
        private bool _isHidden;
        private bool _isOccludedSleeping;

        private Vector2 _fairyPos = new(1400f, 520f);
        private Vector2 _fairyTargetPos = new(1400f, 520f);
        private Vector2 _fairyVel = Vector2.Zero;
        private float _fairyExtraTilt;
        private bool _fairyFaceRight;

        private string _lastWarningHint = "";
        private float _patrolTimer;
        private float _occlusionTimer;
        private float _zOrderTimer;
        private float _manualWakeTimer;
        private float _autoRestoreCountdown = -1f;
        private int _startupFrames;
        private bool _layeredPassthroughReady;
        private bool _wasRebinding;
        private bool _iconScanInFlight;
        private bool _hasRealDesktopIcons;
        private float _shellHealthTimer;
        private long _lastTaskbarHwnd;
        private uint _lastTaskbarPid;

        // Chang'e & Jade Rabbit special choreography state (continuous multi-icon spree)
        private readonly List<RealDesktopIcon> _rabbitSpreeTargets = new();
        private int _rabbitSpreeIndex;
        private int _rabbitSpreeHitCount;
        private float _rabbitSegDuration = 0.50f;
        private Vector2 _rabbitStartPos;
        private Vector2 _rabbitImpactPos;
        private float _rabbitEscapeDirX = -1f;
        private float _rabbitReturnTimer = -1f;
        private Vector2 _rabbitReturnStartPos;
        private sealed class SantaCargoItem
        {
            public RealDesktopIcon Icon;
            public Vector2 OriginalCenter;
            public Vector2 LaunchStart;
            public float LaunchDelay;
            public float FlightAge;
            public float FlightDuration;
            public bool Delivered;
        }

        // Santa Claus & Reindeer Gift Sleigh choreography state
        private readonly List<RealDesktopIcon> _santaVanishQueue = new();
        private readonly List<SantaCargoItem> _santaCargoItems = new();
        private readonly List<SantaCargoVisual> _santaCargoVisualBuffer = new();
        private float _santaVanishStaggerTimer;
        private float _santaPostVanishPause;
        private bool _santaWaveBurstFired;
        private bool _santaEnterFromRight = true;
        private bool _santaFirstCyclePending = true;
        private Vector2 _santaStartPos;
        private Vector2 _santaStopPos;
        private Vector2 _santaExitPos;
        private bool IsJadeRabbitMode => _fairy2D != null && _fairy2D.IsJadeRabbitSkin;
        private bool IsSantaSleighMode => _fairy2D != null && _fairy2D.IsSantaSleighSkin;

        public static int ComputeSantaVanishCount(int configuredThreshold, int availableIcons)
        {
            if (availableIcons <= 0) return 0;
            int desired = Math.Max(8, configuredThreshold);
            return Math.Min(desired, availableIcons);
        }

        public override void _Ready()
        {
            ulong t0 = Time.GetTicksMsec();
            AppLogger.InstallGlobalExceptionHooks();

            bool isCliRestore = false;
            foreach (var arg in OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()))
            {
                if (arg.Equals("--restore-icons", StringComparison.OrdinalIgnoreCase))
                {
                    isCliRestore = true;
                    break;
                }
            }

            // Enforce single-instance Mutex BEFORE any CLI restore or startup I/O!
            if (!_desktop.TryAcquireSingleInstanceMutex())
            {
                SetProcess(false);
                SetProcessInput(false);
                if (isCliRestore)
                {
                    AppLogger.Warn("CLI --restore-icons aborted because a primary instance is currently running.");
                }
                else
                {
                    AppLogger.Info("Second instance detected; surfacing existing console and exiting.");
                    Win32DesktopBridge.BringExistingConsoleToFront();
                }
                GetTree().Quit();
                return;
            }

            if (isCliRestore)
            {
                SetProcess(false);
                SetProcessInput(false);
                int n = _desktop.RecoverStrandedIconsFromLedger();
                AppLogger.Info($"CLI --restore-icons completed: restored {n} icon(s).");
                _desktop.ReleaseSingleInstanceMutex();
                GetTree().Quit();
                return;
            }

            GetTree().Root.GuiEmbedSubwindows = false;
            AppLogger.Info($"Startup | GPU={RenderingServer.GetVideoAdapterName()} | OS={OS.GetName()}");

            // Recover any desktop icons stranded offscreen by a prior crash/taskkill before scanning!
            int recovered = _desktop.RecoverStrandedIconsFromLedger();
            if (recovered > 0)
                GD.Print($"[FeitianDesktop] Recovered {recovered} stranded desktop icon(s) from crash ledger.");

            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                _desktop.RestoreAllRealIcons(_monitorRect.Position);
                _desktop.ReleaseSingleInstanceMutex();
            };

            _cfg = AppConfig.Load();
            _skins.RefreshSkins();

            _iconsLayer = GetNode<Node2D>("IconsCanvasLayer/IconsLayer");
            var photorealLayer = GetNode<CanvasLayer>("PhotorealFairyLayer");
            _fairy2D = new PhotorealFairy2D { Name = "PhotorealFairy2D" };
            photorealLayer.AddChild(_fairy2D);

            _wallpaper = new WallpaperManager { Name = "WallpaperManager" };
            AddChild(_wallpaper);
            _wallpaper.BindBridge(_desktop);

            _music = new MusicManager { Name = "MusicManager" };
            AddChild(_music);

            ApplyActiveSkin(_cfg.ActiveSkinId);
            ApplyTargetMonitor(_cfg.TargetScreenIndex, loadIconsSync: false);
            GetViewport().SizeChanged += OnViewportSizeChanged;
            Vector2 initCanvas = GetEffectiveCanvasSize();
            _fairyPos = ClampFairyCenter(new Vector2(initCanvas.X * 0.78f, initCanvas.Y * 0.44f));
            _fairyTargetPos = _fairyPos;

            ApplyDesktopLayerWindow();

            _trayConsole = new TrayConsoleWindow { Name = "TrayConsoleWindow" };
            AddChild(_trayConsole);
            _trayConsole.SetPreloadedAvatarSource(_fairy2D.IdleSourceImage, _cfg.ActiveSkinId);
            _trayConsole.Initialize(_cfg, _hotkeys, _skins, _wallpaper);
            (_lastTaskbarHwnd, _lastTaskbarPid) = _desktop.GetTaskbarIdentity();
            WireConsoleEvents();
            _wallpaper.OnGalleryStateChanged += () => _trayConsole.RefreshWallpaperUI();

            // Kick off all heavy disk / Win32 Shell COM / MP3 / wallpaper I/O off the UI thread!
            if (!_cfg.VisualOnlyMode)
                StartAsyncDesktopIconsScan();
            _wallpaper.ApplyConfigAsync(_cfg, applyToDesktop: true);

            if (!string.IsNullOrEmpty(_cfg.MusicFilePath))
            {
                _trayConsole.SetMusicStatus($"正在加载：{System.IO.Path.GetFileName(_cfg.MusicFilePath)}...");
                _music.LoadMp3FileAsync(_cfg.MusicFilePath, _cfg.MusicLoop, _cfg.MusicVolumeLinear, autoPlay: true, (ok, msg) =>
                {
                    _trayConsole.SetMusicStatus(msg);
                    _trayConsole.SyncMusicPlaying(_music.IsPlaying);
                });
            }

            UpdateStatus();
            GD.Print($"[FeitianDesktop] Fast Ready in {Time.GetTicksMsec() - t0}ms | Monitor={_monitorRect.Size.X}x{_monitorRect.Size.Y} | Skin={_cfg.ActiveSkinId}");
        }

        private void ApplyActiveSkin(string skinId)
        {
            var skin = _skins.FindById(skinId);
            if (skin == null) return;
            if (_fairy2D.LoadSkin(skin))
            {
                _cfg.ActiveSkinId = skin.Id;
                _fairy2D.Visible = !_isHidden;
                _fairy2D.SetDisplaySizeForScreen(GetEffectiveCanvasSize(), _cfg?.FairySizePreset ?? "medium");
                _fairy2D.SetParticlesEnabled(_cfg.EnableParticles && !_isOccludedSleeping);
            }
        }

        private void WireConsoleEvents()
        {
            _trayConsole.OnActionRequested += HandleAction;
            _trayConsole.OnMonitorSelected += idx =>
            {
                RestoreSantaCargoImmediately();
                _desktop.RestoreAllRealIcons(_monitorRect.Position);
                ClearFallenBodies();
                ResetToIdle();
                _cfg.TargetScreenIndex = idx;
                _cfg.Save();
                ApplyTargetMonitor(idx, loadIconsSync: false);
                if (!_cfg.VisualOnlyMode) StartAsyncDesktopIconsScan();
                Vector2 monCanvas = GetEffectiveCanvasSize();
                _fairyPos = ClampFairyCenter(new Vector2(monCanvas.X * 0.78f, monCanvas.Y * 0.44f));
                _fairyTargetPos = _fairyPos;
                UpdateStatus();
            };
            _trayConsole.OnSkinSelected += skinId =>
            {
                RestoreSantaCargoImmediately();
                _desktop.RestoreAllRealIcons(_monitorRect.Position);
                ClearFallenBodies();
                _cfg.ActiveSkinId = skinId;
                _cfg.Save();
                _rabbitReturnTimer = -1f;
                _fairy2D?.SetRabbitHidden();
                ApplyActiveSkin(skinId);
                _santaFirstCyclePending = true;
                ResetToIdle();
                _trayConsole.SetPreloadedAvatarSource(_fairy2D.IdleSourceImage, _cfg.ActiveSkinId);
                UpdateStatus();
            };
            _trayConsole.OnFairySizePresetSelected += preset =>
            {
                _cfg.FairySizePreset = preset;
                _cfg.Save();
                Vector2 canvas = GetEffectiveCanvasSize();
                _fairy2D?.SetDisplaySizeForScreen(canvas, preset);
                _fairyPos = ClampFairyCenter(_fairyPos);
                _fairyTargetPos = ClampFairyCenter(_fairyTargetPos);
                UpdateStatus();
            };
            _trayConsole.OnSkinsRefreshRequested += () =>
            {
                _skins.RefreshSkins();
                _trayConsole.PopulateSkins(_skins);
            };
            _trayConsole.OnWallpaperConfigChanged += rescan => _wallpaper.ApplyConfig(_cfg, rescanFolders: rescan);
            _trayConsole.OnWallpaperPrevRequested += () => _wallpaper.PreviousImage();
            _trayConsole.OnWallpaperNextRequested += () => _wallpaper.NextImage();
            _trayConsole.OnWallpaperRandomRequested += () => _wallpaper.RandomImage();
            _trayConsole.OnWallpaperClearRequested += () => _wallpaper.ClearGallery();
            _trayConsole.OnMp3ImportRequested += path =>
            {
                var (ok, msg) = _music.LoadMp3File(path, _cfg.MusicLoop, _cfg.MusicVolumeLinear, autoPlay: true);
                if (ok) { _cfg.MusicFilePath = path; _cfg.Save(); }
                _trayConsole.SetMusicStatus(msg);
                _trayConsole.SyncMusicPlaying(_music.IsPlaying);
                _trayConsole.ShowToast(ok ? $"🎵 {msg}" : $"⚠ {msg}");
            };
            _trayConsole.OnMusicPlayToggled += play =>
            {
                _music.SetPlaying(play);
                _trayConsole.SyncMusicPlaying(_music.IsPlaying);
            };
            _trayConsole.OnMusicPauseToggled += () =>
            {
                if (!_music.HasStream)
                {
                    _trayConsole.ShowToast("🎵 当前未加载背景音乐");
                    return;
                }
                bool nowPlaying = _music.TogglePause();
                _trayConsole.SyncMusicPlaying(_music.IsPlaying);
                _trayConsole.ShowToast(nowPlaying ? "▶ 已继续播放音乐" : "⏸ 已暂停背景音乐");
            };
            _trayConsole.OnMusicVolumeChanged += v => _music.SetVolumeLinear(v);
            _trayConsole.OnMusicLoopChanged += loop => _music.SetLoop(loop);
            _trayConsole.OnHotkeyRebound += ApplyHotkeyRebind;
            _trayConsole.OnSafeQuitRequested += SafeQuit;
        }

        private int _iconScanGeneration;

        private void ApplyTargetMonitor(int requestedIndex, bool loadIconsSync = true)
        {
            int count = DisplayServer.GetScreenCount();
            int screenIdx = (requestedIndex >= 0 && requestedIndex < count) ? requestedIndex : DisplayServer.GetPrimaryScreen();
            Vector2I monPos = DisplayServer.ScreenGetPosition(screenIdx);
            Vector2I monSize = DisplayServer.ScreenGetSize(screenIdx);

            Rect2I usable = DisplayServer.ScreenGetUsableRect(screenIdx);
            Vector2I winPos = usable.Size.X > 200 && usable.Size.Y > 200 ? usable.Position : monPos;
            Vector2I winSize = usable.Size.X > 200 && usable.Size.Y > 200 ? usable.Size : monSize;
            if (winSize.X >= monSize.X && winSize.Y >= monSize.Y)
                winSize.Y = monSize.Y - 2;

            _fullMonitorRect = new Rect2I(monPos, monSize);
            _monitorRect = new Rect2I(winPos, winSize);

            DisplayServer.WindowSetPosition(winPos);
            DisplayServer.WindowSetSize(winSize);
            _dpiScale = Mathf.Clamp(DisplayServer.ScreenGetDpi(screenIdx) / 96f, 1.0f, 3.0f);

            // Sync with actual visible viewport dimensions so high-DPI 13~16" laptops NEVER overshoot screen bounds!
            Vector2 canvasSize = GetEffectiveCanvasSize();
            _fairy2D?.SetDisplaySizeForScreen(canvasSize, _cfg?.FairySizePreset ?? "medium");

            var floorInfo = _desktop.GetSafeUnobstructedFloor(_fullMonitorRect, _monitorRect, _dpiScale);
            _safeMaxFloorY = Mathf.Min(floorInfo.safeMaxY, Mathf.Max(120f, canvasSize.Y - Mathf.Max(60f, 44f * _dpiScale + 20f)));
            _hasBottomTaskbar = floorInfo.hasBottomTaskbar;
            _bottomBarPx = floorInfo.bottomBarPx;

            if (loadIconsSync)
            {
                _realIcons.Clear();
                _realIcons.AddRange(_desktop.ReadRealDesktopIcons(_monitorRect));
            }

            if (!_cfg.VisualOnlyMode && _desktop.IsDesktopAutoArrangeEnabled())
            {
                _lastWarningHint = "检测到桌面已勾选“自动排列图标”！请桌面右键 → 查看 → 取消勾选“自动排列图标”，图标才能掉落";
                _trayConsole?.SetDesktopWarning(_lastWarningHint);
            }
            else
            {
                _lastWarningHint = "";
                _trayConsole?.SetDesktopWarning("");
            }
        }

        private void StartAsyncDesktopIconsScan()
        {
            int gen = ++_iconScanGeneration;
            _iconScanInFlight = true;
            Rect2I rectCopy = _monitorRect;
            // Dedicated STA thread ensures Windows Shell COM (IShellFolder) runs cleanly off the UI thread!
            var thread = new System.Threading.Thread(() =>
            {
                var scanned = _desktop.ReadRealDesktopIcons(rectCopy);
                Callable.From(() =>
                {
                    if (gen != _iconScanGeneration || !IsInstanceValid(this)) return;
                    _iconScanInFlight = false;
                    // Preserve IsKnockedDown for any icons currently fallen on screen or riding in Santa's gift sleigh
                    var fallenLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var fb in _fallenBodies)
                        if (IsInstanceValid(fb) && !string.IsNullOrEmpty(fb.SourceIcon?.Label))
                            fallenLabels.Add(fb.SourceIcon.Label);
                    foreach (var sc in _santaCargoItems)
                        if (sc?.Icon != null && !sc.Delivered && !string.IsNullOrEmpty(sc.Icon.Label))
                            fallenLabels.Add(sc.Icon.Label);
                    foreach (var item in scanned)
                        if (!string.IsNullOrEmpty(item.Label) && fallenLabels.Contains(item.Label))
                            item.IsKnockedDown = true;

                    _realIcons.Clear();
                    _realIcons.AddRange(scanned);
                    _hasRealDesktopIcons = false;
                    for (int k = 0; k < scanned.Count; k++)
                        if (scanned[k].ListViewIndex >= 0) { _hasRealDesktopIcons = true; break; }
                    if (!_cfg.VisualOnlyMode && _desktop.IsDesktopAutoArrangeEnabled())
                    {
                        _lastWarningHint = "检测到桌面已勾选“自动排列图标”！请桌面右键 → 查看 → 取消勾选“自动排列图标”，图标才能掉落";
                        _trayConsole?.SetDesktopWarning(_lastWarningHint);
                    }
                    else if (!_cfg.VisualOnlyMode && scanned.Count == 0 && !string.IsNullOrEmpty(_desktop.LastDesktopError))
                    {
                        _lastWarningHint = _desktop.LastDesktopError;
                        _trayConsole?.SetDesktopWarning(_lastWarningHint);
                    }
                    else if (scanned.Count > 0)
                    {
                        _lastWarningHint = "";
                        _trayConsole?.SetDesktopWarning("");
                    }
                    UpdateStatus();
                }).CallDeferred();
            })
            {
                IsBackground = true,
                Name = "DesktopIconScanSTA"
            };
            if (OperatingSystem.IsWindows())
                thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
        }

        private void ApplyDesktopLayerWindow()
        {
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Transparent, true);
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.AlwaysOnTop, false);
            GetTree().Root.TransparentBg = true;
            long hwnd = DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, 0);
            _desktop.ApplyDesktopLayerZOrder(hwnd);
            _desktop.KeepBehindNormalApps(force: true);
            Engine.MaxFps = 60;
        }

        public override void _Input(InputEvent ev)
        {
            if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    Vector2 mp = GetViewport().GetMousePosition();
                    for (int i = _fallenBodies.Count - 1; i >= 0; i--)
                    {
                        var body = _fallenBodies[i];
                        if (!body.IsBeingCarried && body.ContainsScreenPoint(mp))
                        {
                            // Double-clicking even a fallen icon immediately launches/opens that app, file, or Shell folder (This PC / Recycle Bin)!
                            if (mb.DoubleClick && !string.IsNullOrEmpty(body.SourceIcon?.FilePath))
                            {
                                string target = body.SourceIcon.FilePath;
                                if (target.StartsWith("::", StringComparison.Ordinal))
                                    OS.CreateProcess("explorer.exe", new[] { target });
                                else if (System.IO.Path.IsPathFullyQualified(target) &&
                                         (System.IO.File.Exists(target) || System.IO.Directory.Exists(target)))
                                    OS.ShellOpen(target);
                                return;
                            }
                            _draggedBody = body;
                            _draggedBody.StartDrag(mp);
                            break;
                        }
                    }
                }
                else if (_draggedBody != null)
                {
                    if (IsInstanceValid(_draggedBody)) _draggedBody.EndDrag();
                    _draggedBody = null;
                }
            }
        }

        public override void _Process(double delta)
        {
            if (_cfg == null || _trayConsole == null) return;
            float dt = Mathf.Min((float)delta, 0.05f);

            if (_manualWakeTimer > 0f) _manualWakeTimer -= dt;

            // Release stale drag if node was freed or mouse button was released outside our overlay window!
            if (_draggedBody != null)
            {
                if (!IsInstanceValid(_draggedBody))
                    _draggedBody = null;
                else if (!Input.IsMouseButtonPressed(MouseButton.Left))
                {
                    _draggedBody.EndDrag();
                    _draggedBody = null;
                }
            }

            // Only pause global hotkey polling while rebinding a key — sync key states right after rebind finishes!
            bool rebinding = _trayConsole.IsRebinding;
            if (!rebinding)
            {
                if (_wasRebinding) _hotkeys.SyncCurrentKeyStates(_cfg);
                string action = _hotkeys.PollTriggeredAction(_cfg);
                if (action != null) HandleAction(action);
            }
            _wasRebinding = rebinding;

            // Wait 5 rendered frames before activating WS_EX_LAYERED|WS_EX_TRANSPARENT + LWA_ALPHA=255
            // so Windows DWM composites per-pixel transparency cleanly (never blank!).
            if (!_layeredPassthroughReady)
            {
                _startupFrames++;
                if (_startupFrames >= 5)
                {
                    _desktop.FinalizeLayeredClickThrough();
                    _layeredPassthroughReady = true;
                    GD.Print("[FeitianDesktop] Layered click-through finalized (LWA_ALPHA=255)");
                }
            }
            else
            {
                // Dynamic click-through over empty desktop / real icons; captures mouse ONLY over visible fallen icons
                bool captureMouse = !_isHidden && _draggedBody != null && IsInstanceValid(_draggedBody);
                if (!captureMouse && !_isHidden && _fallenBodies.Count > 0)
                {
                    Vector2 localMouse = _desktop.GetGlobalCursorPos() - new Vector2(_monitorRect.Position.X, _monitorRect.Position.Y);
                    for (int i = 0; i < _fallenBodies.Count; i++)
                    {
                        var fb = _fallenBodies[i];
                        if (IsInstanceValid(fb) && !fb.IsBeingCarried && fb.ContainsScreenPoint(localMouse))
                        {
                            captureMouse = true;
                            break;
                        }
                    }
                }
                _desktop.SetClickThrough(!captureMouse);
            }

            _zOrderTimer += dt;
            if (_zOrderTimer >= 1.2f)
            {
                _zOrderTimer = 0f;
                _desktop.KeepBehindNormalApps(force: false);
            }

            // Periodic Shell & Display Topology resilience (handles explorer.exe restart, monitor unplug, DPI change, GPU TDR)
            _shellHealthTimer += dt;
            if (_shellHealthTimer >= 3.0f)
            {
                _shellHealthTimer = 0f;
                if (_layeredPassthroughReady)
                    _desktop.EnsureLayeredAttributesIntact();

                int count = DisplayServer.GetScreenCount();
                int idx = (_cfg.TargetScreenIndex >= 0 && _cfg.TargetScreenIndex < count) ? _cfg.TargetScreenIndex : DisplayServer.GetPrimaryScreen();
                Rect2I curFull = new(DisplayServer.ScreenGetPosition(idx), DisplayServer.ScreenGetSize(idx));
                Rect2I curUsable = DisplayServer.ScreenGetUsableRect(idx);
                float curDpiScale = Mathf.Clamp(DisplayServer.ScreenGetDpi(idx) / 96f, 1.0f, 3.0f);
                bool topologyChanged = curFull != _fullMonitorRect
                    || (curUsable.Size.X > 200 && curUsable.Size.Y > 200 && (curUsable.Position != _monitorRect.Position || Mathf.Abs(curUsable.Size.Y - _monitorRect.Size.Y) > 4))
                    || Mathf.Abs(curDpiScale - _dpiScale) > 0.05f;
                var (curTrayHwnd, curTrayPid) = _desktop.GetTaskbarIdentity();
                bool taskbarRestarted = Win32DesktopBridge.DetectTaskbarRestart(
                    ref _lastTaskbarHwnd, ref _lastTaskbarPid, curTrayHwnd, curTrayPid);

                if (taskbarRestarted)
                {
                    AppLogger.Warn($"Windows Explorer taskbar recreated (hwnd={curTrayHwnd}, pid={curTrayPid}); rebuilding system tray and re-binding desktop.");
                    _trayConsole.RecreateSystemTray();
                    if (!_cfg.VisualOnlyMode)
                    {
                        _santaVanishQueue.Clear();
                        _santaCargoItems.Clear();
                        _santaCargoVisualBuffer.Clear();
                        _fairy2D?.ClearSantaCargoVisuals();
                        ClearFallenBodies();
                        ResetToIdle();
                        _desktop.ResetMovedIconsAndRecoverOnExplorerRestart();
                        StartAsyncDesktopIconsScan();
                    }
                    _desktop.KeepBehindNormalApps(force: true);
                }

                if (topologyChanged)
                {
                    AppLogger.Info($"Display topology/DPI changed: {_fullMonitorRect} -> {curFull}, usable={curUsable}, dpiScale={curDpiScale:F2}");
                    RestoreSantaCargoImmediately();
                    _desktop.RestoreAllRealIcons(_monitorRect.Position);
                    ClearFallenBodies();
                    ResetToIdle();
                    ApplyTargetMonitor(_cfg.TargetScreenIndex, loadIconsSync: false);
                    if (!_cfg.VisualOnlyMode) StartAsyncDesktopIconsScan();
                    _fairyPos = ClampFairyCenter(_fairyPos);
                }
                else if (!taskbarRestarted && !_cfg.VisualOnlyMode && _hasRealDesktopIcons && !_iconScanInFlight && !_desktop.IsListViewAlive())
                {
                    AppLogger.Warn("Windows Explorer SysListView32 invalidated (explorer.exe restarted); re-binding.");
                    _santaVanishQueue.Clear();
                    _santaCargoItems.Clear();
                    _santaCargoVisualBuffer.Clear();
                    _fairy2D?.ClearSantaCargoVisuals();
                    ClearFallenBodies();
                    ResetToIdle();
                    _desktop.ResetMovedIconsAndRecoverOnExplorerRestart();
                    StartAsyncDesktopIconsScan();
                    _desktop.KeepBehindNormalApps(force: true);
                }
            }

            _occlusionTimer += dt;
            if (_occlusionTimer >= 0.5f)
            {
                _occlusionTimer = 0f;
                bool allowSleep = _cfg.AutoSleepWhenOccluded && !_trayConsole.IsConsoleVisible && _manualWakeTimer <= 0f;
                bool occluded = allowSleep && _desktop.IsTargetMonitorOccluded(_monitorRect, _trayConsole.ConsoleNativeWindowId);
                if (occluded != _isOccludedSleeping)
                {
                    _isOccludedSleeping = occluded;
                    _music.SetOccludedMute(occluded && _cfg.AutoMuteWhenOccluded);
                    _fairy2D.SetParticlesEnabled(!occluded && _cfg.EnableParticles);
                    UpdateStatus();
                }
            }

            if (_isHidden || _isOccludedSleeping)
            {
                Engine.MaxFps = _trayConsole.IsConsoleVisible ? 30 : 12;
                return;
            }

            Engine.MaxFps = (_fallenBodies.Count > 0 || _phase != ChoreoPhase.IdleHover || (_fairy2D != null && _fairy2D.HasActiveMagicVfx)) ? 60 : 30;

            if (!_isPaused)
                StepChoreography(dt);

            _fairy2D.SetTransformState(_fairyPos, _fairyVel, _fairyFaceRight, dt, _fairyExtraTilt);
        }

        private void StepChoreography(float dt)
        {
            _phaseTimer += dt;
            int restoreLimit = AppConfig.ComputeEffectiveBatchLimit(_cfg.AutoRestoreThreshold, _realIcons.Count);
            Vector2 prevPos = _fairyPos;

            switch (_phase)
            {
                case ChoreoPhase.IdleHover:
                {
                    _fairy2D.SetWhipRibbonState(false, Vector2.Zero, 0f);
                    _fairy2D.SetPickupTether(false, Vector2.Zero);
                    _fairyExtraTilt = 0f;

                    if (IsSantaSleighMode)
                    {
                        _fairy2D.SetSleighSpriteVisible(false);
                        _fairy2D.SetSantaGiftGlow(0f);
                        _fairy2D.ClearSantaCargoVisuals();
                        if (_cfg.AutoPatrolEnabled)
                        {
                            _patrolTimer += dt;
                            float waitSec = _santaFirstCyclePending ? 1.2f : 4.6f;
                            if (_patrolTimer >= waitSec)
                            {
                                _patrolTimer = 0f;
                                StartSantaMagicCycle();
                            }
                        }
                        break;
                    }

                    // Keep fairy gracefully in the open right-side area, well clear of desktop icons on the left!
                    Vector2 idleCanvas = GetEffectiveCanvasSize();
                    Vector2 home = new(idleCanvas.X * 0.78f, idleCanvas.Y * 0.44f);
                    float swayX = Mathf.Min(75f, idleCanvas.X * 0.045f);
                    float swayY = Mathf.Min(32f, idleCanvas.Y * 0.032f);
                    _fairyTargetPos = ClampFairyCenter(home + new Vector2(Mathf.Sin(_phaseTimer * 0.50f) * swayX, Mathf.Cos(_phaseTimer * 0.65f) * swayY));
                    _fairyPos = _fairyPos.Lerp(_fairyTargetPos, Mathf.Clamp(dt * 2.4f, 0f, 1f));

                    // In Chang'e & Jade Rabbit mode, play a cute hop-back cameo right after restoring a shortcut so the rabbit lands smoothly back in her arms!
                    if (IsJadeRabbitMode && _rabbitReturnTimer >= 0f)
                    {
                        const float returnDur = 0.85f;
                        _rabbitReturnTimer += dt;
                        float rt = Mathf.Clamp(_rabbitReturnTimer / returnDur, 0f, 1f);
                        Vector2 chestPos = _fairy2D.GetEmbraceChestScreenPos();
                        _fairyFaceRight = _rabbitReturnStartPos.X > _fairyPos.X;
                        _fairy2D.SetPose(FairyPoseKind.WhipStrike); // welcoming open arms

                        // 2 lively incoming hops from screen edge straight into Chang'e's embrace
                        Vector2 linear = _rabbitReturnStartPos.Lerp(chestPos, rt);
                        float hops = MathF.Abs(Mathf.Sin(rt * Mathf.Pi * 2.0f)) * 70f * (1f - rt * 0.3f);
                        Vector2 rPos = new(linear.X, linear.Y - hops);
                        bool rFaceRight = chestPos.X >= _rabbitReturnStartPos.X;
                        float rAlpha = Mathf.Clamp(rt * 5.0f, 0f, 1f);
                        _fairy2D.SetRabbitSpriteState(true, rPos, rFaceRight, rotRad: (rFaceRight ? -0.10f : 0.10f) * Mathf.Cos(rt * Mathf.Pi * 2.0f), stretchX: 1.06f, stretchY: 0.96f, alpha: rAlpha);

                        if (rt >= 1f)
                        {
                            _rabbitReturnTimer = -1f;
                            _fairy2D.SetRabbitHidden();
                            _fairy2D.SetPose(FairyPoseKind.Idle);
                            _fairy2D.SpawnImpactBurst(chestPos);
                            _patrolTimer = 0f;
                            UpdateStatus();
                        }
                        break;
                    }

                    _fairy2D.SetPose(FairyPoseKind.Idle);
                    _fairy2D.SetRabbitHidden();
                    _fairyFaceRight = false;

                    if (_cfg.AutoPatrolEnabled)
                    {
                        int standingCount = 0;
                        for (int i = 0; i < _realIcons.Count; i++)
                            if (!_realIcons[i].IsKnockedDown) standingCount++;
                        bool reachedBatchLimit = _fallenBodies.Count >= restoreLimit || (standingCount == 0 && _fallenBodies.Count > 0);
                        if (reachedBatchLimit)
                        {
                            if (_autoRestoreCountdown < 0f)
                            {
                                _autoRestoreCountdown = IsJadeRabbitMode ? 0.55f : Mathf.Max(1.0f, _cfg.RestoreWaitSeconds);
                                UpdateStatus();
                            }
                            if (_draggedBody != null)
                                _autoRestoreCountdown = Mathf.Max(_autoRestoreCountdown, 1.5f);
                            else
                            {
                                _autoRestoreCountdown -= dt;
                                if (_autoRestoreCountdown <= 0f)
                                {
                                    _autoRestoreCountdown = -1f;
                                    StartSequentialPickup();
                                }
                            }
                        }
                        else
                        {
                            _autoRestoreCountdown = -1f;
                            _patrolTimer += dt;
                            float patrolInterval = IsJadeRabbitMode ? 3.4f : 4.2f;
                            if (_patrolTimer >= patrolInterval)
                            {
                                _patrolTimer = 0f;
                                StartRandomRibbonWhip();
                            }
                        }
                    }
                    break;
                }

                // === SCREENSHOT 1: Hover across the screen & shoot 3 long silk ribbons (or launch the Jade Rabbit!) ===
                case ChoreoPhase.WhipPositioning:
                {
                    if (_whipTargetIcon == null || _whipTargetIcon.IsKnockedDown) { ResetToIdle(); break; }
                    // Chang'e keeps cradling the Jade Rabbit until the exact moment it leaps out!
                    _fairy2D.SetPose(IsJadeRabbitMode ? FairyPoseKind.Idle : FairyPoseKind.WhipStrike);
                    _fairy2D.SetWhipRibbonState(false, Vector2.Zero, 0f);
                    _fairy2D.SetPickupTether(false, Vector2.Zero);
                    _fairy2D.SetRabbitHidden();
                    _fairyExtraTilt = ComputeGentleAimTilt(_fairyTargetPos, _whipTargetIcon.OriginalPos + new Vector2(24f, 24f));
                    _fairyPos = _fairyPos.Lerp(_fairyTargetPos, Mathf.Clamp(dt * 5.2f, 0f, 1f));

                    if (_fairyPos.DistanceTo(_fairyTargetPos) < 42f || _phaseTimer >= 1.25f)
                    {
                        _phase = ChoreoPhase.WhipExtend;
                        _phaseTimer = 0f;
                        _whipImpactFired = false;
                        if (IsJadeRabbitMode)
                        {
                            if (_rabbitSpreeTargets.Count == 0 && _whipTargetIcon != null)
                                _rabbitSpreeTargets.Add(_whipTargetIcon);
                            _rabbitSpreeIndex = 0;
                            _rabbitSpreeHitCount = 0;
                            _rabbitStartPos = _fairy2D.GetEmbraceChestScreenPos();
                            _rabbitImpactPos = _rabbitSpreeTargets[0].OriginalPos + new Vector2(24f, 24f);
                            _rabbitSegDuration = ComputeRabbitHopDuration(_rabbitStartPos, _rabbitImpactPos, isFirstLeap: true);
                            _rabbitEscapeDirX = _rabbitImpactPos.X >= _rabbitStartPos.X ? 1f : -1f;
                        }
                        UpdateStatus();
                    }
                    break;
                }

                case ChoreoPhase.WhipExtend:
                {
                    if (_whipTargetIcon == null) { ResetToIdle(); break; }
                    Vector2 iconCenter = _whipTargetIcon.OriginalPos + new Vector2(24f, 24f);

                    if (IsJadeRabbitMode)
                    {
                        float t = Mathf.Clamp(_phaseTimer / Mathf.Max(0.18f, _rabbitSegDuration), 0f, 1f);
                        float hopDist = _rabbitStartPos.DistanceTo(_rabbitImpactPos);
                        float arcH = _rabbitSpreeIndex == 0
                            ? Mathf.Clamp(hopDist * 0.24f, 70f, 160f)
                            : Mathf.Clamp(hopDist * 0.22f, 48f, 132f);
                        Vector2 rPos = PhotorealFairy2D.ComputeParabolicLeap(_rabbitStartPos, _rabbitImpactPos, t, arcH);
                        Vector2 rNext = PhotorealFairy2D.ComputeParabolicLeap(_rabbitStartPos, _rabbitImpactPos, Mathf.Min(1f, t + 0.04f), arcH);
                        Vector2 rVel = rNext - rPos;
                        bool rFaceRight = _rabbitImpactPos.X >= _rabbitStartPos.X;
                        float pitch = Mathf.Clamp(rVel.Y / Mathf.Max(8f, Mathf.Abs(rVel.X)) * 0.35f, -0.38f, 0.38f) * (rFaceRight ? 1f : -1f);
                        float hopArcSin = Mathf.Sin(t * Mathf.Pi);
                        float stretchX = 0.96f + hopArcSin * 0.16f;
                        float stretchY = 1.05f - hopArcSin * 0.12f;

                        _fairy2D.SetPose(FairyPoseKind.WhipStrike); // startled empty arms watching the rampaging rabbit!
                        _fairy2D.SetWhipRibbonState(false, Vector2.Zero, 0f);
                        _fairy2D.SetRabbitSpriteState(true, rPos, rFaceRight, pitch, stretchX, stretchY, alpha: 1f);
                        _fairyFaceRight = rPos.X > _fairyPos.X;
                        _fairyExtraTilt = ComputeGentleAimTilt(_fairyPos, rPos);
                        _fairyPos = _fairyPos.Lerp(ClampFairyCenter(_fairyTargetPos + new Vector2(_fairyFaceRight ? -20f : 20f, -10f)), Mathf.Clamp(dt * 4.5f, 0f, 1f));

                        if (!_whipImpactFired && t >= 0.86f)
                        {
                            _whipImpactFired = true;
                            var curIcon = (_rabbitSpreeIndex < _rabbitSpreeTargets.Count) ? _rabbitSpreeTargets[_rabbitSpreeIndex] : _whipTargetIcon;
                            Vector2 bumpDir = (_rabbitImpactPos - _rabbitStartPos).Normalized();
                            if (bumpDir.LengthSquared() < 0.01f) bumpDir = new Vector2(-1f, 0f);
                            bool knocked = curIcon != null && !curIcon.IsKnockedDown &&
                                KnockDownIcon(curIcon, bumpDir * 310f + new Vector2(0f, -195f));
                            if (knocked)
                            {
                                _rabbitSpreeHitCount++;
                                _fairy2D.SpawnImpactBurst(_rabbitImpactPos);
                                UpdateStatus();
                            }
                            else
                            {
                                // Desktop blocked hide (e.g. Auto-Arrange/Align-to-Grid) — stop spree cleanly without spamming errors!
                                _rabbitSpreeIndex = _rabbitSpreeTargets.Count;
                            }
                        }

                        if (t >= 1f)
                        {
                            _rabbitSpreeIndex++;
                            while (_rabbitSpreeIndex < _rabbitSpreeTargets.Count &&
                                   (_rabbitSpreeTargets[_rabbitSpreeIndex] == null || _rabbitSpreeTargets[_rabbitSpreeIndex].IsKnockedDown))
                            {
                                _rabbitSpreeIndex++;
                            }

                            if (_rabbitSpreeIndex < _rabbitSpreeTargets.Count)
                            {
                                // Seamless continuous dash directly into the next icon with ZERO pause!
                                _rabbitStartPos = _rabbitImpactPos;
                                _whipTargetIcon = _rabbitSpreeTargets[_rabbitSpreeIndex];
                                _rabbitImpactPos = _whipTargetIcon.OriginalPos + new Vector2(24f, 24f);
                                _rabbitSegDuration = ComputeRabbitHopDuration(_rabbitStartPos, _rabbitImpactPos, isFirstLeap: false);
                                _phaseTimer = 0f;
                                _whipImpactFired = false;
                            }
                            else
                            {
                                Vector2 canvas = GetEffectiveCanvasSize();
                                _rabbitEscapeDirX = _rabbitImpactPos.X < canvas.X * 0.5f ? -1f : 1f;
                                _phase = ChoreoPhase.WhipRetract;
                                _phaseTimer = 0f;
                                UpdateStatus();
                            }
                        }
                        break;
                    }

                    const float extendDur = 0.42f;
                    float wt = Mathf.Clamp(_phaseTimer / extendDur, 0f, 1f);
                    float ease = 1f - Mathf.Pow(1f - wt, 2.5f);

                    _fairy2D.SetPose(FairyPoseKind.WhipStrike);
                    _fairy2D.SetWhipRibbonState(true, iconCenter, ease);
                    _fairyExtraTilt = ComputeGentleAimTilt(_fairyPos, iconCenter);
                    _fairyPos = _fairyPos.Lerp(ClampFairyCenter(_fairyTargetPos + new Vector2(_fairyFaceRight ? -20f : 20f, -8f)), Mathf.Clamp(dt * 6f, 0f, 1f));

                    if (!_whipImpactFired && wt >= 0.86f)
                    {
                        _whipImpactFired = true;
                        Vector2 whipDir = (iconCenter - _fairyPos).Normalized();
                        KnockDownIcon(_whipTargetIcon, whipDir * 290f + new Vector2(0f, -180f));
                        _fairy2D.SpawnImpactBurst(iconCenter);
                    }

                    if (wt >= 1f)
                    {
                        _phase = ChoreoPhase.WhipRetract;
                        _phaseTimer = 0f;
                    }
                    break;
                }

                case ChoreoPhase.WhipRetract:
                {
                    if (IsJadeRabbitMode)
                    {
                        // Jade Rabbit bounces playfully away in 3 energetic hops until it vanishes off-screen!
                        const float escapeDur = 1.20f;
                        float t = Mathf.Clamp(_phaseTimer / escapeDur, 0f, 1f);
                        Vector2 canvas = GetEffectiveCanvasSize();
                        float targetEdgeX = _rabbitEscapeDirX < 0f ? -120f : canvas.X + 120f;
                        float floorY = Mathf.Clamp(_rabbitImpactPos.Y + 90f, 120f, Mathf.Max(120f, _safeMaxFloorY - 24f));
                        Vector2 escapeEnd = new(targetEdgeX, floorY);
                        Vector2 linear = _rabbitImpactPos.Lerp(escapeEnd, t);

                        float hopPhase = t * 3.0f; // 3 bouncy hops
                        float hopSin = MathF.Abs(Mathf.Sin(hopPhase * Mathf.Pi));
                        float hopHeight = 82f * (1f - t * 0.25f);
                        Vector2 rPos = new(linear.X, linear.Y - hopSin * hopHeight);
                        bool rFaceRight = _rabbitEscapeDirX > 0f;
                        float stretchX = 0.96f + hopSin * 0.16f;
                        float stretchY = 1.06f - hopSin * 0.12f;
                        float rot = Mathf.Cos(hopPhase * Mathf.Pi) * 0.22f * (rFaceRight ? -1f : 1f);
                        float alpha = t > 0.84f ? Mathf.Clamp((1f - t) / 0.16f, 0f, 1f) : 1f;

                        _fairy2D.SetPose(t < 0.55f ? FairyPoseKind.WhipStrike : FairyPoseKind.OopsSurprised);
                        _fairy2D.SetRabbitSpriteState(true, rPos, rFaceRight, rot, stretchX, stretchY, alpha);
                        _fairyPos = _fairyPos.Lerp(_fairyTargetPos, Mathf.Clamp(dt * 3.0f, 0f, 1f));

                        if (t >= 1f)
                        {
                            _fairy2D.SetRabbitHidden();
                            _phase = ChoreoPhase.WhipOopsReaction;
                            _phaseTimer = 0f;
                            UpdateStatus();
                        }
                        break;
                    }

                    const float retractDur = 0.45f;
                    float rt = Mathf.Clamp(_phaseTimer / retractDur, 0f, 1f);
                    float ease = Mathf.Pow(1f - rt, 1.8f);
                    Vector2 iconCenter = _whipTargetIcon != null ? _whipTargetIcon.OriginalPos + new Vector2(24f, 24f) : _fairyPos + new Vector2(-400f, 0f);
                    _fairy2D.SetWhipRibbonState(ease > 0.02f, iconCenter, ease);
                    _fairyPos = _fairyPos.Lerp(_fairyTargetPos, Mathf.Clamp(dt * 3.5f, 0f, 1f));

                    if (rt >= 1f)
                    {
                        _fairy2D.SetWhipRibbonState(false, Vector2.Zero, 0f);
                        // Transition into adorable "oops! I accidentally knocked it down!" reaction looking down at the fallen icon!
                        _phase = ChoreoPhase.WhipOopsReaction;
                        _phaseTimer = 0f;
                        UpdateStatus();
                    }
                    break;
                }

                case ChoreoPhase.WhipOopsReaction:
                {
                    _fairy2D.SetPose(FairyPoseKind.OopsSurprised);
                    _fairy2D.SetWhipRibbonState(false, Vector2.Zero, 0f);
                    _fairy2D.SetRabbitHidden();
                    Vector2 lookPt = _fallenBodies.Count > 0
                        ? _fallenBodies[^1].GlobalPosition
                        : new Vector2(GetEffectiveCanvasSize().X * 0.35f, _safeMaxFloorY);

                    if (IsJadeRabbitMode)
                    {
                        // Chang'e looks embarrassed, peeks LEFT, peeks RIGHT to make sure nobody saw, then hurries to pick it up!
                        if (_phaseTimer < 0.65f)
                        {
                            _fairyFaceRight = lookPt.X > _fairyPos.X;
                            _fairyExtraTilt = ComputeGentleAimTilt(_fairyPos, lookPt) * 1.05f;
                        }
                        else if (_phaseTimer < 1.35f)
                        {
                            // Peek left nervously
                            _fairyFaceRight = false;
                            _fairyExtraTilt = -0.075f;
                        }
                        else if (_phaseTimer < 2.05f)
                        {
                            // Peek right nervously
                            _fairyFaceRight = true;
                            _fairyExtraTilt = 0.075f;
                        }
                        else
                        {
                            // Nobody noticed! Turn back toward the fallen icon with a small hurried lift
                            _fairyFaceRight = lookPt.X > _fairyPos.X;
                            _fairyExtraTilt = ComputeGentleAimTilt(_fairyPos, lookPt) * 1.15f;
                        }

                        float bobOff = _phaseTimer >= 2.05f ? -22f : -12f;
                        Vector2 peekHover = ClampFairyCenter(_fairyTargetPos + new Vector2(0f, bobOff));
                        _fairyPos = _fairyPos.Lerp(peekHover, Mathf.Clamp(dt * 3.4f, 0f, 1f));

                        if (_phaseTimer >= 2.45f)
                        {
                            _whipTargetIcon = null;
                            if (_fallenBodies.Count > 0)
                            {
                                StartSequentialPickup();
                            }
                            else
                            {
                                ResetToIdle();
                                BeginRabbitReturnToEmbrace();
                            }
                        }
                        break;
                    }

                    _fairyFaceRight = lookPt.X > _fairyPos.X;
                    _fairyExtraTilt = ComputeGentleAimTilt(_fairyPos, lookPt) * 1.15f;
                    // Gentle startled hover recoil upward slightly while glancing sheepishly down at the rolling icon
                    Vector2 oopsHover = ClampFairyCenter(_fairyTargetPos + new Vector2(0f, -18f));
                    _fairyPos = _fairyPos.Lerp(oopsHover, Mathf.Clamp(dt * 3.0f, 0f, 1f));

                    if (_phaseTimer >= 1.45f)
                    {
                        _whipTargetIcon = null;
                        ResetToIdle();
                    }
                    break;
                }

                // === SCREENSHOT 2: Fly smoothly to each fallen icon, pick up & carry back while keeping BOTH fairy & icon 100% inside screen ===
                case ChoreoPhase.PickupFlyToIcon:
                {
                    if (_pickupTargetBody == null || !IsInstanceValid(_pickupTargetBody) || _pickupTargetBody.IsBeingDragged)
                    {
                        StartNextPickupOrFinish();
                        break;
                    }

                    _fairy2D.SetPose(FairyPoseKind.PickupReach);
                    _fairy2D.SetWhipRibbonState(false, Vector2.Zero, 0f);
                    _fairy2D.SetRabbitHidden();

                    Vector2 iconPos = _pickupTargetBody.GlobalPosition;
                    _fairyFaceRight = iconPos.X > GetEffectiveCanvasSize().X * 0.65f;
                    Vector2 handOff = _fairy2D.GetHandOffsetFromBodyCenter(_fairyFaceRight);
                    _fairyTargetPos = ClampFairyCenter(iconPos - handOff);
                    _fairyExtraTilt = ComputeGentleAimTilt(_fairyTargetPos, iconPos);

                    float approachSpeed = IsJadeRabbitMode ? 7.6f : 6.0f;
                    float hurryStepBob = IsJadeRabbitMode ? Mathf.Sin(_phaseTimer * 11f) * 4.5f : 0f;
                    _fairyPos = _fairyPos.Lerp(_fairyTargetPos + new Vector2(0f, hurryStepBob), Mathf.Clamp(dt * approachSpeed, 0f, 1f));
                    _fairy2D.SetPickupTether(_fairyPos.DistanceTo(_fairyTargetPos) < 70f, iconPos);

                    if (_fairyPos.DistanceTo(_fairyTargetPos) < 26f || _phaseTimer >= 1.50f)
                    {
                        _pickupTargetBody.AttachToFairyHand();
                        _fairy2D.SpawnImpactBurst(iconPos);
                        _phase = ChoreoPhase.PickupGrabPause;
                        _phaseTimer = 0f;
                    }
                    break;
                }

                case ChoreoPhase.PickupGrabPause:
                {
                    if (_pickupTargetBody == null || !IsInstanceValid(_pickupTargetBody))
                    {
                        StartNextPickupOrFinish();
                        break;
                    }
                    Vector2 handPos = ClampIconInsideScreen(_fairy2D.GetOutstretchedHandScreenPos());
                    _pickupTargetBody.SetCarriedScreenPos(handPos, dt);
                    _fairy2D.SetPickupTether(true, _pickupTargetBody.GlobalPosition);

                    if (_phaseTimer >= 0.18f)
                    {
                        _phase = ChoreoPhase.PickupCarryToSlot;
                        _phaseTimer = 0f;
                    }
                    break;
                }

                case ChoreoPhase.PickupCarryToSlot:
                {
                    if (_pickupTargetBody == null || !IsInstanceValid(_pickupTargetBody))
                    {
                        StartNextPickupOrFinish();
                        break;
                    }

                    Vector2 slotPos = _pickupTargetBody.SourceIcon.OriginalPos + new Vector2(24f, 24f);
                    _fairyFaceRight = slotPos.X > GetEffectiveCanvasSize().X * 0.65f;
                    Vector2 handOff = _fairy2D.GetHandOffsetFromBodyCenter(_fairyFaceRight);
                    _fairyTargetPos = ClampFairyCenter(slotPos - handOff);
                    _fairyExtraTilt = ComputeGentleAimTilt(_fairyTargetPos, slotPos);

                    float carrySpeed = IsJadeRabbitMode ? 7.0f : 5.6f;
                    _fairyPos = _fairyPos.Lerp(_fairyTargetPos, Mathf.Clamp(dt * carrySpeed, 0f, 1f));
                    float distToBodyTarget = _fairyPos.DistanceTo(_fairyTargetPos);
                    // Blend smoothly from palm to exact original slot as fairy arrives so edge-row icons land accurately while fairy stays 100% on-screen!
                    float snapBlend = Mathf.Clamp(1f - distToBodyTarget / 140f, 0f, 1f);
                    Vector2 carryPos = ClampIconInsideScreen(_fairy2D.GetOutstretchedHandScreenPos().Lerp(slotPos, snapBlend * snapBlend));
                    _pickupTargetBody.SetCarriedScreenPos(carryPos, dt);
                    _fairy2D.SetPickupTether(true, _pickupTargetBody.GlobalPosition);

                    if (distToBodyTarget < 24f || _phaseTimer >= 1.65f)
                    {
                        _pickupTargetBody.GlobalPosition = slotPos;
                        _pickupTargetBody.Rotation = 0f;
                        _fairy2D.SpawnImpactBurst(slotPos);
                        _phase = ChoreoPhase.PickupPlacePause;
                        _phaseTimer = 0f;
                    }
                    break;
                }

                case ChoreoPhase.PickupPlacePause:
                {
                    if (_pickupTargetBody != null && IsInstanceValid(_pickupTargetBody))
                    {
                        Vector2 slotPos = _pickupTargetBody.SourceIcon.OriginalPos + new Vector2(24f, 24f);
                        _pickupTargetBody.SetCarriedScreenPos(slotPos, dt);
                        _fairy2D.SetPickupTether(true, slotPos);
                    }

                    if (_phaseTimer >= 0.20f)
                    {
                        _fairy2D.SetPickupTether(false, Vector2.Zero);
                        if (_pickupTargetBody != null && IsInstanceValid(_pickupTargetBody))
                            _pickupTargetBody.CompleteHandPlacement();
                        _pickupTargetBody = null;
                        StartNextPickupOrFinish();
                    }
                    break;
                }

                // === SANTA CLAUS & REINDEER GIFT SLEIGH CHOREOGRAPHY ===
                case ChoreoPhase.SantaVanish:
                {
                    _fairy2D.SetSleighSpriteVisible(false);
                    _fairy2D.SetSantaGiftGlow(0f);
                    _fairy2D.ClearSantaCargoVisuals();

                    if (_santaVanishQueue.Count > 0)
                    {
                        _santaVanishStaggerTimer -= dt;
                        if (_santaVanishStaggerTimer <= 0f)
                        {
                            _santaVanishStaggerTimer = 0.11f;
                            var icon = _santaVanishQueue[0];
                            _santaVanishQueue.RemoveAt(0);
                            if (icon != null && !icon.IsKnockedDown)
                            {
                                if (_desktop.HideRealIconAndVerifyEmpty(icon, _monitorRect))
                                {
                                    _lastWarningHint = "";
                                    _trayConsole.SetDesktopWarning("");
                                    icon.IsKnockedDown = true;
                                    _desktop.EnsureIconTexture(icon);
                                    Vector2 origCenter = icon.OriginalPos + new Vector2(24f, 24f);
                                    _santaCargoItems.Add(new SantaCargoItem
                                    {
                                        Icon = icon,
                                        OriginalCenter = origCenter,
                                        Delivered = false
                                    });
                                    _fairy2D.SpawnIconVanishEffect(icon.IconTexture, origCenter);
                                    UpdateStatus();
                                }
                                else
                                {
                                    _lastWarningHint = string.IsNullOrEmpty(_desktop.LastDesktopError)
                                        ? "桌面图标无法移出原位：请桌面右键 → 查看 → 取消勾选“自动排列图标”"
                                        : _desktop.LastDesktopError;
                                    _trayConsole.SetDesktopWarning(_lastWarningHint);
                                    _santaVanishQueue.Clear();
                                    UpdateStatus();
                                }
                            }
                        }
                    }
                    else
                    {
                        _santaPostVanishPause += dt;
                        if (_santaPostVanishPause >= 0.75f)
                        {
                            if (_santaCargoItems.Count == 0 && !_cfg.VisualOnlyMode)
                            {
                                ResetToIdle();
                                break;
                            }
                            Vector2 canvas = GetEffectiveCanvasSize();
                            float marginX = Mathf.Max(260f, _fairy2D.SafeHalfWidth + 60f);
                            float rideY = Mathf.Clamp(canvas.Y * 0.42f, _fairy2D.SafeHalfHeight + 24f, MathF.Max(_fairy2D.SafeHalfHeight + 30f, _safeMaxFloorY - _fairy2D.SafeHalfHeight));
                            _santaStartPos = _santaEnterFromRight
                                ? new Vector2(canvas.X + marginX, rideY - 50f)
                                : new Vector2(-marginX, rideY - 50f);
                            _santaStopPos = ClampFairyCenter(new Vector2(canvas.X * (_santaEnterFromRight ? 0.62f : 0.38f), rideY));
                            _santaExitPos = _santaEnterFromRight
                                ? new Vector2(-marginX, rideY - 120f)
                                : new Vector2(canvas.X + marginX, rideY - 120f);
                            _fairyPos = _santaStartPos;
                            _fairyFaceRight = !_santaEnterFromRight;
                            _fairy2D.SetPose(FairyPoseKind.Idle);
                            _fairy2D.SetSleighSpriteVisible(true);
                            _phase = ChoreoPhase.SantaArrive;
                            _phaseTimer = 0f;
                            UpdateStatus();
                        }
                    }
                    break;
                }

                case ChoreoPhase.SantaArrive:
                {
                    const float arriveDur = 2.10f;
                    float t = Mathf.Clamp(_phaseTimer / arriveDur, 0f, 1f);
                    float ease = 1f - Mathf.Pow(1f - t, 3.0f);
                    float waveY = Mathf.Sin(t * Mathf.Pi * 2.0f) * 26f * (1f - t * 0.7f);
                    _fairyPos = _santaStartPos.Lerp(_santaStopPos, ease) + new Vector2(0f, waveY);
                    _fairyFaceRight = !_santaEnterFromRight;
                    _fairyExtraTilt = Mathf.Cos(t * Mathf.Pi * 2.0f) * 0.05f * (1f - t);
                    _fairy2D.SetPose(FairyPoseKind.Idle);
                    _fairy2D.SetSleighSpriteVisible(true);
                    _fairy2D.SetSantaGiftGlow(0.18f * ease);
                    SyncSantaCargoInSleigh(openExcited: 0f);

                    if (t >= 1f)
                    {
                        _phase = ChoreoPhase.SantaWaveOpen;
                        _phaseTimer = 0f;
                        _santaWaveBurstFired = false;
                        UpdateStatus();
                    }
                    break;
                }

                case ChoreoPhase.SantaWaveOpen:
                {
                    const float waveDur = 1.25f;
                    float t = Mathf.Clamp(_phaseTimer / waveDur, 0f, 1f);
                    _fairyPos = _fairyPos.Lerp(_santaStopPos + new Vector2(0f, -8f * Mathf.Sin(t * Mathf.Pi)), Mathf.Clamp(dt * 4.5f, 0f, 1f));
                    _fairyExtraTilt = -0.025f * Mathf.Sin(t * Mathf.Pi);
                    _fairy2D.SetPose(FairyPoseKind.WhipStrike); // Santa waving high + gift box popped wide open!
                    _fairy2D.SetSleighSpriteVisible(true);
                    _fairy2D.SetSantaGiftGlow(Mathf.Clamp(t * 1.4f, 0.25f, 1.0f));
                    SyncSantaCargoInSleigh(openExcited: t);

                    if (!_santaWaveBurstFired && t >= 0.24f)
                    {
                        _santaWaveBurstFired = true;
                        _fairy2D.SpawnImpactBurst(_fairy2D.GetSantaWaveHandScreenPos());
                        _fairy2D.SpawnImpactBurst(_fairy2D.GetSantaGiftBoxScreenPos());
                    }

                    if (t >= 1f)
                    {
                        Vector2 boxPos = _fairy2D.GetSantaGiftBoxScreenPos();
                        for (int i = 0; i < _santaCargoItems.Count; i++)
                        {
                            var item = _santaCargoItems[i];
                            item.LaunchStart = boxPos;
                            item.LaunchDelay = i * 0.14f;
                            item.FlightAge = 0f;
                            item.FlightDuration = Mathf.Clamp(0.62f + boxPos.DistanceTo(item.OriginalCenter) / 2800f, 0.65f, 0.96f);
                            item.Delivered = false;
                        }
                        _phase = ChoreoPhase.SantaDeliver;
                        _phaseTimer = 0f;
                        UpdateStatus();
                    }
                    break;
                }

                case ChoreoPhase.SantaDeliver:
                {
                    _fairy2D.SetPose(FairyPoseKind.WhipStrike);
                    _fairy2D.SetSleighSpriteVisible(true);
                    _fairyPos = _fairyPos.Lerp(_santaStopPos, Mathf.Clamp(dt * 3.5f, 0f, 1f));
                    _fairyExtraTilt = Mathf.Sin(_phaseTimer * 3.0f) * 0.025f;

                    Vector2 boxPos = _fairy2D.GetSantaGiftBoxScreenPos();
                    int remaining = 0;
                    _santaCargoVisualBuffer.Clear();

                    for (int i = 0; i < _santaCargoItems.Count; i++)
                    {
                        var item = _santaCargoItems[i];
                        if (item.Delivered) continue;
                        remaining++;

                        if (_phaseTimer < item.LaunchDelay)
                        {
                            // Still waiting in the glowing open gift box!
                            Vector2 slotOff = ComputeCargoClusterOffset(i, _santaCargoItems.Count, openExcited: 1f);
                            _santaCargoVisualBuffer.Add(new SantaCargoVisual
                            {
                                Texture = item.Icon.IconTexture,
                                Pos = boxPos + slotOff,
                                TrailStart = boxPos,
                                Scale = 0.68f,
                                Rotation = 0f,
                                Alpha = 1f,
                                IsFlying = false
                            });
                            continue;
                        }

                        if (item.FlightAge <= 0.0001f)
                            item.LaunchStart = boxPos;

                        item.FlightAge += dt;
                        float ft = Mathf.Clamp(item.FlightAge / item.FlightDuration, 0f, 1f);
                        float ease = ft < 0.5f ? 2f * ft * ft : 1f - Mathf.Pow(-2f * ft + 2f, 2f) * 0.5f;
                        float arcH = Mathf.Clamp(item.LaunchStart.DistanceTo(item.OriginalCenter) * 0.25f, 95f, 240f);
                        Vector2 curPos = PhotorealFairy2D.ComputeParabolicLeap(item.LaunchStart, item.OriginalCenter, ease, arcH);
                        float sc = 0.68f + Mathf.Sin(ft * Mathf.Pi) * 0.48f + ft * 0.32f;

                        if (ft >= 1f)
                        {
                            item.Delivered = true;
                            item.Icon.IsKnockedDown = false;
                            _desktop.RestoreRealIcon(item.Icon, _monitorRect.Position);
                            _fairy2D.SpawnIconAuspiciousEffect(item.OriginalCenter);
                            remaining--;
                            UpdateStatus();
                        }
                        else
                        {
                            _santaCargoVisualBuffer.Add(new SantaCargoVisual
                            {
                                Texture = item.Icon.IconTexture,
                                Pos = curPos,
                                TrailStart = item.LaunchStart,
                                Scale = sc,
                                Rotation = 0f,
                                Alpha = 1f,
                                IsFlying = true
                            });
                        }
                    }

                    _fairy2D.SetSantaCargoVisuals(_santaCargoVisualBuffer);
                    _fairy2D.SetSantaGiftGlow(remaining > 0 ? 0.95f : Mathf.Max(0f, 0.95f - (_phaseTimer * 0.4f)));

                    if (remaining == 0)
                    {
                        _santaPostVanishPause += dt;
                        if (_santaPostVanishPause >= 0.85f)
                        {
                            _santaCargoItems.Clear();
                            _fairy2D.ClearSantaCargoVisuals();
                            _fairy2D.SetSantaGiftGlow(0f);
                            _fairy2D.SetPose(FairyPoseKind.Idle);
                            _santaStartPos = _fairyPos;
                            _phase = ChoreoPhase.SantaDepart;
                            _phaseTimer = 0f;
                            UpdateStatus();
                        }
                    }
                    else
                    {
                        _santaPostVanishPause = 0f;
                    }
                    break;
                }

                case ChoreoPhase.SantaDepart:
                {
                    const float departDur = 1.95f;
                    float t = Mathf.Clamp(_phaseTimer / departDur, 0f, 1f);
                    float ease = t * t * (2.2f - 1.2f * t);
                    float liftY = -Mathf.Sin(t * Mathf.Pi * 0.85f) * 65f;
                    _fairyPos = _santaStartPos.Lerp(_santaExitPos, ease) + new Vector2(0f, liftY);
                    _fairyFaceRight = !_santaEnterFromRight;
                    _fairyExtraTilt = (_fairyFaceRight ? -0.06f : 0.06f) * t;
                    _fairy2D.SetPose(FairyPoseKind.Idle);
                    _fairy2D.SetSleighSpriteVisible(true);

                    if (t >= 1f)
                    {
                        _santaEnterFromRight = !_santaEnterFromRight;
                        _santaFirstCyclePending = false;
                        _fairy2D.SetSleighSpriteVisible(false);
                        ResetToIdle();
                    }
                    break;
                }
            }

            _fairyVel = dt > 0.0001f ? (_fairyPos - prevPos) / dt : Vector2.Zero;
        }

        /// <summary>
        /// 响应高 DPI 笔记本或窗口尺寸异步完成同步事件，即时重算仙女缩放比例、底部安全线与当前位置边界。
        /// </summary>
        private void OnViewportSizeChanged()
        {
            if (_fairy2D == null) return;
            Vector2 canvasSize = GetEffectiveCanvasSize();
            _fairy2D.SetDisplaySizeForScreen(canvasSize, _cfg?.FairySizePreset ?? "medium");
            var floorInfo = _desktop.GetSafeUnobstructedFloor(_fullMonitorRect, _monitorRect, _dpiScale);
            _safeMaxFloorY = Mathf.Min(floorInfo.safeMaxY, Mathf.Max(120f, canvasSize.Y - Mathf.Max(60f, 44f * _dpiScale + 20f)));
            _hasBottomTaskbar = floorInfo.hasBottomTaskbar;
            _bottomBarPx = floorInfo.bottomBarPx;
            _fairyPos = ClampFairyCenter(_fairyPos);
            _fairyTargetPos = ClampFairyCenter(_fairyTargetPos);
        }

        /// <summary>
        /// 返回当前实际可见的画布尺寸（取显示器可用区与 Godot Viewport 实际可见尺寸的较小值），
        /// 防止 13~16 寸高 DPI 笔记本在窗口尺寸同步期间出现坐标溢出。
        /// </summary>
        private Vector2 GetEffectiveCanvasSize()
        {
            Vector2 monSz = new(_monitorRect.Size.X, _monitorRect.Size.Y);
            bool monValid = monSz.X > 200f && monSz.Y > 200f;
            var vp = GetViewport();
            if (vp != null)
            {
                Vector2 vpSz = vp.GetVisibleRect().Size;
                if (vpSz.X > 200f && vpSz.Y > 200f)
                    return monValid ? new Vector2(Mathf.Min(monSz.X, vpSz.X), Mathf.Min(monSz.Y, vpSz.Y)) : vpSz;
            }
            return monValid ? monSz : new Vector2(1920f, 1080f);
        }

        /// <summary>
        /// 严格全身屏幕边界约束：确保仙女头冠、双臂飘带与双脚在任何分辨率/高 DPI 笔记本上都 100% 处于任务栏之上的可见区域内。
        /// </summary>
        private Vector2 ClampFairyCenter(Vector2 p)
        {
            Vector2 canvas = GetEffectiveCanvasSize();
            float padX = _fairy2D != null ? _fairy2D.SafeHalfWidth : 180f;
            float padY = _fairy2D != null ? _fairy2D.SafeHalfHeight : 180f;
            padX = Mathf.Min(padX, canvas.X * 0.44f);
            padY = Mathf.Min(padY, canvas.Y * 0.44f);
            float maxX = Mathf.Max(padX + 4f, canvas.X - padX);
            float safeBottom = Mathf.Min(canvas.Y - 12f, _safeMaxFloorY);
            float maxY = Mathf.Max(padY + 4f, safeBottom - padY);
            return new Vector2(Mathf.Clamp(p.X, padX, maxX), Mathf.Clamp(p.Y, padY, maxY));
        }

        private Vector2 ClampIconInsideScreen(Vector2 p)
        {
            Vector2 canvas = GetEffectiveCanvasSize();
            return new Vector2(
                Mathf.Clamp(p.X, 48f, Mathf.Max(60f, canvas.X - 48f)),
                Mathf.Clamp(p.Y, 48f, Mathf.Max(60f, _safeMaxFloorY))
            );
        }

        private float ComputeGentleAimTilt(Vector2 fairyPos, Vector2 targetPos)
        {
            Vector2 d = targetPos - fairyPos;
            float rawAngle = Mathf.Atan2(d.Y, Mathf.Max(180f, Mathf.Abs(d.X)));
            float signed = _fairyFaceRight ? rawAngle : -rawAngle;
            return Mathf.Clamp(signed * 0.28f, -0.14f, 0.14f);
        }

        private void ReleaseCarriedPickupTarget()
        {
            if (_pickupTargetBody != null && IsInstanceValid(_pickupTargetBody))
                _pickupTargetBody.DetachFromFairyHand();
            _pickupTargetBody = null;
        }

        private void StartRandomRibbonWhip()
        {
            if (_cfg.VisualOnlyMode) return;
            _rabbitReturnTimer = -1f;
            _fairy2D?.SetRabbitHidden();
            ReleaseCarriedPickupTarget();
            var standing = new List<RealDesktopIcon>();
            for (int i = 0; i < _realIcons.Count; i++)
                if (!_realIcons[i].IsKnockedDown) standing.Add(_realIcons[i]);

            if (standing.Count == 0)
            {
                // Only trigger a rescan if we have NO real icons and NO active fallen icons
                if (_realIcons.Count == 0 && _fallenBodies.Count == 0 && !_iconScanInFlight)
                    StartAsyncDesktopIconsScan();
                return;
            }

            // 每次出招前实时向 Windows SysListView32 校对目标图标的最新索引与坐标，
            // 即使用户刚拖拽过桌面快捷方式或增删图标，也能精准打落并准确放回新位置！
            _rabbitSpreeTargets.Clear();
            _rabbitSpreeIndex = 0;
            _rabbitSpreeHitCount = 0;

            RealDesktopIcon picked = null;
            bool needBackgroundRescan = false;

            if (IsJadeRabbitMode)
            {
                // 按控制台「最多打落数量」(上限 8 个；若桌面不足则有几个打落几个) 一次性规划玉兔连续奔跑撞落路径！
                int maxBatch = AppConfig.ComputeEffectiveBatchLimit(_cfg.AutoRestoreThreshold, _realIcons.Count);
                int desiredBatch = Math.Max(1, maxBatch - _fallenBodies.Count);
                var verified = new List<RealDesktopIcon>();
                int attemptsLimit = standing.Count;
                for (int t = 0; t < attemptsLimit && verified.Count < desiredBatch; t++)
                {
                    int idx = (int)(GD.Randi() % standing.Count);
                    var cand = standing[idx];
                    standing.RemoveAt(idx);
                    if (_desktop.RefreshSingleIconLivePosition(cand, _monitorRect))
                        verified.Add(cand);
                    else
                        needBackgroundRescan = true;
                }

                if (verified.Count > 0)
                {
                    // Pick first icon, then chain remaining icons via nearest-neighbor so the Jade Rabbit runs smoothly from icon to icon!
                    picked = verified[0];
                    _rabbitSpreeTargets.Add(picked);
                    if (verified.Count > 1)
                    {
                        var remaining = verified.GetRange(1, verified.Count - 1);
                        var pts = new List<Vector2>(remaining.Count);
                        for (int i = 0; i < remaining.Count; i++)
                            pts.Add(remaining[i].OriginalPos + new Vector2(24f, 24f));
                        var order = PhotorealFairy2D.OrderIndicesByNearestNeighbor(picked.OriginalPos + new Vector2(24f, 24f), pts, remaining.Count);
                        foreach (int oi in order)
                            _rabbitSpreeTargets.Add(remaining[oi]);
                    }
                }
            }
            else
            {
                int maxTries = Math.Min(6, standing.Count);
                for (int t = 0; t < maxTries; t++)
                {
                    int idx = (int)(GD.Randi() % standing.Count);
                    var cand = standing[idx];
                    standing.RemoveAt(idx);
                    if (_desktop.RefreshSingleIconLivePosition(cand, _monitorRect))
                    {
                        picked = cand;
                        break;
                    }
                    needBackgroundRescan = true;
                }
            }

            if (needBackgroundRescan && !_iconScanInFlight)
                StartAsyncDesktopIconsScan();
            if (picked == null)
            {
                // If desktop had fewer remaining valid icons than configured limit, immediately recover any already-fallen icons!
                if (_fallenBodies.Count > 0)
                    StartSequentialPickup();
                return;
            }

            _whipTargetIcon = picked;
            Vector2 iconCenter = _whipTargetIcon.OriginalPos + new Vector2(24f, 24f);

            Vector2 canvas = GetEffectiveCanvasSize();
            bool placeOnLeft = iconCenter.X > canvas.X * 0.52f;
            _fairyFaceRight = placeOnLeft;
            float minGap = Mathf.Clamp(canvas.X * 0.36f, 260f, 680f);
            float desiredX = placeOnLeft
                ? Mathf.Min(iconCenter.X - minGap, canvas.X * 0.24f)
                : Mathf.Max(iconCenter.X + minGap, canvas.X * 0.76f);
            float minMidY = canvas.Y * 0.28f;
            float maxMidY = Mathf.Min(canvas.Y * 0.58f, _safeMaxFloorY - (_fairy2D?.SafeHalfHeight ?? 160f));
            float desiredY = Mathf.Clamp(iconCenter.Y, minMidY, Mathf.Max(minMidY, maxMidY));
            _fairyTargetPos = ClampFairyCenter(new Vector2(desiredX, desiredY));

            _phase = ChoreoPhase.WhipPositioning;
            _phaseTimer = 0f;
            _whipImpactFired = false;
            UpdateStatus();
        }

        private void StartSequentialPickup()
        {
            _whipTargetIcon = null;
            _autoRestoreCountdown = -1f;
            _fairy2D.SetWhipRibbonState(false, Vector2.Zero, 0f);
            StartNextPickupOrFinish();
        }

        private void StartNextPickupOrFinish()
        {
            ReleaseCarriedPickupTarget();
            _pickupTargetBody = _fallenBodies.FirstOrDefault(b => IsInstanceValid(b) && !b.IsBeingDragged);
            if (_pickupTargetBody != null)
            {
                _phase = ChoreoPhase.PickupFlyToIcon;
                _phaseTimer = 0f;
                UpdateStatus();
            }
            else
            {
                bool triggerRabbitReturn = IsJadeRabbitMode && _phase != ChoreoPhase.IdleHover;
                ResetToIdle();
                if (triggerRabbitReturn) BeginRabbitReturnToEmbrace();
            }
        }

        private void BeginRabbitReturnToEmbrace()
        {
            if (!IsJadeRabbitMode) return;
            Vector2 canvas = GetEffectiveCanvasSize();
            float startX = _rabbitEscapeDirX < 0f ? -80f : canvas.X + 80f;
            float startY = Mathf.Clamp(_fairyPos.Y + 60f, 140f, Mathf.Max(140f, _safeMaxFloorY - 24f));
            _rabbitReturnStartPos = new Vector2(startX, startY);
            _rabbitReturnTimer = 0f;
            UpdateStatus();
        }

        private static float ComputeRabbitHopDuration(Vector2 from, Vector2 to, bool isFirstLeap)
        {
            float dist = from.DistanceTo(to);
            return isFirstLeap
                ? Mathf.Clamp(0.36f + dist / 1800f, 0.42f, 0.62f)
                : Mathf.Clamp(0.20f + dist / 1650f, 0.24f, 0.46f);
        }

        private void ResetToIdle()
        {
            ReleaseCarriedPickupTarget();
            if (_draggedBody != null && IsInstanceValid(_draggedBody)) _draggedBody.EndDrag();
            _draggedBody = null;
            _phase = ChoreoPhase.IdleHover;
            _phaseTimer = 0f;
            _patrolTimer = 0f;
            _whipTargetIcon = null;
            _rabbitSpreeTargets.Clear();
            _rabbitSpreeIndex = 0;
            _rabbitSpreeHitCount = 0;
            _fairy2D?.SetPose(FairyPoseKind.Idle);
            _fairy2D?.SetWhipRibbonState(false, Vector2.Zero, 0f);
            _fairy2D?.SetPickupTether(false, Vector2.Zero);
            _fairy2D?.SetRabbitHidden();
            _fairyExtraTilt = 0f;
            UpdateStatus();
        }

        private bool KnockDownIcon(RealDesktopIcon icon, Vector2 initialVel)
        {
            if (!_desktop.HideRealIconAndVerifyEmpty(icon, _monitorRect))
            {
                _lastWarningHint = string.IsNullOrEmpty(_desktop.LastDesktopError)
                    ? "桌面图标无法移出原位：请桌面右键 → 查看 → 取消勾选“自动排列图标”"
                    : _desktop.LastDesktopError;
                _trayConsole.SetDesktopWarning(_lastWarningHint);
                UpdateStatus();
                return false;
            }
            _lastWarningHint = "";
            _trayConsole.SetDesktopWarning("");
            icon.IsKnockedDown = true;
            _desktop.EnsureIconTexture(icon);

            var body = new DesktopIconBody();
            _iconsLayer.AddChild(body);
            Vector2 vel = new(0f, Mathf.Clamp(initialVel.Y, -280f, -150f));

            Vector2 canvas = GetEffectiveCanvasSize();
            var floorInfo = _desktop.GetSafeUnobstructedFloor(_fullMonitorRect, _monitorRect, _dpiScale);
            _safeMaxFloorY = Mathf.Min(floorInfo.safeMaxY, Mathf.Max(120f, canvas.Y - Mathf.Max(60f, 44f * _dpiScale + 20f)));
            _hasBottomTaskbar = floorInfo.hasBottomTaskbar;
            _bottomBarPx = floorInfo.bottomBarPx;

            // Choose a guaranteed non-overlapping landing spot so fallen icons roll cleanly into empty desktop space!
            Vector2 restSpot = FindNonOverlappingLandingSpot(icon.OriginalPos + new Vector2(24f, 24f));
            body.Initialize(icon, vel, restSpot, canvas.X);
            body.OnRestoreCompleted += b =>
            {
                _fallenBodies.Remove(b);
                b.SourceIcon.IsKnockedDown = false;
                _desktop.RestoreRealIcon(b.SourceIcon, _monitorRect.Position);
                UpdateStatus();
            };
            _fallenBodies.Add(body);
            UpdateStatus();
            return true;
        }

        private void WakeUpImmediately(float seconds)
        {
            _manualWakeTimer = MathF.Max(_manualWakeTimer, seconds);
            _isOccludedSleeping = false;
            _isPaused = false;
            if (_isHidden)
            {
                _isHidden = false;
                _fairy2D.Visible = true;
                _iconsLayer.Visible = true;
            }
            _music.SetOccludedMute(false);
            _fairy2D.SetParticlesEnabled(_cfg.EnableParticles);
        }

        private static Vector2 ComputeCargoClusterOffset(int idx, int total, float openExcited)
        {
            int count = Math.Max(1, total);
            float spread = (count <= 1) ? 0f : ((idx / (float)(count - 1)) - 0.5f) * 2f; // -1 .. +1
            int row = idx % 2;
            float ox = spread * 38f;
            float oy = -14f - row * 18f - openExcited * (14f + (idx % 3) * 6f);
            return new Vector2(ox, oy);
        }

        private void SyncSantaCargoInSleigh(float openExcited)
        {
            _santaCargoVisualBuffer.Clear();
            if (_santaCargoItems.Count == 0 || _fairy2D == null)
            {
                _fairy2D?.ClearSantaCargoVisuals();
                return;
            }
            Vector2 boxPos = _fairy2D.GetSantaGiftBoxScreenPos();
            for (int i = 0; i < _santaCargoItems.Count; i++)
            {
                var item = _santaCargoItems[i];
                if (item.Delivered) continue;
                Vector2 off = ComputeCargoClusterOffset(i, _santaCargoItems.Count, openExcited);
                float bob = Mathf.Sin(_phaseTimer * 4.5f + i * 0.9f) * 3.5f;
                _santaCargoVisualBuffer.Add(new SantaCargoVisual
                {
                    Texture = item.Icon.IconTexture,
                    Pos = boxPos + off + new Vector2(0f, bob),
                    TrailStart = boxPos,
                    Scale = 0.62f + openExcited * 0.12f,
                    Rotation = 0f,
                    Alpha = 1f,
                    IsFlying = false
                });
            }
            _fairy2D.SetSantaCargoVisuals(_santaCargoVisualBuffer);
        }

        private void RestoreSantaCargoImmediately(bool withAuspiciousVfx = false)
        {
            _santaVanishQueue.Clear();
            foreach (var item in _santaCargoItems)
            {
                if (item?.Icon != null && !item.Delivered)
                {
                    item.Delivered = true;
                    item.Icon.IsKnockedDown = false;
                    _desktop.RestoreRealIcon(item.Icon, _monitorRect.Position);
                    if (withAuspiciousVfx)
                        _fairy2D?.SpawnIconAuspiciousEffect(item.OriginalCenter);
                }
            }
            _santaCargoItems.Clear();
            _santaCargoVisualBuffer.Clear();
            _fairy2D?.ClearSantaCargoVisuals();
            _fairy2D?.SetSantaGiftGlow(0f);
        }

        private void StartSantaMagicCycle()
        {
            _santaFirstCyclePending = false;
            _santaVanishQueue.Clear();
            _santaCargoItems.Clear();
            _santaPostVanishPause = 0f;
            _santaVanishStaggerTimer = 0f;

            if (_cfg.VisualOnlyMode)
            {
                // Visual-only mode still plays the festive Santa sleigh fly-by without touching desktop icons!
                _phase = ChoreoPhase.SantaVanish;
                _phaseTimer = 0f;
                _santaPostVanishPause = 0.70f;
                UpdateStatus();
                return;
            }

            var standing = new List<RealDesktopIcon>();
            for (int i = 0; i < _realIcons.Count; i++)
                if (!_realIcons[i].IsKnockedDown) standing.Add(_realIcons[i]);

            if (standing.Count == 0)
            {
                if (_realIcons.Count == 0 && !_iconScanInFlight)
                    StartAsyncDesktopIconsScan();
                return;
            }

            int wantCount = ComputeSantaVanishCount(_cfg.AutoRestoreThreshold, standing.Count);
            bool needRescan = false;
            for (int i = standing.Count - 1; i >= 0 && _santaVanishQueue.Count < wantCount; i--)
            {
                int pickIdx = (int)(GD.Randi() % standing.Count);
                var cand = standing[pickIdx];
                standing.RemoveAt(pickIdx);
                if (_desktop.RefreshSingleIconLivePosition(cand, _monitorRect))
                    _santaVanishQueue.Add(cand);
                else
                    needRescan = true;
            }

            if (needRescan && !_iconScanInFlight)
                StartAsyncDesktopIconsScan();
            if (_santaVanishQueue.Count == 0) return;

            _phase = ChoreoPhase.SantaVanish;
            _phaseTimer = 0f;
            UpdateStatus();
        }

        private void TriggerSweepNow()
        {
            WakeUpImmediately(14.0f);
            if (IsSantaSleighMode)
            {
                if (_phase == ChoreoPhase.IdleHover)
                    StartSantaMagicCycle();
                return;
            }
            StartRandomRibbonWhip();
        }

        private void TriggerRestoreSequence()
        {
            WakeUpImmediately(18.0f);
            if (_santaCargoItems.Count > 0 || _santaVanishQueue.Count > 0)
            {
                _lastWarningHint = "";
                _trayConsole.SetDesktopWarning("");
                RestoreSantaCargoImmediately(withAuspiciousVfx: true);
                _fairy2D?.SetSleighSpriteVisible(false);
                ResetToIdle();
                return;
            }
            if (_fallenBodies.Count > 0)
            {
                _lastWarningHint = "";
                _trayConsole.SetDesktopWarning("");
                StartSequentialPickup();
            }
            else
            {
                _desktop.RestoreAllRealIcons(_monitorRect.Position);
                _lastWarningHint = "当前桌面没有掉落的图标（如需体验，请先点“飘带扫落”）";
                UpdateStatus();
            }
        }

        private void HandleAction(string action)
        {
            switch (action)
            {
                case "TogglePause": _isPaused = !_isPaused; UpdateStatus(); break;
                case "TriggerSweep": TriggerSweepNow(); break;
                case "TriggerRestore": TriggerRestoreSequence(); break;
                case "ToggleVisibility":
                    _isHidden = !_isHidden;
                    if (_isHidden && _draggedBody != null)
                    {
                        if (IsInstanceValid(_draggedBody)) _draggedBody.EndDrag();
                        _draggedBody = null;
                    }
                    _fairy2D.Visible = !_isHidden;
                    _iconsLayer.Visible = !_isHidden;
                    UpdateStatus();
                    break;
                case "ToggleConsole": _trayConsole.ToggleConsole(); break;
                case "RefreshParticles":
                    _fairy2D.SetParticlesEnabled(_cfg.EnableParticles && !_isOccludedSleeping);
                    break;
                case "VisualOnlyChanged":
                    if (_cfg.VisualOnlyMode)
                    {
                        _iconScanGeneration++;
                        _iconScanInFlight = false;
                        _hasRealDesktopIcons = false;
                        RestoreSantaCargoImmediately();
                        _desktop.RestoreAllRealIcons(_monitorRect.Position);
                        ClearFallenBodies();
                        ResetToIdle();
                        _realIcons.Clear();
                        _lastWarningHint = "";
                        _trayConsole?.SetDesktopWarning("");
                    }
                    else
                    {
                        StartAsyncDesktopIconsScan();
                    }
                    UpdateStatus();
                    break;
            }
        }

        private void ApplyHotkeyRebind(string actionKey, HotkeyBinding b)
        {
            switch (actionKey)
            {
                case "TogglePause": _cfg.TogglePause = b; break;
                case "TriggerSweep": _cfg.TriggerSweep = b; break;
                case "TriggerRestore": _cfg.TriggerRestore = b; break;
                case "ToggleVisibility": _cfg.ToggleVisibility = b; break;
                case "ToggleConsole": _cfg.ToggleConsole = b; break;
            }
            _cfg.Save();
            _hotkeys.SyncCurrentKeyStates(_cfg);
        }

        private void ClearFallenBodies()
        {
            ReleaseCarriedPickupTarget();
            _draggedBody = null;
            foreach (var b in _fallenBodies.ToList())
                if (IsInstanceValid(b)) b.QueueFree();
            _fallenBodies.Clear();
        }

        /// <summary>
        /// Searches open spots in the lower unobstructed desktop band and picks one that NEVER overlaps
        /// any standing Windows desktop icon, any other fallen icon, or the fairy herself!
        /// </summary>
        private Vector2 FindNonOverlappingLandingSpot(Vector2 originCenter)
        {
            Vector2 canvas = GetEffectiveCanvasSize();
            float iconMaxY = Mathf.Max(140f, _safeMaxFloorY - 26f);
            float bandH = Mathf.Min(canvas.Y * 0.22f, _hasBottomTaskbar ? 185f : 210f);
            float minY = Mathf.Max(120f, iconMaxY - bandH);
            float wideMinY = Mathf.Max(120f, canvas.Y * 0.50f);
            float minX = 64f;
            float maxX = Mathf.Max(minX + 100f, canvas.X - 64f);

            var occupied = new List<Vector2>(_realIcons.Count + _fallenBodies.Count);
            foreach (var ri in _realIcons)
                if (!ri.IsKnockedDown) occupied.Add(ri.OriginalPos + new Vector2(24f, 24f));
            foreach (var fb in _fallenBodies)
                if (IsInstanceValid(fb)) occupied.Add(fb.TargetRestSpot);

            Vector2 bestSpot = new(Mathf.Clamp(originCenter.X + 280f, minX, maxX), iconMaxY - 40f);
            float bestScore = -1e9f;

            for (int attempt = 0; attempt < 160; attempt++)
            {
                float cx = (float)GD.RandRange(minX, maxX);
                float cy = attempt < 110
                    ? (float)GD.RandRange(minY, iconMaxY)
                    : (float)GD.RandRange(wideMinY, iconMaxY);
                var cand = new Vector2(cx, cy);

                float minDist = 9999f;
                for (int i = 0; i < occupied.Count; i++)
                {
                    float d = cand.DistanceTo(occupied[i]);
                    if (d < minDist) minDist = d;
                }

                // Strongly forbid overlapping any standing desktop icon or other fallen icon (< 92px = heavy penalty!)
                float overlapPenalty = minDist < 92f ? -(92f - minDist) * 14f - 450f : 0f;
                float clearScore = Mathf.Min(minDist, 150f) * 4.2f;
                float lowerBandBonus = cy >= minY ? 45f : 0f;
                float rollDist = Mathf.Abs(cx - originCenter.X);
                float rollPreference = -Mathf.Abs(rollDist - 360f) * 0.10f;
                float fairyClear = cand.DistanceTo(_fairyPos) < 230f ? -180f : 0f;
                float score = overlapPenalty + clearScore + lowerBandBonus + rollPreference + fairyClear;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestSpot = cand;
                }
            }
            return bestSpot;
        }

        private string PhaseDisplayName()
        {
            if (IsSantaSleighMode)
            {
                return _phase switch
                {
                    ChoreoPhase.IdleHover => "冬日飞雪·静候奇缘",
                    ChoreoPhase.SantaVanish => $"神秘星光·图标消失 ({_santaCargoItems.Count})",
                    ChoreoPhase.SantaArrive => "圣诞老人驾驯鹿礼车登场！",
                    ChoreoPhase.SantaWaveOpen => "圣诞老人一挥手·礼盒打开！",
                    ChoreoPhase.SantaDeliver => "快捷键飞回原位·祥光显瑞！",
                    ChoreoPhase.SantaDepart => "圣诞老人驾驯鹿礼车驶离~",
                    _ => "运行中"
                };
            }
            if (IsJadeRabbitMode)
            {
                return _phase switch
                {
                    ChoreoPhase.IdleHover => _rabbitReturnTimer >= 0f ? "玉兔蹦回怀中~" : "怀抱玉兔·凌空轻悬",
                    ChoreoPhase.WhipPositioning => "玉兔蓄势待跃",
                    ChoreoPhase.WhipExtend => _rabbitSpreeTargets.Count > 1
                        ? $"玉兔连续撞落 ({_rabbitSpreeHitCount}/{_rabbitSpreeTargets.Count})"
                        : "玉兔跃出撞落快捷方式",
                    ChoreoPhase.WhipRetract => "玉兔撒欢跑没影了~",
                    ChoreoPhase.WhipOopsReaction => "不好意思四处偷看...",
                    ChoreoPhase.PickupFlyToIcon or ChoreoPhase.PickupGrabPause => "趁没人赶快跑去捡起",
                    ChoreoPhase.PickupCarryToSlot or ChoreoPhase.PickupPlacePause => "悄悄放回原位复原",
                    _ => "运行中"
                };
            }
            return _phase switch
            {
                ChoreoPhase.IdleHover => "凌空悬停",
                ChoreoPhase.WhipPositioning or ChoreoPhase.WhipExtend or ChoreoPhase.WhipRetract => "长飘带横扫打落",
                ChoreoPhase.WhipOopsReaction => "哎呀不小心打掉了~",
                ChoreoPhase.PickupFlyToIcon or ChoreoPhase.PickupGrabPause => "飞往地面拾取图标",
                ChoreoPhase.PickupCarryToSlot or ChoreoPhase.PickupPlacePause => "亲手送回原位",
                _ => "运行中"
            };
        }

        private void UpdateStatus()
        {
            string state = _isHidden ? "已隐藏" : (_isOccludedSleeping ? "遮挡休眠(12fps)" : (_isPaused ? "已暂停" : PhaseDisplayName()));
            int activeMissing = IsSantaSleighMode ? _santaCargoItems.Count(x => !x.Delivered) : _fallenBodies.Count;
            int limit = IsSantaSleighMode
                ? ComputeSantaVanishCount(_cfg.AutoRestoreThreshold, _realIcons.Count > 0 ? _realIcons.Count : 8)
                : AppConfig.ComputeEffectiveBatchLimit(_cfg.AutoRestoreThreshold, _realIcons.Count);
            string restoreHint = _autoRestoreCountdown >= 0f ? " (即将亲手捡回)" : "";
            string extra = string.IsNullOrEmpty(_lastWarningHint) ? "" : $"\n提示: {_lastWarningHint}";
            _trayConsole.SetStatus($"状态: {state} | 显示器: {_monitorRect.Size.X}x{_monitorRect.Size.Y} | 图标: {_realIcons.Count} | 掉落: {activeMissing}/{limit}{restoreHint}{extra}");
            bool isWhipping = _phase == ChoreoPhase.WhipPositioning || _phase == ChoreoPhase.WhipExtend || _phase == ChoreoPhase.WhipRetract || _phase == ChoreoPhase.SantaVanish || _phase == ChoreoPhase.SantaArrive;
            bool isPickingUp = _phase == ChoreoPhase.PickupFlyToIcon || _phase == ChoreoPhase.PickupGrabPause || _phase == ChoreoPhase.PickupCarryToSlot || _phase == ChoreoPhase.PickupPlacePause || _phase == ChoreoPhase.SantaWaveOpen || _phase == ChoreoPhase.SantaDeliver;
            _trayConsole.SyncFairyState(_isPaused, _isHidden, _isOccludedSleeping, activeMissing, limit, PhaseDisplayName(), isWhipping, isPickingUp);
        }

        private void SafeQuit()
        {
            RestoreSantaCargoImmediately();
            _desktop.RestoreAllRealIcons(_monitorRect.Position);
            _desktop.ReleaseSingleInstanceMutex();
            GetTree().Quit();
        }

        public override void _Notification(int what)
        {
            if (what == NotificationWMCloseRequest || what == NotificationPredelete)
            {
                RestoreSantaCargoImmediately();
                _desktop.RestoreAllRealIcons(_monitorRect.Position);
                _desktop.ReleaseSingleInstanceMutex();
            }
        }

        public override void _ExitTree()
        {
            RestoreSantaCargoImmediately();
            _desktop.RestoreAllRealIcons(_monitorRect.Position);
            _desktop.ReleaseSingleInstanceMutex();
        }
    }
}
