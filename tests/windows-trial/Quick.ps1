powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/own-settings/windows/speak.ps1 -To out/voice
$at='HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone'
foreach($k in $at,"$at\NonPackaged"){New-Item -Force $k | Out-Null;Set-ItemProperty $k Value Allow}
$bad=0
foreach($v in 'before','after'){"==== $v";python tests/quick-setup/windows/first.py $v out/voice;if($v -eq 'after'){$bad+=$LASTEXITCODE}}
exit $bad
