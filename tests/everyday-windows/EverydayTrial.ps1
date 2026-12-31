#Requires -Version 7
# Gives GODVIEW everyday Windows requests on a throwaway computer with three displays. It changes settings and closes windows.
param([switch]$DisposableSession,[Parameter(Mandatory)][string]$Requests,[int]$Part=0,[int]$Parts=1)
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$files=(New-Item -ItemType Directory -Force "$env:USERPROFILE/Documents/Trial").FullName
Set-Content "$files/notes.txt" "Buy milk`nCall the plumber";Set-Content "$files/budget.csv" "month,food`nJanuary,210"
Set-Content "$env:USERPROFILE/Desktop/letter.txt" 'Dear Anna'
foreach($p in 'HKLM:\SOFTWARE\Policies\Microsoft\Edge','HKLM:\SOFTWARE\Policies\Google\Chrome'){$null=New-Item -Force $p}
Set-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Edge' HideFirstRunExperience 1 -Type DWord
$oobe='HKLM:\SOFTWARE\Policies\Microsoft\Windows\OOBE';$null=New-Item -Force $oobe;Set-ItemProperty $oobe DisablePrivacyExperience 1 -Type DWord
Get-Process WWAHost,ServerManager -ErrorAction SilentlyContinue|Stop-Process -Force
$out=(New-Item -ItemType Directory -Force "$root/artifacts/everyday-windows").FullName
$rows=Get-Content $Requests -Encoding utf8|Where-Object{$_ -and $_[0] -ne '#'};$i=0
$mine=@($rows|Where-Object{($i++)%$Parts -eq $Part});Set-Content "$out/requests.tsv" $mine -Encoding utf8
$env:TRIAL_REQUESTS="$out/requests.tsv";$env:TRIAL_FILES=$files
$work="$env:RUNNER_TEMP/everyday-build";Copy-Item "$root/src" $work -Recurse;Copy-Item "$PSScriptRoot/EverydayTrial.cs" $work
# Everything on a hosted computer runs as administrator, which GODVIEW refuses. Only that check is switched off, in this copy.
$desktop=Get-Content -Raw "$work/Desktop.cs";$same='static bool StandardUser(uint pid)'
if(($desktop -split [regex]::Escape($same)).Count -ne 2){throw 'The administrator check has moved.'}
$desktop.Replace($same,"static bool StandardUser(uint pid)=>true;`n    static bool RealStandardUser(uint pid)")|Set-Content -NoNewline "$work/Desktop.cs"
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.EverydayTrial -o "$work/app" | Select-String 'error|DrewOrbit ->'
if($LASTEXITCODE){throw 'Build failed'}
& "$root/tests/screens/Displays.ps1" -Folder "$root/displays"
(New-Object -ComObject Shell.Application).MinimizeAll()
$screens=Start-Process "$root/displays/IddSampleApp.exe" -PassThru -WindowStyle Hidden;Start-Sleep 12
$page=Start-Process pwsh -ArgumentList '-NoProfile','-File',"$PSScriptRoot/page.ps1" -PassThru -WindowStyle Hidden
try{
  $run=Start-Process "$work/app/Godview.exe" -WorkingDirectory $out -PassThru
  if(!$run.WaitForExit(([int]($env:TRIAL_MINUTES ?? 90)+15)*60000)){$run.Kill($true);Add-Content "$out/verification.txt" 'FAIL the test took too long'}
}finally{Stop-Process $page,$screens -ErrorAction SilentlyContinue}
Get-Content "$out/verification.txt" -Encoding utf8
if((Get-Content "$out/verification.txt")[-1] -notlike 'END*'){throw 'The test did not finish'}
