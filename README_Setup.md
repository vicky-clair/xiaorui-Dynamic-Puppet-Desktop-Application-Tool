# `U3Dfenitiang` — 敦煌飞天仙女 3D 角色原型工作区

本目录用于推进 **路线 1（原创 A-Pose 三视图概念设定）+ 路线 3（可运行 3D 飞天灰盒骨架与 Unity 实时飘带原型）**，可直接对接 `MAGIC CUBE ARENA`（Unity `6000.7.1f1` + URP `17.7.0`）。

---

## 目录结构

```text
C:\XMWJJ\U3Dfenitiang\
├── Concept\
│   └── Feitian_APose_Prompt.md           # 原创 A-Pose 三视图提示词（待生图算力恢复后一键生成）
├── Blender_Exports\
│   └── Feitian_Greybox_Rigged.fbx        # 4 模块网格 + 33 根骨骼（17 Humanoid + 2x8 飘带链）+ 48 帧悬浮动画
├── Unity_Scripts\
│   ├── FeitianRibbonSpringBone.cs        # 零依赖 Verlet 飘带实时物理脚本（PC/Mobile 通用）
│   ├── FeitianCharacterController.cs     # 凌空悬浮/滑翔倾斜/召唤缩放出场/击鼓攻击控制器
│   └── Feitian_GauzeRibbon_URP.shader    # URP 双面半透明青绿-橘金流光薄纱着色器
└── Previews\                             # Blender 预览图
```

---

## 5 分钟接入 Unity（`MAGIC CUBE ARENA`）步骤

1. **导入资产**：将 `Blender_Exports/Feitian_Greybox_Rigged.fbx` 与 `Unity_Scripts/` 复制到 Unity 项目测试目录（如 `Assets/Tests/Feitian_Prototype/`）。
2. **骨骼设置**：在 `Feitian_Greybox_Rigged.fbx` 的 `Rig` 标签页中，可保持 `Generic` 直接跑 48 帧内置动画，或切为 `Humanoid` 复用通用飞天/舞蹈动捕动画。
3. **飘带材质**：新建材质选用 Shader `U3DFeitian/URP_GauzeRibbon`，赋给子对象 `Ribbons_Gauze`（双面半透明 + 青绿到橘金渐变 + 尾部柔化 + 菲涅尔仙气边光）。
4. **挂载实时飘带物理**：
   - 在根节点添加 `FeitianRibbonSpringBone` 组件；
   - 将骨骼层级中的 `Ribbon_L_01` 与 `Ribbon_R_01` 拖入 `ribbonRoots` 列表，运行 Play Mode 即可看到两条 8 节飘带随移动和风场实时飘动。
5. **挂载角色控制**：
   - 在根节点添加 `FeitianCharacterController`，绑定 `ribbonPhysics`，按 `WASD` 即可凌空滑翔、按 `Space` 触发击鼓攻击、启动自动播放召唤出场效果。
6. **后续无缝替换正式高模**：
   - 后续无论是用 `generate_3d`（Meshy/Tripo）还是美术精修出正式飞天高模，只需保持 `Body_Face` / `Costume_Ornament` / `Ribbons_Gauze` / `Prop_Drum` 4 模块划分与 `Ribbon_L_01..08` / `Ribbon_R_01..08` 骨骼命名，即可直接复用上述全部控制脚本、飘带物理与 URP 薄纱着色器，无需重写代码。
