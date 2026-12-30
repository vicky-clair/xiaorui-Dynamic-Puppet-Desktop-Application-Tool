# Phase 10 — Independent Code Quality Review (`v1.1` M0–M2)

* **Reviewer Role**: Fresh-Context Read-Only Reviewer (`research` subagent)
* **Date**: 2026-12-30
* **Scope**: `AppLogger.cs`, `AppConfig.cs`, `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs`, `TrayConsoleWindow.cs`, `CoreLogicTests.cs`
* **Initial Verdict**: `Conditional Pass` (**2 High**, **5 Medium**, **4 Low** — **all 11 items remediated & re-verified before Phase 11 Release**)

---

## 1. Findings & Post-Review Remediation Status

| ID | Severity | Location | Root Cause Summary | Post-Review Status |
| :--- | :---: | :--- | :--- | :---: |
| `CQ-001` | **High** | `MainDesktopOverlay.cs:82-101, 367` | Early `GetTree().Quit()` in `--restore-icons` and second-instance paths did not call `SetProcess(false)` / `SetProcessInput(false)`, risking `_Process()` NRE before shutdown completes. | `Resolved` (added `SetProcess(false)`/`SetProcessInput(false)` + null guard in `_Process`) |
| `CQ-002` | **High** | `Win32DesktopBridge.cs:416-476` | `BuildLiveLabelIndexMap` mapped only `firstIndex` per label and `RecoverStrandedIconsFromLedger` unconditionally wiped the ledger even on partial recovery. | `Resolved` (multi-index `List<int>` per label + retain unrecovered entries on partial recovery) |
| `CQ-003` | Medium | `MainDesktopOverlay.cs:82-92` | CLI `--restore-icons` ran before `TryAcquireSingleInstanceMutex()`, risking race with a live instance. | `Resolved` (acquires Mutex before CLI restore; aborts cleanly if live instance holds Mutex) |
| `CQ-004` | Medium | `MainDesktopOverlay.cs:449-456` | `_shellHealthTimer` looped every 3s in 6-demo-icon fallback mode when `SysListView32` was absent. | `Resolved` (gated on `_hasRealDesktopIcons`) |
| `CQ-005` | Medium | `MainDesktopOverlay.cs:449-456` | Explorer restart path did not clear stale `_movedIcons` or replay recovery ledger. | `Resolved` (calls `ResetMovedIconsAndRecoverOnExplorerRestart()`) |
| `CQ-006` | Medium | `MainDesktopOverlay.cs:186, 256, 956` | `VisualOnlyMode` bypassed on monitor switch and in-flight scan race; stale warning not cleared. | `Resolved` (gated all `explorer.exe` IPC on `!_cfg.VisualOnlyMode` + bumped `_iconScanGeneration` + cleared warning) |
| `CQ-007` | Medium | `Win32DesktopBridge.cs:270-296` | Unsynchronized cross-thread `ReleaseMutex()` in `ProcessExit` and silent catch in `TryAcquireSingleInstanceMutex`. | `Resolved` (`Interlocked.Exchange`, owner-thread check, `AppLogger.Warn`) |
| `CQ-008` | Low | `AppConfig.cs:188`, `Win32DesktopBridge.cs:367` | `Encoding.UTF8` emitted UTF-8 BOM. | `Resolved` (`new UTF8Encoding(false)`) |
| `CQ-009` | Low | `AppLogger.cs:20-26` | Lazy `_logDir` init could call `ProjectSettings.GlobalizePath` off-thread in unhandled exception hook. | `Resolved` (eagerly initialized on main thread inside `InstallGlobalExceptionHooks()`) |
| `CQ-010` | Low | `Win32DesktopBridge.cs:666-695` | `HasNormalAppBelowOverlay()` did not exclude `DWMWA_CLOAKED` windows. | `Resolved` (added `DWMWA_CLOAKED` check) |
| `CQ-011` | Low | `TrayConsoleWindow.cs:788-793` | Clicking "飘带扫落图标" in `VisualOnlyMode` showed misleading sweep toast. | `Resolved` (shows explicit `VisualOnlyMode` info toast) |

---

## 2. Factual Automated Test Coverage Snapshot (No Fabricated %)

- **Test Suite**: `Tests/FeitianDesktopFairy.Tests/CoreLogicTests.cs` (**13 passing xUnit test cases**)
- **Partially Tested Production Files (5 / 11)**:
  - `AppConfig.cs` (`NormalizePath`, `TryAddWallpaperFolder`, `Sanitize`, `SchemaVersion`, `VisualOnlyMode`)
  - `AppLogger.cs` (`WriteEntry`, `RotateLogs`)
  - `HotkeyConfig.cs` (`HotkeyBinding.ToDisplayString`, `VkToName`)
  - `MusicManager.cs` (`LooksLikeMp3`)
  - `Win32DesktopBridge.cs` (`ParseRecoveryLedgerJson`, `MakeLedgerKey`, `ClampToVirtualWorkArea`)
- **Zero-Test Production Files (6 / 11)**:
  - `MainDesktopOverlay.cs`, `TrayConsoleWindow.cs`, `DesktopIconBody.cs`, `PhotorealFairy2D.cs`, `SkinManager.cs`, `WallpaperManager.cs`
