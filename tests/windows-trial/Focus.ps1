#Requires -Version 7
param([Parameter(Mandatory)][ValidateSet('Windows','Browsers')][string]$Suite)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:FOCUS_RUNNER -ne 'github-hosted'){
    throw 'Only for a disposable hosted desktop.'
}
$identity=[Security.Principal.WindowsIdentity]::GetCurrent()
if(([Security.Principal.WindowsPrincipal]$identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    throw 'This trial requires a standard account.'
}
foreach($folder in 'Desktop','Documents'){
    New-Item -ItemType Directory -Force -Path (Join-Path $env:USERPROFILE $folder) | Out-Null
}
# Both fixtures own their own HWNDs. PowerShell only starts the programs.
if($Suite -eq 'Windows'){
    & ./tests/focus-window/Run.ps1 -HostedDesktop
}else{
    $dll=(Resolve-Path src/bin/Release/net10.0-windows10.0.19041.0/win-x64/Godview.dll).Path
    & ./tests/focus-browser/Run.ps1 -GodviewDll $dll
}
if($LASTEXITCODE){throw "$Suite checks failed"}
