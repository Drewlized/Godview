#Requires -Version 7
# Builds the test together with the app's own source, unchanged. The result is one program in the given folder.
param([Parameter(Mandatory)][string]$Out)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path;$work=Join-Path $root 'artifacts/many-displays'
if(Test-Path $work){Remove-Item $work -Recurse -Force}
New-Item -ItemType Directory -Force (Split-Path $work) | Out-Null
Copy-Item "$root/src" $work -Recurse;Copy-Item "$PSScriptRoot/ManyDisplays.cs" $work
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:EnableWindowsTargeting=true -p:StartupObject=DrewOrbit.ManyDisplays -p:OutputType=Exe -v q -o $Out
if($LASTEXITCODE){throw 'Build failed'}
