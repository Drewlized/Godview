#Requires -Version 7
param([Parameter(Mandatory)][string]$GodviewDll)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:FOCUS_RUNNER -cne 'github-hosted' -or
   $env:RUNNER_OS -cne 'Windows' -or ![OperatingSystem]::IsWindowsVersionAtLeast(10,0,26100) -or ![Environment]::UserInteractive){
    throw 'Browser smoke requires an interactive disposable GitHub-hosted Windows 2025 runner.'
}
$dll=(Resolve-Path -LiteralPath $GodviewDll).Path
$stage=Join-Path $PSScriptRoot ('obj/focus-'+[guid]::NewGuid().ToString('N'))
dotnet publish "$PSScriptRoot/FocusBrowser.csproj" -c Release --self-contained false -o "$stage/app"
if($LASTEXITCODE){throw 'Browser fixture build failed'}
Copy-Item -LiteralPath $dll -Destination "$stage/app/Godview.dll"
$dir=New-Item -ItemType Directory -Path "$stage/run"
Push-Location $dir
try{
    & "$stage/app/FocusBrowser.exe" "$stage/app/Godview.dll"
    if($LASTEXITCODE){throw 'Browser focus regression'}
}finally{Pop-Location}
