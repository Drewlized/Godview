#Requires -Version 7
# Moves the real mouse and types, so it runs only on a throwaway computer.
param([switch]$DisposableSession)
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$out=(New-Item -ItemType Directory -Force "$root/artifacts/drawn-app").FullName
$env:APP_TRIAL_OUT=(New-Item -ItemType Directory -Force "$env:RUNNER_TEMP/drawn-trial").FullName
$version='45.8.3';$hash='ecd177071a451c969516cc945187ea1c9dcd5c95804c852081e8d36a994c7600'
$zip="$env:RUNNER_TEMP/electron.zip"
Invoke-WebRequest "https://github.com/electron/electron/releases/download/v$version/electron-v$version-win32-x64.zip" -OutFile $zip
if((Get-FileHash $zip -Algorithm SHA256).Hash -ne $hash){throw 'The downloaded file is not the expected one.'}
$app="$env:RUNNER_TEMP/drawn-app"
Expand-Archive $zip $app
Rename-Item "$app/electron.exe" 'DrawnApp.exe'
$null=New-Item -ItemType Directory -Force "$app/resources/app"
Copy-Item "$PSScriptRoot/main.js" "$app/resources/app/"
'{"name":"drawn","main":"main.js","version":"1.0.0"}'|Set-Content "$app/resources/app/package.json"
$env:DRAWN_APP="$app/DrawnApp.exe"
# Everything on a hosted computer runs as administrator, which GODVIEW refuses. Only that check is
# switched off, in this throwaway copy.
$work="$env:RUNNER_TEMP/drawn-build"
Copy-Item "$root/src" $work -Recurse
Copy-Item "$PSScriptRoot/DrawnTrial.cs" $work
$desktop=Get-Content -Raw "$work/Desktop.cs";$same="static bool StandardUser(uint pid)"
if(($desktop -split [regex]::Escape($same)).Count -ne 2){throw 'The administrator check has moved.'}
$desktop.Replace($same,"static bool StandardUser(uint pid)=>true;`n    static bool RealStandardUser(uint pid)")|Set-Content -NoNewline "$work/Desktop.cs"
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.DrawnTrial -o "$work/app"
if($LASTEXITCODE){throw 'Build failed'}
try{
  $run=Start-Process "$work/app/DrewOrbit.exe" -WorkingDirectory $out -PassThru
  if(!$run.WaitForExit(300000)){$run.Kill($true);Add-Content "$out/verification.txt" 'FAIL took longer than five minutes'}
}finally{
  Get-Process DrawnApp -ErrorAction SilentlyContinue|Stop-Process -Force
  Copy-Item "$env:APP_TRIAL_OUT/drawn.log" $out -ErrorAction SilentlyContinue
}
Get-Content "$out/verification.txt"
if((Get-Content "$out/verification.txt")[-1] -ne 'PASS drawn app trial'){throw 'Drawn app trial failed'}
