# Run in Windows PowerShell with the built-in speech synthesizer.
param([string]$OutDir)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Speech
$voice=New-Object System.Speech.Synthesis.SpeechSynthesizer
try {
    $voice.SelectVoiceByHints([System.Speech.Synthesis.VoiceGender]::NotSet,
        [System.Speech.Synthesis.VoiceAge]::NotSet,0,[cultureinfo]'en-US')
    Write-Host "Fixture voice $($voice.Voice.Name)"
    $format=New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo -ArgumentList 16000,
        ([System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen),([System.Speech.AudioFormat.AudioChannel]::Mono)
    $clips=@('stop','cancel','stop it','cancel that',"don't stop",'do not cancel','cancel that meeting',
        'stop sign','stopwatch','please keep going','never stop','open the second tab')
    foreach($rate in -2,0,2){
        $voice.Rate=$rate
        for($i=0;$i -lt $clips.Count;$i++){
            $group=if($i -lt 4){'halt'}else{'control'}
            $voice.SetOutputToWaveFile((Join-Path $OutDir "$group-$i-$rate.wav"),$format)
            $voice.Speak($clips[$i])
            $voice.SetOutputToNull()
        }
    }
}finally{$voice.Dispose()}
