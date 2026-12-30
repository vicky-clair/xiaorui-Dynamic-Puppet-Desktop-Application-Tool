# AGENTS.md — Engineering Standards for `FeitianDesktopFairy`

## 1. Project Identity & Workspace Map
- **Repository Root**: `C:\XMWJJ\U3Dfenitiang\`
- **Godot 4.4.1 (.NET 8 / C#) Project**: `GodotProject/` (`FeitianDesktopFairy.csproj`, `project.godot`, `export_presets.cfg`)
- **Automated Unit Tests**: `Tests/FeitianDesktopFairy.Tests/` (`xUnit 2.9.2`)
- **Governance & Architecture Docs**: `GodotProject/docs/SITEMAP.md`, `PROJECT-STATUS.md`
- **Portable Release Output** *(git-ignored)*: `Release/FeitianDesktopFairy/` & `Release/FeitianDesktopFairy_Win64_Portable.zip`

## 2. Hard Red Lines (Non-Negotiable)
1. **Desktop Icon Safety First**: NEVER delete, rename, or modify user `.lnk`/desktop files. Every offscreen move MUST write to the atomic recovery ledger (`user://desktop_icon_ledger.json`) BEFORE moving the real icon and restore cleanly on exit/crash.
2. **No Blind Visibility / Click-Through Changes**: NEVER modify `WS_EX_LAYERED`, `WS_EX_TRANSPARENT`, `SetLayeredWindowAttributes(LWA_ALPHA=255)`, or `project.godot` renderer settings without empirically verifying BOTH real-screen visibility (`CopyFromScreen`) AND cross-process click-through (`WindowFromPoint` != overlay).
3. **Strict Thread Boundaries**: Godot `Node`, `ImageTexture`, and UI mutations MUST run on the main thread. `IShellFolder` COM calls on background threads MUST run in an `STA` thread and release all COM RCWs via `SafeReleaseCom(...)`.
4. **Zero Unverified Claims**: Report every build, test, and smoke command strictly as `Passed`, `Failed`, `Blocked`, or `Not Run` with real command output. Never mark planned code fixes as `Resolved`.
5. **Approval Gates**: Never run `git push`, major dependency upgrades, or public releases without explicit user approval. Never commit `Release/`, `.godot/`, `bin/`, `obj/`, or secrets.

## 3. Build, Test & Export Commands

```powershell
# 1. Build main Godot C# assembly (must be 0 warnings, 0 errors)
dotnet build GodotProject\FeitianDesktopFairy.csproj --nologo

# 2. Run automated xUnit tests (must be 100% passing)
dotnet test Tests\FeitianDesktopFairy.Tests\FeitianDesktopFairy.Tests.csproj --nologo --verbosity minimal

# 3. Check NuGet package advisories
dotnet list GodotProject\FeitianDesktopFairy.csproj package --vulnerable

# 4. Export standalone Windows x64 release (sync GodotProject\skins\ excluding *.import/.gdignore)
C:\Tools\Godot_v4.4.1-stable_mono_win64\Godot_v4.4.1-stable_mono_win64_console.exe --headless --quit --path GodotProject --export-release "Windows Desktop" Release\FeitianDesktopFairy\FeitianDesktopFairy.exe
```

## 4. Coding & Architecture Invariants
- **Win32 P/Invoke**: Always check `VirtualAllocEx` != `IntPtr.Zero`, `GetDC` != `IntPtr.Zero`, and free every handle/remote buffer in `finally`. On x64 Windows, `STRRET` size MUST remain `272` bytes.
- **Async Callbacks**: Every `Task.Run` / `Thread` deferred callback MUST check a monotonic generation/version counter AND `IsInstanceValid(this)` before mutating state.
- **Lazy Console UI**: Whenever `TrayConsoleWindow.RebuildConsoleContents()` frees `_rootBgPanel`, ALL cached `Control` fields MUST be nulled immediately, and every UI updater MUST guard with `IsInstanceValid(...)`.
- **Atomic Persistence**: Write JSON files to `*.tmp` first, then replace via `File.Move(tmp, target, overwrite: true)`. Validate untrusted user JSON (`Color.HtmlIsValid`, file size caps, numeric range clamping).
- **Zero-Allocation Hot Paths**: Reuse pre-allocated arrays in `_Draw()` (`PhotorealFairy2D.DrawSilkRibbon`) and avoid per-frame LINQ allocations in `_Process()`.

## 5. Required Handoff Format
Every completed milestone or fix turn MUST report:
1. Completed `TASK-ID`s and modified files (with clickable links).
2. Real verification table (`dotnet build`, `dotnet test`, and live EXE smoke/visual verification if UI/Win32 changed).
3. Remaining risks, deferred items, and recommended next step.
