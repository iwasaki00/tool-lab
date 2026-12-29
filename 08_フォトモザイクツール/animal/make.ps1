$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$root='lab/animal-world'
if(Test-Path artifacts/animal-world/web){Write-Output "Existing web directory preserved. Open the viewer instead.";exit 0}
if(!(Test-Path "$root/metadata/manifest.json") -or !(Test-Path "$root/targets.txt")){throw 'Curated manifest and targets required. See docs/animal-world.md.'}
$rows=Get-Content -Encoding UTF8 -Raw "$root/metadata/manifest.json" | ConvertFrom-Json
if($rows.Count -ne 1000){throw '1000 reviewed photos required'}
$python=@($env:PHOTO_PYTHON,(Join-Path $env:ProgramData 'anaconda3\python.exe'),(Join-Path $env:USERPROFILE 'anaconda3\python.exe'),'python.exe') | Where-Object {$_ -and (Get-Command $_ -ErrorAction SilentlyContinue)} |Select-Object -First 1
if(!$python){throw 'Set PHOTO_PYTHON to Python with Pillow and numpy'}
& $python -c "import PIL,numpy"
if($LASTEXITCODE){throw 'Pillow and numpy required'}
& "$PSScriptRoot/compile.ps1"
& "$root/bin/Demo.exe" world
if($LASTEXITCODE){throw 'World generation failed'}
& "$root/bin/Demo.exe" compare
if($LASTEXITCODE){throw 'Comparison failed'}
foreach($f in 'gallery','check'){
    & $python "animal/$f.py"
    if($LASTEXITCODE){throw $f}
}
Write-Output 'ANIMAL WORLD OK'
