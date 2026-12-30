# Phase 1 — Requirements Analysis (`FeitianDesktopFairy`)

* **Project**: 敦煌飞天桌面互动精灵 (`FeitianDesktopFairy`)
* **Version Baseline**: v1.0 Portable (Windows 10/11 x64)
* **Date**: 2026-12-30
* **Status**: `Baseline Confirmed (v1.0)` + `Proposed (v1.1+)`

---

## 1. Product Vision & Target Users

Build a lightweight, low-resource Windows desktop companion featuring a photorealistic Dunhuang Feitian (敦煌飞天) celestial fairy that lives **strictly between the desktop wallpaper and normal application windows**, playfully sweeps real Windows desktop shortcuts off their slots using flowing silk ribbons, reacts with an endearing "oops!" expression, lets the fallen icons bounce and roll into non-overlapping open space above the taskbar, and then flies down to pick them up by hand and restore them cleanly to their exact original desktop positions.

### Target Environment
- **OS**: Windows 10 / Windows 11 (64-bit, x86_64)
- **Distribution**: Self-contained portable folder / ZIP — zero prerequisite installs (no Godot, no .NET runtime install required)
- **Hardware Goal**: Low idle CPU/GPU footprint, automatic low-power sleep when covered by full-screen/maximized work or game apps.

---

## 2. Confirmed Requirements (`Confirmed` — Implemented & Verified in v1.0)

| ID | Category | Priority | Requirement | Verification Basis |
| :--- | :--- | :---: | :--- | :--- |
| `REQ-001` | Visual Character | P0 | Render a photorealistic 2.5D Dunhuang Feitian with 4 transparent poses (`pose_idle`, `pose_whip`, `pose_oops`, `pose_pickup`), 3 procedural translucent silk ribbons, and toggleable golden stardust sparkles. | `PhotorealFairy2D.cs`, real `CopyFromScreen` captures |
| `REQ-002` | Real Desktop Icon Sweep | P0 | Sweep strictly 1 random real Windows desktop icon per whip; hide the real icon offscreen and verify the original slot is empty (zero duplicate icons). | `Win32DesktopBridge.cs` (`HideRealIconAndVerifyEmpty`) |
| `REQ-003` | Fallen Icon Physics & Avoidance | P0 | Fallen icons keep crisp 1:1 aspect ratio without text labels, never dip behind the bottom taskbar, and bounce/roll into open spaces clear of standing desktop icons, other fallen icons, and the fairy. | `DesktopIconBody.cs`, `MainDesktopOverlay.cs` (`FindNonOverlappingLandingSpot`) |
| `REQ-004` | Real Windows Shell Icon Fidelity | P0 | Extract crisp transparent icons via Windows Shell (`IShellFolder` + `IShellItemImageFactory` + `SHGetFileInfo(PIDL)` + `hbmMask`) so system virtual icons (This PC, Recycle Bin, Control Panel), localized shortcuts, and legacy `.exe` icons never turn into solid-color squares. | `Win32DesktopBridge.cs` (353/353 host match) |
| `REQ-005` | Interactive Fallen & Standing Icons | P0 | Standing real desktop icons remain 100% natively clickable/double-clickable/right-clickable (`WS_EX_LAYERED \| WS_EX_TRANSPARENT` + `LWA_ALPHA=255`); fallen icons support mouse drag/fling and double-click launch (including virtual Shell folders). | `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs`, `WindowFromPoint` verified |
| `REQ-006` | Sequential Hand-Pickup & Crash Recovery | P0 | After N knocked-down icons (default 5, configurable 1–20), the fairy sequentially flies to each fallen icon, grabs it in her outstretched palm, and returns it to its exact original slot. Persist an atomic crash-recovery ledger (`desktop_icon_ledger.json`) to restore stranded icons on restart after abnormal exit. | `MainDesktopOverlay.cs`, `Win32DesktopBridge.cs` (`RecoverStrandedIconsFromLedger`) |
| `REQ-007` | Window Layering & Single-Monitor Lock | P0 | Render the fairy strictly on 1 selected monitor (default Primary, never duplicated across monitors), strictly behind normal application windows (`HWND_BOTTOM`), hidden from the Windows Taskbar (`WS_EX_TOOLWINDOW`), and auto-sleeping at 12 FPS when occluded >= 85%. | `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs` |
| `REQ-008` | Hot-Swappable External Skin Packs | P1 | Auto-discover external `skins/<folder>/` packs (preferring writable folder beside `.exe`) with `skin.json` ribbon/particle colors and one-click UI refresh. | `SkinManager.cs`, `skins/README_如何添加新皮肤.txt` |
| `REQ-009` | Multi-Monitor Wallpaper Manager | P1 | Native Windows `IDesktopWallpaper` manager with folder auto-scan, deduplication, one-click clear, prev/next/random, countdown timer, 5 fit modes, 4 multi-screen modes (`SyncAll / Independent / SpanAcross / PrimaryOnly`), and `.webp` caching. | `WallpaperManager.cs`, `Win32DesktopBridge.cs` |
| `REQ-010` | Background MP3 Player | P1 | Import and play arbitrary MP3 files (with 100 MB OOM safety cap and 4-byte header check), loop toggle, volume slider, and auto-mute when occluded. | `MusicManager.cs` |
| `REQ-011` | Refined 5-Theme System Tray Console | P1 | System tray golden lotus icon + 5-theme Console Window (`敦煌青绿 / 晴空蔚蓝 / 樱花淡粉 / 暮紫星云 / 曜石暗夜`) with hero avatar, segmented tabs, vector checkboxes, live stateful toggle buttons, instant toast feedback, and Esc-cancellable customizable global hotkeys. | `TrayConsoleWindow.cs`, `HotkeyConfig.cs` |
| `REQ-012` | Fast Startup Performance | P1 | Warm startup <= 2.5 seconds via Vulkan Mobile renderer (with automatic OpenGL 3.3 fallback), async desktop icon STA scan, async secondary pose decode, async wallpaper/MP3 load, and lazy console tab construction. | Exported EXE benchmark (`1.76s` overlay / `2.19s` console) |

---

## 3. Proposed Future Requirements (`Proposed` — Pending User Approval for v1.1+)

| ID | Category | Priority | Requirement | Status |
| :--- | :--- | :---: | :--- | :---: |
| `REQ-101` | Hotkey Reliability | P2 | Replace 12 FPS `GetAsyncKeyState` polling during hidden/occluded sleep with Win32 `RegisterHotKey` so quick taps (< 83 ms) are never missed. | `Proposed` |
| `REQ-102` | Windows PE Polish | P2 | Embed a custom golden-lotus `.ico` and Windows PE version metadata (`FileVersion`, `ProductName`) into `FeitianDesktopFairy.exe` via `rcedit`. | `Proposed` |
| `REQ-103` | Startup Auto-Launch | P2 | Optional "Run at Windows Startup" toggle in Settings (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`). | `Proposed` |
| `REQ-104` | Commercial Code Signing | P3 | Sign release `.exe` with an Authenticode certificate to eliminate Windows Defender SmartScreen first-run prompts on third-party PCs. | `Proposed` |
