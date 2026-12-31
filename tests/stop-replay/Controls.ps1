$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
$format = [System.Speech.AudioFormat.SpeechAudioFormatInfo]::new(16000,
    [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen,
    [System.Speech.AudioFormat.AudioChannel]::Mono)
$reader = [System.Speech.Synthesis.SpeechSynthesizer]::new()
try {
    $voice = $reader.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -like 'en-*' } | Select-Object -First 1
    if (!$voice) { throw 'An English voice is required for the negative controls' }
    $reader.SelectVoice($voice.VoiceInfo.Name)
    Write-Host "Fixture voice $($reader.Voice.Name)"
    $items = Get-Content "$PSScriptRoot/source.json" -Raw | ConvertFrom-Json
    $index = 0
    foreach ($rate in -2,2) {
        $reader.Rate = $rate
        foreach ($phrase in $items.controls) {
            $reader.SetOutputToWaveFile("$PWD/inputs/control-$index.wav", $format)
            $reader.Speak($phrase)
            $reader.SetOutputToNull()
            $index++
        }
    }
} finally { $reader.Dispose() }
