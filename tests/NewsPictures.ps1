# Runs the scratch app and tries "What's new" and the two looks of the floating answer. Nothing private is in it.
param([string]$Out='news-check')
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$full=(Resolve-Path $Out).Path
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained -p:GodviewLocal=true -o news-app -v q
if($LASTEXITCODE){throw 'Build failed'}
$env:INKDEMO=$full
$app=Start-Process news-app/DrewOrbit.exe -ArgumentList '--open' -PassThru
if(!$app.WaitForExit(60000)){$app.Kill();Write-Host 'FAILED: the pictures of the answers'}
"pictures of the answers: "+(Get-Content (Join-Path $full 'done.txt') -Encoding utf8)+", "+@(Get-ChildItem $full -Filter *.png).Count
Remove-Item Env:INKDEMO;$env:NEWSDEMO=$full;$env:NEWSFILM='1'
$app=Start-Process news-app/DrewOrbit.exe -ArgumentList '--open' -PassThru
if(!$app.WaitForExit(280000)){$app.Kill();Write-Host 'FAILED: still running'}
$text=Get-Content (Join-Path $full 'log.txt') -Encoding utf8;$text
if(!($text -match 'PASS what is new')){exit 1}
