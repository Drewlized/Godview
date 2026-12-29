#Requires -Version 7
$ErrorActionPreference = 'Stop'
# Keep the baseline test script and production checkout unchanged. Windows Server
# hosted runners lack packaged Paint. The P0-07 test isolated this dependency by
# supplying the known Paint catalog entry in the disposable source copy.
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../../')).Path
$copy = Join-Path $env:RUNNER_TEMP ('p009-offline-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $copy | Out-Null
try {
    Copy-Item (Join-Path $root 'src') $copy -Recurse
    Copy-Item (Join-Path $root 'tests') $copy -Recurse
    $apps = Join-Path $copy 'src/Apps.cs'
    $cache = 'new(() => Task.Run(Discover));'
    $source = Get-Content -LiteralPath $apps -Raw
    if (!$source.Contains($cache)) { throw 'Update the disposable Paint catalog fixture.' }
    $source = $source.Replace($cache, 'new(() => Task.Run(() => Discover().Concat(Known.Where(a => a.Name == "Paint")).DistinctBy(a => a.Name).ToArray()));')
    Set-Content -LiteralPath $apps -Value $source -Encoding utf8
    Write-Host 'Offline suite uses an isolated Paint catalog entry on Windows Server; no production source modified.'
    & pwsh -NoProfile -File (Join-Path $copy 'tests/Offline.ps1')
    if ($LASTEXITCODE) { throw "Offline suite failed: $LASTEXITCODE" }
} finally {
    Remove-Item -LiteralPath $copy -Recurse -Force -ErrorAction SilentlyContinue
}
