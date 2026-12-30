#Requires -Version 7
param([switch]$DisposableSession)
# Known steps in real programs: Notepad, Paint, Settings, Edge and Chrome. ONLY for a disposable
# GitHub computer. It uses the visible desktop, the mouse position and the keyboard, opens and closes
# those programs, and turns "Transparency effects" in Settings on and off.
# It refuses to start anywhere else. No AI model, microphone or network is used.
# To stop it early: cancel the run on GitHub.
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or ![Environment]::UserInteractive){throw 'Only for a disposable GitHub computer'}
$root=Split-Path -Parent $PSScriptRoot
$out=New-Item -ItemType Directory -Force -Path (Join-Path $root 'artifacts/known-apps')
$work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/known-build-'+[guid]::NewGuid().ToString('N').Substring(0,10)))
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/KnownAppsTrial.cs" $work
# Every program on these computers runs as administrator, and GODVIEW rightly refuses those.
# Only this throwaway copy leaves that one check out. The source is not changed.
$file=Join-Path $work 'WindowReason.cs';$text=Get-Content -Raw $file
$check='elevated!=0?Refusal.Administrator:null'
if(($text.Split($check).Count-1) -ne 1){throw 'The administrator check has moved'}
Set-Content -NoNewline -Encoding utf8 $file $text.Replace($check,'null')
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.KnownAppsTrial -p:OutputType=Exe -o "$work/app"
if($LASTEXITCODE){throw 'Build failed'}
Push-Location $out
try{
    $p=Start-Process "$work/app/DrewOrbit.exe" -ArgumentList '--disposable' -PassThru -WindowStyle Hidden
    if(!$p.WaitForExit(600000)){$p.Kill();throw 'The trial took more than ten minutes'}
    Get-Content -Encoding utf8 verification.txt
    if((Get-Content verification.txt)[-1] -ne 'PASS known apps'){throw 'Known apps trial failed'}
}finally{Pop-Location}
