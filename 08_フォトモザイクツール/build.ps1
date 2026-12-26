param([switch]$CompileOnly)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$folder = 'dist\PhotoMosaicLab-0.4.0-win-x64'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
Copy-Item viewer $folder -Force -Recurse
Copy-Item vendor\QRCoder* $folder -Force
& $compiler /r:vendor\QRCoder.dll /nologo /target:winexe /platform:x64 /optimize+ /debug- /codepage:65001 /out:"$folder\PhotoMosaicLab.exe" /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll *.cs
if ($LASTEXITCODE -ne 0) { throw 'Release build failed' }
if($CompileOnly){return}
$launcher = [char]0x8d77 + [string][char]0x52d5 + '.cmd'
@('@echo off','cd /d "%~dp0"','start "" "%~dp0PhotoMosaicLab.exe"') | Set-Content -LiteralPath (Join-Path $folder $launcher) -Encoding ASCII
if(Test-Path README.md){Copy-Item README.md $folder -Force}
Copy-Item -LiteralPath 'serve.ps1' -Destination $folder -Force
Get-ChildItem -Filter 'Web*.cmd' | Copy-Item -Destination $folder -Force
foreach($set in @('world10','world30','world100','photo13')){
    if(Test-Path -LiteralPath $set){
        $dest=Join-Path $folder $set
        Copy-Item -LiteralPath $set -Destination $folder -Recurse -Force
        Copy-Item viewer\* $dest -Force
        $checks=Join-Path $dest 'checksums.json'
        if(Test-Path $checks){
            $list=Get-Content $checks -Encoding UTF8 -Raw | ConvertFrom-Json
            foreach($file in Get-ChildItem viewer -File){
                $list | Add-Member -NotePropertyName $file.Name -NotePropertyValue ((Get-FileHash $file.FullName).Hash.ToLowerInvariant()) -Force
            }
            [IO.File]::WriteAllText((Resolve-Path $checks),($list | ConvertTo-Json -Compress))
        }
    }
}
if(Test-Path 'docs'){Copy-Item -LiteralPath docs -Destination $folder -Recurse -Force}
Compress-Archive -LiteralPath $folder -DestinationPath "$folder.zip" -Force
