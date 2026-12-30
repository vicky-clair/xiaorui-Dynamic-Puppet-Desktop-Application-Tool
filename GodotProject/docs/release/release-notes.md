# Release Notes — `FeitianDesktopFairy` v1.1

* **Date**: 2026-12-30
* **Package**: `FeitianDesktopFairy_Win64_Portable.zip` (Windows 10/11 64-bit, self-contained)

## Highlights
- **Data Safety & Single-Instance Protection (`M0`)**:
  - Added per-user Win32 named `Mutex` (`Local\FeitianDesktopFairy_SingleInstance`) so duplicate launches surface the existing console and exit cleanly without racing on desktop icons or config files.
  - Hardened crash-recovery ledger (`desktop_icon_ledger.json`, `SchemaVersion = 1`) with `Flush(true)` durability, duplicate-label multi-index handling, partial-recovery retention, virtual-desktop coordinate clamping, and standalone `FeitianDesktopFairy.exe --restore-icons` CLI recovery.
  - Added `SchemaVersion = 1` and atomic BOM-less UTF-8 `Flush(true)` writes to `app_config.json`.
- **Desktop Shell Resilience & Observability (`M1`)**:
  - Automatic detection of `explorer.exe` restarts and mid-session monitor/DPI topology changes.
  - Periodic re-verification of `WS_EX_LAYERED` + `LWA_ALPHA=255` after display resets.
  - Added bounded rotating file logger (`user://logs/app.log`, 3×1 MB) with global unhandled exception hooks and a one-click **「📂 打开运行日志目录」** button in Settings.
- **Broad-PC Compatibility & Licensing (`M2`)**:
  - Added **「纯观赏模式（不移动真实桌面图标）」** in Console Settings for PCs running third-party desktop organizers or strict AV/EDR rules.
  - Filtered invisible `DWMWA_CLOAKED` UWP/virtual-desktop windows from occlusion sleep and Z-order checks.
  - Bundled `THIRD_PARTY_NOTICES.txt` (Godot MIT + .NET MIT).
- **Quality Assurance**:
  - Expanded xUnit test suite to 13 passing test cases and remediated all 11 findings from Phase 10 independent code review.
