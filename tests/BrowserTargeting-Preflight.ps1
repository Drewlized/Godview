#Requires -Version 7
[CmdletBinding()]
param(
    [switch]$AllowSingleDisplay,
    [string]$Chrome = "$env:ProgramFiles\Google\Chrome\Application\chrome.exe"
)
# Read-only diagnostic. No credentials, accounts, interactive applications, screen captures,
# desktop focus, display settings, builds or files are created or changed.
$ErrorActionPreference = 'Stop'
$session = (Get-Process -Id $PID).SessionId
$chromeCount = @(Get-Process chrome -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session).Count
$godviewCount = @(Get-Process DrewOrbit -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session).Count
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
try {
    $admin = [Security.Principal.WindowsPrincipal]::new($identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
} finally { $identity.Dispose() }
Add-Type -AssemblyName System.Windows.Forms
$screens = [System.Windows.Forms.Screen]::AllScreens
$git = [bool](Get-Command git -CommandType Application -ErrorAction SilentlyContinue)
$hasSdk = $false
if (Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue) {
    $hasSdk = [bool](@(dotnet --list-sdks | Where-Object { $_ -match '^10\.' }).Count)
}
$chromeInstalled = Test-Path -LiteralPath $Chrome -PathType Leaf
$interactive = [Environment]::UserInteractive
Write-Output "PREFLIGHT session=$session interactive=$interactive elevated=$admin git=$git dotnet10=$hasSdk chromeInstalled=$chromeInstalled displays=$($screens.Count) chromeProcesses=$chromeCount godviewProcesses=$godviewCount"
foreach ($screen in $screens) {
    # PowerShell may be DPI virtualized; the compiled fixture reports physical geometry and per-window DPI.
    Write-Output "PREFLIGHT display=$($screen.DeviceName) logicalBounds=$($screen.Bounds) logicalWork=$($screen.WorkingArea) primary=$($screen.Primary)"
}
$reasons = @()
if ($chromeCount -or $godviewCount) { $reasons += 'Chrome or Godview is active in this session; do not close personal processes. Use an isolated environment.' }
if (!$interactive -or $session -eq 0) { $reasons += 'No interactive user session.' }
if (!$admin) { $reasons += 'Test launcher needs elevation inside the disposable environment only.' }
if (!$git -or !$hasSdk -or !$chromeInstalled) { $reasons += 'Missing Git, .NET 10 SDK or Chrome.' }
if (!$AllowSingleDisplay -and $screens.Count -lt 2) { $reasons += 'Physical matrix requires at least two extended displays.' }
if ($reasons.Count) {
    $reasons | ForEach-Object { Write-Output "PREFLIGHT BLOCKED: $_" }
    exit 2
}
Write-Output 'PREFLIGHT READY FOR MANUAL REVIEW: not proof of isolation or an unlocked desktop. Never run the launcher in a personal session.'
