# Phase 1 — Open Questions (`OQ-*`)

* **Date**: 2026-12-30
* **Purpose**: Track unresolved product, distribution, and compatibility decisions requiring user confirmation before v1.1+.

| ID | Category | Question | Current Default / Behavior | Impact if Changed | Status |
| :--- | :--- | :--- | :--- | :--- | :---: |
| `OQ-001` | Distribution | Will `FeitianDesktopFairy` be shared only with friends/internal testers, or published publicly online? | Unsigned portable ZIP (`68.16 MB`) | Public release strongly benefits from Authenticode signing (`REQ-104`) and a custom `.ico` (`REQ-102`). | `Open` |
| `OQ-002` | Multi-PC Compatibility | On target PCs running third-party desktop organizers (Wallpaper Engine, Fences, 360/Tencent Desktop), should the app offer a "Demo Overlay Mode" (visual-only without moving real icons) when `SysListView32` is hijacked? | Currently falls back to 6 demo icons if `SysListView32` cannot be found | Adding an explicit non-destructive "Visual Companion Only" toggle avoids confusing users of third-party desktop organizers. | `Open` |
| `OQ-003` | Startup UX | Should the app start minimized to the System Tray (showing only the fairy on the desktop), or always open the Console Window on launch? | Opens Console Window on launch | Starting minimized-to-tray (optional checkbox) is cleaner for daily auto-start users (`REQ-103`). | `Open` |
| `OQ-004` | Sleep Hotkeys | Is 12 FPS `GetAsyncKeyState` polling acceptable while hidden/occluded, or should we migrate to Win32 `RegisterHotKey` (`REQ-101`)? | 12 FPS polling (quick taps < 83 ms may be missed while sleeping) | `RegisterHotKey` guarantees 100% instant hotkey response even at 0% polling CPU, at the cost of a small native WndProc hook. | `Open` |
| `OQ-005` | Asset Licensing | Are the AI-generated Dunhuang Feitian pose sprites intended for personal/free distribution or commercial monetization? | Bundled in `skins/dunhuang_feitian_photoreal/` | Commercial sale requires confirming asset terms/IP clearance and optionally commissioning original artist packs. | `Open` |
