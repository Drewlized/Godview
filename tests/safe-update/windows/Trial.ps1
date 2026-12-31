param([string]$Only='')
# A fresh server account may not use a microphone. On a person's PC this is the switch under Settings, Privacy, Microphone.
$at='HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone'
foreach($k in $at,"$at\NonPackaged"){New-Item -Force $k|Out-Null;Set-ItemProperty $k Value Allow}
$env:ONLY=$Only
python tests/safe-update/windows/trial.py out/old out/good out/faulty out/Models
exit $LASTEXITCODE
