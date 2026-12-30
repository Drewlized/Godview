#Requires -Version 7
# -Browser also starts Chrome on the private desktop with a throwaway profile and a local page.
# -Source reads another copy of src, to compare read.txt before and after a change.
param([switch]$Browser,[int]$Runs=25,[string]$Source='src',
    [string]$Scenes='wpf,forms,win32,wpf-list,forms-list,wpf-deep,wpf-slow,stop-wpf,stop-forms')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/bulk-'+[guid]::NewGuid().ToString('N')))
Get-ChildItem (Join-Path $root $Source) -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/PrivateDesktop.ps1","$PSScriptRoot/BulkControls.cs","$PSScriptRoot/BulkScenes.cs" $work
Push-Location $work
try {
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.BulkControls $(if(Test-Path BulkRead.cs){'-p:DefineConstants=BULK'}) -o app
    if($LASTEXITCODE){throw 'Fixture build failed'}
    $env:GODVIEW_BULK_RUNS=$Runs
    $failed=@()
    # One private desktop for each window, so a stuck one cannot hide the others.
    foreach($scene in @($Scenes -split ',')+@(if($Browser){'chrome'})){
        $env:GODVIEW_BULK_SCENE=$scene -replace '^shown-'
        if($env:RUNNER_ENVIRONMENT -eq 'github-hosted' -and $scene -match '^(chrome|shown-)'){
            # Chrome shows no window on a private desktop there.
            $d=New-Item -ItemType Directory ('run-'+[guid]::NewGuid().ToString('N').Substring(0,8))
            $p=Start-Process ./app/DrewOrbit.exe -ArgumentList '--shown' -WorkingDirectory $d -PassThru
            if(!$p.WaitForExit(150000)){$p.Kill($true)};$global:LASTEXITCODE=0;Get-Content "$d/verification.txt"
        }else{powershell.exe -NoProfile -File ./PrivateDesktop.ps1}
        $log=Get-ChildItem ./run-*/verification.txt | Sort-Object LastWriteTime | Select-Object -Last 1
        if($LASTEXITCODE -or !$log -or (Get-Content $log)[-1] -ne 'PASS bulk controls'){$failed+=$scene}
    }
    if($failed){throw "Bulk control test failed: $failed"}
}finally{
    Pop-Location
    Remove-Item Env:GODVIEW_BULK_RUNS,Env:GODVIEW_BULK_SCENE -ErrorAction SilentlyContinue
    # Only programs started from this run's own folder.
    Get-Process DrewOrbit -ErrorAction SilentlyContinue | Where-Object {$_.Path -like "$work*"} | Stop-Process -Force
}
