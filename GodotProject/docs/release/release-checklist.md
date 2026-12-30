# Phase 11 — Release Readiness Checklist (`v1.1` Portable)

* **Release Candidate**: `FeitianDesktopFairy` v1.1 (`Release/FeitianDesktopFairy_Win64_Portable.zip`)
* **Date**: 2026-12-30
* **Honest Release Verdict**: **`CONDITIONAL GO`**
  - **`GO`** for multi-PC user acceptance testing (all local builds, 13/13 xUnit tests, CLI recovery, single-instance Mutex, layered click-through, and logger verified).
  - **`Hold Broad Public Distribution`** until verified on at least 1 Intel UHD / AMD Radeon iGPU laptop and 1 Windows 10 machine (`KI-001`), and until `OQ-001`/`OQ-005` (Authenticode signing & commercial sprite terms) are decided.

## 13-Item Release Readiness Check

| # | Check Item | Status | Evidence |
| :---: | :--- | :---: | :--- |
| 1 | Clean build (`dotnet build`) with 0 warnings / 0 errors | `Passed` | `0 warnings, 0 errors` |
| 2 | Automated test suite (`dotnet test`) 100% green | `Passed` | `13 / 13` xUnit cases passing |
| 3 | Dependency vulnerability audit (`dotnet list package --vulnerable`) | `Passed` | 0 vulnerable packages |
| 4 | All Critical & High Phase 0 & Phase 10 code findings resolved | `Passed` | `F-001..F-013` & `CQ-001..CQ-011` resolved |
| 5 | Crash-recovery ledger + `--restore-icons` CLI verified | `Passed` | Atomic `Flush(true)` + composite matching + CLI `ExitCode=0` |
| 6 | Single-instance Mutex verified on exported EXE | `Passed` | 2nd instance exits cleanly, primary stays alive |
| 7 | Visual transparency & OS-level click-through verified | `Passed` | `ExStyle=0x80800B0`, `LWA=True(a=255)`, click-through verified |
| 8 | Self-contained `.NET 8` runtime & external `skins/` verified | `Passed` | 187 runtime DLLs (`hostfxr.dll`/`coreclr.dll`) + 4-pose `skins/` |
| 9 | Third-party MIT notices bundled (`THIRD_PARTY_NOTICES.txt`) | `Passed` | Bundled in `Release/FeitianDesktopFairy/` |
| 10 | User documentation (`使用说明.txt`, `skins/README_如何添加新皮肤.txt`) accurate | `Passed` | Updated to match v1.1 UI labels & renderer |
| 11 | Git repository clean (`.gitignore` excludes `Release/`, `.godot/`, `bin/`, `obj/`) | `Passed` | Clean `.gitignore` verified |
| 12 | Multi-PC hardware matrix (Intel/AMD iGPU + Windows 10) | `Unverified` | Host is Win11 + RTX 2060 (`KI-001`) |
| 13 | Authenticode code signing & custom PE `.ico` | `Deferred` | Tracked in `TASK-OPT-001` / `TASK-OPT-003` (`OQ-001`) |
