# `scripts/` Directory Contract (EGM Phase 0)

Contains all 10 production C# source files for `FeitianDesktopFairy` (total **5,581 LOC**, targeting `net8.0` via `Godot.NET.Sdk/4.4.1`).

## File Inventory & Responsibilities

| File | LOC | Responsibility | Key External / OS Dependencies | Automated Tests |
| :--- | ---: | :--- | :--- | :---: |
| `MainDesktopOverlay.cs` | 956 | Root orchestrator: startup sequencing, choreography state machine (`IdleHover` → `Whip*` → `WhipOopsReaction` → `Pickup*`), non-overlapping landing spot search, drag/double-click dispatch, occlusion sleep | `Godot`, `System.Threading`, `OS.ShellOpen` / `OS.Execute` | 0 |
| `TrayConsoleWindow.cs` | 1,927 | Native Windows System Tray (`StatusIndicator` + `PopupMenu`) and 5-theme multi-tab Console Window with custom vector checkboxes, stateful buttons, and live toast banner | `Godot` UI, `FileDialog`, `OS.ShellOpen` | 0 |
| `Win32DesktopBridge.cs` | 1,183 | Win32 P/Invoke & Shell COM bridge: desktop Z-order, layered click-through (`LWA_ALPHA=255`), taskbar floor detection, `SysListView32` cross-process icon read/hide/restore, `IShellFolder`/`IShellItemImageFactory` icon extraction, `IDesktopWallpaper` multi-monitor wallpaper | `user32.dll`, `kernel32.dll`, `shell32.dll`, `gdi32.dll`, `shlwapi.dll`, `ole32.dll` | 0 |
| `PhotorealFairy2D.cs` | 403 | 2.5D character sprite renderer: 4-pose smooth crossfade, async secondary pose decode, 3 procedural translucent silk whip ribbons, pickup tether, golden stardust particles | `Godot` 2D, `System.Threading.Tasks` | 0 |
| `WallpaperManager.cs` | 340 | Folder-based wallpaper gallery scanner (sync + async), slideshow timer, history, `.webp` → `.png` cache transcoder | `System.IO`, `Win32DesktopBridge` | 0 |
| `DesktopIconBody.cs` | 260 | Fallen icon 2D physics body: parabolic launch, bounce, wheel-rolling kinematics into non-overlapping open space, mouse drag/fling, fairy-hand carry latch | `Godot` 2D | 0 |
| `AppConfig.cs` | 162 | JSON configuration model & persistence (`user://app_config.json`), path normalization & deduplication | `System.Text.Json`, `Godot.FileAccess` | 0 |
| `MusicManager.cs` | 152 | MP3 header validation, sync/async file loading, playback/loop/volume & occlusion mute | `Godot.AudioStreamMP3`, `System.IO` | 0 |
| `SkinManager.cs` | 102 | Discovers external `skins/<folder>/` packs (portable EXE dir preferred over `res://skins`) and parses `skin.json` | `System.IO`, `System.Text.Json` | 0 |
| `HotkeyConfig.cs` | 96 | Global Windows hotkey edge detection & rebind capture via `GetAsyncKeyState` | `user32.dll` | 0 |

## Known Hygiene Issue (Read-Only Finding)
- `FeitianFairy3D.cs.uid` is an orphan `.uid` left behind after removing the legacy 3D script (scheduled for cleanup in Phase 0 fix plan).
