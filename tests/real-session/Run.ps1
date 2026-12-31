'throwaway' | Set-Content throwaway-computer.txt
& "$PSScriptRoot/../../session/RealSession.exe" "$PSScriptRoot/../../app/Godview.exe" @args;exit $LASTEXITCODE
