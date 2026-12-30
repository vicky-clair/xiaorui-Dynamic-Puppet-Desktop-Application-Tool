# `scripts/` 目录契约（EGM Phase 0–13 同步版）

本目录包含 `FeitianDesktopFairy` 全部 **11 个**生产级 C# 脚本（目标框架 `net8.0`，`Godot.NET.Sdk/4.4.1`）。

## 脚本清单与职责分工

| 文件 | 职责说明 | 关键外部 / 系统依赖 | 单元测试覆盖 |
| :--- | :--- | :--- | :---: |
| `MainDesktopOverlay.cs` | 根编排器：单实例互斥、CLI `--restore-icons`、编舞状态机（悬停/扫落/微惊/亲手拾取）、非重叠落点搜索、拖拽与双击启动、Explorer/显示器自愈与遮挡休眠 | `Godot`, `System.Threading`, `OS.CreateProcess` / `OS.ShellOpen` | 间接（待扩充 UI 测试） |
| `TrayConsoleWindow.cs` | Windows 系统托盘与 5 套主题独立控制台：圆形头像 Hero 卡、懒加载分段页签、自绘抗锯齿复选框、有状态按钮、即时提示条、纯观赏模式开关与日志目录入口 | `Godot` UI, `FileDialog`, `OS.ShellOpen` | 0 |
| `Win32DesktopBridge.cs` | Win32 P/Invoke 与 Shell COM 桥接：桌面置底 Z-Order、延迟分层点击穿透（`LWA_ALPHA=255`）、任务栏避让、`IShellFolder`/`IShellItemImageFactory`/`hbmMask` 图标提取、原子崩溃恢复账本、单实例 Mutex、`DWMWA_CLOAKED` 过滤与 `IDesktopWallpaper` 多屏壁纸 | `user32.dll`, `kernel32.dll`, `shell32.dll`, `gdi32.dll`, `shlwapi.dll`, `ole32.dll`, `dwmapi.dll` | 部分（账本解析/键值/坐标裁剪） |
| `PhotorealFairy2D.cs` | 2.5D 电影写实飞天渲染器：4 姿态平滑淡入淡出、次姿态后台并行解码、预分配数组零 GC 丝绸长飘带与金色星尘粒子 | `Godot` 2D, `System.Threading.Tasks` | 0 |
| `WallpaperManager.cs` | 文件夹递归异步壁纸扫描、自动去重、轮播倒计时、历史回退与 `.webp` 内容哈希原子转码缓存 | `System.IO`, `Win32DesktopBridge` | 0 |
| `DesktopIconBody.cs` | 掉落图标 2D 物理实体：抛物线起跳、滚轮角速度滚入空位、鼠标拖拽抛掷与仙女手掌拾取/安全脱手 | `Godot` 2D | 0 |
| `AppConfig.cs` | JSON 配置持久化（`user://app_config.json`，`SchemaVersion = 1`）：原子 `Flush(true)` 写盘、损坏自动 `.bak` 备份、路径规范化去重与数值清洗 | `System.Text.Json`, `System.IO` | 是（4 项用例） |
| `MusicManager.cs` | MP3 背景音乐管理器：异步读取、4 字节头预检、100 MB 防 OOM 上限、单曲循环、音量与遮挡静音 | `Godot.AudioStreamMP3`, `System.IO` | 是（1 项用例） |
| `SkinManager.cs` | 外部 `skins/<子目录>/` 热插拔皮肤发现与 `skin.json` 安全解析（64 KB 上限 + `Color.HtmlIsValid` 校验） | `System.IO`, `System.Text.Json` | 0 |
| `HotkeyConfig.cs` | 基于 `GetAsyncKeyState` 的全局快捷键边沿检测、状态同步与改键捕获 | `user32.dll` | 是（4 项用例） |
| `AppLogger.cs` | 有界轮转文件日志器（`user://logs/app.log`，最多 3×1 MB）与全局未捕获异常钩子 | `System.IO`, `AppDomain` | 是（1 项用例） |
