param([string]$Folder = "$PSScriptRoot\photo13",[switch]$Check)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Folder).Path
if (!(Test-Path -LiteralPath (Join-Path $root 'manifest.json'))) {throw 'Missing manifest.json'}
$types=@{'.js'='text/javascript';'.json'='application/json';'.html'='text/html';'.css'='text/css';'.jpg'='image/jpeg';'.png'='image/png'}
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
      if($valid -and $request -match '^GET /([A-Za-z0-9._-]*) HTTP/1\.[01]$'){
        $name=$Matches[1]
        if(!$name){$name='index.html'}
        $file=Join-Path $root $name
        if($name -in @('index.html','style.css','viewer.js','gpu.js','camera.js','lab.js')){$file=Join-Path "$PSScriptRoot\viewer" $name}
        $ext=[IO.Path]::GetExtension($name)
        if($types.ContainsKey($ext) -and (Test-Path -LiteralPath $file -PathType Leaf) -and !((Get-Item -LiteralPath $file).Attributes -band [IO.FileAttributes]::ReparsePoint)){
          $status='200 OK';$mime=$types[$ext];$bytes=[IO.File]::ReadAllBytes($file)
        }
      }
      $head=[Text.Encoding]::ASCII.GetBytes("HTTP/1.1 $status`r`nContent-Type: $mime`r`nContent-Length: $($bytes.Length)`r`nConnection: close`r`n`r`n")
      $stream.Write($head,0,$head.Length)
      if($bytes.Length){$stream.Write($bytes,0,$bytes.Length)}
    }catch [IO.IOException]{}finally{$client.Dispose()}
    if($Check){break}
  }
}finally{$listener.Stop()}
