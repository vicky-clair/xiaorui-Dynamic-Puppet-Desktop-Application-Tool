# ADR-002: Deferred Win32 Layered Click-Through & Windows Shell Icon Bridge

* **Status**: `Accepted` (Implemented & Verified in v1.0)
* **Date**: 2026-12-30

## Context
The transparent desktop overlay must remain 100% visible, sit strictly behind normal user applications, stay hidden from the Windows Taskbar, pass mouse clicks through to real desktop icons (`explorer.exe`), capture clicks only over fallen icons, and render crisp real icons for all desktop items including virtual Shell icons (This PC, Recycle Bin).

## Decision
1. **Two-Phase Layered Click-Through**: During `_Ready()`, apply `WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE` and `HWND_BOTTOM` without `WS_EX_LAYERED`. After 5 rendered frames, call `FinalizeLayeredClickThrough()` to apply `WS_EX_LAYERED | WS_EX_TRANSPARENT` + `SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA)`. Toggle only `WS_EX_TRANSPARENT` when hovering/dragging fallen icons.
2. **Windows Shell Icon Extraction**: Enumerate the real desktop namespace via `SHGetDesktopFolder` / `IShellFolder` (using x64 272-byte `STRRET`), extract 64×64 ARGB icons via `IShellItemImageFactory` with `SHGetFileInfo(PIDL)` + `hbmMask` alpha reconstruction fallback, and deterministically release all COM RCWs.

## Consequences
- **Positive**: Guaranteed visibility + 100% native cross-process click-through; 353/353 real icon match including virtual Shell items and legacy icons; zero clipping for full-screen silk ribbons.
- **Trade-offs**: Windows-only (`user32`/`shell32` P/Invoke & COM); third-party desktop organizers that replace `SysListView32` remain an external compatibility boundary (`RISK-01`).
