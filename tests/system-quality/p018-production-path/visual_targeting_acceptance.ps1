#Requires -Version 7
[CmdletBinding()]
param(
    [switch]$DisposableSession,
    [switch]$AllowSingleDisplay,
    [switch]$CompileOnly,
    [string]$WorkerPath = "worker01",
    [string]$Chrome = "$env:ProgramFiles\Google\Chrome\Application\chrome.exe"
)
$ErrorActionPreference = 'Stop'
# Load the type for PowerShell parsing; compile-only mode never queries display state.
Add-Type -AssemblyName System.Windows.Forms
if (-not $CompileOnly) {
    if (-not $DisposableSession) { throw 'Use only a dedicated disposable Windows runner/session.' }
    $principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Runtime acceptance requires an elevated disposable runner.' }
    if (-not (Test-Path -LiteralPath $Chrome -PathType Leaf)) { throw 'Chrome executable not found.' }
 }
function Assert-DisposableDesktop {
    if (-not [Environment]::UserInteractive) { throw 'An unlocked interactive Windows session is required.' }
    $session = (Get-Process -Id $PID).SessionId
    if (Get-Process chrome,DrewOrbit -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session) {
        throw 'Chrome or GODVIEW is already present in this session; no process was terminated.'
    }
    if (!$AllowSingleDisplay -and [System.Windows.Forms.Screen]::AllScreens.Count -lt 2) {
        throw 'Extend at least two displays or explicitly use AllowSingleDisplay in the disposable runner.'
    }
}
if (-not $CompileOnly) { Assert-DisposableDesktop }
$repo = (git -C $PSScriptRoot rev-parse --show-toplevel).Trim()
$worker = Join-Path $repo $WorkerPath
if (-not (Test-Path (Join-Path $worker 'src/VisualCards.cs'))) { throw 'Exact W01 source checkout is missing.' }
$work = Join-Path $repo ("artifacts/p018-visual-targeting-" + $env:GITHUB_RUN_ID)
$source = Join-Path $work 'src'
New-Item -ItemType Directory -Path $source -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $repo 'src') -File | Copy-Item -Destination $source
foreach ($file in 'VisualCards.cs','PageLinks.cs') {
    Copy-Item -LiteralPath (Join-Path $worker "src/$file") -Destination $source
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'visual_targeting_acceptance.cs') -Destination (Join-Path $source 'BrowserTargeting.cs')
$visual = Get-Content -LiteralPath (Join-Path $worker 'src/VisualCards.cs') -Raw
$durationGuard = $visual.IndexOf('if(length>0)return')
$modelFallback = $visual.IndexOf('brain.LocalCards')
if ($durationGuard -lt 0 -or $modelFallback -lt 0 -or $durationGuard -gt $modelFallback) {
    throw 'W01 must keep unresolved duration requests out of visual-model fallback.'
}
Write-Host "W04 source: $(git -C $repo rev-parse HEAD)"
Write-Host "W01 candidate: $(git -C $worker rev-parse HEAD)"
Write-Host 'Independent case: one accessible/OCR duration match plus one unreadable competitor; require zero clicks.'
if (-not $CompileOnly) { Assert-DisposableDesktop }
$app = Join-Path $work 'app'
dotnet publish (Join-Path $source 'DrewOrbit.csproj') -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.BrowserTargeting -p:OutputType=Exe -o $app | Out-Host
if ($LASTEXITCODE) { throw 'Independent W01 targeting acceptance build failed.' }
if ($CompileOnly) {
    Write-Host 'PASS W01 independent targeting harness compiled; no Chrome session or desktop interaction was started.'
    return
}
Assert-DisposableDesktop
$name = 'gv' + [guid]::NewGuid().ToString('N').Substring(0,12)
$password = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) + 'Aa9!'
$account = New-LocalUser -Name $name -Password (ConvertTo-SecureString $password -AsPlainText -Force)
try {
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
    $displayArgs = @()
    if (!$AllowSingleDisplay) { $displayArgs = @('--require-multiple') }
    Assert-DisposableDesktop
    $password | & (Join-Path $app 'DrewOrbit.exe') $Chrome $name $account.SID.Value @displayArgs |
        Tee-Object -FilePath (Join-Path $work 'matrix.txt')
    if ($LASTEXITCODE) { throw 'Independent visual-targeting matrix failed; inspect matrix.txt.' }
} finally {
    Remove-LocalUser -SID $account.SID
    $profile = Get-CimInstance Win32_UserProfile -Filter "SID='$($account.SID.Value)'"
    if ($profile -and !$profile.Loaded) {
        try { $profile | Remove-CimInstance -ErrorAction Stop }
        catch { Write-Warning 'Temporary fixture profile cleanup was deferred to disposable-runner cleanup.' }
    } elseif ($profile) {
        Write-Warning 'Temporary fixture profile remains loaded; cleanup is deferred.'
    }
}
