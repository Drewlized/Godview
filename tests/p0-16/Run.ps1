#Requires -Version 7
$ErrorActionPreference='Stop'
$project=Join-Path $PSScriptRoot 'ModelSafetyChecks.csproj'
dotnet run --project $project -c Release
if($LASTEXITCODE){throw 'P0-16 verification checks failed.'}
