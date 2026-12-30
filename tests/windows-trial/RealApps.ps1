#Requires -Version 7
# Installs the real Spotify and Discord for a temporary ordinary user on a disposable GitHub computer, prints how they
# registered themselves, and checks that GODVIEW finds and starts them. Nobody signs in.
param([string]$App='artifacts/program')
$ErrorActionPreference='Continue';if($env:GITHUB_ACTIONS -ne 'true'){throw 'Only for a disposable GitHub runner.'}
# Installers use this user's real folders, so the app must see the same ones.
$env:USERPROFILE=[Environment]::GetFolderPath('UserProfile');$env:LOCALAPPDATA=[Environment]::GetFolderPath('LocalApplicationData');$env:APPDATA=[Environment]::GetFolderPath('ApplicationData')
$work=New-Item -ItemType Directory -Force (Join-Path $env:TEMP 'real-apps')
foreach($i in @(@('Spotify','https://download.scdn.co/SpotifyFullSetupX64.exe','/silent'),@('Discord','https://discord.com/api/download?platform=win','-s'))){
  $file=Join-Path $work "$($i[0])Setup.exe"
  try{
    Invoke-WebRequest $i[1] -OutFile $file;$sign=Get-AuthenticodeSignature $file;"$($i[0]) installer: $([math]::Round((Get-Item $file).Length/1MB)) MB, signature $($sign.Status), $($sign.SignerCertificate.Subject)"
    if($sign.Status -ne 'Valid'){"$($i[0]) skipped: its signature isn't valid";continue}
    $p=Start-Process $file $i[2] -PassThru;if(!$p.WaitForExit(240000)){"$($i[0]) installer still open after 4 minutes"}else{"$($i[0]) installer ended with $($p.ExitCode)"}
  }catch{"$($i[0]) could not be installed: $_"}
}
Start-Sleep 25
Get-Process Spotify,Discord,Update -ErrorAction SilentlyContinue | Where-Object {$_.Path -like "$env:APPDATA*" -or $_.Path -like "$env:LOCALAPPDATA*"} | Stop-Process -Force
$shell=New-Object -ComObject WScript.Shell
Get-ChildItem ([Environment]::GetFolderPath('Programs')) -Recurse -Filter *.lnk | Where-Object Name -match 'Spotify|Discord' | ForEach-Object {$l=$shell.CreateShortcut($_.FullName);"SHORTCUT $($_.Name) | target $($l.TargetPath) | arguments $($l.Arguments)"}
Get-ChildItem HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall -ErrorAction SilentlyContinue | ForEach-Object {$v=Get-ItemProperty $_.PSPath;"ENTRY $($_.PSChildName) | DisplayName $($v.DisplayName) | InstallLocation $($v.InstallLocation) | DisplayIcon $($v.DisplayIcon) | UninstallString $($v.UninstallString)"}
dotnet run -c Release --project tests/windows-trial/real-apps/RealApps.csproj -- (Resolve-Path $App).Path Spotify Discord
exit $LASTEXITCODE
