#Requires -Version 7
# Installs real programs from their makers and gives GODVIEW everyday requests. It opens and closes programs
# and uses the real mouse and keyboard, so it runs only on a throwaway computer.
param([switch]$DisposableSession,[Parameter(Mandatory)][string]$Apps)
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$list=$Apps.Split(',')
# Windows' package tool takes each program from its maker's own address and checks its published hash.
$ids=@{firefox='Mozilla.Firefox';vlc='VideoLAN.VLC';vscode='Microsoft.VisualStudioCode';'notepad++'='Notepad++.Notepad++';'7-zip'='7zip.7zip';libreoffice='TheDocumentFoundation.LibreOffice';obs='OBSProject.OBSStudio';gimp='GIMP.GIMP.3'}
foreach($app in $list){
  if(!$ids[$app]){continue}
  $id=$ids[$app];$clock=[Diagnostics.Stopwatch]::StartNew()
  winget install --id $id --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Out-File "$env:RUNNER_TEMP/winget-$app.txt"
  $code=$LASTEXITCODE
  $have=(winget list --id $id --exact --accept-source-agreements --disable-interactivity 2>&1 | Select-String -SimpleMatch $id | Select-Object -Last 1)
  "INSTALL $app code $code, $([int]$clock.Elapsed.TotalSeconds) s: $have"
  if(!$have){Get-Content "$env:RUNNER_TEMP/winget-$app.txt" -Tail 6}
}
# Made-up files, and first-start questions already answered, as on a computer in daily use.
$files=(New-Item -ItemType Directory -Force "$env:USERPROFILE/Documents/Trial").FullName
$null=New-Item -ItemType Directory -Force "$files/recipes"
Set-Content "$files/notes.txt" "Buy milk`nCall the plumber`nPancakes on Sunday"
Set-Content "$files/budget.csv" "month,food,rent`nJanuary,210,800`nFebruary,190,800"
Set-Content "$files/recipes/pancakes.txt" 'Flour, milk, eggs'
Add-Type -AssemblyName System.Drawing
$b=[Drawing.Bitmap]::new(640,400);$g=[Drawing.Graphics]::FromImage($b);$g.Clear([Drawing.Color]::SkyBlue);$g.FillEllipse([Drawing.Brushes]::Gold,420,40,110,110);$g.FillRectangle([Drawing.Brushes]::SandyBrown,0,280,640,120);$b.Save("$files/holiday.png");$g.Dispose();$b.Dispose()
Compress-Archive "$files/holiday.png" "$files/pictures.zip" -Force
$w=[IO.BinaryWriter]::new([IO.File]::Create("$files/song.wav"));$n=8000*180
$w.Write([Text.Encoding]::ASCII.GetBytes('RIFF'));$w.Write([int](36+$n));$w.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt '));$w.Write(16);$w.Write([int16]1);$w.Write([int16]1);$w.Write(8000);$w.Write(8000);$w.Write([int16]1);$w.Write([int16]8);$w.Write([Text.Encoding]::ASCII.GetBytes('data'));$w.Write([int]$n);$w.Write([byte[]](,128*$n));$w.Close()
$null=New-Item -ItemType Directory -Force "$env:APPDATA/vlc","$env:APPDATA/obs-studio","$env:APPDATA/Code/User"
Set-Content "$env:APPDATA/vlc/vlcrc" "[qt]`nqt-privacy-ask=0`nqt-updates-notif=0"
foreach($f in 'global.ini','user.ini'){Set-Content "$env:APPDATA/obs-studio/$f" "[General]`nFirstRun=true`nEnableAutoUpdates=false"}
Set-Content "$env:APPDATA/Code/User/settings.json" '{"workbench.startupEditor":"none","security.workspace.trust.enabled":false,"update.mode":"none","telemetry.telemetryLevel":"off","chat.commandCenter.enabled":false}'
$edge='HKLM:\SOFTWARE\Policies\Microsoft\Edge';$null=New-Item -Force $edge;Set-ItemProperty $edge HideFirstRunExperience 1 -Type DWord
$fox='HKLM:\SOFTWARE\Policies\Mozilla\Firefox';$null=New-Item -Force $fox;foreach($k in 'DontCheckDefaultBrowser','DisableTelemetry','SkipTermsOfUse'){Set-ItemProperty $fox $k 1 -Type DWord}
Set-ItemProperty $fox OverrideFirstRunPage '';Set-ItemProperty $fox OverridePostUpdatePage ''
# LibreOffice's welcome tour and daily tip.
$lo="$env:APPDATA/LibreOffice/4/user";$null=New-Item -ItemType Directory -Force $lo
Set-Content "$lo/registrymodifications.xcu" '<?xml version="1.0" encoding="UTF-8"?><oor:items xmlns:oor="http://openoffice.org/2001/registry"><item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="FirstRun" oor:op="fuse"><value>false</value></prop></item><item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="ShowTipOfTheDay" oor:op="fuse"><value>false</value></prop></item><item oor:path="/org.openoffice.Setup/Product"><prop oor:name="ooSetupLastVersion" oor:op="fuse"><value>26.8</value></prop></item></oor:items>'
$out=(New-Item -ItemType Directory -Force "$root/artifacts/real-apps").FullName
$env:REAL_FILES=$files;$env:REAL_APPS=$Apps;$env:REAL_REQUESTS=$env:REAL_LIST ? "$root/$env:REAL_LIST" : "$PSScriptRoot/requests.txt"
# Everything on a hosted computer runs as administrator, which GODVIEW refuses. Only that check is
# switched off, in this throwaway copy.
$work="$env:RUNNER_TEMP/real-build";Copy-Item "$root/src" $work -Recurse;Copy-Item "$PSScriptRoot/RealTrial.cs" $work
$desktop=Get-Content -Raw "$work/Desktop.cs";$same='static bool StandardUser(uint pid)'
if(($desktop -split [regex]::Escape($same)).Count -ne 2){throw 'The administrator check has moved.'}
$desktop.Replace($same,"static bool StandardUser(uint pid)=>true;`n    static bool RealStandardUser(uint pid)")|Set-Content -NoNewline "$work/Desktop.cs"
if($env:REAL_DIAG -eq "1"){
  # Extra lines in the record, only in this throwaway copy.
  Copy-Item "$root/tests/two-lost/Lost.cs" $work
  foreach($r in @("Desktop.cs","throw Error(Covering(hwnd,point))","throw Error(Trial(hwnd,item,point)+Covering(hwnd,point))",2),@("Desktop.cs","Covering(hwnd,p):","Trial(hwnd,item,p)+Covering(hwnd,p):",1),@("ControlExposure.cs",":Covering(h,point)",":Trial(h,item,point)+Covering(h,point)",1)){
    $t=Get-Content -Raw "$work/$($r[0])";if(($t -split [regex]::Escape($r[1])).Count -ne $r[3]+1){throw "Moved: $($r[1])"}
    $t.Replace($r[1],$r[2])|Set-Content -NoNewline "$work/$($r[0])"}
  if($env:REAL_QUICK -ne "1"){$t=Get-Content -Raw "$work/RealTrial.cs";$t.Replace("QuickReading.Start().Wait();","")|Set-Content -NoNewline "$work/RealTrial.cs"}
  if($env:REAL_BEFORE -eq "1"){$t=Get-Content -Raw "$work/ProgramWork.cs";$t.Replace("found.Length==0 && view.Cut","false")|Set-Content -NoNewline "$work/ProgramWork.cs";$t=Get-Content -Raw "$work/InFront.cs";$t.Replace("OwnBar.Over(p) is not 0 and var bar?bar:top","top")|Set-Content -NoNewline "$work/InFront.cs"}
}
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -p:StartupObject=DrewOrbit.RealTrial -o "$work/app" | Select-String 'error|DrewOrbit ->'
if($LASTEXITCODE){throw 'Build failed'}
$page=Start-Process pwsh -ArgumentList '-NoProfile','-File',"$PSScriptRoot/page.ps1" -PassThru -WindowStyle Hidden
try{
  $run=Start-Process "$work/app/DrewOrbit.exe" -WorkingDirectory $out -PassThru
  if(!$run.WaitForExit(6600000)){$run.Kill($true);Add-Content "$out/verification.txt" 'FAIL the test took longer than 110 minutes'}
}finally{Stop-Process $page -ErrorAction SilentlyContinue}
Get-Content "$out/verification.txt" -Encoding utf8
if((Get-Content "$out/verification.txt")[-1] -notlike 'END*'){throw 'The test did not finish'}
