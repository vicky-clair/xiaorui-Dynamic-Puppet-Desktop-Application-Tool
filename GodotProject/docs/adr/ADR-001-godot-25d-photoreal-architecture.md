# ADR-001: Godot 4.4.1 (.NET) + Photorealistic 2.5D Multi-Pose Architecture

* **Status**: `Accepted` (Implemented & Verified in v1.0)
* **Date**: 2026-12-30

## Context
The user requires a lightweight Windows desktop companion that visually matches cinematic photorealistic Dunhuang Feitian video footage while keeping CPU/GPU usage low and allowing easy future skin additions.

## Decision
Use **Godot 4.4.1 (.NET 8 / C#)** with a pure **2.5D multi-pose sprite + procedural silk ribbon** rendering architecture (`PhotorealFairy2D.cs`), loading external `skins/<folder>/` PNG packs (`pose_idle`, `pose_whip`, `pose_oops`, `pose_pickup` + `skin.json`). Remove all legacy Blender 3D `.glb` meshes and 3D `SubViewport` nodes.

## Consequences
- **Positive**: Film-grade photorealism at minimal GPU cost; zero 3D shader/rigging complexity; users can add new skins by dropping transparent PNGs into `skins/`.
- **Trade-offs**: Poses are discrete sprite crossfades rather than continuous 3D skeletal poses (mitigated by smooth crossfade, breathing/bobbing/velocity tilt, and real-time 60 FPS procedural silk ribbons).
