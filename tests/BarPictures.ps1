# Runs the scratch app with scripted states and puts pictures of the bar in one sheet. Nothing private is in it.
param([string]$Out='bar-pictures')
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$full=(Resolve-Path $Out).Path
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained -p:GodviewLocal=true -o bar-app -v q
if($LASTEXITCODE){throw 'Build failed'}
$env:BARDEMO=$full
$app=Start-Process bar-app/DrewOrbit.exe -ArgumentList '--open' -PassThru
if(!$app.WaitForExit(180000)){$app.Kill();Write-Host 'FAILED bar pictures: still running after 3 minutes'}
$log=Join-Path $full 'log.txt'
if(!(Test-Path $log)){throw 'FAILED bar pictures: the app wrote no log'}
$text=Get-Content $log -Encoding utf8;$text
Add-Type -AssemblyName System.Drawing
$files=Get-ChildItem $full -Filter *.png | Where-Object Name -ne 'sheet.png' | Sort-Object Name
$sheet=[Drawing.Bitmap]::new(1290,[int][Math]::Ceiling($files.Count/3)*140);$g=[Drawing.Graphics]::FromImage($sheet);$g.Clear([Drawing.Color]::FromArgb(223,233,236))
for($i=0;$i -lt $files.Count;$i++){
  $p=[Drawing.Image]::FromFile($files[$i].FullName);$w=[Math]::Min($p.Width,860);$h=[Math]::Min($p.Height,480)
  $top=[Math]::Min(225,[Math]::Max(0,$p.Height-260))
  $g.DrawImage($p,[Drawing.Rectangle]::new(($i%3)*430,[Math]::Floor($i/3)*140,$w/2,130),[Drawing.Rectangle]::new(0,$top,$w,260),[Drawing.GraphicsUnit]::Pixel);$p.Dispose()
}
$png=Join-Path $full 'sheet.png';$sheet.Save($png,[Drawing.Imaging.ImageFormat]::Png)
Write-Host 'SHEET-BEGIN';[Convert]::ToBase64String([IO.File]::ReadAllBytes($png),'InsertLineBreaks');Write-Host 'SHEET-END'
if($text[-1] -ne 'END' -or $text -match 'Exception'){Write-Host 'FAILED bar pictures';exit 1}
Write-Host "PASS bar pictures: $($files.Count)"
