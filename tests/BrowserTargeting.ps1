#Requires -Version 7
#Requires -RunAsAdministrator
[CmdletBinding()]
param(
    [Parameter(Mandatory)][switch]$DisposableSession,
    [switch]$AllowSingleDisplay,
    [switch]$Benchmark,
    [string]$Chrome = "$env:ProgramFiles\Google\Chrome\Application\chrome.exe"
)
$ErrorActionPreference = 'Stop'
if (-not $DisposableSession) { throw 'Use a disposable VM or dedicated interactive Windows test session only.' }
if (-not (Test-Path -LiteralPath $Chrome -PathType Leaf)) { throw 'Chrome executable not found.' }
function Assert-DisposableDesktop {
    if (-not [Environment]::UserInteractive) { throw 'An unlocked interactive Windows session is required.' }
    $session = (Get-Process -Id $PID).SessionId
    if (Get-Process chrome,DrewOrbit -ErrorAction SilentlyContinue | Where-Object SessionId -eq $session) {
        throw 'Chrome or Godview is present in this session. Use a separate disposable VM/session. No processes were terminated.'
    }
    if (!$AllowSingleDisplay -and [System.Windows.Forms.Screen]::AllScreens.Count -lt 2) {
        throw 'Extend at least two active displays in the disposable session before running the physical matrix.'
    }
}
Add-Type -AssemblyName System.Windows.Forms
Assert-DisposableDesktop
$count = [System.Windows.Forms.Screen]::AllScreens.Count

$root = Split-Path -Parent $PSScriptRoot
$work = Join-Path $root ("artifacts/browser-target-" + [guid]::NewGuid().ToString('N').Substring(0,12))
New-Item -ItemType Directory -Path $work | Out-Null
Write-Host "Test head: $(git -C $root rev-parse HEAD); display count: $count"
Write-Host "Local test logs: $work"

function Build-Fixture([string]$variant) {
    $source = New-Item -ItemType Directory -Path (Join-Path $work $variant)
    Get-ChildItem -LiteralPath (Join-Path $root 'src') -File | Copy-Item -Destination $source
    Copy-Item "$PSScriptRoot/BrowserTargeting.cs" -Destination $source
    if ($variant -eq 'baseline') {
        # Compare to the last verified revision with the same final visual guard.
        # Use original tracked contents for both production files.
        $base = 'f8d8d3b48a51d190ef3bf6cc2273e2bce9577904'
        foreach ($file in 'PageLinks.cs','VisualCards.cs') {
            $original = git -C $root show "${base}:src/$file"
            if ($LASTEXITCODE -ne 0) { throw "Cannot read baseline $base; fetch branch history." }
            $original | Set-Content -LiteralPath (Join-Path $source $file) -Encoding utf8NoBOM
        }
    }
    if ($Benchmark) {
        # Timing instrumentation exclusively in the throwaway test source copy.
        $path = Join-Path $source 'VisualCards.cs'
        $code = Get-Content -LiteralPath $path -Raw
        $needle = 'activationGuard:VerifyVisual'
        if (([regex]::Matches($code,[regex]::Escape($needle))).Count -ne 1) { throw 'Update the benchmark instrumentation for the current visual guard.' }
        $wrapper = 'activationGuard:()=>{var timer=System.Diagnostics.Stopwatch.StartNew();try{VerifyVisual();}finally{Console.WriteLine($"FINAL_VERIFY_MS={timer.Elapsed.TotalMilliseconds:F3}");}}'
        $code.Replace($needle,$wrapper) | Set-Content -LiteralPath $path -Encoding utf8NoBOM
    }
    $app = Join-Path $work "$variant-app"
    dotnet publish (Join-Path $source 'DrewOrbit.csproj') -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.BrowserTargeting -p:OutputType=Exe -o $app | Out-Host
    if ($LASTEXITCODE) { throw "$variant fixture build failed" }
    return (Join-Path $app 'DrewOrbit.exe')
}
$candidate = Build-Fixture 'candidate'
if ($Benchmark) { $baseline = Build-Fixture 'baseline' }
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
    if ($Benchmark) {
        Assert-DisposableDesktop
        # Red/green evidence: reproduce the original accessible ambiguity with an observation-only probe.
        $password | & $baseline $Chrome $name $account.SID.Value --probe-accessible-conflict @displayArgs | Tee-Object -FilePath (Join-Path $work 'accessible-baseline.txt')
        if ($LASTEXITCODE) { throw 'Previous-revision accessible conflict reproduction failed' }
        # Stable synthetic page only, never use the older revision for a mutation
        # or outside this disposable account. Reverse order to limit drift.
        $block=0
        foreach ($variant in 'baseline','candidate','candidate','baseline') {
            $block++
            $exe = if ($variant -eq 'baseline') { $baseline } else { $candidate }
            Write-Host "BENCH BLOCK $block variant=$variant"
            Assert-DisposableDesktop
            $password | & $exe $Chrome $name $account.SID.Value --benchmark 10 @displayArgs | Tee-Object -FilePath (Join-Path $work "$variant-$block.txt")
            if ($LASTEXITCODE) { throw "$variant benchmark correctness failed" }
        }
        foreach ($variant in 'baseline','candidate') {
            $files = Get-ChildItem $work -Filter "$variant-*.txt"
            $samples = @(Get-Content $files.FullName | ForEach-Object {
                if ($_ -match 'BENCH observation_ms=(\d+) activation_ms=(\d+) total_ms=(\d+) pass=True') {
                    [pscustomobject]@{ Observation=[double]$Matches[1]; Activation=[double]$Matches[2]; Total=[double]$Matches[3] }
                }
            })
            if ($samples.Count -ne ($count*20)) { throw "Missing $variant benchmark samples: $($samples.Count)" }
            foreach ($metric in 'Observation','Activation','Total') {
                $ordered = @($samples | ForEach-Object { $_.$metric } | Sort-Object)
                $mid = [int][math]::Floor($ordered.Count/2)
                $median = if ($ordered.Count % 2) { $ordered[$mid] } else { ($ordered[$mid-1]+$ordered[$mid])/2 }
                $p95 = $ordered[[int][math]::Ceiling($ordered.Count*0.95)-1]
                Write-Host "BENCH SUMMARY variant=$variant metric=$metric n=$($ordered.Count) min=$($ordered[0]) median=$median p95=$p95 max=$($ordered[-1]) ms"
            }
            $guard = @(Get-Content $files.FullName | ForEach-Object {
                if ($_ -match 'FINAL_VERIFY_MS=([\d.,]+)') { [double]::Parse($Matches[1].Replace(',','.'),[cultureinfo]::InvariantCulture) }
            } | Sort-Object)
            if ($guard.Count -ne ($count*20)) { throw "Missing $variant final verification timings: $($guard.Count)" }
            $mid = [int][math]::Floor($guard.Count/2)
            $median = if ($guard.Count % 2) { $guard[$mid] } else { ($guard[$mid-1]+$guard[$mid])/2 }
            $p95 = $guard[[int][math]::Ceiling($guard.Count*0.95)-1]
            Write-Host "BENCH SUMMARY variant=$variant metric=FinalVerify n=$($guard.Count) min=$($guard[0]) median=$median p95=$p95 max=$($guard[-1]) ms"
        }
    }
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
