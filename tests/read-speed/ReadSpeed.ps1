#Requires -Version 7
# Installs four free programs from their makers and only reads their windows. For a throwaway computer.
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$ErrorActionPreference='Continue'
dotnet publish "$PSScriptRoot/ReadSpeed.csproj" -c Release -o "$env:RUNNER_TEMP/speed"; if($LASTEXITCODE){throw 'Build failed'}
winget install --id TheDocumentFoundation.LibreOffice --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity | Out-Null
$null=Start-Process "$env:ProgramFiles/LibreOffice/program/swriter.exe" -ArgumentList '--norestore','--nologo','--nofirststartwizard'
Start-Sleep 25
& "$env:RUNNER_TEMP/speed/ReadSpeed.exe" pressed soffice.bin
'END read speed'
exit 0
