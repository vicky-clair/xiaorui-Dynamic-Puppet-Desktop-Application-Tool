# Phase 9 — QA Test Report (`FeitianDesktopFairy` v1.1)

* **Execution Date**: 2026-12-30
* **Tested Artifact**: `Release/FeitianDesktopFairy/FeitianDesktopFairy.exe` (`22:39:01`) & `FeitianDesktopFairy_Win64_Portable.zip` (`68.17 MB`)

## Results Summary

| Test ID | Status | Root Cause Category | Real Recorded Output |
| :--- | :---: | :---: | :--- |
| `QA-UNIT-01` (`dotnet build`) | **`Passed`** | N/A | `0 个警告, 0 个错误` (`3.08s`) |
| `QA-UNIT-02` (`dotnet test`) | **`Passed`** | N/A | `失败: 0, 通过: 13, 跳过: 0, 总计: 13` (`1s`) |
| `QA-SEC-01` (`package --vulnerable`) | **`Passed`** | N/A | `没有易受攻击的包` (0 advisories) |
| `QA-LIVE-01` (`--restore-icons`) | **`Passed`** | N/A | `Exited=True ExitCode=0`, logged `CLI --restore-icons completed: restored 0 icon(s).` |
| `QA-LIVE-02` (Overlay & Click-Through) | **`Passed`** | N/A | `Responding=True Overlay=9252738 ExStyle=0x80800B0 LWA=True(a=255) Hit=Chrome_RenderWidgetHostHWND` |
| `QA-LIVE-03` (Single-Instance Mutex) | **`Passed`** | N/A | `SecondExitedCleanly=True PrimaryStillAlive=True`, logged `Second instance detected; surfacing existing console and exiting.` |
| `QA-LIVE-04` (`AppLogger` file output) | **`Passed`** | N/A | `app.log` created and populated with timestamped GPU/OS, CLI, and Mutex logs |
| `QA-LIVE-05` (Intel/AMD iGPU & Win10) | **`Not Run`** | Env (Host is Win11 + RTX 2060) | Requires physical testing on secondary Intel/AMD/Win10 machines |
| `QA-LIVE-06` (Live `taskkill /F` crash-replay with real icon) | **`Not Run`** | Safety (Host Desktop Protection) | Unit-tested ledger serialization/parsing/clamping + CLI exit verified; live forced-kill on user's desktop deferred to user acceptance test |
