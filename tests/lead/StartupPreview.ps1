#Requires -Version 7
param(
    [Parameter(Mandatory)][string]$AppDirectory,
    [Parameter(Mandatory)][string]$Evidence,
    [switch]$DisposableWindowsAccount
)
$ErrorActionPreference = 'Stop'
if (!$DisposableWindowsAccount -and $env:GITHUB_ACTIONS -ne 'true') {
    throw 'Run only in a disposable Windows test account or isolated VM. Do not use a live Godview installation.'
}
$app = (Resolve-Path -LiteralPath $AppDirectory).Path
$revision = (Get-Content -LiteralPath (Join-Path $app 'source-revision.txt') -Raw).Trim()
# Only the pinned baseline predates the assembly rename. Never fall back to an old candidate binary.
$binary = if ($revision -eq 'a20618e17af29a633843891186ec13dbfaa568f2') { 'DrewOrbit.exe' } else { 'Godview.exe' }
$exe = Join-Path $app $binary
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing published executable $binary for $revision" }
function Assert-NoGodview {
    if (@(Get-Process -Name Godview,DrewOrbit -ErrorAction SilentlyContinue).Count -gt 0) {
        throw 'Another Godview process is running. No command was dispatched.'
    }
}
function Measure-TrayInterval([Diagnostics.Process]$Process) {
    $cpuBefore = $Process.TotalProcessorTime.TotalMilliseconds
    $sample = [Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Milliseconds 3000
    $Process.Refresh()
    if ($Process.HasExited) { throw 'Godview exited during idle observation' }
    $cpu = $Process.TotalProcessorTime.TotalMilliseconds - $cpuBefore
    $wall = $sample.Elapsed.TotalMilliseconds
    if ($cpu -lt 0 -or $wall -le 0) { throw 'Invalid process timing during idle observation' }
    [pscustomobject]@{
        idleSampleMs = [math]::Round($wall,2)
        processCpuMs = [math]::Round($cpu,2)
        normalizedCpuPercent = [math]::Round(100*$cpu/$wall/[Environment]::ProcessorCount,3)
        workingSetBytes = $Process.WorkingSet64
        privateBytes = $Process.PrivateMemorySize64
    }
}
function Start-Observed([int]$iteration) {
    Assert-NoGodview
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $process = Start-Process -FilePath $exe -ArgumentList '--tray' -WorkingDirectory $app -PassThru
    $quit = $null
    try {
        $eventName = "Local\DrewOrbit.Main.2026.idle.$($process.Id)"
        $ready = $false
        while ($watch.Elapsed.TotalSeconds -lt 25) {
            $process.Refresh()
            if ($process.HasExited) { throw "Godview exited before readiness: $($process.ExitCode)" }
            try {
                $event = [Threading.EventWaitHandle]::OpenExisting($eventName)
                try { $ready = $event.WaitOne(0) } finally { $event.Dispose() }
            } catch [Threading.WaitHandleCannotBeOpenedException] {}
            if ($ready) { break }
            Start-Sleep -Milliseconds 40
        }
        if (!$ready) { throw 'Tray idle readiness was not observed' }
        $startup = $watch.Elapsed.TotalMilliseconds
        Start-Sleep -Milliseconds 1000
        $process.Refresh()
        if ($process.HasExited) { throw 'Godview exited during idle observation' }
        # Keep the original interval for comparisons. Sample again before
        # shutdown to distinguish work after tray readiness from ongoing load.
        $initial = Measure-TrayInterval $process
        $later = Measure-TrayInterval $process
        $shutdown = [Diagnostics.Stopwatch]::StartNew()
        $quit = Start-Process -FilePath $exe -ArgumentList '--quit' -WorkingDirectory $app -PassThru
        if (!$quit.WaitForExit(10000)) { throw 'Quit command process did not exit' }
        if ($quit.ExitCode -ne 0) { throw "Quit command exited $($quit.ExitCode)" }
        if (!$process.WaitForExit(15000)) { throw 'Godview did not shut down on its own' }
        if ($process.ExitCode -ne 0) { throw "Godview exit code $($process.ExitCode)" }
        Assert-NoGodview
        [pscustomobject]@{
            iteration = $iteration
            trayReadyMs = [math]::Round($startup,2)
            idleSampleMs = $initial.idleSampleMs
            processCpuMs = $initial.processCpuMs
            normalizedCpuPercent = $initial.normalizedCpuPercent
            workingSetBytes = $initial.workingSetBytes
            privateBytes = $initial.privateBytes
            nextIdle = $later
            shutdownMs = [math]::Round($shutdown.Elapsed.TotalMilliseconds,2)
            cleanExit = $true
        }
    } finally {
        if ($null -ne $quit) {
            if (!$quit.HasExited) { $quit.Kill(); $quit.WaitForExit() }
            $quit.Dispose()
        }
        if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}
Assert-NoGodview
$observations = @()
foreach ($iteration in 1..3) {
    $observations += Start-Observed $iteration
}
$report = [ordered]@{
    sourceRevision = $revision
    executable = $binary
    environment = 'disposable hosted Windows x64'
    logicalProcessors = [Environment]::ProcessorCount
    sampleCount = $observations.Count
    readiness = 'actual application tray-ready event; no microphone or external inference model activated'
    observations = $observations
}
$report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $Evidence -Encoding utf8
$report | ConvertTo-Json -Depth 5
Write-Host 'PASS three actual startup, idle observation and clean restart cycles'
