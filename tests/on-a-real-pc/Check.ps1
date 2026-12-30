#Requires -Version 7
# For a PC that is in use. Shows nothing, plays nothing, does not touch the mouse, the keyboard, the installed app or its settings.
# 1. The real displays: does GODVIEW have the place, size and scaling of each? No picture of them is taken.
#    Then made-up windows are moved and pressed on a desktop that nobody sees.
# 2. Did GODVIEW leave a picture, sound or video on the disk lately? Only the kind, size and name inside GODVIEW's own folders are read out.
param([int]$Minutes=1440)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path;$out=Join-Path $root 'artifacts/real-pc';$bad=0
& "$root/tests/many-displays/Build.ps1" -Out "$out/many" | Out-Null
dotnet publish "$root/tests/real-session/RealSession.csproj" -c Release -v q -o "$out/session" | Out-Null
if($LASTEXITCODE){throw 'Build failed'}
'== displays';& "$out/many/DrewOrbit.exe" --hidden;if($LASTEXITCODE){$bad++}
"== kept in the last $Minutes minutes";& "$out/session/RealSession.exe" --scan $Minutes;if($LASTEXITCODE){$bad++}
if($bad){'NOT ALL GOOD, please send back everything above.'}else{'ALL GOOD'}
exit $bad
