#Requires -Version 7
# Installs the real Spotify and Discord for the signed-in user of a disposable GitHub computer, prints how they
# registered themselves, and checks that GODVIEW finds and starts them. Nobody signs in.
param([string]$App='artifacts/program')
$ErrorActionPreference='Continue';if($env:GITHUB_ACTIONS -ne 'true'){throw 'Only for a disposable GitHub runner.'}
# A temporary second user has no desktop of its own, and Windows then never fills its list of Start menu apps.
# So this runs as the signed-in user, and Spotify's installer, which refuses an administrator, starts with ordinary rights.
$work=New-Item -ItemType Directory -Force (Join-Path $env:TEMP 'real-apps')
foreach($i in @(@('Spotify','https://download.scdn.co/SpotifyFullSetupX64.exe','/silent'),@('Discord','https://discord.com/api/download?platform=win','-s'))){
  $file=Join-Path $work "$($i[0])Setup.exe"
  try{
    Invoke-WebRequest $i[1] -OutFile $file;$sign=Get-AuthenticodeSignature $file;"$($i[0]) installer: $([math]::Round((Get-Item $file).Length/1MB)) MB, signature $($sign.Status), $($sign.SignerCertificate.Subject)"
    if($sign.Status -ne 'Valid'){"$($i[0]) skipped: its signature isn't valid";continue}
    $p=if($i[0] -eq 'Spotify'){runas /trustlevel:0x20000 "`"$file`" $($i[2])";Start-Sleep 5;Get-Process SpotifySetup -ErrorAction SilentlyContinue | Select-Object -First 1}else{Start-Process $file $i[2] -PassThru}
    if(!$p){"$($i[0]) installer isn't running any more";Start-Sleep 60;continue}
    if(!$p.WaitForExit(240000)){"$($i[0]) installer still open after 4 minutes"}else{"$($i[0]) installer ended with $($p.ExitCode)"}
  }catch{"$($i[0]) could not be installed: $_"}
}
Start-Sleep 25
Get-Process Spotify,Discord,Update -ErrorAction SilentlyContinue | Where-Object {$_.Path -like "$env:APPDATA*" -or $_.Path -like "$env:LOCALAPPDATA*"} | Stop-Process -Force
$shell=New-Object -ComObject WScript.Shell
Get-ChildItem ([Environment]::GetFolderPath('Programs')) -Recurse -Filter *.lnk | Where-Object Name -match 'Spotify|Discord' | ForEach-Object {$l=$shell.CreateShortcut($_.FullName);"SHORTCUT $($_.Name) | target $($l.TargetPath) | arguments $($l.Arguments)"}
Get-ChildItem HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall -ErrorAction SilentlyContinue | ForEach-Object {$v=Get-ItemProperty $_.PSPath;"ENTRY $($_.PSChildName) | DisplayName $($v.DisplayName) | InstallLocation $($v.InstallLocation) | DisplayIcon $($v.DisplayIcon) | UninstallString $($v.UninstallString)"}
"Start menu list: "+(((New-Object -ComObject Shell.Application).NameSpace('shell:AppsFolder').Items() | ForEach-Object Name) -join ', ')
dotnet run -c Release --project tests/windows-trial/real-apps/RealApps.csproj -- (Resolve-Path $App).Path Spotify Discord
$real=$LASTEXITCODE
dotnet run -c Release --project tests/personal-apps/PersonalApps.csproj -- (Resolve-Path $App).Path;$rules=$LASTEXITCODE
exit [int]($real -or $rules)
