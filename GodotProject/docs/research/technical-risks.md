# Phase 2 — Technical Risks & Mitigations

* **Date**: 2026-12-30

| Risk ID | Risk Description | Likelihood | Impact | Current Mitigation | Verification Status |
| :--- | :--- | :---: | :---: | :--- | :---: |
| `RISK-01` | **Third-party desktop organizers** (Wallpaper Engine, Fences, 360/Tencent Desktop) hijack `WorkerW`/`SysListView32`, preventing real icon movement or hiding the overlay behind custom desktop layers. | High | Medium | Detects failure and shows actionable guidance in Console banner; falls back gracefully without crashing. (`OQ-002` tracks optional Visual-Only mode.) | `Unverified` on 3rd-party desktop tools |
| `RISK-02` | **Windows Desktop Auto-Arrange enabled** snaps moved icons immediately back to original grid slots. | High | Low | `IsDesktopAutoArrangeEnabled()` checks `LVS_AUTOARRANGE` and displays prominent amber top banner guiding user to uncheck it. | `Verified` |
| `RISK-03` | **Antivirus / SmartScreen false positive** on unsigned `.exe` using `OpenProcess`/`VirtualAllocEx`/`WriteProcessMemory` against `explorer.exe`. | Medium | Medium | All `VirtualAllocEx` pointers null-checked; clean error message shown if blocked. Commercial Authenticode signing tracked in `REQ-104`. | `Unverified` across 3rd-party AV suites |
| `RISK-04` | **Abnormal crash / power loss leaving desktop icons offscreen**. | Low | High | **Mitigated in v1.0**: Atomic recovery ledger (`user://desktop_icon_ledger.json`) persisted *before* moving any icon; replayed on next startup by stable label across all `SysListView32` items; `ProcessExit` hook added. | `Verified` (code & build); crash-replay manual test `Unverified` |
| `RISK-05` | **GPU driver / iGPU differences (Intel UHD, AMD Radeon, dual-GPU laptops)** with Vulkan per-pixel transparency + `WS_EX_LAYERED`. | Medium | High | `rendering_device/fallback_to_opengl3=true` enabled; deferred 5-frame layered activation avoids DWM blank surface. | `Verified` on NVIDIA RTX 2060; `Unverified` on Intel/AMD iGPU |
| `RISK-06` | **Sleep-mode 12 FPS hotkey polling** may drop quick taps (< 83 ms) when hidden or occluded. | Low | Low | Acceptable for v1.0; Win32 `RegisterHotKey` tracked as `REQ-101`. | `Verified` limitation |
| `RISK-07` | **Zero UI/Win32 automated integration tests** (only pure-logic unit tests exist: 8/8 passing). | Medium | Medium | Core config/hotkey/MP3 logic covered by `FeitianDesktopFairy.Tests`; Win32 & UI changes require manual/scripted smoke verification until harness expands. | `Verified` |
