#Requires -Version 7
# Builds the measurement with the app's own source, unchanged. -From: a commit, or nothing for the files that are here.
param([string]$From='',[Parameter(Mandatory)][string]$Out,[switch]$Whole)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path;$work=Join-Path $root ('artifacts/smooth-'+[guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Force $work | Out-Null
if($From){git -C $root archive --format=zip -o "$work.zip" $From src;if($LASTEXITCODE){throw 'No such version'};Expand-Archive "$work.zip" $work}else{Copy-Item "$root/src" $work -Recurse}
Copy-Item "$PSScriptRoot/Smooth.cs" "$work/src"
dotnet publish "$work/src/DrewOrbit.csproj" -c Release -r win-x64 --self-contained $($Whole ? 'true' : 'false') -p:EnableWindowsTargeting=true -p:StartupObject=DrewOrbit.Smoothness -p:OutputType=Exe -v q -o $Out
if($LASTEXITCODE){throw 'Build failed'}
