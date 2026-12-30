# Phase 3 — System Architecture (`FeitianDesktopFairy`)

* **Project**: `FeitianDesktopFairy` (Windows 10/11 x64 Portable Desktop Companion)
* **Date**: 2026-12-30
* **Status**: `Baseline Architecture (v1.0)` — strictly reflects implemented & verified system; no unapproved new selections introduced.

---

## 1. High-Level System Architecture

```mermaid
flowchart LR
    subgraph OS["Windows 10/11 Desktop Shell"]
        Explorer["explorer.exe<br/>(Progman / SysListView32)"]
        DWM["Windows DWM<br/>(Compositor & Z-Order)"]
        ShellCOM["Windows Shell COM<br/>(IShellFolder / IShellItemImageFactory / IDesktopWallpaper)"]
    end

    subgraph App["FeitianDesktopFairy.exe (Godot 4.4.1 .NET 8)"]
        Main["MainDesktopOverlay<br/>(Choreography & Lifecycle)"]
        Fairy["PhotorealFairy2D<br/>(Layer 5: 4 Poses + 3 Silk Ribbons + Sparkles)"]
        Icons["DesktopIconBody[]<br/>(Layer 10: Fallen Icon Physics & Interaction)"]
        Bridge["Win32DesktopBridge<br/>(P/Invoke + COM + Recovery Ledger)"]
        Console["TrayConsoleWindow<br/>(Separate Non-Embedded Window + Tray Icon)"]
        WP["WallpaperManager<br/>(Async Scan + WebP Cache)"]
        Music["MusicManager<br/>(Async MP3 Player)"]
        Skin["SkinManager<br/>(External skins/ Loader)"]
        Cfg["AppConfig<br/>(Atomic JSON Persistence)"]
    end

    Main --> Fairy
    Main --> Icons
    Main --> Bridge
    Main --> Console
    Main --> WP
    Main --> Music
    Main --> Skin
    Main --> Cfg
    WP --> Bridge
    Bridge <--> Explorer
    Bridge <--> DWM
    Bridge <--> ShellCOM
```

---

## 2. Choreography State Machine (`MainDesktopOverlay.cs`)

```mermaid
stateDiagram-v2
    [*] --> IdleHover
    IdleHover --> WhipPositioning : AutoPatrol or Manual Sweep
    WhipPositioning --> WhipExtend : Arrived at Aim Spot
    WhipExtend --> WhipRetract : Impact Fired (Hide Real Icon + Spawn Fallen Body)
    WhipRetract --> WhipOopsReaction : Ribbons Retracted
    WhipOopsReaction --> IdleHover : 1.45s Surprised Glance Done
    IdleHover --> PickupFlyToIcon : Fallen >= Threshold or Manual Restore
    PickupFlyToIcon --> PickupGrabPause : Reached Fallen Icon
    PickupGrabPause --> PickupCarryToSlot : Attached to Fairy Palm
    PickupCarryToSlot --> PickupPlacePause : Reached Original Desktop Slot
    PickupPlacePause --> PickupFlyToIcon : More Fallen Icons
    PickupPlacePause --> IdleHover : All Restored
```

- **Interrupt Safety**: Any interruption during `Pickup*` calls `ReleaseCarriedPickupTarget()` (`DesktopIconBody.DetachFromFairyHand()`), releasing the icon smoothly back into gravity so no icon can ever freeze mid-air.

---

## 3. Concurrency & Threading Model

| Thread / Execution Context | Responsibilities | Synchronization & Safety Invariants |
| :--- | :--- | :--- |
| **Godot Main Thread** | Scene rendering, input handling, choreography, `TrayConsoleWindow` UI, `ImageTexture` creation, `HideRealIcon`/`RestoreRealIcon` | All Godot `Node`/`ImageTexture` mutations happen strictly on the main thread. |
| **Dedicated STA Worker Thread (`DesktopIconScanSTA`)** | `Win32DesktopBridge.ReadRealDesktopIcons()` (`IShellFolder` COM + `SysListView32` IPC) | Runs with `ApartmentState.STA` on Windows; never creates GPU `ImageTexture` or calls `GD.Print`; marshals results back via `Callable.From(...).CallDeferred()` guarded by monotonic `_iconScanGeneration`. |
| **.NET ThreadPool (`Task.Run`)** | Secondary skin pose PNG decode (`PhotorealFairy2D`), recursive wallpaper scan (`WallpaperManager`), MP3 file read (`MusicManager`) | Pure CPU/disk I/O only; every async callback checks monotonic generation/request version (`_skinLoadGeneration`, `_requestVersion`, `_loadVersion`) and `IsInstanceValid(this)` before applying on the main thread. |

---

## 4. Data Persistence & Crash Recovery

| File | Location | Write Mechanism | Recovery Strategy |
| :--- | :--- | :--- | :--- |
| User Configuration | `user://app_config.json` | Atomic `.tmp` write + `File.Move(..., overwrite: true)` | On corrupt JSON load, backs up to `app_config.json.bak` and sanitizes defaults (`AppConfig.Sanitize()`). |
| Desktop Icon Crash Ledger | `user://desktop_icon_ledger.json` | Atomic `.tmp` write + `File.Move(..., overwrite: true)` before hiding any real icon | Replayed on startup (`RecoverStrandedIconsFromLedger()`) by matching stable `Label` across all `SysListView32` items regardless of monitor bounds; removed once restored. |
| Transcoded WebP Wallpapers | `user://wallpaper_cache/monitor_{slot}_{hash}.png` | Atomic `.tmp.png` write + `File.Move`, pruning superseded slot files | Self-healing cache; regenerated automatically if deleted. |

---

## 5. Security & Trust Boundaries

- **Zero Network Access**: The application makes zero outbound HTTP/socket connections at runtime.
- **Process Boundary (`explorer.exe`)**: Cross-process memory operations (`OpenProcess`, `VirtualAllocEx`, `WriteProcessMemory`) strictly null-check every allocation, free all remote blocks in `finally`, and operate exclusively on `SysListView32` item positions/labels.
- **Shell Execution Guard**: Double-clicking fallen icons uses non-blocking `OS.CreateProcess("explorer.exe", ...)` for `::` CLSID virtual folders and requires `Path.IsPathFullyQualified` + file/directory existence before calling `OS.ShellOpen`.
- **Untrusted User Assets**: `skin.json` caps file size at 64 KB and validates all hex colors with `Color.HtmlIsValid`; MP3 import enforces a 4-byte ID3/MPEG sync header pre-check and a 100 MB OOM cap.

---

## 6. Explicitly N/A Architecture Sections

- **Cloud Backend / Microservices / REST & GraphQL APIs**: `N/A` — 100% local offline Windows desktop application.
- **Relational / NoSQL Database & Schema Migrations**: `N/A` — uses lightweight atomic JSON files under `user://`.
- **Docker / Kubernetes / Container Orchestration**: `N/A` — relies directly on Windows DWM, Win32 `SysListView32`, and Windows Shell COM.
- **Authentication / Multi-Tenancy**: `N/A` — single-user local desktop companion.
