#Requires -Version 7
param([switch]$DisposableSession)
# Many ordinary lists of presses, to find a wrong one. ONLY for a disposable GitHub computer.
# It uses the visible desktop, the mouse position and the keyboard, opens and closes windows of its own,
# Edge, Chrome and Firefox with profiles of their own, File Explorer, Settings and other programs of Windows. It refuses to start anywhere else.
# No AI model, microphone or network is used. To stop it early: cancel the run on GitHub.
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or ![Environment]::UserInteractive){throw 'Only for a disposable GitHub computer'}
$root=Split-Path -Parent $PSScriptRoot
$out=New-Item -ItemType Directory -Force -Path (Join-Path $root 'artifacts/everyday')
$work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/everyday-build-'+[guid]::NewGuid().ToString('N').Substring(0,10)))
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/EverydayTrial.cs","$PSScriptRoot/EverydayPractice.cs","$PSScriptRoot/EverydayReal.cs" $work
# Every program on GitHub's computers runs as administrator, and GODVIEW rightly refuses those.
# Only this throwaway copy leaves that check out, and only there. The source is not changed.
& "$PSScriptRoot/LeaveOutAdminCheck.ps1" $work
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.EverydayTrial -p:OutputType=Exe -o "$work/app"
if($LASTEXITCODE){throw 'Build failed'}
Push-Location $out
try{
    $p=Start-Process "$work/app/Godview.exe" -ArgumentList '--disposable' -PassThru -WindowStyle Hidden
    if(!$p.WaitForExit(3600000)){$p.Kill();Get-Content -Encoding utf8 verification.txt;throw 'The trial took more than an hour'}
    Get-Content -Encoding utf8 verification.txt
    if((Get-Content verification.txt)[-1] -ne 'PASS everyday'){throw 'Everyday trial failed'}
}finally{Pop-Location}
