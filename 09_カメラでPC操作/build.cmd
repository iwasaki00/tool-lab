@echo off
setlocal
cd /d "%~dp0"
set "SDK=dotnet"
if exist ".sdk\dotnet.exe" set "SDK=.sdk\dotnet.exe"
"%SDK%" publish app -c Release -r win-x64 --self-contained true -o dist\MotionLab || exit /b 1
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; Copy-Item -LiteralPath ([char]0x8d77+[string][char]0x52d5+'.cmd') -Destination dist; Copy-Item README.md,docs -Destination dist -Recurse -Force; if(Test-Path .sdk\LICENSE.txt){Copy-Item .sdk\LICENSE.txt,.sdk\ThirdPartyNotices.txt dist\MotionLab}; Add-Type -AssemblyName System.IO.Compression.FileSystem; $zip='MotionControlLab-0.2.3-win-x64.zip'; $tmp=$zip+'.tmp'; [IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path dist).Path,(Join-Path $PWD $tmp),[IO.Compression.CompressionLevel]::Fastest,$false,[Text.Encoding]::UTF8); Move-Item -LiteralPath $tmp -Destination $zip -Force"
