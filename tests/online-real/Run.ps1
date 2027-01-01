#Requires -Version 7
param([string]$Assembly="$PSScriptRoot/../../src/bin/Release/net10.0-windows10.0.19041.0/win-x64/Godview.dll")
$ErrorActionPreference='Stop'
$dll=(Resolve-Path -LiteralPath $Assembly).Path
$stage=Join-Path $PSScriptRoot ('obj/smoke-'+[guid]::NewGuid().ToString('N'))
dotnet publish "$PSScriptRoot/OnlineReal.csproj" -c Release -p:NuGetAudit=false --self-contained false -o "$stage/app"
if($LASTEXITCODE){throw 'Fixture build failed'}
Copy-Item -LiteralPath $dll -Destination "$stage/app/Godview.dll"
# Reuse the private desktop launcher, changing only the executable in the disposable copy.
$launcher=Get-Content -Raw -LiteralPath "$PSScriptRoot/../PrivateDesktop.ps1"
if(!$launcher.Contains('app/Godview.exe')){throw 'Unexpected private launcher'}
$launcher.Replace('app/Godview.exe','app/OnlineReal.exe') | Set-Content "$stage/PrivateDesktop.ps1"
powershell.exe -NoProfile -File "$stage/PrivateDesktop.ps1"
if($LASTEXITCODE){throw 'Private desktop launch failed'}
$log=Get-Content "$stage/run-*/verification.txt"
if($log[-1] -ne 'PASS all 4 offline picture checks' -or @($log -match '^PASS window ').Count -ne 4){throw 'Offline picture checks incomplete'}
