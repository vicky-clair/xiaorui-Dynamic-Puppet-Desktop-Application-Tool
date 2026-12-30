# Phase 2 — Technology Research & License Audit

* **Project**: `FeitianDesktopFairy`
* **Date**: 2026-12-30
* **Status**: Verified on Windows 11 x64 + NVIDIA RTX 2060 (items not yet tested on Intel/AMD iGPUs or Win10 are explicitly marked `Unverified`).

---

## 1. Core Runtime & Graphics Stack

| Component | Version / API | Role | Verification Status |
| :--- | :--- | :--- | :---: |
| **Godot Engine (.NET)** | `4.4.1.stable.mono` | 2D transparent overlay host, procedural ribbon/particle rendering, multi-window Console UI, Windows System Tray (`StatusIndicator`) | `Verified` |
| **.NET Runtime** | `net8.0` (self-contained in `data_FeitianDesktopFairy_windows_x86_64/`) | C# scripting, async I/O, JSON serialization, Win32 P/Invoke & COM interop | `Verified` |
| **Graphics Backend** | Vulkan Mobile (`renderer/rendering_method="mobile"`) + OpenGL 3.3 fallback (`fallback_to_opengl3=true`) | Avoids NVIDIA OpenGL `NVAPI` 4.35 s startup stall while preserving older GPU compatibility | `Verified` (NVIDIA Vulkan & OpenGL); `Unverified` (Intel UHD / AMD Radeon iGPU) |
| **Windows Shell & Win32 APIs** | `user32.dll`, `kernel32.dll`, `shell32.dll`, `gdi32.dll`, `shlwapi.dll`, `ole32.dll` | Z-order (`HWND_BOTTOM`), layered click-through (`WS_EX_LAYERED \| WS_EX_TRANSPARENT` + `LWA_ALPHA=255`), `SysListView32` icon move/restore, `IShellFolder`/`IShellItemImageFactory`, `IDesktopWallpaper` | `Verified` (Windows 11 x64 Dual-Monitor); `Unverified` (Windows 10 / 3rd-party desktop organizers) |
| **Test Framework** | `xUnit 2.9.2` + `Microsoft.NET.Test.Sdk 17.11.1` | Pure-logic automated regression tests (`FeitianDesktopFairy.Tests`) | `Verified` (8/8 passing) |

---

## 2. Open-Source & Asset License Audit

| Dependency / Asset | License | Runtime / Dev | Commercial Compatibility | Notes |
| :--- | :--- | :---: | :---: | :--- |
| Godot Engine 4.4.1 | MIT | Runtime | Permissive (include MIT copyright notice if redistributing) | Zero royalties |
| .NET 8 Runtime (`Godot.NET.Sdk`) | MIT | Runtime | Permissive | Bundled self-contained |
| xUnit / Test SDK | Apache-2.0 / MIT | Dev-only | Permissive | Not shipped in `Release/` |
| Windows Win32 / Shell COM APIs | Windows OS Platform | Runtime | Standard OS API | No extra redistribution |
| `skins/dunhuang_feitian_photoreal/*.png` | AI-generated custom sprites | Runtime | **Needs User Confirmation (`OQ-005`)** | Suitable for personal/demo use; verify IP terms before commercial monetization |

---

## 3. Empirical Findings Recorded During Development

1. **DWM Layered OpenGL/Vulkan Visibility Trap**: Setting `WS_EX_LAYERED` while hidden (`SW_HIDE`) before the first frame presents, or omitting `SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA)`, causes Windows DWM to render the entire transparent overlay invisible. Waiting 5 rendered frames before calling `FinalizeLayeredClickThrough()` (`WS_EX_LAYERED | WS_EX_TRANSPARENT` + `LWA_ALPHA=255`) reliably yields both 100% visibility and 100% OS-level click-through.
2. **NVIDIA OpenGL NVAPI Startup Bottleneck**: Godot 4.4 `gl_compatibility` executes `NVAPI_Initialize` + `NvAPI_DRS_LoadSettings` on NVIDIA drivers, adding **~4,350 ms** to every launch. Switching to Vulkan Mobile + `pen_tablet/driver.windows="dummy"` + async I/O cut warm startup from **6.08 s → 1.76–2.19 s**.
3. **Windows 11 `SysListView32` Icon Offscreen Clamping**: Negative offscreen coordinates may be clamped on some Win11 / Align-to-Grid setups; trying large positive offscreen coordinates first (`vx + vw + 2400`) and verifying against the full virtual desktop rect works reliably across multi-monitor layouts.
4. **x64 `STRRET` Alignment**: On x64 Windows, `STRRET` requires **272 bytes** (`8 + 260`, padded to 8-byte alignment); using 264 bytes risks stack corruption on long `STRRET_CSTR` paths.
