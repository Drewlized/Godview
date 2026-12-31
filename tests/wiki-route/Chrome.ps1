#Requires -Version 7
#Requires -RunAsAdministrator
[CmdletBinding()]
param(
    [Parameter(Mandatory)][switch]$DisposableSession,
    [switch]$AllowSingleDisplay,
    [string]$Chrome = "$env:ProgramFiles\Google\Chrome\Application\chrome.exe"
)
$ErrorActionPreference = 'Stop'
if (-not $DisposableSession) { throw 'Use a disposable VM or dedicated interactive Windows test session only.' }
if (-not (Test-Path -LiteralPath $Chrome -PathType Leaf)) { throw 'Chrome executable not found.' }
function Assert-DisposableDesktop {
    if (-not [Environment]::UserInteractive) { throw 'An unlocked interactive Windows session is required.' }
    $session = (Get-Process -Id $PID).SessionId
    if (Get-Process chrome,Godview,DrewOrbit -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session) {
        throw 'Chrome or Godview is present in this session. Use a separate disposable VM/session. No processes were terminated.'
    }
    if (!$AllowSingleDisplay -and [System.Windows.Forms.Screen]::AllScreens.Count -lt 2) {
        throw 'Extend at least two active displays in the disposable session before running the physical matrix.'
    }
}
Add-Type -AssemblyName System.Windows.Forms
Assert-DisposableDesktop
$count = [System.Windows.Forms.Screen]::AllScreens.Count

$root = (Get-Location).Path
$work = Join-Path $root ("artifacts/browser-target-" + [guid]::NewGuid().ToString('N').Substring(0,12))
New-Item -ItemType Directory -Path $work | Out-Null
Write-Host "Test head: $(git -C $root rev-parse HEAD); display count: $count"
Write-Host "Local test logs: $work"

function Build-Fixture([string]$variant) {
    $source = New-Item -ItemType Directory -Path (Join-Path $work $variant)
    Get-ChildItem -LiteralPath (Join-Path $root 'src') -File | Copy-Item -Destination $source
    Copy-Item "$PSScriptRoot/BrowserTargeting.cs.txt" -Destination "$source/BrowserTargeting.cs"
    # Only the disposable copy accepts this harness's exact loopback origin.
    $wiki = Join-Path $source 'Wiki.cs'
    $s = Get-Content $wiki -Raw
    $needle = 'u.Scheme=="https" && u.IsDefaultPort'
    if (!$s.Contains($needle)) { throw 'Review origin adapter' }
    $s.Replace($needle,'((u.Scheme=="http" && u.Host=="127.0.0.1" && u.Port==BrowserTargeting.Port) || u.Scheme=="https" && u.IsDefaultPort').Replace('StringComparison.OrdinalIgnoreCase));','StringComparison.OrdinalIgnoreCase)));') | Set-Content $wiki
    $app = Join-Path $work "$variant-app"
    dotnet publish (Join-Path $source 'DrewOrbit.csproj') -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.BrowserTargeting -p:OutputType=Exe -o $app | Out-Host
    if ($LASTEXITCODE) { throw "$variant fixture build failed" }
    return (Join-Path $app 'Godview.exe')
}
$candidate = Build-Fixture 'candidate'
# Compilation may take minutes. Fail before creating the temporary account if the session changed.
Assert-DisposableDesktop

$name = 'gv' + [guid]::NewGuid().ToString('N').Substring(0,12)
$password = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) + 'Aa9!'
$account = New-LocalUser -Name $name -Password (ConvertTo-SecureString $password -AsPlainText -Force)
try {
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $account
    $displayArgs = @()
    if (!$AllowSingleDisplay) { $displayArgs = @('--require-multiple') }
    Assert-DisposableDesktop
    $password | & $candidate $Chrome $name $account.SID.Value @displayArgs | Tee-Object -FilePath (Join-Path $work 'matrix.txt')
    if ($LASTEXITCODE) { throw 'Browser targeting matrix failed' }
} finally {
    # Test fixture disposes each Chrome process/profile; never kill personal browsers.
    Remove-LocalUser -SID $account.SID
    # Remove only the temporary account's profile if Windows has unloaded it.
    $profile = Get-CimInstance Win32_UserProfile -Filter "SID='$($account.SID.Value)'"
    if ($profile -and !$profile.Loaded) {
        try { $profile | Remove-CimInstance -ErrorAction Stop }
        catch { Write-Warning "Temporary fixture profile cleanup was deferred. Use disposable VM/session cleanup." }
    } elseif ($profile) {
        Write-Warning "Temporary fixture profile still loaded; deferred cleanup."
    }
}
