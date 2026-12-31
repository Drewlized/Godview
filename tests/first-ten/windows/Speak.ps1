# Made-up speech with Windows' own voice. Run with Windows PowerShell 5.
param([Parameter(Mandatory)][string]$To)
Add-Type -AssemblyName System.Speech;New-Item -ItemType Directory -Force $To|Out-Null
$lines=@{can='What can you do?';capital='What is the capital of France?';notepad='Open Notepad.';type='Type hello, this is my first note.';weather="What's the weather like today?";screen="What's on my screen?";louder='Make the text bigger.';close='Close it.';thanks='Thank you.';stop='Stop.';paint='Open Paint.'}
$voice=New-Object System.Speech.Synthesis.SpeechSynthesizer
foreach($n in $lines.Keys){$voice.SetOutputToWaveFile((Join-Path $To "$n.wav"));$voice.Speak($lines[$n])};$voice.Dispose()
