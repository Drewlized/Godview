param([string]$Lines,[string]$Out)
Add-Type -AssemblyName System.Speech
New-Item -ItemType Directory -Force $Out | Out-Null
$format=New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,[System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen,[System.Speech.AudioFormat.AudioChannel]::Mono)
$i=0
foreach($line in Get-Content $Lines -Encoding utf8){
    if(!$line -or $line[0] -eq '#'){continue}
    $s=New-Object System.Speech.Synthesis.SpeechSynthesizer
    $s.SelectVoice($(if($i%2){'Microsoft Zira Desktop'}else{'Microsoft David Desktop'}));$s.Rate=1
    $s.SetOutputToWaveFile((Join-Path $Out ("{0:d3}.wav" -f $i)),$format);$s.Speak($line.Split('|')[0].Trim());$s.Dispose();$i++
}
