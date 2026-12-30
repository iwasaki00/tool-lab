$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$folder='lab\animal-world\bin'
New-Item -Type Directory -Force $folder |Out-Null
Copy-Item viewer $folder -Recurse -Force
Copy-Item vendor\QRCoder* $folder -Force
Copy-Item vendor\codecs\* $folder -Force
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /main:AnimalDemo /define:LAB8 /r:System.Xaml.dll /r:"$fw\netstandard.dll" /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\WindowsBase.dll" /r:vendor\codecs\Magick.NET.Core.dll /r:vendor\codecs\Magick.NET-Q8-x64.dll /r:vendor\QRCoder.dll /nologo /target:exe /platform:x64 /optimize+ /unsafe /debug- /codepage:65001 /out:"$folder\Demo.exe" /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs animal\AnimalDemo.cs |Where-Object {$_ -notmatch 'CS0649'}
if($LASTEXITCODE){throw 'compile'}
