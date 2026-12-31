#Requires -Version 7
# Installs real programs from their makers and gives GODVIEW everyday requests. It opens and closes programs
# and uses the real mouse and keyboard, so it runs only on a throwaway computer.
param([switch]$DisposableSession,[Parameter(Mandatory)][string]$Apps,[string]$Requests="$PSScriptRoot/requests.txt")
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a throwaway hosted computer.'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$list=$Apps.Split(',')|ForEach-Object{$_ -replace '^[mf]-',''}
# Windows' package tool takes each program from its maker's own address and checks its published hash.
$ids=@{firefox='Mozilla.Firefox';vlc='VideoLAN.VLC';vscode='Microsoft.VisualStudioCode';'notepad++'='Notepad++.Notepad++';'7-zip'='7zip.7zip';libreoffice='TheDocumentFoundation.LibreOffice';obs='OBSProject.OBSStudio';gimp='GIMP.GIMP.3';drawio='JGraph.Draw';irfanview='IrfanSkiljan.IrfanView';paintdotnet='dotPDN.PaintDotNet';audacity='Audacity.Audacity';inkscape='Inkscape.Inkscape'}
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
Set-Content "$files/../budget.fods" '<?xml version="1.0" encoding="UTF-8"?><office:document xmlns:office="urn:oasis:names:tc:opendocument:xmlns:office:1.0" xmlns:table="urn:oasis:names:tc:opendocument:xmlns:table:1.0" xmlns:text="urn:oasis:names:tc:opendocument:xmlns:text:1.0" office:version="1.3" office:mimetype="application/vnd.oasis.opendocument.spreadsheet"><office:body><office:spreadsheet><table:table table:name="Budget"><table:table-row><table:table-cell office:value-type="string"><text:p>month</text:p></table:table-cell><table:table-cell office:value-type="string"><text:p>food</text:p></table:table-cell><table:table-cell office:value-type="string"><text:p>rent</text:p></table:table-cell></table:table-row><table:table-row><table:table-cell office:value-type="string"><text:p>January</text:p></table:table-cell><table:table-cell office:value-type="string"><text:p>210</text:p></table:table-cell><table:table-cell office:value-type="string"><text:p>800</text:p></table:table-cell></table:table-row><table:table-row><table:table-cell office:value-type="string"><text:p>February</text:p></table:table-cell><table:table-cell office:value-type="string"><text:p>190</text:p></table:table-cell><table:table-cell office:value-type="string"><text:p>800</text:p></table:table-cell></table:table-row></table:table></office:spreadsheet></office:body></office:document>'
# GIMP keeps its settings in a folder for each version.
$gimp='3.2.8';$found=Get-Item "$env:ProgramFiles/GIMP 3/bin/gimp-3.exe" -ErrorAction SilentlyContinue;if($found.VersionInfo.ProductVersion -match '\d+\.\d+\.\d+'){$gimp=$Matches[0]}
foreach($v in '3.0','3.2'){$null=New-Item -ItemType Directory -Force "$env:APPDATA/GIMP/$v";Set-Content "$env:APPDATA/GIMP/$v/gimprc" "(config-version `"$gimp`")`n(show-welcome-dialog no)`n(check-updates no)"}
Set-Content "$files/../plan.svg" '<svg xmlns="http://www.w3.org/2000/svg" width="200" height="120"><rect x="20" y="20" width="80" height="50" fill="green"/></svg>'
if($list -contains 'audacity' -and !(Test-Path "$env:ProgramFiles/Audacity/Audacity.exe")){
  $exe=Get-ChildItem $env:ProgramFiles,${env:ProgramFiles(x86)},$env:LOCALAPPDATA -Recurse -Depth 4 -Filter 'Audacity*.exe' -ErrorAction SilentlyContinue|Select-Object -First 3
  "FOUND $($exe.FullName -join ' ; ')"
  if($exe){$null=New-Item -ItemType Junction -Force "$env:ProgramFiles/Audacity" -Target $exe[0].DirectoryName;if($exe[0].Name -ne 'Audacity.exe'){Copy-Item $exe[0].FullName (Join-Path $exe[0].DirectoryName 'Audacity.exe')}}
}
Set-Content "$files/recipes/pancakes.txt" 'Flour, milk, eggs'
Add-Type -AssemblyName System.Drawing
$b=[Drawing.Bitmap]::new(640,400);$g=[Drawing.Graphics]::FromImage($b);$g.Clear([Drawing.Color]::SkyBlue);$g.FillEllipse([Drawing.Brushes]::Gold,420,40,110,110);$g.FillRectangle([Drawing.Brushes]::SandyBrown,0,280,640,120);$b.Save("$files/holiday.png");$g.Dispose();$b.Dispose()
Set-Content "$files/plan.drawio" '<mxfile><diagram name="Plan"><mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/><mxCell id="2" value="Garden" vertex="1" parent="1"><mxGeometry x="80" y="80" width="120" height="60" as="geometry"/></mxCell></root></mxGraphModel></diagram></mxfile>'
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
$env:REAL_FILES=$files;$env:REAL_APPS=$Apps;$env:REAL_REQUESTS=(Resolve-Path $Requests).Path;$env:DRAWIO_DISABLE_UPDATE='true'
# Everything on a hosted computer runs as administrator, which GODVIEW refuses. Only that check is
# switched off, in this throwaway copy.
$work="$env:RUNNER_TEMP/real-build";Copy-Item "$root/src" $work -Recurse;Copy-Item "$PSScriptRoot/RealTrial.cs" $work
$desktop=Get-Content -Raw "$work/Desktop.cs";$same='static bool StandardUser(uint pid)'
if(($desktop -split [regex]::Escape($same)).Count -ne 2){throw 'The administrator check has moved.'}
$desktop.Replace($same,"static bool StandardUser(uint pid)=>true;`n    static bool RealStandardUser(uint pid)")|Set-Content -NoNewline "$work/Desktop.cs"
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained ($env:RUNNER_ARCH -eq 'ARM64' ? 'true' : 'false') -p:StartupObject=DrewOrbit.RealTrial -o "$work/app" | Select-String 'error|DrewOrbit ->'
if($LASTEXITCODE){throw 'Build failed'}
# The first sign-in page of Windows 11 stands in front of everything on a hosted computer.
$oobe='HKLM:\SOFTWARE\Policies\Microsoft\Windows\OOBE';$null=New-Item -Force $oobe;Set-ItemProperty $oobe DisablePrivacyExperience 1 -Type DWord
Get-Process WWAHost -ErrorAction SilentlyContinue|Stop-Process -Force
$page=Start-Process pwsh -ArgumentList '-NoProfile','-File',"$PSScriptRoot/page.ps1" -PassThru -WindowStyle Hidden
# Some hosted computers open a terminal for Linux again and again, in front of the program that is tested.
$tidy=Start-Process pwsh -ArgumentList '-NoProfile','-Command','while($true){Get-CimInstance Win32_Process -Filter "Name=''wsl.exe''"|ForEach-Object{Add-Content "$env:RUNNER_TEMP/wsl.txt" "$($_.CommandLine) from $((Get-Process -Id $_.ParentProcessId -ErrorAction SilentlyContinue).Name)";Stop-Process -Id $_.ProcessId -Force};Start-Sleep -Milliseconds 300}' -PassThru -WindowStyle Hidden
try{
  $run=Start-Process "$work/app/Godview.exe" -WorkingDirectory $out -PassThru
  if(!$run.WaitForExit([int]($env:REAL_MINUTES ?? 110)*60000)){$run.Kill($true);Add-Content "$out/verification.txt" 'FAIL the test took too long'}
}finally{Stop-Process $page,$tidy -ErrorAction SilentlyContinue;Get-Content "$env:RUNNER_TEMP/wsl.txt" -ErrorAction SilentlyContinue|Select-Object -First 3}
Get-Content "$out/verification.txt" -Encoding utf8
if((Get-Content "$out/verification.txt")[-1] -notlike 'END*'){throw 'The test did not finish'}
