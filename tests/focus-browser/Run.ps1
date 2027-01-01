#Requires -Version 7
param([Parameter(Mandatory)][string]$GodviewDll)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:FOCUS_RUNNER -cne 'github-hosted' -or
   $env:RUNNER_OS -cne 'Windows' -or $env:ImageOS -cne 'win25' -or ![Environment]::UserInteractive){
    throw 'Browser smoke requires an interactive disposable GitHub-hosted Windows 2025 runner.'
}
$dll=(Resolve-Path -LiteralPath $GodviewDll).Path
dotnet run -c Release --project "$PSScriptRoot/FocusBrowser.csproj" -p:NuGetAudit=false -- "$dll"
if($LASTEXITCODE){throw 'Browser focus regression'}
