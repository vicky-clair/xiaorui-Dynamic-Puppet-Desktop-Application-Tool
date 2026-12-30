# Phase 13 — Next-Version Requirements (`v1.2` Backlog)

* **Date**: 2026-12-30

## 1. Bug Fixes & Verification Gaps
- **`V12-BUG-01`**: Execute physical multi-PC verification matrix on Intel UHD laptop, AMD Radeon desktop, and Windows 10 x64 (`KI-001`).
- **`V12-BUG-02`**: Execute live forced-kill (`taskkill /F`) crash-replay verification on an isolated test desktop account (`QA-LIVE-06`).
- **`V12-DOC-01`**: Sync `scripts/README.md` to include `AppLogger.cs` (11 scripts total).

## 2. Enhancements (Pending Approval)
- **`REQ-101` (`TASK-OPT-002`)**: Replace 12 FPS sleep hotkey polling with Win32 `RegisterHotKey` for zero-drop responsiveness.
- **`REQ-102` (`TASK-OPT-001`)**: Embed custom golden-lotus `.ico` and Windows PE version metadata via `rcedit`.
- **`REQ-103` (`TASK-OPT-002`)**: Add optional "开机自启" (`HKCU\...\Run`) and "启动时最小化到托盘" settings.
- **`REQ-104` (`TASK-OPT-003`)**: Authenticode code signing for public distribution.
- **`V12-ENH-01`**: Add automated Win32/UI integration test harness covering `SkinManager`, `WallpaperManager`, and `AppConfig.Load/Save` end-to-end.

## 3. RFC — Architecture Change Proposals (Exploratory Only)
- **`RFC-001`**: Evaluate a GitHub Actions Windows build/test CI workflow (`dotnet build` + `dotnet test` on every PR/push) to prevent future regressions.
- **`RFC-002`**: Evaluate an optional lightweight native Win32/Direct2D host only if target devices require < 30 MB ZIP or < 0.5 s cold boot (not needed for v1.1/v1.2).
