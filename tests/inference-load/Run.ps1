#Requires -Version 7
$ErrorActionPreference='Stop'
$project=Join-Path $PSScriptRoot 'ModelSafetyChecks.csproj'
dotnet run --project $project -c Release
if($LASTEXITCODE){throw 'P0-16 verification checks failed.'}
pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Run-BrainStream.ps1')
if($LASTEXITCODE){throw 'P0-16 inference timing checks failed.'}
dotnet run --project (Join-Path $PSScriptRoot '../truncated-replies/TruncatedReplies.csproj') -c Release
if($LASTEXITCODE){throw 'P0-16 cut-off reply checks failed.'}
