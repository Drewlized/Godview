#Requires -Version 7
# Uses the real mouse and keyboard on a made-up program, so it runs only on a throwaway computer.
param([switch]$DisposableSession)
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$work="$env:RUNNER_TEMP/menu-safety";Copy-Item "$root/src" $work -Recurse;Copy-Item "$PSScriptRoot/MenuSafety.cs" $work
$desktop=Get-Content -Raw "$work/Desktop.cs";$same='static bool StandardUser(uint pid)'
if(($desktop -split [regex]::Escape($same)).Count -ne 2){throw 'The administrator check has moved.'}
$desktop.Replace($same,"static bool StandardUser(uint pid)=>true;`n    static bool RealStandardUser(uint pid)")|Set-Content -NoNewline "$work/Desktop.cs"
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.MenuSafety -o "$work/app" | Select-String 'error|DrewOrbit ->'
if($LASTEXITCODE){throw 'Build failed'}
$out=(New-Item -ItemType Directory -Force "$root/artifacts/menu-safety").FullName
$run=Start-Process "$work/app/Godview.exe" -WorkingDirectory $out -PassThru
if(!$run.WaitForExit(300000)){$run.Kill($true);Add-Content "$out/verification.txt" 'FAIL the test took too long'}
Get-Content "$out/verification.txt" -Encoding utf8
if((Get-Content "$out/verification.txt")[-1] -ne 'PASS menu safety'){throw 'Menu safety test failed'}
