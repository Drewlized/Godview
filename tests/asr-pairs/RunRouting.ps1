#Requires -Version 7
param([string]$TranscriptLog,[string]$PcmFolder,[string]$VoiceRoot,[string]$WhisperFile,
    [ValidateSet('tiny.en','small.en','large-v3-turbo')][string]$DiagnosticPrimary,[switch]$LocalRuntime,[switch]$DiagnosticOnset)
if($DiagnosticOnset -and (!$PcmFolder -or $DiagnosticPrimary)){throw 'Onset diagnostics require PCM and no primary override'}
if($DiagnosticPrimary -and !$PcmFolder){throw 'Primary diagnostics require synthetic PCM'}
$ErrorActionPreference='Stop'
if([bool]$TranscriptLog -eq [bool]$PcmFolder){throw "Choose one frozen log or PCM directory"}
if($PcmFolder -and !$VoiceRoot){throw "Native replay requires speech packs"}
$project=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$probe=Join-Path $project ('artifacts/route-'+[guid]::NewGuid().ToString('N').Substring(0,10))
$null=New-Item -ItemType Directory -Path $probe
Get-ChildItem (Join-Path $project src) -File | Copy-Item -Destination $probe
Copy-Item "$PSScriptRoot/RouteProbe.cs" $probe
dotnet publish "$probe/DrewOrbit.csproj" -c Release "-p:GodviewLocal=$($LocalRuntime.IsPresent)" -p:StartupObject=DrewOrbit.RouteProbe -p:OutputType=Exe -p:DisableWinExeOutputInference=true -r win-x64 --self-contained false -o "$probe/app"
if($LASTEXITCODE){throw 'Routing probe build failed'}
$arguments=@((Resolve-Path -LiteralPath ($TranscriptLog ? $TranscriptLog : $PcmFolder)).Path)
if($VoiceRoot -or $WhisperFile){
    if(!$VoiceRoot -or !$WhisperFile){throw 'Provide both speech pack paths for synthetic replay'}
    $null=New-Item -ItemType Directory -Path "$probe/app/voice"
    Copy-Item -LiteralPath "$VoiceRoot/parakeet" -Recurse -Destination "$probe/app/voice/parakeet"
    $model=if($DiagnosticPrimary){$DiagnosticPrimary}else{'tiny.en'}
    Copy-Item -LiteralPath $WhisperFile -Destination "$probe/app/voice/ggml-$model.bin"
    Copy-Item -LiteralPath "$VoiceRoot/stream" -Recurse -Destination "$probe/app/voice/stream"
    Copy-Item -LiteralPath (Join-Path (Split-Path $WhisperFile) "ggml-silero-v6.2.0.bin") -Destination "$probe/app/voice"
    $arguments+='synthetic'
    if($DiagnosticPrimary){$arguments+=$DiagnosticPrimary}
    if($DiagnosticOnset){$arguments+='onset'}
}
& "$probe/app/DrewOrbit.exe" @arguments
exit $LASTEXITCODE
