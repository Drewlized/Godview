python -c "import ctypes;print('administrator:',bool(ctypes.windll.shell32.IsUserAnAdmin()))"
python tests/own-settings/windows/trial.py program
exit $LASTEXITCODE
