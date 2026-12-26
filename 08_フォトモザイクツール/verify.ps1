$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
& .\build.ps1
$dir = Join-Path $PSScriptRoot ('lab\run-' + (Get-Date -Format yyyyMMdd-HHmmss-fff))
New-Item -ItemType Directory -Path $dir | Out-Null
foreach ($mode in @('--test','--restore-test')) {
    $p = Start-Process -FilePath '.\dist\PhotoMosaicLab-0.4.0-win-x64\PhotoMosaicLab.exe' -ArgumentList @($mode,('"' + $dir + '"')) -WindowStyle Hidden -Wait -PassThru
    if ($p.ExitCode -ne 0) {Get-Content "$dir\*.txt" -Encoding UTF8; throw "Test failed $dir"}
}
Get-Content "$dir\results.txt" -Encoding UTF8
Write-Output $dir
