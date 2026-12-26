$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$folder = 'dist\PhotoMosaicLab-0.3.0-win-x64'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
Copy-Item viewer $folder -Force -Recurse
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /debug- /codepage:65001 /out:"$folder\PhotoMosaicLab.exe" /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll *.cs
if ($LASTEXITCODE -ne 0) { throw 'Release build failed' }
$launcher = [char]0x8d77 + [string][char]0x52d5 + '.cmd'
@('@echo off','cd /d "%~dp0"','start "" "%~dp0PhotoMosaicLab.exe"') | Set-Content -LiteralPath (Join-Path $folder $launcher) -Encoding ASCII
if(Test-Path README.md){Copy-Item README.md $folder -Force}
Copy-Item -LiteralPath 'serve.ps1' -Destination $folder -Force
Get-ChildItem -Filter 'Web*.cmd' | Copy-Item -Destination $folder -Force
foreach($set in @('world10','world30','world100','photo13')){
    if(Test-Path -LiteralPath $set){
        Copy-Item -LiteralPath $set -Destination $folder -Recurse -Force
    }
}
if(Test-Path 'docs'){Copy-Item -LiteralPath docs -Destination $folder -Recurse -Force}
Compress-Archive -LiteralPath $folder -DestinationPath "$folder.zip" -Force
