'throwaway' | Set-Content throwaway-computer.txt
& "$PSScriptRoot/../../session/RealSession.exe" "$PSScriptRoot/../../app/DrewOrbit.exe" @args;exit $LASTEXITCODE
