#Requires -Version 7
param([switch]$DisposableSession,[switch]$OwnPc)
# Many ordinary lists of presses, to find a wrong one. For a disposable GitHub computer, or with -OwnPc on somebody's own one that is free.
# With -OwnPc GODVIEW's administrator check stays in, a hand on the mouse ends it, and windows that were open before are not used or closed.
# It uses the visible desktop, the mouse position and the keyboard, opens and closes windows of its own,
# Edge, Chrome and Firefox with profiles of their own, File Explorer, Settings and other programs of Windows. Without one of the two it refuses to start.
# No AI model, microphone or network is used. To stop it early: cancel the run on GitHub.
$ErrorActionPreference='Stop'
if(![Environment]::UserInteractive -or (!$OwnPc -and (!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'))){throw 'Only for a disposable GitHub computer, or with -OwnPc'}
$env:ORBIT_OWN_PC=if($OwnPc){'1'}else{''}
$root=Split-Path -Parent $PSScriptRoot
$out=New-Item -ItemType Directory -Force -Path (Join-Path $root 'artifacts/everyday')
$work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/everyday-build-'+[guid]::NewGuid().ToString('N').Substring(0,10)))
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/EverydayTrial.cs","$PSScriptRoot/EverydayPractice.cs","$PSScriptRoot/EverydayReal.cs" $work
# Every program on GitHub's computers runs as administrator, and GODVIEW rightly refuses those.
# Only this throwaway copy leaves that check out, and only there. The source is not changed.
if(!$OwnPc){& "$PSScriptRoot/LeaveOutAdminCheck.ps1" $work}
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.EverydayTrial -p:OutputType=Exe -o "$work/app"
if($LASTEXITCODE){throw 'Build failed'}
Push-Location $out
try{
    $p=Start-Process "$work/app/Godview.exe" -ArgumentList $(if($OwnPc){'--own-pc'}else{'--disposable'}) -PassThru -WindowStyle Hidden
    if(!$p.WaitForExit(3600000)){$p.Kill();Get-Content -Encoding utf8 verification.txt;throw 'The trial took more than an hour'}
    Get-Content -Encoding utf8 verification.txt
    if((Get-Content verification.txt)[-1] -ne 'PASS everyday'){throw 'Everyday trial failed'}
}finally{Pop-Location}
