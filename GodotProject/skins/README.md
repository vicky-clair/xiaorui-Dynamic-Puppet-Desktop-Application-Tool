# `skins/` Directory Contract (EGM Phase 0)

Contains hot-swappable photorealistic 2.5D character skin packs loaded dynamically at runtime by `SkinManager.cs` and `PhotorealFairy2D.cs`.

## Active Skin Pack

| Folder | Files | Format | Purpose |
| :--- | :--- | :--- | :--- |
| `dunhuang_feitian_photoreal/` | `pose_idle.png` (608 KB)<br>`pose_whip.png` (833 KB)<br>`pose_oops.png` (619 KB)<br>`pose_pickup.png` (600 KB)<br>`skin.json` (0.2 KB) | 1024×1024 32-bit RGBA PNG (chroma-keyed transparent) + JSON metadata | Default Dunhuang Feitian 4-pose skin pack |

## User Documentation
- `README_如何添加新皮肤.txt` — End-user guide for dropping new `skins/<folder>/` packs.

## Known Packaging Findings (Read-Only)
1. `pose_*.png.import` files exist because `skins/` lacks a `.gdignore` file, causing Godot to embed duplicate `.ctex` copies inside `FeitianDesktopFairy.exe` despite `exclude_filter="skins/*"`.
2. `README_如何添加新皮肤.txt` currently contains a hardcoded local developer path and outdated button name (`打开目录` vs. `皮肤目录`).
3. `skin.json` `DisplayName` contains an internal reference suffix (`（图1/图2同款）`).
