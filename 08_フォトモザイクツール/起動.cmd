@echo off
setlocal
cd /d "%~dp0"
if not exist "dist\PhotoMosaicLab-0.4.0-win-x64\PhotoMosaicLab.exe" (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
    if errorlevel 1 (
        pause
        exit /b 1
    )
)
start "" "%~dp0dist\PhotoMosaicLab-0.4.0-win-x64\PhotoMosaicLab.exe"
