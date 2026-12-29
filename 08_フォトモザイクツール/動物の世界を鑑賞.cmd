@echo off
setlocal
cd /d "%~dp0"
if not exist "artifacts\animal-world\web\manifest.json" (
 echo ANIMAL WORLD is not built. See docs\animal-world.md.
 pause
 exit /b 1
)
if /i "%~1"=="--check" (
 powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\serve.ps1" -Folder ".\artifacts\animal-world\web" -Check
 exit /b
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\serve.ps1" -Folder ".\artifacts\animal-world\web"
if errorlevel 1 pause
