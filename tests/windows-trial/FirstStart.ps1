powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/own-settings/windows/speak.ps1 -To out/voice
# A fresh server account may not use a microphone. On a person's PC this is the switch under Settings, Privacy, Microphone.
$at='HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone'
foreach($k in $at,"$at\NonPackaged"){New-Item -Force $k | Out-Null;Set-ItemProperty $k Value Allow}
python -c "import sounddevice as sd; print(sd.query_devices()); r=sd.rec(4800,samplerate=16000,channels=1); sd.wait(); print('microphone opens, peak',abs(r).max())"
python tests/own-settings/windows/together.py program out/voice
exit $LASTEXITCODE
