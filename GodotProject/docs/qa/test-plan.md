# Phase 9 — QA Test Plan (`FeitianDesktopFairy` v1.1)

* **Date**: 2026-12-30
* **Scope**: Non-destructive unit tests, build/dependency checks, and live exported-EXE behavioral verification on Windows 11 x64 (`NVIDIA GeForce RTX 2060`, dual-monitor `3440×1440` + `2160×3840`).
* **Safety Rule**: Never modify or delete user desktop `.lnk` files; run CLI recovery non-destructively against empty ledger.

| Test ID | Category | Target | Verification Method |
| :--- | :--- | :--- | :--- |
| `QA-UNIT-01` | Build | `FeitianDesktopFairy.csproj` | `dotnet build --nologo` (must be 0 warnings, 0 errors) |
| `QA-UNIT-02` | Unit Tests | `FeitianDesktopFairy.Tests` (13 xUnit cases) | `dotnet test --nologo` (AppConfig, HotkeyBinding, MusicManager, RecoveryLedger v0/v1/clamping/keying, AppLogger rotation) |
| `QA-SEC-01` | Dependencies | NuGet packages | `dotnet list package --vulnerable` (0 advisories) |
| `QA-LIVE-01` | CLI Recovery | `FeitianDesktopFairy.exe --restore-icons` | Process exits cleanly with `ExitCode=0` and logs completion to `app.log` |
| `QA-LIVE-02` | Overlay & Click-Through | Exported `FeitianDesktopFairy.exe` | `Responding=True`, `ExStyle=0x80800B0`, `LWA=True(a=255)`, `WindowFromPoint` passes through overlay |
| `QA-LIVE-03` | Single-Instance Guard | 2 concurrent `FeitianDesktopFairy.exe` launches | 2nd instance exits cleanly automatically while 1st stays alive |
| `QA-LIVE-04` | Rotating File Logger | `%APPDATA%\Godot\app_userdata\FeitianDesktopFairy\logs\app.log` | File exists and records startup GPU/OS + CLI + single-instance events |
| `QA-LIVE-05` | Multi-PC Matrix | Intel UHD / AMD Radeon iGPU & Windows 10 | Deferred to user multi-PC testing (`Not Run` on host) |
