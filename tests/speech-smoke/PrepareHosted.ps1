#Requires -Version 7
# Only the hosted validation jobs provision models. Nothing is installed into
# the runner profile, source checkout or uploaded application directories.
param([Parameter(Mandatory)][string]$App)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or
   $env:RUNNER_OS -cne 'Windows' -or !$env:RUNNER_TEMP){
    throw 'Provisioning requires an ephemeral GitHub-hosted Windows runner.'
}
$exe=(Resolve-Path -LiteralPath $App).Path
$work=(New-Item -ItemType Directory -Path (Join-Path $env:RUNNER_TEMP ('speech-'+[guid]::NewGuid().ToString('N')))).FullName
$profileRoot=Join-Path $work 'profile'
$voice=Join-Path $profileRoot 'Godview/Models/voice'
$stream=Join-Path $voice 'stream'
$extract=Join-Path $work 'extract'
New-Item -ItemType Directory -Path $stream,$extract | Out-Null

$manifest=Get-Content -LiteralPath "$PSScriptRoot/../../src/speech-models.txt"
function Get-PinnedAsset([string]$Id,[string]$Path){
    $lines=@($manifest | Where-Object { ($_ -split '\s+')[2] -ceq $Id })
    if($lines.Count -ne 1){throw "Missing or ambiguous pin for $Id"}
    $hash,$size,$model,$file,$url=$lines[0] -split '\s+'
    if($hash -notmatch '^[a-f0-9]{64}$' -or $size -notmatch '^\d+$' -or $url -notmatch '^https://(github\.com|huggingface\.co)/'){
        throw "Malformed pin for $Id"
    }
    curl.exe --fail --silent --show-error --location --proto '=https' --retry 3 --max-time 240 --output $Path $url
    if($LASTEXITCODE -ne 0 -or (Get-Item -LiteralPath $Path).Length -ne [long]$size -or
        (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $hash){throw "Invalid download for $Id"}
}
Get-PinnedAsset 'vad' (Join-Path $voice 'ggml-silero-v6.2.0.bin')
$archive=Join-Path $work 'zipformer.tar.bz2'
Get-PinnedAsset 'zipformer-en' $archive
tar.exe -xjf $archive -C $extract --strip-components 1
if($LASTEXITCODE -ne 0){throw 'Streaming archive extraction failed'}
$names=@{
    'encoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx'='encoder.int8.onnx'
    'decoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx'='decoder.int8.onnx'
    'joiner-epoch-99-avg-1-chunk-16-left-128.onnx'='joiner.onnx'
    'tokens.txt'='tokens.txt'
}
foreach($entry in $names.GetEnumerator()){
    Copy-Item -LiteralPath (Join-Path $extract $entry.Key) -Destination (Join-Path $stream $entry.Value)
}

function Test-PublishedSpeech([string]$Program){
    powershell.exe -NoProfile -NonInteractive -File "$PSScriptRoot/Run.ps1" -App $Program -ProfileRoot $profileRoot
    if($LASTEXITCODE -ne 0){throw 'Published speech smoke failed'}
}
Write-Host 'Checking the published executable with managed Zipformer and VAD.'
Test-PublishedSpeech $exe

# Regression: older per-file resolution preferred a neighboring int8 joiner
# over the matching managed joiner.onnx. Supply an incompatible but valid ONNX
# graph under that name, outside the managed root and the artifact tree.
$copy=Join-Path $work 'mixed'
Copy-Item -LiteralPath (Split-Path -Parent $exe) -Destination $copy -Recurse
$legacy=Join-Path $copy 'voice/stream'
New-Item -ItemType Directory -Path $legacy -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $stream 'decoder.int8.onnx') -Destination (Join-Path $legacy 'joiner.int8.onnx')
Write-Host 'Checking that an unrelated legacy joiner cannot override the managed set.'
Test-PublishedSpeech (Join-Path $copy 'Godview.exe')
