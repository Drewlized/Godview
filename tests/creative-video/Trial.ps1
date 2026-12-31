#Requires -Version 7
# Runs the video and Blender jobs with the real Windows programs. ONLY for a disposable GitHub computer: it installs
# Shotcut and Blender from their makers with winget. Every video and Blender file it uses is made up.
param([switch]$DisposableSession,[ValidateSet('','words','video','blender')][string]$Only='')
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub computer'}
foreach($id in 'Meltytech.Shotcut','BlenderFoundation.Blender'){
    if($Only -eq 'video' -and $id -like 'Blender*'){continue} # Shotcut is always needed: the checks measure with its ffmpeg.
    winget install --id $id --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 2
    if($LASTEXITCODE){winget install --id $id --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 2}
}
Get-ChildItem "$env:ProgramFiles/Shotcut/*.exe","$env:LOCALAPPDATA/Programs/Shotcut/*.exe","$env:ProgramFiles/Blender Foundation/*/blender.exe" -ErrorAction Ignore | ForEach-Object{"$($_.FullName) $($_.VersionInfo.FileVersion)"}
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$env:CREATIVE_OUT="$env:RUNNER_TEMP/creative-video"
$log="$env:RUNNER_TEMP/creative-video.txt"
dotnet run --project "$PSScriptRoot/CreativeVideo.csproj" -c Release -- @(if($Only){$Only}) 2>&1 | Tee-Object $log
if((Get-Content $log)[-1] -ne 'END creative'){throw 'The trial did not finish'}
if(Select-String -Path $log -Pattern "`tWRONG`t" -Quiet){exit 1}
