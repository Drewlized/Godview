#Requires -Version 7
# Gives GODVIEW everyday requests in real Chrome and Edge, on a page with a video that plays, and checks the page afterwards.
# It opens and closes programs and uses the real mouse and keyboard, so it runs only on a throwaway computer.
param([switch]$DisposableSession,[Parameter(Mandatory)][string]$Apps,[string]$Requests="$PSScriptRoot/requests.txt")
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$files=(New-Item -ItemType Directory -Force "$env:USERPROFILE/Documents/Trial").FullName
curl.exe -sSL --fail --retry 3 -o "$env:RUNNER_TEMP/film.mp4" https://media.w3.org/2010/05/sintel/trailer.mp4
if($LASTEXITCODE){throw 'No film'}
$edge='HKLM:\SOFTWARE\Policies\Microsoft\Edge';$null=New-Item -Force $edge;Set-ItemProperty $edge HideFirstRunExperience 1 -Type DWord
$out=(New-Item -ItemType Directory -Force "$root/artifacts/web-basics").FullName
$env:REAL_FILES=$files;$env:REAL_APPS=$Apps;$env:REAL_REQUESTS=(Resolve-Path $Requests).Path;
# Everything on a hosted computer runs as administrator, which GODVIEW refuses. Only that check is
# switched off, in this throwaway copy.
$work="$env:RUNNER_TEMP/web-build";Copy-Item "$root/src" $work -Recurse;Copy-Item "$PSScriptRoot/WebTrial.cs" $work
$desktop=Get-Content -Raw "$work/Desktop.cs";$same='static bool StandardUser(uint pid)'
if(($desktop -split [regex]::Escape($same)).Count -ne 2){throw 'The administrator check has moved.'}
$desktop.Replace($same,"static bool StandardUser(uint pid)=>true;`n    static bool RealStandardUser(uint pid)")|Set-Content -NoNewline "$work/Desktop.cs"
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained ($env:RUNNER_ARCH -eq 'ARM64' ? 'true' : 'false') -p:StartupObject=DrewOrbit.RealTrial -o "$work/app" | Select-String 'error|DrewOrbit ->'
if($LASTEXITCODE){throw 'Build failed'}
# The first sign-in page of Windows 11 stands in front of everything on a hosted computer.
$oobe='HKLM:\SOFTWARE\Policies\Microsoft\Windows\OOBE';$null=New-Item -Force $oobe;Set-ItemProperty $oobe DisablePrivacyExperience 1 -Type DWord
Get-Process WWAHost -ErrorAction SilentlyContinue|Stop-Process -Force
$page=Start-Process pwsh -ArgumentList '-NoProfile','-File',"$PSScriptRoot/page.ps1",'-Video',"$env:RUNNER_TEMP/film.mp4" -PassThru -WindowStyle Hidden
# The hosted Windows 11 opens a terminal for Linux again and again, in front of the program that is tested. This test needs no Linux.
if($env:RUNNER_ARCH -eq 'ARM64'){$no='HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\wsl.exe';$null=New-Item -Force $no;Set-ItemProperty $no Debugger 'wscript.exe //B //Nologo'}
try{
  $run=Start-Process "$work/app/Godview.exe" -WorkingDirectory $out -PassThru
  if(!$run.WaitForExit([int]($env:REAL_MINUTES ?? 110)*60000)){$run.Kill($true);Add-Content "$out/verification.txt" 'FAIL the test took too long'}
}finally{Stop-Process $page -ErrorAction SilentlyContinue}
Get-Content "$out/verification.txt" -Encoding utf8
if((Get-Content "$out/verification.txt")[-1] -notlike 'END*'){throw 'The test did not finish'}
if(Select-String -Quiet -SimpleMatch '· harness ' "$out/verification.txt"){throw 'Some requests could not be tried'}
