param([string]$Folder = "$PSScriptRoot\photo13",[switch]$Check)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Folder).Path
if (!(Test-Path -LiteralPath (Join-Path $root 'manifest.json'))) {throw 'Missing manifest.json'}
$types=@{'.js'='text/javascript';'.json'='application/json';'.html'='text/html';'.css'='text/css';'.jpg'='image/jpeg';'.png'='image/png'}
$allowed=@{}
foreach($name in @('index.html','style.css','viewer.js','gpu.js','camera.js','lab.js','discovery.js','hunt.js','manifest.json','game.json')){$allowed[$name]=$true}
$index=Get-Content -LiteralPath (Join-Path $root 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
foreach($w in $index.works){
  if($w.id -notmatch '^[0-9a-f]{32}$'){throw 'Invalid work ID'}
  foreach($suffix in @('.jpg','.small.jpg','.json')){$allowed[$w.id+$suffix]=$true}
  if($index.experiments){
    if($w.width -gt 2048 -or $w.height -gt 2048){throw 'Invalid work size'}
    for($x=0;$x -lt $w.width;$x+=256){
      for($y=0;$y -lt $w.height;$y+=256){$allowed["$($w.id)-$($x/256)-$($y/256).jpg"]=$true}
    }
    $mapFile=Join-Path $root ($w.id+'.json')
    if((Test-Path -LiteralPath $mapFile) -and !((Get-Item -LiteralPath $mapFile).Attributes -band [IO.FileAttributes]::ReparsePoint)){
      $map=Get-Content -LiteralPath $mapFile -Encoding UTF8 -Raw | ConvertFrom-Json
      foreach($p in $map.direct.PSObject.Properties){
        if($p.Value -match '^[a-f0-9]{64}-[a-f0-9]{6}-[01]\.jpg$'){$allowed[$p.Value+'.png']=$true}
      }
    }
  }
}
if($index.detail -eq 'detail.json'){
  $allowed['detail.json']=$true
  $detailFile=Join-Path $root 'detail.json'
  if((Test-Path -LiteralPath $detailFile) -and !((Get-Item -LiteralPath $detailFile).Attributes -band [IO.FileAttributes]::ReparsePoint)){
    $details=Get-Content -LiteralPath $detailFile -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach($p in $details.PSObject.Properties){
      foreach($item in $p.Value){
        if($item.src -match '^[a-f0-9]{64}-[a-f0-9]{6}-[01]-[0-9]+\.jpg$'){$allowed[$item.src]=$true}
      }
    }
  }
}
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,18433)
try {$listener.Start()} catch {
  $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
  $listener.Start()
}
try {
  $port=$listener.LocalEndpoint.Port
  $url="http://127.0.0.1:$port/"
  Write-Output "PHOTO MOSAIC LAB $url   Close this window to stop."
  if(!$Check){Start-Process $url}
  while($true){
    $client=$listener.AcceptTcpClient()
    try{
      $client.ReceiveTimeout=1500
      $stream=$client.GetStream()
      $reader=[IO.StreamReader]::new($stream,[Text.Encoding]::ASCII)
      $request=$reader.ReadLine()
      $valid=$false
      while($line=$reader.ReadLine()){if($line -eq "Host: 127.0.0.1:$port"){$valid=$true}}
      $status='404 Not Found';$bytes=@();$mime='text/plain'
      if($valid -and $request -match '^(?:GET|HEAD) /([A-Za-z0-9._-]*) HTTP/1\.[01]$'){
        $name=$Matches[1]
        if(!$name){$name='index.html'}
        $file=Join-Path $root $name
        if($name -eq 'game.json' -and !(Test-Path -LiteralPath $file)){$file=Join-Path "$PSScriptRoot\viewer" $name}
        if($name -in @('index.html','style.css','viewer.js','gpu.js','camera.js','lab.js','discovery.js','hunt.js')){$file=Join-Path "$PSScriptRoot\viewer" $name}
        $ext=[IO.Path]::GetExtension($name)
        if($allowed.ContainsKey($name) -and $types.ContainsKey($ext) -and (Test-Path -LiteralPath $file -PathType Leaf) -and !((Get-Item -LiteralPath $file).Attributes -band [IO.FileAttributes]::ReparsePoint)){
          $status='200 OK';$mime=$types[$ext];$bytes=[IO.File]::ReadAllBytes($file)
        }
      }
      $head=[Text.Encoding]::ASCII.GetBytes("HTTP/1.1 $status`r`nContent-Type: $mime`r`nContent-Length: $($bytes.Length)`r`nConnection: close`r`n`r`n")
      $stream.Write($head,0,$head.Length)
      if($bytes.Length -and $request -notlike 'HEAD *'){$stream.Write($bytes,0,$bytes.Length)}
    }catch [IO.IOException]{}finally{$client.Dispose()}
    if($Check){break}
  }
}finally{$listener.Stop()}
