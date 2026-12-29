#Requires -Version 7
#Requires -RunAsAdministrator
param([Parameter(Mandatory)][switch]$DisposableSession,
    [string]$Chrome = "$env:ProgramFiles\Google\Chrome\Application\chrome.exe")
$ErrorActionPreference='Stop'
if (!$DisposableSession -or ![Environment]::UserInteractive) { throw 'Use an isolated interactive Windows test session.' }
if (!(Test-Path -LiteralPath $Chrome -PathType Leaf)) { throw 'Chrome not found.' }
$session=(Get-Process -Id $PID).SessionId
if (Get-Process chrome,DrewOrbit -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session) {
    throw 'Close browsers and Godview in the disposable session; no processes were terminated.'
}
$root=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$work=Join-Path $root ('artifacts/p011-native-'+[guid]::NewGuid().ToString('N'))
function Build-Fixture([string]$variant) {
    $src=New-Item -ItemType Directory -Path (Join-Path $work "$variant-src") -Force
    Get-ChildItem -LiteralPath (Join-Path $root 'src') -File | Copy-Item -Destination $src
    Copy-Item "$PSScriptRoot/ScrollIntegration.cs" $src
    if ($variant -eq 'baseline') {
        $original=git -C $root show '6498f4f1d071afa1c3a45024f630e83f8c9965ed:src/Scroll.cs'
        if ($LASTEXITCODE) {throw 'Cannot fetch verified comparison source'}
        $original | Set-Content -LiteralPath (Join-Path $src 'Scroll.cs') -Encoding utf8NoBOM
    }
    $app=Join-Path $work "$variant-app"
    dotnet publish (Join-Path $src 'DrewOrbit.csproj') -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.ScrollIntegration -p:OutputType=Exe -o $app | Out-Host
    if ($LASTEXITCODE) { throw "$variant native scroll harness build failed" }
    return (Join-Path $app 'DrewOrbit.exe')
}
$baseline=Build-Fixture 'baseline'
$candidate=Build-Fixture 'candidate'
$name='gv'+[guid]::NewGuid().ToString('N').Substring(0,12)
$password=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))+'Aa9!'
$account=New-LocalUser -Name $name -Password (ConvertTo-SecureString $password -AsPlainText -Force)
try {
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
    foreach($variant in 'baseline','candidate') {
        $exe=if($variant -eq 'baseline'){$baseline}else{$candidate}
        $password | & $exe $Chrome $name (Join-Path $PSScriptRoot 'fixture.html') $variant | Tee-Object -FilePath (Join-Path $work "$variant.txt")
        if ($LASTEXITCODE) { throw "$variant native scroll regression failed" }
    }
} finally {
    Remove-LocalUser -SID $account.SID
    $profile=Get-CimInstance Win32_UserProfile -Filter "SID='$($account.SID.Value)'"
    if ($profile -and !$profile.Loaded) {
        try {$profile | Remove-CimInstance -ErrorAction Stop}
        catch {Write-Warning 'Temporary profile cleanup deferred to disposable VM cleanup'}
    } elseif ($profile) {Write-Warning 'Temporary profile still loaded; deferred cleanup'}
}
