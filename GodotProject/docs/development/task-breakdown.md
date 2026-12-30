# Phase 6 — Task Breakdown (`v1.1` Approved Architecture Items & Isolated Optionals)

* **Rule**: Each task touches at most 1–3 cohesive modules, includes explicit acceptance criteria and test requirements.

## Core Milestones (`M0` ~ `M2`)

| TASK-ID | Milestone | Addresses | Modules (≤ 3) | Dependencies | Acceptance & Test Requirement |
| :--- | :---: | :--- | :--- | :---: | :--- |
| `TASK-V11-001` | `M0` | `ARCH-001` | `MainDesktopOverlay.cs`, `Win32DesktopBridge.cs` | None | Acquire `Local\FeitianDesktopFairy_SingleInstance` named `Mutex` at boot; second launch exits cleanly without reading/writing ledger or icons; unit/smoke test verifies second instance exits cleanly. |
| `TASK-V11-002` | `M0` | `ARCH-002`, `ARCH-003` | `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs` | `TASK-V11-001` | Add `--restore-icons` pre-UI CLI flag, `FileStream.Flush(true)` before `File.Move`, corrupt ledger `.bak` backup, composite (`Label` + `FilePath`) key, and virtual-screen clamping; verified via real `taskkill /F` replay test + unit test for clamping/composite matching. |
| `TASK-V11-007` | `M0` | `ARCH-008` | `AppConfig.cs`, `Win32DesktopBridge.cs` | None | Add `SchemaVersion = 1` to `AppConfig` and `IconRecoveryEntry` ledger wrapper with backward-compatible load of v0 files; unit test v0→v1 migration. |
| `TASK-V11-003` | `M1` | `ARCH-004` | `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs` | `M0` | Detect `SysListView32` invalidation (`!IsWindow`) / `explorer.exe` PID change; reconcile fallen icons, re-resolve `SysListView32`, re-apply `HWND_BOTTOM` + layered attributes. |
| `TASK-V11-004` | `M1` | `ARCH-005` | `MainDesktopOverlay.cs`, `Win32DesktopBridge.cs` | `M0` | Periodically verify target monitor rect & DPI work area; re-anchor to Primary if selected monitor disconnects and recompute safe taskbar floor. |
| `TASK-V11-005` | `M1` | `ARCH-006` | `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs` | `TASK-V11-004` | Re-verify `WS_EX_LAYERED` + `LWA_ALPHA=255` after display changes; log active renderer (`Vulkan` vs `OpenGL3`); verify on Intel/AMD iGPU + Win10. |
| `TASK-V11-006` | `M1` | `ARCH-007` | New `AppLogger.cs`, `MainDesktopOverlay.cs`, `TrayConsoleWindow.cs` | None | Bounded rotating log files (`user://logs/`, max 3×1 MB); hook `UnhandledException` & `UnobservedTaskException`; add "打开日志目录" button in Settings. |
| `TASK-V11-008` | `M2` | `ARCH-009`, `OQ-002` | `AppConfig.cs`, `MainDesktopOverlay.cs`, `TrayConsoleWindow.cs` | `M1` | Add optional "纯观赏模式（不移动真实桌面图标）" toggle that skips all `OpenProcess`/`VirtualAllocEx` calls for third-party desktop organizers / strict AV. |
| `TASK-V11-009` | `M2` | `ARCH-011` | `Win32DesktopBridge.cs`, `Release/THIRD_PARTY_NOTICES.txt` | None | Filter `DWMWA_CLOAKED` windows via `DwmGetWindowAttribute` in `IsTargetMonitorOccluded()`; bundle Godot MIT + .NET MIT notices in `Release/`. |

---

## Isolated Optional Tasks (Unapproved — Require Explicit User Approval)

| TASK-ID | Linked `REQ-*` / `OQ-*` | Scope | Notes |
| :--- | :--- | :--- | :--- |
| `TASK-OPT-001` | `REQ-102` | Custom golden-lotus `.ico` + Windows PE version metadata via `rcedit` | Requires `.ico` asset & `rcedit` configured in Godot Editor. |
| `TASK-OPT-002` | `REQ-101`, `REQ-103` | Win32 `RegisterHotKey` sleep hotkeys + Windows Startup toggle (`HKCU\...\Run`) + "Start Minimized to Tray" | Modifies Windows user startup registry key when user enables toggle. |
| `TASK-OPT-003` | `REQ-104`, `OQ-001` | Commercial Authenticode code signing for public distribution | Requires user-supplied code-signing certificate. |
