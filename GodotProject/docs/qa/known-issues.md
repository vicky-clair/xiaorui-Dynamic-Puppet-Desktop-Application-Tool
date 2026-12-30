# Phase 9 — Known Issues & Limitations (`v1.1`)

* **Date**: 2026-12-30

| ID | Severity | Description | Workaround / Planned Resolution |
| :--- | :---: | :--- | :--- |
| `KI-001` | Medium | **Unverified on Intel UHD / AMD Radeon iGPUs & Windows 10**: All live visual/click-through tests ran on Windows 11 x64 + NVIDIA RTX 2060. | Automatic OpenGL 3.3 fallback (`fallback_to_opengl3=true`) and `VisualOnlyMode` are bundled; verify on 2–3 target PCs before broad public release. |
| `KI-002` | Medium | **Third-Party Desktop Organizers**: Wallpaper Engine, Fences, 360/Tencent Desktop may hijack `SysListView32`. | Enable **「纯观赏模式（不移动真实桌面图标）」** in Console Settings (`Tab 2`). |
| `KI-003` | Low | **12 FPS Sleep Hotkey Polling**: Quick hotkey taps (< 83 ms) while hidden/occluded may be missed (`F-023`). | Hold hotkey briefly (~100 ms) or approve `TASK-OPT-002` (`RegisterHotKey`) in v1.2. |
| `KI-004` | Low | **Unsigned Release Binary & Generic Godot EXE Icon**: First launch on other PCs may trigger Windows SmartScreen prompt. | Click "More info → Run anyway" for testing; approve `TASK-OPT-001` / `TASK-OPT-003` for public distribution. |
| `KI-005` | Low | **Test Project Build Warning (`CS8785`)**: `FeitianDesktopFairy.Tests` prints a harmless Godot source-generator warning (`GodotProjectDir is null or empty`) during `dotnet test` (does not affect main project build or test execution). | Cosmetic only; main project builds with 0 warnings, 0 errors. |
