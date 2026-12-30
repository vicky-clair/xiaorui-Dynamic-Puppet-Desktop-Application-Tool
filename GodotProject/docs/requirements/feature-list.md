# Phase 1 — Feature List & Implementation Matrix

* **Date**: 2026-12-30
* **Status**: Verified against real codebase (`GodotProject/scripts/*.cs`)

| Feature ID | Linked `REQ-*` | Feature Name | Scope / Module | Status |
| :--- | :--- | :--- | :--- | :---: |
| `FEAT-01` | `REQ-001` | 4-Pose Photorealistic Dunhuang Feitian (`Idle / Whip / Oops / Pickup`) | `PhotorealFairy2D.cs`, `skins/dunhuang_feitian_photoreal/` | `Implemented` |
| `FEAT-02` | `REQ-001` | 3 Real-Time Translucent Silk Ribbons & Golden Stardust Sparkles | `PhotorealFairy2D.cs` | `Implemented` |
| `FEAT-03` | `REQ-002`, `REQ-004` | Windows Shell (`IShellFolder` + `IShellItemImageFactory` + `hbmMask`) Desktop Icon Reader | `Win32DesktopBridge.cs` | `Implemented` |
| `FEAT-04` | `REQ-002` | Zero-Duplicate Real Icon Offscreen Hide & Auto-Arrange Detection Banner | `Win32DesktopBridge.cs`, `TrayConsoleWindow.cs` | `Implemented` |
| `FEAT-05` | `REQ-003` | Taskbar-Aware Non-Overlapping Rolling Icon Physics | `DesktopIconBody.cs`, `MainDesktopOverlay.cs` | `Implemented` |
| `FEAT-06` | `REQ-005` | OS-Level Layered Click-Through + Fallen Icon Drag & Double-Click Launch | `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs` | `Implemented` |
| `FEAT-07` | `REQ-006` | Sequential Hand-Carry Restoration Choreography | `MainDesktopOverlay.cs`, `DesktopIconBody.cs` | `Implemented` |
| `FEAT-08` | `REQ-006` | Atomic Crash-Recovery Ledger (`desktop_icon_ledger.json`) | `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs` | `Implemented` |
| `FEAT-09` | `REQ-007` | Single-Monitor Lock, Behind-Apps Z-Order & Occlusion Auto-Sleep | `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs` | `Implemented` |
| `FEAT-10` | `REQ-008` | External `skins/` Hot-Swap & `skin.json` Validation | `SkinManager.cs`, `PhotorealFairy2D.cs` | `Implemented` |
| `FEAT-11` | `REQ-009` | Native `IDesktopWallpaper` Multi-Monitor Gallery & WebP Cache | `WallpaperManager.cs`, `Win32DesktopBridge.cs` | `Implemented` |
| `FEAT-12` | `REQ-010` | Async MP3 Background Music Player with OOM Guard | `MusicManager.cs` | `Implemented` |
| `FEAT-13` | `REQ-011` | 5-Theme System Tray Console with Stateful Buttons & Toast Feedback | `TrayConsoleWindow.cs`, `HotkeyConfig.cs` | `Implemented` |
| `FEAT-14` | `REQ-012` | Vulkan Mobile Fast Boot + OpenGL3 Fallback + Async Startup Pipeline | `project.godot`, `MainDesktopOverlay.cs` | `Implemented` |
| `FEAT-15` | `REQ-101` | Win32 `RegisterHotKey` Zero-Drop Sleep Hotkeys | `HotkeyConfig.cs` | `Proposed` |
| `FEAT-16` | `REQ-102` | Custom `.exe` Icon & Windows PE File Properties | `export_presets.cfg` | `Proposed` |
| `FEAT-17` | `REQ-103` | Optional Windows Startup Auto-Launch | `AppConfig.cs`, `TrayConsoleWindow.cs` | `Proposed` |
| `FEAT-18` | `REQ-104` | Authenticode Code Signing for Public Release | Build / Release Pipeline | `Proposed` |
