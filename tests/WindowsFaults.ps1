#Requires -Version 7
# Faults reported against comparable Windows assistants. Everything runs on a
# private desktop with a disposable settings folder. No device is opened.
#   -Part quick   hooks, microphone formats, setup, transparency, adapters, targets
#   -Part soak    handles and memory over many show, update and hide cycles
#   -Only NAME -Scale N   one kind of window for N times as many cycles
param([ValidateSet('quick','soak','all')][string]$Part='all',[int]$Scale=1,[string]$Only='')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/faults-'+[guid]::NewGuid().ToString('N').Substring(0,10)))
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/PrivateDesktop.ps1","$PSScriptRoot/WindowsFaults.cs" $work
Push-Location $work
try {
    dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.WindowsFaults -o app
    if($LASTEXITCODE){throw 'Fixture build failed'}
    $env:GODVIEW_FAULT_SCALE="$Scale"
    # One process for each kind of window: the launcher allows 150 seconds.
    $kinds=if($Only){$Only}else{'caption','pointer','guide arrow','number labels','display label','display shape','edge lights','orb','tray icon'}
    $runs=@()
    if($Part -ne 'soak'){$runs+=,@('quick','')}
    if($Part -ne 'quick'){foreach($kind in $kinds){$runs+=,@('soak',$kind)}}
    foreach($run in $runs){
        $env:GODVIEW_FAULT_PART=$run[0];$env:GODVIEW_FAULT_ONLY=$run[1]
        Get-ChildItem -Directory -Filter 'run-*' | Remove-Item -Recurse -Force
        powershell.exe -NoProfile -File ./PrivateDesktop.ps1
        if($LASTEXITCODE -or (Get-Content ./run-*/verification.txt)[-1] -ne "PASS windows faults $($run[0])"){throw "Windows fault check failed: $run"}
    }
}finally{
    # The launcher leaves its process behind after a timeout. Stop only ours.
    Get-Process DrewOrbit -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq (Join-Path $work 'app/DrewOrbit.exe').Replace('/','\')} | ForEach-Object {Stop-Process -Id $_.Id}
    Remove-Item Env:GODVIEW_FAULT_PART,Env:GODVIEW_FAULT_SCALE,Env:GODVIEW_FAULT_ONLY -ErrorAction SilentlyContinue
    Pop-Location
}
