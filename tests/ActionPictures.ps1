# Runs the scratch app, moves its pointer over a made-up window and prints checks and one sheet of pictures. Nothing private is in it.
param([string]$Out='action-pictures')
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$full=(Resolve-Path $Out).Path
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained -p:GodviewLocal=true -o action-app -v q
if($LASTEXITCODE){throw 'Build failed'}
$env:VISDEMO=$full
$app=Start-Process action-app/DrewOrbit.exe -ArgumentList '--open' -PassThru
if(!$app.WaitForExit(240000)){$app.Kill();Write-Host 'FAILED: still running after 4 minutes'}
$log=Join-Path $full 'log.txt'
if(!(Test-Path $log)){throw 'FAILED: the app wrote no log'}
$text=Get-Content $log -Encoding utf8;$text
Add-Type -AssemblyName System.Drawing
$ways=@(Get-ChildItem $full -Filter 'way*.png' | Sort-Object Name);$words=@(Get-ChildItem $full -Filter 'word*.png' | Sort-Object Name)
$sheet=[Drawing.Bitmap]::new(1720,2600);$g=[Drawing.Graphics]::FromImage($sheet);$g.Clear([Drawing.Color]::Gray)
for($i=0;$i -lt 16 -and $ways.Count;$i++){
  $p=[Drawing.Image]::FromFile($ways[[Math]::Floor($i*($ways.Count-1)/15)].FullName);$g.DrawImage($p,($i%3)*573,[Math]::Floor($i/3)*287,570,285);$p.Dispose()
}
for($i=0;$i -lt $words.Count;$i++){
  $p=[Drawing.Image]::FromFile($words[$i].FullName);$g.DrawImage($p,($i%3)*573,1722+[Math]::Floor($i/3)*108,570,[int](570*$p.Height/$p.Width));$p.Dispose()
}
$png=Join-Path $full 'sheet.png';$sheet.Save($png,[Drawing.Imaging.ImageFormat]::Png)
Write-Host 'SHEET-BEGIN';[Convert]::ToBase64String([IO.File]::ReadAllBytes($png),'InsertLineBreaks');Write-Host 'SHEET-END'
if(!($text -match 'PASS visible actions')){exit 1}
