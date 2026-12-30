powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/own-settings/windows/speak.ps1 -To out/voice
python tests/own-settings/windows/together.py program out/voice
exit $LASTEXITCODE
