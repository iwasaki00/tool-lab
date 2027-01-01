@echo off
setlocal
cd /d "%~dp0"
if "%~1"=="--smoke" (
 "MotionLab\MotionLab.exe" --smoke
 exit /b
)
if exist "dist\MotionLab\MotionLab.exe" (
 start "" "dist\MotionLab\MotionLab.exe"
 exit /b
)
if exist "MotionLab\MotionLab.exe" (
 start "" "MotionLab\MotionLab.exe"
 exit /b
)
echo Run build.cmd with .NET 10 SDK first.
pause
