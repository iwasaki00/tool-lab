@echo off
setlocal
cd /d "%~dp0"
if not exist "artifacts\animal-world\reports\compare.html" (
 echo See docs\animal-world.md
 pause
 exit /b 1
)
start "" "artifacts\animal-world\reports\compare.html"
