#Requires -Version 7
param([switch]$Stop)
# The fast helper with real Windows signals, controls and presses. It runs on a
# private desktop with its own small windows, so nothing appears on the screen
# and the mouse and keyboard stay free. No AI model, screen picture, network,
# microphone or saved setting is used. It takes about two minutes.
#
# On the visible screen: only the PowerShell window it is started from. The small
# windows "Music fixture" and "Permission" are on the private desktop.
# To stop it early, run this in a second PowerShell window:
#   pwsh -NoProfile -File tests/FastHelper.ps1 -Stop
# That ends only programs built by this test, never an installed Godview.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if($Stop){
    $mine=(Join-Path $root 'artifacts\fast-helper-').Replace('/','\')
    $found=@(Get-Process DrewOrbit -ErrorAction SilentlyContinue | Where-Object {$_.Path -and $_.Path.StartsWith($mine,[StringComparison]::OrdinalIgnoreCase)})
    $found | Stop-Process -Force
    "Stopped $($found.Count) test program(s)."
    exit
}
$work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/fast-helper-'+[guid]::NewGuid().ToString('N').Substring(0,10)))
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/PrivateDesktop.ps1","$PSScriptRoot/FastHelperTrial.cs" $work
# Every program on GitHub's computers runs as administrator, and GODVIEW rightly refuses those.
# Only this throwaway copy leaves that check out, and only there. The source is not changed.
if($env:RUNNER_ENVIRONMENT -eq 'github-hosted'){& "$PSScriptRoot/LeaveOutAdminCheck.ps1" $work}
$before=$env:ORBIT_FAST_HELPER
Push-Location $work
try{
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.FastHelperTrial -o app
    if($LASTEXITCODE){throw 'Fixture build failed'}
    # For this process and its children only.
    $env:ORBIT_FAST_HELPER='1'
    powershell.exe -NoProfile -File ./PrivateDesktop.ps1
    if($LASTEXITCODE -or (Get-Content ./run-*/verification.txt)[-1] -ne 'PASS fast helper'){throw 'Fast helper test failed'}
}finally{
    $env:ORBIT_FAST_HELPER=$before
    # The launcher leaves its process behind after a timeout. Stop only ours.
    Get-Process DrewOrbit -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq (Join-Path $work 'app/DrewOrbit.exe').Replace('/','\')} | ForEach-Object {Stop-Process -Id $_.Id}
    Pop-Location
}
