# Phase 12 — Architecture & Documentation Drift Report

* **Date**: 2026-12-30
* **Baseline Compared**: Phase 3 (`system-architecture.md`, `ADR-001..004`) vs. v1.1 Implemented Code (`GodotProject/scripts/*.cs`)

| Area | Classification | Details |
| :--- | :---: | :--- |
| Single-Instance Win32 Mutex (`ARCH-001`) | `Approved Change` | Implemented in `Win32DesktopBridge.cs` & `MainDesktopOverlay.cs` per Phase 5 `M0` resolution. |
| Headless `--restore-icons`, `Flush(true)`, Multi-Index Ledger & Clamping (`ARCH-002`, `ARCH-003`) | `Approved Change` | Implemented in `Win32DesktopBridge.cs` & `MainDesktopOverlay.cs`; unit-tested & CLI-verified. |
| Explorer Restart & Display Topology Resilience (`ARCH-004`, `ARCH-005`, `ARCH-006`) | `Approved Change` | Implemented in `MainDesktopOverlay.cs` (`_shellHealthTimer`) & `Win32DesktopBridge.cs`. |
| Rotating File Logger (`AppLogger.cs`, `ARCH-007`) | `Approved Change` | New module `scripts/AppLogger.cs` added per `TASK-V11-006`; `scripts/README.md` should include `AppLogger.cs` in next doc sync. |
| JSON `SchemaVersion = 1` (`ARCH-008`) | `Approved Change` | Added to `AppConfig` and `IconRecoveryLedgerFile`; v0 backward compatibility unit-tested. |
| `VisualOnlyMode` & `DWMWA_CLOAKED` Filter (`ARCH-009`, `ARCH-011`) | `Approved Change` | Implemented across `AppConfig.cs`, `MainDesktopOverlay.cs`, `TrayConsoleWindow.cs`, `Win32DesktopBridge.cs`; `THIRD_PARTY_NOTICES.txt` bundled. |
| `scripts/README.md` LOC/File Count | `Documentation Drift` | Lists 10 scripts (pre-`AppLogger.cs`); actual count is now **11 scripts**. |
| Intel UHD / AMD Radeon iGPU & Windows 10 Verification | `Unverified` | Still pending physical testing on non-NVIDIA / Win10 hardware (`KI-001`). |
| Unapproved Architecture Drift | **None** | Zero unapproved frameworks, network calls, or dependency additions. |
