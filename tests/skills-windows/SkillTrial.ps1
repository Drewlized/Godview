#Requires -Version 7
# Runs app skills in the real programs. ONLY for a disposable GitHub computer: it uses the visible desktop, the
# keyboard and the mouse position, closes File Explorer, Settings, Chrome, Edge and OBS, and changes their settings.
param([switch]$DisposableSession,[Parameter(Mandatory)][string]$Plan,[switch]$Show,[switch]$New,[string]$Only='') # Only: names of skills with a comma between, or their beginnings
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or ![Environment]::UserInteractive){throw 'Only for a disposable GitHub computer'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$out=(New-Item -ItemType Directory -Force "$root/artifacts/skills-$Plan").FullName
$work=(New-Item -ItemType Directory "$root/artifacts/skills-build-$([guid]::NewGuid().ToString('N').Substring(0,10))").FullName
Copy-Item "$root/src/*" $work -Recurse
Copy-Item "$PSScriptRoot/SkillTrial.cs" $work
# Everything on GitHub's computers runs as administrator, and GODVIEW rightly refuses that.
# Only this throwaway copy leaves the check out.
& "$root/tests/LeaveOutAdminCheck.ps1" $work
$arch=if([Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64'){'win-arm64'}else{'win-x64'}
dotnet publish "$work/DrewOrbit.csproj" -c Release -r $arch --self-contained false -p:StartupObject=DrewOrbit.SkillTrial -p:OutputType=Exe -o "$work/app" | Select-String 'error|warning|DrewOrbit ->'
if($LASTEXITCODE){throw 'Build failed'}
if($Plan -like 'obs*'){
    winget install --id OBSProject.OBSStudio --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 3
    $null=New-Item -ItemType Directory -Force "$env:APPDATA/obs-studio"
    foreach($f in 'global.ini','user.ini'){Set-Content "$env:APPDATA/obs-studio/$f" "[General]`nFirstRun=true`nEnableAutoUpdates=false"}
}
if($Plan -eq 'vlc'){
    winget install --id VideoLAN.VLC --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 3
}
if($Plan -eq 'vlc' -and $New){
    # Its status bar shows the speed.
    $null=New-Item -ItemType Directory -Force "$env:APPDATA/vlc";Set-Content "$env:APPDATA/vlc/vlc-qt-interface.ini" "[MainWindow]`nstatus-bar-visible=true"
}
if($Plan -eq 'audacity'){
    # The skills know version 3.7. Version 4 has other menus, another folder and another name.
    winget install --id Audacity.Audacity --exact --version 3.7.7 --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 3
    $null=New-Item -ItemType Directory -Force "$env:APPDATA/audacity"
    Set-Content "$env:APPDATA/audacity/audacity.cfg" "[Version]`nMajor=3`nMinor=7`nMicro=7`n[GUI]`nShowSplashScreen=0`n[Update]`nUpdateNoticeShown=1`nDefaultUpdatesChecking=0"
}
if($Plan -eq 'handbrake'){
    winget install --id HandBrake.HandBrake --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 3
}
if($Plan -eq 'npp'){
    winget install --id Notepad++.Notepad++ --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 3
}
if($Plan -eq 'firefox' -and !(Test-Path "$env:ProgramFiles/Mozilla Firefox/firefox.exe")){
    winget install --id Mozilla.Firefox --exact --source winget --scope machine --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 3
}
# A larger display, so that no window reaches below its edge.
try{Set-DisplayResolution -Width 1920 -Height 1080 -Force -ErrorAction Stop}catch{"The display stays as it is: $_"}
Add-Type -AssemblyName System.Windows.Forms;"Display $([Windows.Forms.Screen]::PrimaryScreen.Bounds)"
# First-start pages are answered already, as on a computer in daily use.
$edge='HKLM:\SOFTWARE\Policies\Microsoft\Edge';$null=New-Item -Force $edge;Set-ItemProperty $edge HideFirstRunExperience 1 -Type DWord
$files=(New-Item -ItemType Directory -Force "$env:PUBLIC/Skill trial").FullName
$inner=(New-Item -ItemType Directory -Force "$files/Made-up folder/Inner").FullName
$null=New-Item -ItemType Directory -Force "$inner/Recipes"
Set-Content "$inner/notes.txt" 'Buy milk';Set-Content "$inner/budget.csv" 'month,food';Set-Content "$inner/secret.txt" 'Made up'
(Get-Item "$inner/secret.txt").Attributes='Hidden'
$names='one','two','three','four','five','six','seven','eight','nine'
for($i=1;$i -le 9;$i++){Set-Content -Encoding utf8 "$files/page$i.html" @"
<!doctype html><html lang=en><meta charset=utf-8><title>Page $($names[$i-1])</title><style>body{font:18px sans-serif;height:4000px}#bar{position:fixed;top:0;background:#fff}h1{margin-top:60px}</style>
<div id=bar><p id=z></p><p id=l></p><p id=s>at the top</p></div><h1>Page $($names[$i-1])</h1><p>Pancakes with milk. Pancakes with syrup. Pancakes again.</p><p><a id=a href="page$(($i % 9)+1).html">Onward</a></p>
<script>const n=(+sessionStorage.n||0)+1;sessionStorage.n=n;l.textContent='loaded '+n;const f=()=>z.textContent='zoom '+Math.round(devicePixelRatio*100);f();onresize=f;onscroll=()=>s.textContent=scrollY<5?'at the top':scrollY+innerHeight>document.documentElement.scrollHeight-5?'at the bottom':'between';a.focus()</script></html>
"@}
if($Plan -in 'vlc','audacity','win11','win11b','handbrake'){
    # A made-up video of moving grey and a quiet made-up tone, five minutes each.
    $s=[IO.File]::Create("$files/clip.y4m");$b=[Text.Encoding]::ASCII.GetBytes("YUV4MPEG2 W160 H120 F5:1 Ip A1:1 C420jpeg`n");$s.Write($b,0,$b.Length)
    $f=[Text.Encoding]::ASCII.GetBytes("FRAME`n");$half=[byte[]]::new(9600);[Array]::Fill($half,[byte]128)
    for($i=0;$i -lt 1500;$i++){$y=[byte[]]::new(19200);[Array]::Fill($y,[byte](40+$i%160));$s.Write($f,0,6);$s.Write($y,0,19200);$s.Write($half,0,9600)};$s.Close()
    $n=8000*300;$w=[IO.BinaryWriter]::new([IO.File]::Create("$files/tone.wav"))
    $w.Write([Text.Encoding]::ASCII.GetBytes('RIFF'));$w.Write([int](36+$n));$w.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt '));$w.Write(16);$w.Write([int16]1);$w.Write([int16]1);$w.Write(8000);$w.Write(8000);$w.Write([int16]1);$w.Write([int16]8);$w.Write([Text.Encoding]::ASCII.GetBytes('data'));$w.Write([int]$n)
    $second=[byte[]](0..7999|ForEach-Object{128+[int](20*[Math]::Sin($_*0.35))});for($i=0;$i -lt 300;$i++){$w.Write($second)};$w.Close()
}
Add-Type -AssemblyName System.Drawing;$b=[Drawing.Bitmap]::new(400,300);$b.SetPixel(50,50,[Drawing.Color]::Red);$b.Save("$files/made-up.png");$b.Dispose()
$env:SKILL_PLAN="$PSScriptRoot/$Plan.tsv";$env:SKILL_FILES=$files;$env:ORBIT_SKILLS='1';$env:SKILL_SHOW=if($Show){'1'}else{'0'};$env:SKILL_ONLY=$Only;$env:SKILL_NEW=if($New){'1'}else{'0'} # New: only skills without a mark
if($Plan -like 'win11*'){
    # Something on GitHub's Windows 11 starts the Linux part again and again, and its black window comes to the front. Here it only ends at once.
    $stop='HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\wsl.exe'
    $null=New-Item -Force $stop;Set-ItemProperty $stop Debugger "$env:windir\System32\systray.exe"
    Get-CimInstance Win32_Process -Filter "Name='wsl.exe'"|ForEach-Object{"wsl.exe was started by $((Get-Process -Id $_.ParentProcessId -ErrorAction SilentlyContinue).ProcessName): $($_.CommandLine)"}
    Get-Process wsl -ErrorAction SilentlyContinue|Stop-Process -Force
}
Push-Location $out
try{
    $p=Start-Process (@("$work/app/Godview.exe","$work/app/DrewOrbit.exe")|Where-Object{Test-Path $_}|Select-Object -First 1) -PassThru -WindowStyle Hidden
    if(!$p.WaitForExit(2100000)){$p.Kill();'The trial took more than 35 minutes'}
    Get-Content -Encoding utf8 verification.txt
    if((Get-Content verification.txt)[-1] -ne 'END skills'){throw 'The trial did not finish'}
}finally{Pop-Location}
