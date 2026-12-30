# Phase 6 — Milestones (`v1.1` Hardening & Public-Release Readiness)

* **Baseline**: `v1.0` Portable (Shipped & Verified on Windows 11 x64 NVIDIA)
* **Gate Rule**: Execute strictly one milestone at a time; stop and verify at every milestone boundary (`M0` → verify → wait for approval → `M1` → `M2`).

| Milestone | Theme | Included Tasks | Exit Criteria |
| :---: | :--- | :--- | :--- |
| **`M0`** | Data Safety & Single-Instance Hardening | `TASK-V11-001`, `TASK-V11-002`, `TASK-V11-007` | Single-instance `Mutex` prevents duplicate launch races; `--restore-icons` CLI + `Flush(true)` + composite ledger key + work-area clamping verified via real `taskkill /F` test; `schemaVersion = 1` in both JSON files; `dotnet test` 100% green. |
| **`M1`** | Desktop Shell Resilience & Observability | `TASK-V11-003`, `TASK-V11-004`, `TASK-V11-005`, `TASK-V11-006` | Clean recovery from `explorer.exe` restart (`TaskbarCreated`); safe handling of mid-session DPI / monitor hot-plug; layered attribute re-verification on display reset; bounded rotating file logger (`user://logs/`) + "Open Logs" UI button. |
| **`M2`** | Broad-PC Compatibility & Release Polish | `TASK-V11-008`, `TASK-V11-009` | Optional "Visual Companion Only" mode (zero `OpenProcess`/`VirtualAllocEx`) for third-party desktop organizers; `DWMWA_CLOAKED` occlusion filter; `THIRD_PARTY_NOTICES.txt` bundled in `Release/`; Intel/AMD iGPU + Windows 10 smoke matrix passed. |
| **`Optional`** | Unapproved Enhancements (`TASK-OPT-*`) | `TASK-OPT-001` ~ `TASK-OPT-003` | Isolated pending explicit user approval (PE `.ico` metadata, `RegisterHotKey` sleep hotkeys, Windows Startup toggle & Authenticode signing). |
