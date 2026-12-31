# Made-up speech with Windows' own voice. Run with Windows PowerShell 5.
param([Parameter(Mandatory)][string]$To)
Add-Type -AssemblyName System.Speech
New-Item -ItemType Directory -Force $To | Out-Null
$lines=@{quieter='Talk quieter.';undo='Undo that.';back='Put it back.';settings='Open your settings.';orb='Show me the next orb.';micloud='My microphone is too loud.';yes='Yes.';louder='Make my microphone louder.'
 long='I was walking through the garden this morning and the light was very nice. There were some birds in the tree, and the old bench was still a little wet from the rain. My neighbor was painting the fence, and the smell reminded me of last summer, when we all had lunch outside.'}
$voice=New-Object System.Speech.Synthesis.SpeechSynthesizer
foreach($n in $lines.Keys){$voice.SetOutputToWaveFile((Join-Path $To "$n.wav"));$voice.Speak($lines[$n])}
$voice.Dispose();"$($lines.Count) lines with $((New-Object System.Speech.Synthesis.SpeechSynthesizer).Voice.Name)"
