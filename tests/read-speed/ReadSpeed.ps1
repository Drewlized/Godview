#Requires -Version 7
# Installs four free programs from their makers and only reads their windows. For a throwaway computer.
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$ErrorActionPreference='Continue'
dotnet publish "$PSScriptRoot/ReadSpeed.csproj" -c Release -o "$env:RUNNER_TEMP/speed"; if($LASTEXITCODE){throw 'Build failed'}
$null=Start-Process "$env:RUNNER_TEMP/speed/ReadSpeed.exe" -ArgumentList 'boxes'
Start-Sleep 4
foreach($mode in 'old','null'){& "$env:RUNNER_TEMP/speed/ReadSpeed.exe" $mode ReadSpeed}
$page="$env:RUNNER_TEMP/boxes.html";'<title>Boxes</title><label>plain web<input value="plain"></label><label>private web<input type="password" value="private"></label>'|Set-Content $page
Start-Process msedge.exe -ArgumentList '--no-first-run','--force-renderer-accessibility',"file:///$($page -replace '\\','/')"
Start-Sleep 12
foreach($mode in 'old','null'){& "$env:RUNNER_TEMP/speed/ReadSpeed.exe" $mode msedge}
'END read speed'
exit 0
