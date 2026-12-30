# `scenes/` Directory Contract (EGM Phase 0)

Contains the Godot scene entry point for `FeitianDesktopFairy`.

## Scene Inventory

| Scene | Root Node & Script | Layer Hierarchy | Notes |
| :--- | :--- | :--- | :--- |
| `Main.tscn` | `Main` (`Node`, script `res://scripts/MainDesktopOverlay.cs`) | `PhotorealFairyLayer` (`CanvasLayer`, Layer 5) → `PhotorealFairy2D` added dynamically<br>`IconsCanvasLayer` (`CanvasLayer`, Layer 10) → `IconsLayer` (`Node2D`) | Pure 2D transparent scene; all legacy 3D `SubViewport` / `.glb` nodes have been removed. |
