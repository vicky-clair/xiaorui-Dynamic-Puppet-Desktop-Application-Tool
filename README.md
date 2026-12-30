# 敦煌飞天桌面互动精灵（FeitianDesktopFairy）

一款基于 **Godot 4.4.1（.NET 8 / C#）** 与 **Windows 原生 Win32 / Shell COM 接口**打造的轻量级 Windows 桌面互动精灵软件。

电影级写实 2.5D 敦煌飞天仙子悬浮在**桌面壁纸与普通应用窗口之间**（绝不遮挡你的工作/游戏窗口），用 3 条实时飘动的半透明丝绸长飘带把**真实的 Windows 桌面快捷图标**随机扫落到桌面下方空位，露出“哎呀不小心打掉了”的灵动微惊表情，等图标滚入不重叠的空位停稳后，再凌空飞下亲手拾起、逐一送回原来的桌面槽位。

---

## 核心特性

- **电影级写实 4 姿态飞天 + 实时长飘带与星尘**：
  - 内置 `pose_idle`（凌空悬停）、`pose_whip`（长飘带横扫）、`pose_oops`（哎呀不小心打掉了）、`pose_pickup`（伸手亲手拾取）4 套透明高清姿态，配 3 条丝绸长飘带与可开关金色星尘粒子。
- **真实 Windows 桌面图标互动（零重复、不重叠、不断腿）**：
  - 通过 Windows Shell（`IShellFolder` + `IShellItemImageFactory` + `hbmMask`）精准提取桌面图标（包含「此电脑」「回收站」「控制面板」等系统虚拟图标与本地化快捷方式）；
  - 每次随机扫落 1 个真实图标，原位清空不产生重影；掉落图标无文字、不拉伸、严格避开底部 Windows 任务栏，并自动滚入与所有桌面图标不重叠的空位；
  - **未掉落图标**保持 100% 原生单击/双击/右键可用；**已掉落图标**支持鼠标拖拽抛掷，双击同样可直接打开对应程序或系统文件夹。
- **异常退出自动恢复账本 + 单实例保护**：
  - 移动任意桌面图标前原子落盘恢复账本（`desktop_icon_ledger.json`，`Flush(true)` 持久化），即便遭遇强杀或断电，下次启动自动还原残留图标；亦支持命令行 `FeitianDesktopFairy.exe --restore-icons` 紧急恢复。
  - 内置单实例命名互斥锁，重复双击自动唤起已有控制台，不会冲突。
- **多屏原生壁纸轮播 + MP3 背景音乐**：
  - 通过 Windows `IDesktopWallpaper` 原生接口支持按文件夹自动扫描导入、去重、一键清空、倒计时轮播、5 种缩放模式与 4 种多屏模式（全部同步 / 每屏独立 / 跨屏拼接 / 仅主屏），自动转码 `.webp`。
  - 支持导入本地 MP3（100 MB 防 OOM 安全上限、4 字节头校验）、单曲循环、音量调节及全屏窗口遮挡自动静音。
- **5 套主题托盘控制台 + 低占用工作防打扰**：
  - 不常驻 Windows 底部任务栏，收纳在右下角系统托盘（金色莲花图标）；支持 **敦煌青绿 / 晴空蔚蓝 / 樱花淡粉 / 暮紫星云 / 曜石暗夜** 5 套高对比度主题、自定义全局快捷键、单屏显示锁定、全屏遮挡自动低耗休眠（12 FPS），以及兼容第三方桌面整理软件的 **「纯观赏模式」**。
- **极速启动**：
  - 默认 **Vulkan Mobile** 渲染后端（常规热启动约 1.8–2.2 秒），不支持 Vulkan 的老旧显卡自动回退 **OpenGL 3.3**；全链路异步扫描桌面图标、次姿态贴图、壁纸与 MP3。

---

## 运行环境要求

- **操作系统**：Windows 10 / Windows 11（64 位 `x86_64`）
- **显卡支持**：支持 Vulkan 1.0+（首选）或 OpenGL 3.3（自动回退）
- **运行库**：便携发布包已自包含完整 `.NET 8` 运行时，**普通用户无需安装 Godot 或 .NET**

---

## 普通用户快速上手（便携版）

1. 将 `FeitianDesktopFairy_Win64_Portable.zip` 完整解压到任意可写目录（例如 `D:\Apps\FeitianDesktopFairy\`，**请勿单独把 `.exe` 拖出文件夹**）。
2. 双击 `FeitianDesktopFairy.exe` 启动。
3. **关闭 Windows 自动排列图标（首次必看）**：
   - 在桌面空白处右键 → **查看** → 取消勾选 **「自动排列图标」**（若勾选，Windows 会把移走的图标立刻弹回原位；程序控制台顶部也会自动弹出橙色提示）。
4. **日常操作**：
   - 左键点击右下角系统托盘的金色莲花图标可随时打开/隐藏控制台，右键打开快捷菜单；
   - 默认全局快捷键（可在控制台「快捷键与设置」页自由修改或点「执行」测试）：
     | 快捷键 | 功能 |
     | :--- | :--- |
     | `Ctrl + Alt + P` | 暂停 / 继续仙女动作 |
     | `Ctrl + Alt + F` | 立即触发飘带扫落 1 个图标 |
     | `Ctrl + Alt + R` | 立即亲手捡回全部掉落图标 |
     | `Ctrl + Alt + H` | 隐藏 / 显示仙女 |
     | `Ctrl + Alt + S` | 打开 / 隐藏控制台 |

---

## 注意事项与常见问题（FAQ）

1. **装了 Wallpaper Engine / Fences / 360 或腾讯桌面整理，图标不掉落怎么办？**
   - 这类软件会接管 Windows 原生桌面图层 `SysListView32`。请在控制台 **「快捷键与设置」** 页勾选 **「纯观赏模式（不移动真实桌面图标）」**，即可零冲突正常观赏仙女、使用壁纸轮播与背景音乐。
2. **首次启动弹出 Windows SmartScreen 或杀毒软件提示？**
   - 因本软件为开源未签名便携版，且移动真实桌面图标需要访问 `explorer.exe` 的桌面列表坐标，首次运行可能弹出提醒，点击「更多信息 → 仍要运行 / 允许」即可（本程序**零网络请求**，完全本地离线运行）。
3. **如果电脑异常断电导致桌面图标没回来怎么恢复？**
   - 直接重新打开 `FeitianDesktopFairy.exe` 即可自动读取恢复账本还原；
   - 也可以在命令行执行紧急恢复（不启动图形界面）：
     ```powershell
     .\FeitianDesktopFairy.exe --restore-icons
     ```
4. **如何查看运行日志排查问题？**
   - 在控制台「快捷键与设置」页点击 **「📂 打开运行日志目录」**（位于 `%APPDATA%\Godot\app_userdata\FeitianDesktopFairy\logs\app.log`）。
5. **如何安全退出？**
   - 请通过控制台底部 **「安全退出并还原所有桌面图标」** 或托盘右键 **「安全退出（恢复桌面）」** 退出。

---

## 如何添加自定义人物皮肤

1. 在控制台「人偶与音乐」页点击 **「皮肤目录」**（即程序同级 `skins\` 文件夹）。
2. 新建一个英文/拼音子文件夹（如 `skins\gufeng_red\`），放入透明背景 PNG（建议 1024×1024、人物朝左）：
   - `pose_idle.png`（必填：悬停待机姿态）
   - `pose_whip.png`（选填：甩飘带扫落姿态）
   - `pose_oops.png`（选填：不小心打掉后的微惊表情）
   - `pose_pickup.png`（选填：伸手捡起/放回姿态）
   - `skin.json`（选填：皮肤显示名称与 3 条丝绸飘带 / 星尘十六进制配色）
3. 回到控制台点一下 **「刷新」**，下拉选择新皮肤即可热切换。详细示例见 [skins/README_如何添加新皮肤.txt](./GodotProject/skins/README_如何添加新皮肤.txt)。

---

## 开发者构建、测试与导出指南

### 环境依赖
- [Godot Engine 4.4.1 .NET (Mono)](https://godotengine.org/)（Windows x64 + 对应导出模板）
- [.NET 8 SDK](https://dotnet.microsoft.com/)（兼容 .NET 8/9/10/11 SDK 编译 `net8.0`）

### 常用命令

```powershell
# 1. 编译主工程（0 警告 0 错误）
dotnet build GodotProject\FeitianDesktopFairy.csproj --nologo

# 2. 运行 xUnit 自动化单元测试（13/13 通过）
dotnet test Tests\FeitianDesktopFairy.Tests\FeitianDesktopFairy.Tests.csproj --nologo --verbosity minimal

# 3. 依赖安全漏洞检查
dotnet list GodotProject\FeitianDesktopFairy.csproj package --vulnerable

# 4. 导出 Windows 64 位独立便携版（需先将 GodotProject\skins\ 复制到 Release\FeitianDesktopFairy\skins\）
Godot_v4.4.1-stable_mono_win64_console.exe --headless --quit --path GodotProject --export-release "Windows Desktop" Release\FeitianDesktopFairy\FeitianDesktopFairy.exe
```

---

## 项目目录与工程治理文档（EGM Mode B Phase 0–13）

```text
├── README.md                              # 项目总览与用户使用说明（本文件）
├── AGENTS.md                              # Agent 工程规范、构建命令与安全红线
├── PROJECT-STATUS.md                      # 项目当前状态与 13 阶段进度总表
├── Run_Feitian_Desktop.bat                # 本地开发一键启动脚本
├── GodotProject/
│   ├── project.godot                      # Godot 4.4.1 工程配置（Vulkan Mobile + OpenGL3 回退）
│   ├── export_presets.cfg                 # Windows x64 独立导出预设
│   ├── scenes/Main.tscn                   # 主透明覆盖层场景
│   ├── scripts/                           # 全部 11 个核心 C# 脚本（含中文注释）
│   ├── skins/                             # 外部热插拔皮肤包目录（含 .gdignore）
│   └── docs/                              # EGM 完整工程文档（SITEMAP / 需求 / 调研 / 架构 / ADR / QA / 审计 / 发布）
└── Tests/
    └── FeitianDesktopFairy.Tests/         # xUnit 自动化单元测试工程（13 个用例）
```

- 项目知识地图：[GodotProject/docs/SITEMAP.md](./GodotProject/docs/SITEMAP.md)
- 系统架构与 ADR：[system-architecture.md](./GodotProject/docs/architecture/system-architecture.md)
- QA 测试报告与已知限制：[test-report.md](./GodotProject/docs/qa/test-report.md) | [known-issues.md](./GodotProject/docs/qa/known-issues.md)
- 发布说明与部署手册：[release-notes.md](./GodotProject/docs/release/release-notes.md) | [deployment-guide.md](./GodotProject/docs/release/deployment-guide.md)

## 开源许可

本项目代码及运行库遵循 MIT 许可规范（捆绑的 Godot Engine 4.4.1 与 .NET 8 Runtime 均采用 MIT 许可，详见发布包内 `THIRD_PARTY_NOTICES.txt`）。
