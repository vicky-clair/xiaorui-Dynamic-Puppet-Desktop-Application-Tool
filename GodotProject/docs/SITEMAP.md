# FeitianDesktopFairy — Project SITEMAP (EGM Phase 0 Knowledge Map)

* **Project Root**: `C:\XMWJJ\U3Dfenitiang\`
* **Active Godot Project**: `C:\XMWJJ\U3Dfenitiang\GodotProject\`
* **Release Output**: `C:\XMWJJ\U3Dfenitiang\Release\FeitianDesktopFairy\` & `FeitianDesktopFairy_Win64_Portable.zip`
* **Tech Stack**: Godot 4.4.1 (.NET / C# `net8.0`), Vulkan Mobile renderer (with automatic OpenGL 3.3 fallback), Windows 10/11 x64 Win32 P/Invoke & Shell COM (`IShellFolder`, `IShellItemImageFactory`, `IDesktopWallpaper`)
* **Version Control**: Local Git initialized (`C:\XMWJJ\U3Dfenitiang\.git`, with `.gitignore`)
* **Automated Test Suite**: **xUnit 2.9.2** (`Tests/FeitianDesktopFairy.Tests/`, **8 / 8 passing** — covers `AppConfig`, `HotkeyBinding`, `MusicManager`; Win32/UI integration tests planned in v1.1)
* **Last Updated**: 2026-12-30 (EGM Mode B Phases 0–7 complete; v1.0 hardening complete)

---

## 1. Repository Directory Map

| Path | Status | Purpose | Contract Doc |
| :--- | :--- | :--- | :--- |
| `GodotProject/scenes/` | Active | Godot scene tree (`Main.tscn` — pure 2D overlay layers) | [scenes/README.md](../scenes/README.md) |
| `GodotProject/scripts/` | Active | All 10 production C# modules (5,581 LOC) + 1 orphan `.uid` | [scripts/README.md](../scripts/README.md) |
| `GodotProject/skins/` | Active | External hot-swappable photorealistic 2.5D pose PNG packs | [skins/README.md](../skins/README.md) |
| `GodotProject/assets/` | Empty | Legacy placeholder directory (previously held removed 3D `.glb` assets) | — |
| `GodotProject/docs/` | Phase 0 | EGM governance documentation, `SITEMAP.md`, and audit reports | This file |
| `Release/FeitianDesktopFairy/` | Built Artifact | Portable Windows x64 standalone `.exe` + self-contained `.NET 8` runtime + `skins/` | [Release/README.md](../../Release/README.md) |
| `Unity_Scripts/` | Legacy / Unused | Earlier Unity C# prototype (`FeitianCharacterController.cs`, `FeitianRibbonSpringBone.cs`), not part of Godot build | — |

---

## 2. Architecture Overview (Verified Against Real Source)

```mermaid
flowchart TD
    Main["MainDesktopOverlay.cs<br/>(Root Orchestrator & Choreography)"]
    Fairy["PhotorealFairy2D.cs<br/>(4-Pose Crossfade + 3 Silk Ribbons + Sparkles)"]
    Icon["DesktopIconBody.cs<br/>(Fallen Icon Physics, Roll, Drag, Double-Click)"]
    Win32["Win32DesktopBridge.cs<br/>(Z-Order, Layered Click-Through, Shell Icons, IDesktopWallpaper)"]
    Console["TrayConsoleWindow.cs<br/>(System Tray + 5-Theme Multi-Tab Console UI)"]
    Wallpaper["WallpaperManager.cs<br/>(Folder Scan, Slideshow, WebP Cache)"]
    Music["MusicManager.cs<br/>(Unlimited MP3 Async Loader & Player)"]
    Skin["SkinManager.cs<br/>(External skins/ Discovery & skin.json)"]
    Hotkey["HotkeyConfig.cs<br/>(Global GetAsyncKeyState Hotkeys)"]
    Cfg["AppConfig.cs<br/>(user://app_config.json Persistence)"]

    Main --> Fairy
    Main --> Icon
    Main --> Win32
    Main --> Console
    Main --> Wallpaper
    Main --> Music
    Main --> Skin
    Main --> Hotkey
    Main --> Cfg
    Wallpaper --> Win32
    Console --> Skin
    Console --> Wallpaper
    Console --> Hotkey
    Console --> Cfg
```

---

## 3. Verified vs. Unimplemented / Missing Capabilities

### Verified Implemented Features
- **Single-Monitor Transparent Desktop Overlay**: Strictly restricted to one user-selected monitor (default Primary), positioned behind normal application windows (`HWND_BOTTOM` + `WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`), deferred `WS_EX_LAYERED | WS_EX_TRANSPARENT` + `LWA_ALPHA=255` after 5 frames for guaranteed visibility + OS-level click-through.
- **Photorealistic 4-Pose Dunhuang Feitian**: `pose_idle.png`, `pose_whip.png`, `pose_oops.png`, `pose_pickup.png` + 3 real-time procedural translucent silk ribbons + golden stardust sparkles.
- **Real Desktop Icon Interaction**: Reads real `SysListView32` icons + Windows Shell `IShellFolder` / `IShellItemImageFactory` (353/353 matched on host), hides real icon offscreen with zero-duplicate verification, bounces & rolls fallen icon into non-overlapping unobstructed space above the Windows Taskbar, supports mouse drag/fling and double-click launch, and sequentially hand-carries fallen icons back to exact original slots.
- **Multi-Monitor Wallpaper Slideshow**: Native Windows `IDesktopWallpaper` COM API supporting `SyncAll / Independent / SpanAcross / PrimaryOnly`, folder auto-scan, `.webp` transcoding, countdown, and one-click clear.
- **Background MP3 Music Player**: Async MP3 loader with loop, volume, and auto-mute when occluded.
- **5-Theme System Tray & Console UI**: Hidden from Windows Taskbar, hero avatar header, segmented tabs, custom vector checkboxes, stateful action buttons, live toast feedback, and customizable global hotkeys.
- **Fast Startup**: Vulkan Mobile renderer (`~1.8–2.2s` warm launch) with `fallback_to_opengl3=true`, async desktop icon STA scan, async 3-pose decode, async wallpaper/MP3 load, and lazy tab construction.

### Verified Remaining Governance / Future Items (v1.1 Roadmap)
- **Single-Instance Mutex & Headless Crash-Replay CLI (`--restore-icons`)**: Planned in `M0` (`ARCH-001`, `ARCH-002`).
- **Explorer Restart & Mid-Session DPI/Hot-Plug Handling**: Planned in `M1` (`ARCH-004`, `ARCH-005`).
- **Intel/AMD iGPU & Windows 10 Multi-PC Verification Matrix**: `Unverified` — tracked in `RISK-05` / `M1`.
- **Windows PE Icon & Authenticode Code Signing**: Optional (`TASK-OPT-001`, `TASK-OPT-003`).

---

## 4. Key Governance & Audit Documents (EGM Mode B Phases 0–13)
- **Project Status & Agent Standards**: [PROJECT-STATUS.md](../../PROJECT-STATUS.md) | [AGENTS.md](../../AGENTS.md)
- **Phase 0 — Initial Audit & Fix Plan**: [phase0-audit-and-fix-plan.md](./audits/phase0-audit-and-fix-plan.md)
- **Phase 1 — Requirements**: [requirements-analysis.md](./requirements/requirements-analysis.md) | [feature-list.md](./requirements/feature-list.md) | [open-questions.md](./requirements/open-questions.md)
- **Phase 2 — Research & Risks**: [technology-research.md](./research/technology-research.md) | [technology-comparison.md](./research/technology-comparison.md) | [technical-risks.md](./research/technical-risks.md)
- **Phase 3 — Architecture & ADRs**: [system-architecture.md](./architecture/system-architecture.md) | [ADR-001](./adr/ADR-001-godot-25d-photoreal-architecture.md) | [ADR-002](./adr/ADR-002-win32-layered-clickthrough-and-shell-bridge.md) | [ADR-003](./adr/ADR-003-vulkan-mobile-with-opengl-fallback-and-async-boot.md) | [ADR-004](./adr/ADR-004-crash-recovery-ledger-and-atomic-config.md)
- **Phase 4–5 — Goldfish Review & Resolution**: [goldfish-architecture-review.md](./audits/goldfish-architecture-review.md) | [review-resolution.md](./audits/review-resolution.md)
- **Phase 6 — Development Roadmap**: [milestones.md](./development/milestones.md) | [development-roadmap.md](./development/development-roadmap.md) | [task-breakdown.md](./development/task-breakdown.md)
- **Phase 9 — QA**: [test-plan.md](./qa/test-plan.md) | [test-report.md](./qa/test-report.md) | [known-issues.md](./qa/known-issues.md)
- **Phase 10 & 12 — Code Quality & Drift Audits**: [code-quality-report.md](./audits/code-quality-report.md) | [architecture-drift-report.md](./audits/architecture-drift-report.md)
- **Phase 11 — Release**: [release-checklist.md](./release/release-checklist.md) | [release-notes.md](./release/release-notes.md) | [deployment-guide.md](./release/deployment-guide.md)
- **Phase 13 — v1.2 Next-Version Plan**: [next-version-requirements.md](./requirements/next-version-requirements.md) | [next-version-plan.md](./development/next-version-plan.md)
