#Requires -Version 7
# Runs synthetic PCM against the source checkout. No app startup or audio device.
param([Parameter(Mandatory)][string]$Models)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$models=(Resolve-Path -LiteralPath $Models).Path
$work=Join-Path ([IO.Path]::GetTempPath()) ("spoken-"+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
Push-Location $work
try {
    Get-ChildItem -LiteralPath "$root/src" -File | Copy-Item -Destination $work
    Copy-Item "$root/src/skills" -Destination $work -Recurse
    Copy-Item "$PSScriptRoot/Regression.cs","$PSScriptRoot/PlaybackProbe.cs" -Destination $work
    # Take the exact approval predicate, supplying only the observed playback state.
    $method=[regex]::Matches((Get-Content VoiceTrust.cs -Raw),'bool TrustsVoice\(float\[\] audio,bool matched\)=>[^;]+;')
    if($method.Count -ne 1){throw 'Review the changed voice approval gate before running this fixture.'}
    (Get-Content Regression.cs -Raw).Replace('/* APPROVAL */',$method[0].Value) | Set-Content Regression.cs
    # All packages must already be cached. No external feed or audit.
    New-Item -ItemType Directory cache | Out-Null
    dotnet restore DrewOrbit.csproj --source "$work/cache" -p:NuGetAudit=false
    if($LASTEXITCODE){throw 'Fixture needs the same cached packages as the app.'}
    dotnet build DrewOrbit.csproj --no-restore -c Release -o app -p:StartupObject=DrewOrbit.SpokenRegression
    if($LASTEXITCODE){throw 'Fixture build failed'}
    New-Item -ItemType Directory app/voice/stream -Force | Out-Null
    Copy-Item "$models/ggml-silero-v6.2.0.bin" app/voice
    foreach($pack in 'parakeet','kokoro-multi-lang-v1_0'){
        Copy-Item -LiteralPath (Join-Path $models $pack) -Destination app/voice -Recurse
    }
    foreach($file in 'encoder.int8.onnx','decoder.int8.onnx','tokens.txt'){
        Copy-Item "$models/stream/$file" app/voice/stream
    }
    $joiner=if(Test-Path "$models/stream/joiner.onnx"){'joiner.onnx'}else{'joiner.int8.onnx'}
    Copy-Item "$models/stream/$joiner" app/voice/stream
    'Open YouTube','Scroll down','Switch to Discord','Click the first video','Pause','Delete it','Yes' | Set-Content lines.txt
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot/MakeSpeech.ps1" -Lines "$work/lines.txt" -Out "$work/app/speech"
    if($LASTEXITCODE){throw 'Windows speech synthesis failed'}
    Copy-Item "$PSScriptRoot/../PrivateDesktop.ps1" $work
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$work/PrivateDesktop.ps1"
    if($LASTEXITCODE){throw 'Private desktop launcher failed'}
    $report=Get-Content -Path 'run-*/verification.txt'
    if(@($report -match '^REPLAY PASS ').Count -ne 12 -or ($report -match '^REPLAY FAIL ')){throw 'Playback regression incomplete or failed'}
    if(@($report -match '^PASS ').Count -ne 11 -or $report[-1] -ne 'COMPLETE 11/11'){throw 'Voice regression incomplete or failed'}
} finally {
    Pop-Location
    Remove-Item -LiteralPath $work -Recurse -Force
}
