#Requires -Version 7
# Builds the tour together with the app's own source, unchanged.
param([Parameter(Mandatory)][string]$Out)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path;$work=Join-Path $root 'artifacts/screens'
New-Item -ItemType Directory -Force (Split-Path $work) | Out-Null
Copy-Item "$root/src" $work -Recurse;Copy-Item "$PSScriptRoot/Tour.cs" $work
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:EnableWindowsTargeting=true -p:StartupObject=DrewOrbit.ScreenTour -p:OutputType=Exe -v q -o $Out
if($LASTEXITCODE){throw 'Build failed'}
