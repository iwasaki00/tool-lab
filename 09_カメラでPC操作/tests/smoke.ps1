$ErrorActionPreference='Stop'
$exe=(Resolve-Path 'dist/MotionLab/MotionLab.exe').Path
$start=Get-Date
$proc=Start-Process -FilePath $exe -ArgumentList '--smoke' -WindowStyle Hidden -PassThru
if (!$proc.WaitForExit(15000)){
 if ($proc.Path -eq $exe) { $proc.Kill() }
 throw 'Startup timeout'
}
if ($proc.ExitCode -ne 0 -or (Get-Item docs/windows.png).LastWriteTime -lt $start){throw "Startup failed $($proc.ExitCode)"}
Write-Output 'PASS WPF smoke'
