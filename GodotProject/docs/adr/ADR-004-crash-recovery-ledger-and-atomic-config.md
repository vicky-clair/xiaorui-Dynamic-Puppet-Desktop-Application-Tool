# ADR-004: Atomic Crash-Recovery Ledger & Atomic Configuration Persistence

* **Status**: `Accepted` (Implemented & Verified in v1.0)
* **Date**: 2026-12-30

## Context
Real Windows desktop icons are temporarily moved outside the virtual screen while knocked down. If the application crashes, is force-killed via Task Manager, or experiences a sudden reboot, in-memory tracking is lost and Explorer persists the offscreen icon positions. Similarly, non-atomic config writes risk wiping user settings on crash or antivirus lock.

## Decision
1. Maintain an atomic recovery ledger (`user://desktop_icon_ledger.json`) written via `.tmp` + `File.Move(..., overwrite: true)` *before* moving any icon offscreen, keyed by stable desktop `Label` + original virtual-screen `(ScreenX, ScreenY)`.
2. Replay and clear leftover ledger entries at the start of `_Ready()` (`RecoverStrandedIconsFromLedger()`), re-resolving live `SysListView32` indices by label in case desktop files changed.
3. Persist `user://app_config.json` atomically via `.tmp` + `File.Move`, back up corrupt files to `.bak` on load error, and sanitize null hotkeys / out-of-range numeric fields.

## Consequences
- **Positive**: Eliminates permanent desktop icon stranding after crashes and protects user settings from truncation or corruption.
- **Trade-offs**: Adds tiny synchronous JSON write (~1 ms) per icon knockdown/restore; if a user manually renames a hidden icon's file while it is offscreen, label matching cannot identify the renamed item.
