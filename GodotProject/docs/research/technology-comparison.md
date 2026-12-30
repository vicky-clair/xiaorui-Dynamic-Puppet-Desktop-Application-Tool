# Phase 2 — Technology Comparison (≥ 2 Options per Key Decision)

* **Date**: 2026-12-30

---

## Decision 1: Desktop Companion Host Framework

| Criterion | Option A: Godot 4.4.1 (.NET / C#) *(Selected)* | Option B: Unity 6 (URP) | Option C: Native WPF / WinUI 3 + Direct2D |
| :--- | :--- | :--- | :--- |
| **Idle Memory & Startup** | Low (~90–140 MB RAM, `1.8–2.2s` warm boot) | Higher (~250–450 MB RAM, `4–8s` boot) | Lowest (~40–80 MB RAM, `< 1s` boot) |
| **2.5D Ribbons & Particle VFX** | Native GPU 2D polygons, mipmaps, smooth 60 FPS | Strong (heavyweight for 2.5D sprites) | Manual Direct2D / SkiaSharp shaders |
| **Win32 P/Invoke & COM** | Full C# `.NET 8` native P/Invoke | Full C# P/Invoke (older Mono/IL2CPP friction) | Full C# `.NET 8` native P/Invoke |
| **Portable Package Size** | ~68 MB ZIP (self-contained) | ~120–250 MB ZIP | ~25–50 MB ZIP |
| **Verdict** | **Best balance** of GPU VFX, rapid UI iteration, and low footprint | Overkill for desktop pet | Better for pure utility apps, slower for VFX |

---

## Decision 2: Character Visual Representation

| Criterion | Option A: Photorealistic 2.5D Multi-Pose PNG + Procedural Ribbons *(Selected)* | Option B: Real-Time 3D `.glb` Rigged Mesh (Blender) | Option C: Live2D Cubism SDK |
| :--- | :--- | :--- | :--- |
| **Visual Realism** | Film-grade CGI realism matching reference video | Requires AAA cloth/hair/skin shaders + high GPU load | Anime/illustrative style, less photorealistic |
| **GPU / CPU Load** | Minimal (4 textures + 3 ribbon strips) | High (skinning, PBR lighting, shadow maps) | Low–Medium |
| **User Extensibility** | Drop 1–4 transparent PNGs into `skins/<folder>/` | Complex rigging, weight painting & export | Requires proprietary Cubism Editor & license |
| **Verdict** | **Selected by user** ("去掉除了电影写实·敦煌飞天仙子之外所有模型") | Removed per user request | Licensing & style mismatch |

---

## Decision 3: Graphics Rendering Backend

| Criterion | Option A: Vulkan Mobile + OpenGL3 Fallback *(Selected)* | Option B: OpenGL Compatibility (`gl_compatibility`) | Option C: Direct3D 12 (`d3d12`) |
| :--- | :--- | :--- | :--- |
| **Warm Startup (RTX 2060)** | **1.76–2.19 s** | 6.08–8.10 s (blocked 4.35 s by NVIDIA NVAPI) | ~5.21 s |
| **Transparent Overlay Support** | Verified crisp per-pixel alpha | Verified crisp per-pixel alpha | `Unverified` visual capture |
| **Old PC Compatibility** | Automatic fallback to OpenGL 3.3 (`fallback_to_opengl3=true`) | Native OpenGL 3.3 | Requires Win10+ D3D12 Agility SDK |
| **Verdict** | **Selected** (3× faster launch + automatic fallback) | Kept only as automatic fallback | Slower boot & larger deploy surface |

---

## Decision 4: Cross-Process Click-Through Mechanism

| Criterion | Option A: Deferred `WS_EX_LAYERED \| WS_EX_TRANSPARENT` + `LWA_ALPHA=255` *(Selected)* | Option B: `SetWindowRgn` Dynamic Region | Option C: `WM_NCHITTEST` (`HTTRANSPARENT`) |
| :--- | :--- | :--- | :--- |
| **Cross-Process (`explorer.exe`) Click-Through** | **100% OS-native** across entire screen | Works outside region only | **Does NOT work across processes on Windows** |
| **Long Ribbon / Fallen Icon Clipping** | Zero clipping anywhere on screen | Clips visuals outside region rects | N/A |
| **Fallen Icon Hover Capture** | Toggles only `WS_EX_TRANSPARENT` when cursor is within 38 px of a fallen icon | Requires rebuilding `HRGN` every frame | N/A |
| **Verdict** | **Selected & empirically verified** | Fallback only | Disqualified by Win32 spec |
