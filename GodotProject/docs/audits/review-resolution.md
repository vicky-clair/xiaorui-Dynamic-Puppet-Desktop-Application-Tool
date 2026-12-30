# Phase 5 — Architecture Review Resolution & Baseline Convergence

* **Date**: 2026-12-30
* **Governance Rule**: Planned code fixes are strictly marked `Accepted` (pending v1.1 milestone execution), NEVER `Resolved`. Only pure documentation fixes already edited and verified are marked `Resolved`.

---

## Resolution Matrix (`ARCH-001` ~ `ARCH-011`)

| ID | Severity | Decision | Target Milestone / Task | Resolution Notes |
| :--- | :---: | :---: | :--- | :--- |
| `ARCH-001` | Critical | **`Accepted`** | `M0` / `TASK-V11-001` | Add per-user Win32 named `Mutex` (`Local\FeitianDesktopFairy_SingleInstance`) on startup before touching ledger or icons. |
| `ARCH-002` | Critical | **`Accepted`** | `M0` / `TASK-V11-002` | Add `--restore-icons` CLI hook, `FileStream.Flush(true)` durability, corrupt ledger `.bak` backup, and execute real `taskkill /F` crash-replay QA test. |
| `ARCH-003` | High | **`Accepted`** | `M0` / `TASK-V11-002` | Upgrade ledger key to composite (`Label` + Shell parsing path) and clamp restored coords into active virtual work area. |
| `ARCH-004` | High | **`Accepted`** | `M1` / `TASK-V11-003` | Detect `explorer.exe` restart (`IsWindow` / PID / `TaskbarCreated`) and cleanly re-bind `SysListView32`, Z-order, and tray icon. |
| `ARCH-005` | High | **`Accepted`** | `M1` / `TASK-V11-004` | Handle mid-session DPI / resolution / monitor hot-plug changes by re-anchoring to Primary if disconnected and recomputing taskbar bounds. |
| `ARCH-006` | High | **`Accepted`** | `M1` / `TASK-V11-005` | Add periodic/reset verification of `WS_EX_LAYERED` + `LWA_ALPHA=255`; schedule Intel/AMD iGPU + Win10 matrix verification. |
| `ARCH-007` | Medium | **`Accepted`** | `M1` / `TASK-V11-006` | Add rotating file logger (`user://logs/`) + global unhandled exception hooks + "Open Logs" action in Settings. |
| `ARCH-008` | Medium | **`Accepted`** | `M0` / `TASK-V11-007` | Add `schemaVersion = 1` to `app_config.json` and `desktop_icon_ledger.json`; local Git is already initialized (`TASK-009`). |
| `ARCH-009` | Medium | **`Accepted`** | `M2` / `TASK-V11-008` | Add optional "Visual Companion Only" mode (zero `OpenProcess`/`VirtualAllocEx`) for third-party desktop organizer / strict EDR environments. |
| `ARCH-010` | Medium | **`Resolved`** | Immediate Doc Sync | Updated `docs/SITEMAP.md` to match current v1.0 baseline (Git initialized, 8/8 xUnit tests passing, crash ledger implemented). |
| `ARCH-011` | Low | **`Accepted`** | `M2` / `TASK-V11-009` | Bundle `THIRD_PARTY_NOTICES.txt` (Godot MIT + .NET MIT) in `Release/` and filter `DWMWA_CLOAKED` windows in occlusion check. |
