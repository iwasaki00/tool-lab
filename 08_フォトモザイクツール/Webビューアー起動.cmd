@echo off
setlocal
cd /d "%~dp0"
if "%~1"=="" (
 powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0serve.ps1"
) else (
 powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0serve.ps1" -Folder "%~f1"
)
if errorlevel 1 pause
