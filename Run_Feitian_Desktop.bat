@echo off
setlocal
set "GODOT_EXE=%GODOT_BIN%"
if "%GODOT_EXE%"=="" if exist "C:\Tools\Godot_v4.4.1-stable_mono_win64\Godot_v4.4.1-stable_mono_win64.exe" set "GODOT_EXE=C:\Tools\Godot_v4.4.1-stable_mono_win64\Godot_v4.4.1-stable_mono_win64.exe"
if "%GODOT_EXE%"=="" set "GODOT_EXE=godot"
start "" "%GODOT_EXE%" --path "%~dp0GodotProject"
