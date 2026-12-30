#Requires -Version 7
# Installs made-up apps under the names Discord, Spotify, OBS Studio and Steam, so it runs only on a
# throwaway computer where none of them exist.
param([switch]$DisposableSession)
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$out=(New-Item -ItemType Directory -Force "$root/artifacts/app-pages").FullName
$env:APP_TRIAL_OUT=(New-Item -ItemType Directory -Force "$env:RUNNER_TEMP/app-trial").FullName
$discord="$env:LOCALAPPDATA\Discord";$spotify="$env:APPDATA\Spotify"
$obs="$env:ProgramFiles\obs-studio\bin\64bit";$steam="${env:ProgramFiles(x86)}\Steam"
foreach($place in $discord,$spotify,"$env:ProgramFiles\obs-studio",$steam){if(Test-Path $place){throw "Something real is already at $place"}}

$version='45.8.3';$hash='ecd177071a451c969516cc945187ea1c9dcd5c95804c852081e8d36a994c7600'
$zip="$env:RUNNER_TEMP/electron.zip"
Invoke-WebRequest "https://github.com/electron/electron/releases/download/v$version/electron-v$version-win32-x64.zip" -OutFile $zip
if((Get-FileHash $zip -Algorithm SHA256).Hash -ne $hash){throw 'The downloaded file is not the expected one.'}
function MadeUp([string]$folder,[string]$name){
  Expand-Archive $zip $folder
  Rename-Item "$folder/electron.exe" "$name.exe"
  $null=New-Item -ItemType Directory -Force "$folder/resources/app"
  Copy-Item "$PSScriptRoot/main.js" "$folder/resources/app/"
  '{"name":"made-up","main":"main.js","version":"1.0.0"}'|Set-Content "$folder/resources/app/package.json"
}
MadeUp "$discord\app-1.0.9" 'Discord'; MadeUp $spotify 'Spotify'
$null=New-Item -ItemType Directory -Force $obs,"$steam\bin\cef\cef.win64"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot/Stubs.ps1" -Update "$discord\Update.exe" -Obs "$obs\obs64.exe" -Steam "$steam\steam.exe" -Helper "$steam\bin\cef\cef.win64\steamwebhelper.exe"
if($LASTEXITCODE){throw 'The made-up programs did not build.'}
$menu=[Environment]::GetFolderPath('Programs');$shell=New-Object -ComObject WScript.Shell
foreach($entry in @('Discord',"$discord\Update.exe",'--processStart Discord.exe'),@('Spotify',"$spotify\Spotify.exe",''),@('OBS Studio',"$obs\obs64.exe",''),@('Steam',"$steam\steam.exe",'')){
  $link=$shell.CreateShortcut("$menu\$($entry[0]).lnk");$link.TargetPath=$entry[1];$link.Arguments=$entry[2];$link.WorkingDirectory=Split-Path $entry[1];$link.Save()
}

# A throwaway copy. Everything on a hosted computer runs as administrator, which GODVIEW refuses, so
# only that one check is switched off here.
$work="$env:RUNNER_TEMP/app-pages-build"
Copy-Item "$root/src" $work -Recurse
Copy-Item "$PSScriptRoot/AppPagesTrial.cs" $work
$desktop=Get-Content -Raw "$work/Desktop.cs"
$same="static bool StandardUser(uint pid)"
if(($desktop -split [regex]::Escape($same)).Count -ne 2){throw 'The administrator check has moved.'}
$desktop.Replace($same,"static bool StandardUser(uint pid)=>true;`n    static bool RealStandardUser(uint pid)")|Set-Content -NoNewline "$work/Desktop.cs"
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.AppPagesTrial -o "$work/app"
if($LASTEXITCODE){throw 'Build failed'}
Push-Location $out
try{
  $run=Start-Process "$work/app/DrewOrbit.exe" -WorkingDirectory $out -PassThru
  if(!$run.WaitForExit(420000)){$run.Kill($true);Add-Content verification.txt 'FAIL took longer than seven minutes'}
}finally{
  Pop-Location
  Get-Process Discord,Spotify,obs64,steam,steamwebhelper -ErrorAction SilentlyContinue|Stop-Process -Force
  Get-ChildItem $env:APP_TRIAL_OUT -Filter *.log|Copy-Item -Destination $out
}
Get-Content "$out/verification.txt"
if((Get-Content "$out/verification.txt")[-1] -ne 'PASS app pages trial'){throw 'App pages trial failed'}
