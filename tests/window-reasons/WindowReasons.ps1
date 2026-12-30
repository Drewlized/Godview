#Requires -Version 7
# Puts a fixture window into each state on a private desktop and records what Desktop.Check says.
param([string]$Source,[switch]$Report) # -Source another revision's src, -Report prints without judging the wording
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
if(!$Source){$Source=Join-Path $root 'src'}
$work=New-Item -ItemType Directory -Path (Join-Path $root ('artifacts/reasons-'+[guid]::NewGuid().ToString('N').Substring(0,10)))
Get-ChildItem $Source -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/../PrivateDesktop.ps1","$PSScriptRoot/WindowReasons.cs" $work
if($Report){'' | Set-Content "$work/report-only"}
Push-Location $work
try {
    $build=dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.WindowReasons -o app
    if($LASTEXITCODE){$build | Select-String 'error' | Select-Object -First 10 | Out-Host;throw 'Fixture build failed'}
    powershell.exe -NoProfile -File ./PrivateDesktop.ps1
    if($LASTEXITCODE -or (Get-Content ./run-*/verification.txt)[-1] -ne 'PASS window reasons'){throw 'Window reason test failed'}
}finally{Pop-Location}
