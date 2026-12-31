param([switch]$CompileOnly,[switch]$Trial,[switch]$CheckCinema)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$folder = 'dist\PhotoMosaicLab-1.1.3-win-x64'
if($Trial){$folder='lab\density112\bin'}
if($CheckCinema){$Trial=$true;$folder='lab\density112\verify'}
New-Item -ItemType Directory -Path $folder -Force | Out-Null
Copy-Item viewer $folder -Force -Recurse
Copy-Item vendor\QRCoder* $folder -Force
Copy-Item vendor\codecs\* $folder -Force
$fw=Split-Path $compiler
$symbol=if($Trial){'/define:LAB8'}else{'/define:RELEASE'}
& $compiler $symbol /r:System.Xaml.dll /r:"$fw\netstandard.dll" /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\WindowsBase.dll" /r:vendor\codecs\Magick.NET.Core.dll /r:vendor\codecs\Magick.NET-Q8-x64.dll /r:vendor\QRCoder.dll /nologo /target:winexe /win32icon:assets\icons\PhotoMosaicLab.ico /resource:assets\icons\PhotoMosaicLab.ico,PhotoMosaicLab.ico /platform:x64 /optimize+ /unsafe /debug- /codepage:65001 /out:"$folder\PhotoMosaicLab.exe" /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs
if ($LASTEXITCODE -ne 0) { throw 'Release build failed' }
if($CompileOnly){return}
$launcher = [char]0x8d77 + [string][char]0x52d5 + '.cmd'
@('@echo off','cd /d "%~dp0"','start "" "%~dp0PhotoMosaicLab.exe"') | Set-Content -LiteralPath (Join-Path $folder $launcher) -Encoding ASCII
foreach($document in 'README.md','CHANGELOG.md','PROJECT_COMPLETION_v1.0.0.md'){
    Copy-Item -LiteralPath $document -Destination $folder -Force
}
Copy-Item -LiteralPath 'serve.ps1' -Destination $folder -Force
Get-ChildItem -Filter 'Web*.cmd' | Copy-Item -Destination $folder -Force
foreach($set in @('bank100','world10','world30','world100','photo13')){
    if(!(Test-Path -LiteralPath (Join-Path $set 'manifest.json'))){throw "Missing sample: $set"}
    if(Test-Path -LiteralPath $set){
        $dest=Join-Path $folder $set
        Copy-Item -LiteralPath $set -Destination $folder -Recurse -Force
        Copy-Item viewer\* $dest -Force
        $checks=Join-Path $dest 'checksums.json'
        $list=[ordered]@{}
        foreach($file in Get-ChildItem $dest -File){
            if($file.Name -ne 'checksums.json'){
                $list[$file.Name]=(Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant()
            }
        }
        [IO.File]::WriteAllText($checks,($list | ConvertTo-Json -Compress))
    }
}
if(Test-Path 'docs'){Copy-Item -LiteralPath docs -Destination $folder -Recurse -Force}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$src=(Resolve-Path -LiteralPath $folder).Path
$temp="$src.$([guid]::NewGuid()).part"
[System.IO.Compression.ZipFile]::CreateFromDirectory($src,$temp,[System.IO.Compression.CompressionLevel]::Optimal,$true)
if([IO.File]::Exists("$src.zip")){
    [IO.File]::Replace($temp,"$src.zip",[System.Management.Automation.Language.NullString]::Value)
}else{
    [IO.File]::Move($temp,"$src.zip")
}