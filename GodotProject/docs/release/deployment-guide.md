# Phase 11 — Deployment & Operations Guide (`v1.1`)

## 1. Portable Installation (Windows 10/11 x64)
1. Extract `FeitianDesktopFairy_Win64_Portable.zip` to any writable directory (e.g., `D:\Apps\FeitianDesktopFairy\`).
2. Keep `FeitianDesktopFairy.exe`, `data_FeitianDesktopFairy_windows_x86_64/`, and `skins/` together in the same folder.
3. Double-click `FeitianDesktopFairy.exe`. No Godot or .NET installation is required.

## 2. First-Run Desktop Configuration
- To enable real desktop icon sweeping: right-click empty desktop → **查看 (View)** → uncheck **自动排列图标 (Auto arrange icons)**.
- If using Wallpaper Engine, Fences, or 360/Tencent Desktop Organizer: open Console → **快捷键与设置** → enable **纯观赏模式（不移动真实桌面图标）**.

## 3. Emergency Icon Recovery & Diagnostics
- **Automatic Recovery**: Relaunching `FeitianDesktopFairy.exe` after a crash or power loss automatically restores any stranded icons recorded in `%APPDATA%\Godot\app_userdata\FeitianDesktopFairy\desktop_icon_ledger.json`.
- **Headless CLI Recovery** (even if GPU drivers fail):
  ```powershell
  .\FeitianDesktopFairy.exe --restore-icons
  ```
- **Diagnostic Logs**: Click **📂 打开运行日志目录** in Console Settings (or open `%APPDATA%\Godot\app_userdata\FeitianDesktopFairy\logs\app.log`).
