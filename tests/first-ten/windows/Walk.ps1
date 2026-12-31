powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/first-ten/windows/Speak.ps1 -To out/voice
$at='HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone'
foreach($k in $at,"$at\NonPackaged"){New-Item -Force $k|Out-Null;Set-ItemProperty $k Value Allow}
python tests/first-ten/windows/walk.py out/Godview.zip out/voice
exit $LASTEXITCODE
