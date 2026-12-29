# Optional ETW capture. Dedicated P0-18 self-hosted VM only.
param([ValidateSet('Start','Stop')][string]$Action,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$wpr=Get-Command wpr.exe -ErrorAction SilentlyContinue
if(!$wpr){Write-Output 'WPR_UNAVAILABLE';exit 3}
$marker=Join-Path $env:RUNNER_TEMP 'p018-wpr-active.marker'
if($Action -eq 'Start'){
    if(Test-Path $marker){throw 'P0-18 WPR marker already exists; refusing a second trace.'}
    $status=(& wpr.exe -status 2>&1 | Out-String)
    if($status -match '(?i)recording is in progress|recording session is active'){throw 'An ETW/WPR recording is already active; P0-18 will not take it over.'}
    & wpr.exe -start GeneralProfile -filemode
    if($LASTEXITCODE -ne 0){throw "WPR start failed with exit code $LASTEXITCODE"}
    Set-Content -LiteralPath $marker -Value ([DateTime]::UtcNow.ToString('o')) -Encoding ascii
    Write-Output 'P018_WPR=STARTED'
}else{
    if(!(Test-Path $marker)){Write-Output 'P018_WPR=NOT_STARTED';exit 0}
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Output) | Out-Null
    & wpr.exe -stop $Output 'Godview P0-18 dedicated production-path run'
    if($LASTEXITCODE -ne 0){throw "WPR stop failed with exit code $LASTEXITCODE"}
    Remove-Item -LiteralPath $marker -Force
    Write-Output 'P018_WPR=STOPPED'
}
