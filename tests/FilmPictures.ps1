# Runs the scratch app beside made-up full-screen windows. Nothing private is in it.
param([string]$Out='film-check')
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$full=(Resolve-Path $Out).Path
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained -p:GodviewLocal=true -o film-app -v q
if($LASTEXITCODE){throw 'Build failed'}
$env:FILMDEMO=$full
$app=Start-Process film-app/DrewOrbit.exe -ArgumentList '--open' -PassThru
if(!$app.WaitForExit(180000)){$app.Kill();Write-Host 'FAILED: still running after 3 minutes'}
$text=Get-Content (Join-Path $full 'log.txt') -Encoding utf8;$text
if(!($text -match 'PASS full screen')){exit 1}
