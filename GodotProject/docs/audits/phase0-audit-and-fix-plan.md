# EGM Mode B — Phase 0 盘点、独立全量只读审计与待审批修复方案

* **项目名称**：`FeitianDesktopFairy`（敦煌飞天桌面互动精灵）
* **目标路径**：`C:\XMWJJ\U3Dfenitiang\GodotProject\`（发布包：`C:\XMWJJ\U3Dfenitiang\Release\`）
* **版本控制状态**：已按 `TASK-009` 初始化本地 Git 仓库（`C:\XMWJJ\U3Dfenitiang\.git`，未自动 commit/push）
* **执行日期**：2026-12-30
* **当前状态**：`Resolved (TASK-001 ~ TASK-010 Completed & Verified)`（全部 3 项 Critical + 10 项 High + 绝大多数 Medium/Low 已修复并通过 `dotnet build` / `dotnet test` / 实机导出验证；仅保留 2 项可选增强：`F-023` 休眠态 `RegisterHotKey` 与 `export_presets.cfg` 自定义 PE `.ico` 图标）

---

## 1. 非破坏性构建、安全与运行验证汇总

| 检查项 | 状态 | 根因分类 | 实测结果摘要 |
| :--- | :---: | :---: | :--- |
| `one-shot-verify.ps1` 通用栈扫描 | `Advisory` | Env / Tooling | 输出 `Detected stacks: None recognized`（脚本尚未内置 Godot `.csproj` 栈识别，已改用原生 `.NET` + 实机检查补全） |
| `dotnet build FeitianDesktopFairy.csproj` | `Passed` | N/A | **0 警告，0 错误**（用时 `1.29s`，目标 `net8.0` / `Godot.NET.Sdk 4.4.1`） |
| `dotnet list package --vulnerable` | `Passed` | N/A | **0 个已知漏洞包** |
| 独立发布包启动与穿透实机验证（既有成品） | `Passed` | N/A | `FeitianDesktopFairy.exe`（93.24 MB）+ 自包含 `.NET 8`（187 DLL / 76 MB）；常规启动 `1.76s`（覆盖层）/ `2.19s`（控制台）；`ExStyle=0x80800B0`，`LWA=True(a=255)`，`Hit(120,120)=SHELLDLL_DefView`；Windows Shell 图标匹配 `353/353` |
| 自动化单元测试（`dotnet test`） | `Not Run` | Missing Tests | 仓库中无任何测试工程或测试文件（0/10 脚本被测） |
| 3 切片独立只读代码审计（Fresh-Context Subagents） | `Passed` | N/A | 共检出 **27 项去重缺陷**（Critical: **3**，High: **10**，Medium: **9**，Low: **5**） |

---

## 2. 去重后的全量缺陷清单（按严重度排序）

### Critical（3 项 — 建议优先全部修复）

| ID | 位置 (`file:line`) | 根因与真实影响 | 具体修复方案 |
| :--- | :--- | :--- | :--- |
| `F-001` | `scripts/TrayConsoleWindow.cs:547-564, 650-656, 1307-1365, 1419-1450, 1904-1905` | **懒加载页签 + 切换主题触发 `ObjectDisposedException` 崩溃**：`RebuildConsoleContents()` 调用 `_rootBgPanel.QueueFree()` 释放所有页签控件，但未将 18 个直接控件字段置 `null`；因仅懒构建当前页签，非当前页签字段仍指向已释放节点，下一帧 `UpdateStatus()` / `RefreshWallpaperUI()` 直接崩溃。 | 在 `RebuildConsoleContents()` 释放 `_rootBgPanel` 后立即将全部 18 个控件引用置 `null`，并在所有 UI 更新函数中统一加 `IsInstanceValid(ctrl)` 守卫。 |
| `F-002` | `scripts/Win32DesktopBridge.cs:176-182, 928, 934` | **x64 `STRRET` 结构体尺寸不足（栈缓冲区溢出风险）**：`[StructLayout(LayoutKind.Explicit, Size = 264)]` 配合 `FieldOffset(8)` 仅留 256 字节给 `cStr[260]`，而 x64 Windows 下 `sizeof(STRRET)` 为 **272 字节**（`8 + 260` 对齐到 272）。当 `GetDisplayNameOf` 返回长路径 `STRRET_CSTR` 时会写越界导致栈破坏/崩溃。 | 将 `STRRET` 显式大小改为 `Size = 272`（仅限 64 位或按平台布局），防止任何长路径越界写入。 |
| `F-003` | `scripts/Win32DesktopBridge.cs:273, 658-660, 744-844`；`scripts/MainDesktopOverlay.cs:769-798, 943-955` | **无持久化桌面图标恢复账本 + 不稳定 `ListViewIndex` 键控**：被移到屏幕外的真实桌面图标仅保存在内存 `_movedIcons` 中，且按易变的 `ListViewIndex` 索引。一旦程序崩溃、任务管理器强杀或断电，图标将永久滞留屏幕外且下次启动因坐标过滤无法找回；期间若桌面增删文件导致索引漂移，还会还原错位。 | 移出任何桌面图标前，原子写入磁盘恢复账本（`user://desktop_icon_ledger.json`，记录稳定的 Shell 解析路径/显示名与原始屏幕坐标）；还原验证后再移除条目；每次启动 `_Ready()` 先检查并自动恢复上次异常退出的残留图标。 |

### High（10 项）

| ID | 位置 (`file:line`) | 根因与真实影响 | 具体修复方案 |
| :--- | :--- | :--- | :--- |
| `F-004` | `scripts/Win32DesktopBridge.cs:636-638, 650, 669-670, 852-855, 892-897` | **未校验 `VirtualAllocEx` 返回 `IntPtr.Zero`**：若安全软件/权限拦截导致跨进程分配失败，仍会将空指针传给 `explorer.exe` 的 `SysListView32`，存在导致资源管理器崩溃的风险。 | 每次 `VirtualAllocEx` 后立即判空，任一失败即中止并在 `finally` 释放已分配内存，不发送 `LVM_*` 消息。 |
| `F-005` | `scripts/Win32DesktopBridge.cs:622-623, 696, 958, 1152`；`scripts/MainDesktopOverlay.cs:242-264` | **后台 STA 线程违反 Godot 线程安全 + `_listViewHwnd` 竞态**：`ReadRealDesktopIcons()` 在后台线程回退路径调用 `ImageTexture.CreateFromImage()`（GPU 纹理不能在非主线程创建）及 `GD.Print()`，并无锁写 `_listViewHwnd`。 | `BuildFallbackDemoIcons()` 保持 `IconTexture = null` 交由主线程懒创建；`_listViewHwnd` 与日志移回主线程 `CallDeferred` 更新。 |
| `F-006` | `scripts/Win32DesktopBridge.cs:521, 916, 918, 1003` | **COM RCW 泄漏**：`IDesktopWallpaper`、`IShellFolder`、`IEnumIDList`、`IShellItemImageFactory` 均未在 `finally` 调用 `Marshal.ReleaseComObject`，长时运行或短命 STA 线程退出后会累积 COM 句柄泄漏。 | 在所有 COM 调用点用 `try/finally` 显式 `Marshal.ReleaseComObject`。 |
| `F-007` | `scripts/MainDesktopOverlay.cs:145-157, 288-322, 348, 417, 862-866` | **`_draggedBody` 悬空引用导致锁死穿透与自动捡回停摆**：`ClearFallenBodies()` 未清空 `_draggedBody`，且在窗口外松开鼠标时可能漏掉 `MouseUp`，导致 `captureMouse` 永久为 `true`（桌面点不动）、自动捡回倒计时卡死、后续触发 `ObjectDisposedException`。 | `ClearFallenBodies()`/`ResetToIdle()` 清空 `_draggedBody`；`_Process`/`_Input` 均加 `IsInstanceValid` 守卫，并在 `!Input.IsMouseButtonPressed(MouseButton.Left)` 时自动结束拖拽。 |
| `F-008` | `scripts/MainDesktopOverlay.cs:245-272, 665-672` | **异步扫描与手动扫落竞态 + 全掉落误切假图标**：异步扫描未完成时手动扫落会同步重入 `_desktop.ReadRealDesktopIcons` 且不递增 `_iconScanGeneration`，随后异步回调覆盖 `_realIcons` 清掉 `IsKnockedDown`；全部图标掉落时再点扫落会误回退到假演示图标。 | 串行化扫描或加进行中标记，异步回调保留已掉落状态，仅在 `_realIcons.Count == 0 && _fallenBodies.Count == 0` 时允许重扫。 |
| `F-009` | `scripts/MainDesktopOverlay.cs:663-717, 804-825`；`scripts/DesktopIconBody.cs:109-122, 145` | **打断捡回动画导致图标永久悬停半空**：在仙女手捧图标送回途中触发“飘带扫落”，`_pickupTargetBody` 保持 `IsBeingCarried = true`，物理与鼠标交互均跳过它，导致图标永久定格空中。 | 为 `DesktopIconBody` 增加 `DetachFromFairyHand()`，在 `StartRandomRibbonWhip()`/`ResetToIdle()` 及切换目标前统一解绑。 |
| `F-010` | `scripts/TrayConsoleWindow.cs:270, 547-564, 1863-1887` | **改键态 `_rebindingAction` 泄漏到后台应用**：关闭控制台、切主题或切到其他软件后 `IsRebinding` 仍为 `true`，不仅禁用全局热键，还会把用户在其他软件里按的 `Ctrl+C` 静默覆盖成新快捷键。 | 新增 `CancelRebinding()`，在关闭/隐藏/失焦/重建主题时自动取消；仅当控制台可见且聚焦时才允许捕获改键。 |
| `F-011` | `scripts/SkinManager.cs:78-91`；`scripts/PhotorealFairy2D.cs:102-108` | **恶意/格式错误的 `skin.json` 颜色值触发未捕获异常**：未校验 `Color.HtmlIsValid(...)` 直接 `new Color(hex)`，用户输入写错一个字符就会抛出 `ArgumentOutOfRangeException` 导致换肤/启动异常。 | 在 `SkinManager` 和 `PhotorealFairy2D` 双端用 `Color.HtmlIsValid` 校验，非法值自动回退默认敦煌配色。 |
| `F-012` | `scripts/MusicManager.cs:26-55, 84`；`scripts/AppConfig.cs:74-98, 150-161` | **无上限 MP3 读取 OOM + `AppConfig` 非原子写入与误覆写**：同步 `LoadMp3File` 无 `try/catch` 且直接 `File.ReadAllBytes`（2 倍内存放大）；`AppConfig.Save()` 原地截断写入无临时文件替换，`Load()` 遇瞬时文件锁直接用默认配置覆盖用户配置。 | `MusicManager` 先读 4 字节校验文件头并设置合理保护上限（如 100 MB）+ `try/catch`；`AppConfig.Save()` 改为写 `.tmp` 后原子替换，`Load()` 失败先备份 `.bak` 且校验空热键/数值范围。 |
| `F-013` | `export_presets.cfg:10`；`skins/*.import`；全项目 | **构建冗余（皮肤重复打入 EXE）+ 零自动化测试 + 无 Git 版本控制**：`skins/` 缺少 `.gdignore` 导致 4 张 1024 PNG 仍被打包进 `FeitianDesktopFairy.exe`（约 1.57 MB 冗余），`.godot/imported/` 残留旧 3D 模型缓存；且全项目 0 测试、无 `.git`。 | 在 `skins/` 增补 `.gdignore` 并清理 `.import`/旧 3D 缓存；建立 `FeitianDesktopFairy.Tests` 单元测试工程；经用户审批后初始化 Git + `.gitignore`。 |

### Medium（9 项）

| ID | 位置 (`file:line`) | 根因与真实影响 | 具体修复方案 |
| :--- | :--- | :--- | :--- |
| `F-014` | `scripts/MainDesktopOverlay.cs:299-307` | 双击掉落的 Shell 虚拟图标调用同步阻塞的 `OS.Execute("explorer.exe", ...)` 会卡主线程；`OS.ShellOpen` 未校验本地有效路径。 | 改用非阻塞 `OS.CreateProcess`；普通文件先校验 `Path.IsPathFullyQualified` 且存在再打开。 |
| `F-015` | `scripts/PhotorealFairy2D.cs:105-137, 167-184` | 异步加载 3 套次姿态期间若触发 `SetPose`，纹理加载完毕后未刷新 `_spriteA.Texture`，导致该动作全程显示待机图；`Task.Run` 缺 `try/catch`。 | 异步回调中若 `_currentPose != Idle` 立即刷新当前纹理与缩放，并加 `try/catch`。 |
| `F-016` | `scripts/HotkeyConfig.cs:56-75`；`scripts/MainDesktopOverlay.cs:331-335, 846-857` | 改键完成后用户手指尚未松开，下一帧立刻误触发刚绑定的快捷键（如改完控制台键立刻关窗）。 | 增加 `SyncCurrentKeyStates()` 在改键结束时同步按键状态，且 `PollTriggeredAction` 遍历更新全部键位状态。 |
| `F-017` | `scripts/MainDesktopOverlay.cs:348-360, 834-839` | 拖拽掉落图标中途按隐藏键，`_draggedBody` 未释放导致隐身窗口继续截获鼠标点击。 | 隐藏时强制结束拖拽，且 `captureMouse` 仅在 `!_isHidden` 时允许为 `true`。 |
| `F-018` | `scripts/WallpaperManager.cs:72-123, 138, 204-219, 314` | 重扫/清空图库未清空 `_history`，且 `ApplyConfigAsync`/`LoadMp3FileAsync` 缺版本号防旧回调覆盖；`PreviousImage()` 可能越界崩溃。 | 重建图库时清空 `_history`、加边界校验，并为异步壁纸/音乐加载增加单调递增请求版本号。 |
| `F-019` | `scripts/WallpaperManager.cs:89, 148, 320-338` | `SearchOption.AllDirectories` 遇单个无权限子目录即中断整目录扫描；WebP 转码固定写 `monitor_{slot}.png` 可能导致 Windows 忽略刷新或共享冲突。 | 改用 `EnumerationOptions { IgnoreInaccessible = true }`；WebP 缓存文件名带内容哈希/交替后缀并原子写入。 |
| `F-020` | `scripts/Win32DesktopBridge.cs:777, 796-799, 884` | `HideRealIconAndVerifyEmpty` 仅校验移出当前单屏而非整个虚拟桌面，多屏下可能移到副屏仍误判隐藏成功；16 位回退坐标打包存在符号扩展溢出。 | 改为校验移出完整虚拟屏幕边界，16 位打包改用无符号位运算并限制范围。 |
| `F-021` | `scripts/TrayConsoleWindow.cs:950-956, 1367-1387, 1484-1536` | `async void FlashButton*` 缺 `try/catch` 和防并发覆盖；`FileDialog` 可重复连点多开；音量滑块拖动每 0.02 步同步写盘。 | 补齐 `try/catch` + 按钮闪烁代数；限制单实例 `_activeFileDialog`；音量改在 `DragEnded` 落盘。 |
| `F-022` | `scripts/FeitianFairy3D.cs.uid`；`export_presets.cfg:31-39`；`skins/README_如何添加新皮肤.txt:5-6`；`Release/使用说明.txt:6,26`；`.csproj:6` | 残留废弃 `.uid`；发布说明含本机开发路径、旧按钮名及旧渲染器描述；`export_presets.cfg` 未启用 PE 图标/版本元数据；`<Nullable>disable</Nullable>`。 | 删除孤立 `.uid`；修正说明文档与 `skin.json` 展示名；按需启用 PE 图标与渐进式 `#nullable enable`。 |

### Low（5 项）

| ID | 位置 (`file:line`) | 根因与真实影响 | 具体修复方案 |
| :--- | :--- | :--- | :--- |
| `F-023` | `scripts/HotkeyConfig.cs:54-66`；`scripts/MainDesktopOverlay.cs:380-384` | 休眠/隐藏 12 FPS 下快速轻点热键（<83ms）可能漏检。 | 休眠期改用 `RegisterHotKey` 或轻量化独立轮询。 |
| `F-024` | `scripts/PhotorealFairy2D.cs:367-371`；`scripts/MainDesktopOverlay.cs:408` | `DrawSilkRibbon` 每帧分配 15 个托管数组（且 `spine` 只写不读）；`IdleHover` 每帧 LINQ 装箱计数。 | 预分配复用数组并移除无用 `spine`；改为 `for` 计数。 |
| `F-025` | `scripts/TrayConsoleWindow.cs:142, 562, 903-906, 1255` | MP3 校验失败时仍弹出“已导入音乐”成功提示；存在无用字段 `_themeButtons`。 | 按 `LoadMp3File` 真实返回结果显示成功/失败提示；删除 `_themeButtons`。 |
| `F-026` | `scripts/Win32DesktopBridge.cs:1068`；`scripts/SkinManager.cs:60,79`；`scripts/MusicManager.cs:43,99,112`；`scripts/WallpaperManager.cs:225` | 边缘空指针与目录 I/O 保护缺失（`hdc == IntPtr.Zero`、`Directory.GetDirectories`、`_player` 判空、`RandomImage` 历史未限长）。 | 补齐空值与异常守卫，`RandomImage` 同步限制 `_history` 上限 50。 |
| `F-027` | `C:\XMWJJ\U3Dfenitiang\Run_Feitian_Desktop.bat:4`；`AppConfig.cs:39,63`；`WallpaperManager.cs:14` | 启动脚本硬编码本机路径；残留 `3D fairy` / `<= 3 MB` 过时注释。 | 改为 `%~dp0GodotProject` 相对路径并清理过时注释。 |

---

## 3. 真实自动化测试覆盖快照（零编造百分比）

* **已覆盖测试的脚本**：**无（0 个）**
* **零测试的可执行 C# 生产脚本（10 / 10）**：
  1. `scripts/AppConfig.cs`
  2. `scripts/DesktopIconBody.cs`
  3. `scripts/HotkeyConfig.cs`
  4. `scripts/MainDesktopOverlay.cs`
  5. `scripts/MusicManager.cs`
  6. `scripts/PhotorealFairy2D.cs`
  7. `scripts/SkinManager.cs`
  8. `scripts/TrayConsoleWindow.cs`
  9. `scripts/WallpaperManager.cs`
  10. `scripts/Win32DesktopBridge.cs`
* **历史遗留未构建脚本**：`Unity_Scripts/FeitianCharacterController.cs`、`Unity_Scripts/FeitianRibbonSpringBone.cs`（0 测试）

---

## 4. 待审批的分批修复任务单（Gated Fix Plan）

> 每项任务严格控制在 **1–3 个关联模块**，等待你回来确认要批准执行哪些 `TASK-ID`（或全部批准）：

| TASK-ID | 覆盖缺陷 | 涉及模块（≤3） | 依赖 | 验收与测试要求 |
| :--- | :--- | :--- | :---: | :--- |
| **`TASK-001`** | `F-001`, `F-010`, `F-021`, `F-025` | `TrayConsoleWindow.cs` | 无 | 切主题+懒加载页签 0 `ObjectDisposedException`；失焦/关窗自动取消改键；滑块仅 `DragEnded` 写盘；MP3 校验失败显示失败提示 |
| **`TASK-002`** | `F-002`, `F-004`, `F-005`, `F-006`, `F-020`, `F-026` | `Win32DesktopBridge.cs` | 无 | x64 `STRRET` 272 字节；所有 `VirtualAllocEx` 判空；COM 全部 `ReleaseComObject`；后台 STA 线程零 GPU/UI 调用；多屏虚拟边界校验 |
| **`TASK-003`** | `F-003` | `Win32DesktopBridge.cs`, `MainDesktopOverlay.cs` | `TASK-002` | 新增原子持久化 `user://desktop_icon_ledger.json`，强杀进程后重启自动还原滞留图标（按稳定 Shell 名称匹配而非易变索引） |
| **`TASK-004`** | `F-007`, `F-008`, `F-009`, `F-014`, `F-016`, `F-017` | `MainDesktopOverlay.cs`, `DesktopIconBody.cs`, `HotkeyConfig.cs` | `TASK-002` | 切屏/隐藏/窗口外松手零悬空拖拽；打断捡回平滑落地不悬空；改键不误触发；双击虚拟图标非阻塞启动 |
| **`TASK-005`** | `F-011`, `F-015`, `F-024` | `SkinManager.cs`, `PhotorealFairy2D.cs` | 无 | `skin.json` 颜色非法值安全兜底；异步姿态加载后自动刷新当前显示帧；消除 `DrawSilkRibbon` 每帧数组分配 |
| **`TASK-006`** | `F-012`, `F-018`, `F-019` | `AppConfig.cs`, `WallpaperManager.cs`, `MusicManager.cs` | 无 | `AppConfig` 原子落盘 + 损坏备份 `.bak`；MP3 安全大小保护 + `try/catch`；异步壁纸/音乐加请求版本号；WebP 防缓存碰撞 + 无权限子目录跳过 |
| **`TASK-007`** | `F-013`, `F-022`, `F-027` | `skins/.gdignore`, `export_presets.cfg`, 发布说明文档与清理 | 无 | 删除孤立 `FeitianFairy3D.cs.uid` 与冗余 `.import`；修正说明文档路径与按钮文案；清理过时注释与批处理硬编码 |
| **`TASK-008`** | `F-013`（测试缺口） | 新增 `FeitianDesktopFairy.Tests/`（xUnit） | `TASK-005`, `TASK-006` | 为 `AppConfig`、`HotkeyBinding`、`SkinManager`、`MusicManager` 文件头校验与壁纸历史边界建立真实可运行的 `dotnet test` 自动化测试 |
| **`TASK-009`** | `F-013`（版本控制，需单独审批） | `.gitignore` + `git init` | 无 | 初始化本地 Git 仓库并配置 Godot/.NET 忽略规则（不自动 commit/push，按你指令执行） |
| **`TASK-010`** | 全量回归 + 重新打包发布 | Release 导出与便携 ZIP | `TASK-001`~`TASK-008` | `dotnet build` 0 警告 0 错误 + `dotnet test` 全绿 + 实机截屏/穿透/切主题/强杀恢复实测 + 更新 `FeitianDesktopFairy_Win64_Portable.zip` |

---

## 5. 需要你确认的决策（Hard Stop Gate）

1. **修复范围**：是否批准一次性执行 **`TASK-001` ~ `TASK-008` + `TASK-010`**（修复全部 3 个 Critical + 10 个 High + 中低风险项，并补齐自动化单元测试与重新打包）？还是仅先执行其中的某几项？
2. **Git 初始化（`TASK-009`）**：是否批准在 `C:\XMWJJ\U3Dfenitiang\` 初始化本地 Git 仓库（加 `.gitignore`）？
3. **EGM Mode B 后续阶段**：本次已完成 **Phase 0（知识地图 + 全量只读体检）**；修复完上述缺陷后，是否需要继续补齐 Mode B 的 **Phase 1~3（正式需求文档 / 技术风险 / ADR 架构文档）**，还是以稳定发布当前版本为首要目标？
