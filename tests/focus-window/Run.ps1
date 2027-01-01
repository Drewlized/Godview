#Requires -Version 7
param([switch]$HostedDesktop,[switch]$FixtureDesktop,[string]$Assembly="$PSScriptRoot/../../src/bin/Release/net10.0-windows10.0.19041.0/win-x64/Godview.dll")
$ErrorActionPreference='Stop'
if($FixtureDesktop -and ($HostedDesktop -or $PSBoundParameters.ContainsKey('Assembly'))){throw 'Use the default Release assembly with FixtureDesktop only'}
if($HostedDesktop -and ($env:GITHUB_ACTIONS -cne 'true' -or $env:FOCUS_RUNNER -cne 'github-hosted' -or
    $env:RUNNER_OS -cne 'Windows' -or ![OperatingSystem]::IsWindowsVersionAtLeast(10,0,26100) -or ![Environment]::UserInteractive)){
    throw 'Hosted foreground checks require a disposable GitHub-hosted Windows 2025 runner.'
}
$dll=(Resolve-Path -LiteralPath $Assembly).Path
$stage=Join-Path $PSScriptRoot ('obj/focus-'+[guid]::NewGuid().ToString('N'))
dotnet publish "$PSScriptRoot/FocusWindow.csproj" -c Release --self-contained false -o "$stage/app"
if($LASTEXITCODE){throw 'Fixture build failed'}
Copy-Item -LiteralPath $dll -Destination "$stage/app/Godview.dll"
if($HostedDesktop){
    Copy-Item -LiteralPath "$stage/app/FocusWindow.exe" -Destination "$stage/app/HostedDriver.exe"
}
if($HostedDesktop -or $FixtureDesktop){
    $mode=if($HostedDesktop){"hosted"}else{"fixture"}
    $dir=New-Item -ItemType Directory -Path "$stage/run-$mode"
    Push-Location $dir
    try{
        & "$stage/app/FocusWindow.exe" "--$mode"
        if($LASTEXITCODE){
            $code=$LASTEXITCODE
            if(Test-Path ./verification.txt){Get-Content ./verification.txt -Tail 4}
            throw "Focus fixture exited $code"
        }
    }finally{Pop-Location}
}else{
    # Reuse the private desktop launcher, changing only the executable in the disposable copy.
    $launcher=Get-Content -Raw -LiteralPath "$PSScriptRoot/../PrivateDesktop.ps1"
    if(!$launcher.Contains('app/Godview.exe')){throw 'Unexpected private launcher'}
    $launcher.Replace('app/Godview.exe','app/FocusWindow.exe').Replace('150000','420000') | Set-Content "$stage/PrivateDesktop.ps1"
    powershell.exe -NoProfile -File "$stage/PrivateDesktop.ps1"
    if($LASTEXITCODE){throw 'Private desktop launch failed'}
}
$log=Get-Content "$stage/run-*/verification.txt"
if($FixtureDesktop){Write-Output $log[-1]}
$rows=@($log -match '^CASE ')
$keys=@($rows | ForEach-Object { ($_ -split ' \| ',3)[0..1] -join ' | ' } | Sort-Object -Unique)
if($rows.Count -ne 32 -or $keys.Count -ne 32 -or $log[-1] -notmatch '^SUMMARY '){throw 'Incomplete focus matrix'}
$extra=@($log -match '^EXTRA ')
if($extra.Count -ne 7 -or ($extra -match '^EXTRA [^|]+\| [^|]+\| (fail|error) \|')){throw 'Incomplete or failed focus checks'}
if(($HostedDesktop -or $FixtureDesktop) -and @($extra -match '^EXTRA [^|]+\| [^|]+\| pass \|').Count -ne 7){throw 'Missing foreground focus evidence'}
if($rows -match '^CASE [^|]+\| [^|]+\| (wrong|error) \|'){throw 'Wrong action or fixture error detected'}
if($HostedDesktop){
    if(@($log -match '^INPUT Beta=.* sent=2 ').Count -ne 1 -or
       @($log -match '^LASTCLICK pass .*handoff=false neutral=1 ').Count -ne 1 -or
       $log -match '^LASTCLICK fail'){throw 'Hosted last-click verification failed'}
    # A single-monitor hosted runner cannot exercise the monitor rows.
    $misses=@($rows -notmatch '^CASE [^|]+\| [^|]+\| right \|' -notmatch '^CASE monitor \| [^|]+\| unsupported \| no second monitor$')
    if($misses.Count){throw "$($misses.Count) foreground checks did not demonstrate the requested action"}
}
