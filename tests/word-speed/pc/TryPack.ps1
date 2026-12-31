# Test only. Builds the hidden test for a PC, gives it the app's speech models and made-up speech, and runs it.
$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue'
$root=(Get-Location).Path;$pack=(New-Item -ItemType Directory -Force pack).FullName;$data=(New-Item -ItemType Directory -Force data).FullName
'[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("word-speed")]' | Set-Content src/Friend.g.cs
dotnet build src/DrewOrbit.csproj -c Release -o "$root/appdll" -v q;if($LASTEXITCODE){throw 'app'}
dotnet publish tests/word-speed/word-speed.csproj -c Release -r win-x64 --self-contained "-p:App=$root/appdll" -o "$pack/app" -v q;if($LASTEXITCODE){throw 'test'}
foreach($v in 'before','after'){New-Item -ItemType Directory -Force "$pack/versions/$v" | Out-Null;Copy-Item appdll/DrewOrbit.dll "$pack/versions/$v"}
Copy-Item tests/word-speed/pc/run.ps1 $pack
$voice=(New-Item -ItemType Directory -Force "$data/Drew Orbit/Models/voice/stream").Parent.FullName;New-Item -ItemType Directory "$voice/parakeet" | Out-Null
foreach($line in Get-Content src/speech-models.txt){$f=$line -split ' ';if($f[2] -notin 'vad','parakeet','zipformer-en'){continue}
  curl.exe -sSL --retry 3 -o $f[3] $f[4];if((Get-FileHash $f[3]).Hash -ne $f[0]){throw "wrong file $($f[2])"}
  if($f[2] -eq 'vad'){Copy-Item $f[3] $voice}else{New-Item -ItemType Directory -Force "x-$($f[2])" | Out-Null;tar.exe -xjf $f[3] -C "x-$($f[2])" --strip-components 1}}
Copy-Item x-parakeet/* "$voice/parakeet" -Recurse
$z='x-zipformer-en';Copy-Item "$z/encoder*chunk-16-left-128.int8.onnx" "$voice/stream/encoder.int8.onnx";Copy-Item "$z/decoder*chunk-16-left-128.int8.onnx" "$voice/stream/decoder.int8.onnx";Copy-Item "$z/joiner*chunk-16-left-128.onnx" "$voice/stream/joiner.onnx";Copy-Item "$z/tokens.txt" "$voice/stream"
Add-Type -AssemblyName System.Speech
New-Item -ItemType Directory -Force "$pack/sounds/clips" | Out-Null;$rows=@("file`tcondition`twords");$n=0
foreach($t in 'Open the calculator and make the window bigger.','Search for a cheap flight to Lisbon.','Turn the volume down to thirty percent.','Show me the settings for the second display.'){
  $s=New-Object System.Speech.Synthesis.SpeechSynthesizer;$s.SetOutputToWaveFile("$pack/sounds/clips/made-$n.wav",(New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo 16000,([System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen),([System.Speech.AudioFormat.AudioChannel]::Mono)))
  $s.Speak($t);$s.Dispose();$rows+="made-$n.wav`tmade`t$t";$n++}
$rows | Set-Content "$pack/sounds/words.tsv" -Encoding utf8
$p=Start-Process powershell.exe -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-WindowStyle','Hidden','-File',"`"$pack\run.ps1`"",'-Data',"`"$data`"" -PassThru -Wait
"exit $($p.ExitCode)";$text=Get-Content "$pack/result.txt" -Encoding utf8;$text;if(!($text -contains 'DONE')){exit 1}
