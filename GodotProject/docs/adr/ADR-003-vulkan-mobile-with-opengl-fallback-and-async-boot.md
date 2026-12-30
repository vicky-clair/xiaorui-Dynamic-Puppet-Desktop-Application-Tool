# ADR-003: Vulkan Mobile Renderer with OpenGL3 Fallback & Async Startup Pipeline

* **Status**: `Accepted` (Implemented & Verified in v1.0)
* **Date**: 2026-12-30

## Context
Cold/warm startup originally took ~6.1 seconds on Windows 11 + NVIDIA RTX 2060. `--verbose` profiling revealed ~4.35 s spent inside Godot OpenGL's synchronous `NVAPI` initialization, ~0.45 s in WinInk pen tablet enumeration, and ~2.4 s in synchronous `_Ready()` I/O (353 desktop icons, 4× 1024 PNG decodes, 694 wallpaper files, 10 MB MP3).

## Decision
1. Switch `project.godot` to `renderer/rendering_method="mobile"` (Vulkan) with `rendering_device/fallback_to_opengl3=true`, `input_devices/pen_tablet/driver.windows="dummy"`, disabled boot splash, and `Dummy` 2D/3D physics engines.
2. Move desktop icon scanning (STA thread), secondary 3-pose PNG decoding, wallpaper directory scanning, and MP3 byte reads off the UI startup thread, and lazy-build inactive Console tabs (`Tab 1`, `Tab 2`).
3. Place `.gdignore` in `skins/` so Godot does not duplicate external skin PNGs into the embedded PCK.

## Consequences
- **Positive**: Warm launch drops from **6.08 s → 1.76–2.19 s** (>3× speedup) with verified transparent rendering and automatic OpenGL 3.3 fallback for older GPUs.
- **Trade-offs**: Async callbacks require monotonic generation counters and `IsInstanceValid` guards (implemented across `MainDesktopOverlay`, `PhotorealFairy2D`, `WallpaperManager`, `MusicManager`, and `TrayConsoleWindow`).
