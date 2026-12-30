#Requires -Version 7
# Whole requests in the shipped GODVIEW, with real files in a real File Explorer window: a file is chosen, the sentence
# arrives as speech does after it was heard, and the finished file is looked at. ONLY for a disposable GitHub computer:
# it installs GIMP, Shotcut and Blender, opens File Explorer and uses the screen.
# Changed in this throwaway copy: no administrator check, the window in front is always the test folder's, no AI model,
# no sound of other apps, and nothing but the picture and video programs can be started.
param([switch]$DisposableSession)
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub computer'}
$root=Split-Path -Parent $PSScriptRoot
$work=(New-Item -ItemType Directory "$root/artifacts/media-$([guid]::NewGuid().ToString('N').Substring(0,10))").FullName
Get-ChildItem "$root/src" -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/MediaTrial.cs" $work
$code=@{}
function Set-Once($file,$old,$new){
    if(!$code.ContainsKey($file)){$code[$file]=[IO.File]::ReadAllText("$work/$file")}
    if(($code[$file].Split($old).Count-1) -ne 1){throw "Update the trial: '$old' in $file"}
    $code[$file]=$code[$file].Replace($old,$new)
}
Set-Once 'Popup.cs' 'await TypedPaint();' 'await MediaFlow();'
Set-Once 'Live.cs' 'string streaming=words,decoded="";' 'string streaming=words,decoded=words;'
Set-Once 'VoiceTrust.cs' 'static bool SoundWithin(float[] audio)=>' 'static bool SoundWithin(float[] audio)=>false;static bool RealSoundWithin(float[] audio)=>'
Set-Once 'Desktop.cs' 'public static IntPtr Target(IntPtr previous)' 'public static IntPtr Target(IntPtr previous)=>MediaProbe.Window; static IntPtr RealTarget(IntPtr previous)'
Set-Once 'Brain.cs' 'public Task Prepare()=>' 'public Task Prepare()=>Task.CompletedTask;Task RealPrepare()=>'
foreach($f in $code.Keys){[IO.File]::WriteAllText("$work/$f",$code[$f])}
foreach($f in Get-ChildItem $work -File -Filter '*.cs'){
    if($f.Name -in 'MediaTrial.cs','ImageJobs.cs','VideoJobs.cs','BlenderJobs.cs'){continue}
    $s=[IO.File]::ReadAllText($f.FullName)
    $s=$s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")')
    $s=[regex]::Replace($s,'(?<![\w.])(?:System\.Diagnostics\.)?Process\.Start\(','MediaProbe.NoStart(')
    [IO.File]::WriteAllText($f.FullName,$s)
}
& "$PSScriptRoot/LeaveOutAdminCheck.ps1" $work
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -o "$work/app" | Select-String 'error|DrewOrbit ->' | Select-Object -First 20
if($LASTEXITCODE){throw 'Build failed'}
# Made-up files.
$files=(New-Item -ItemType Directory -Force "$env:PUBLIC/Media trial").FullName
Add-Type -AssemblyName System.Drawing
function Picture($name,$w,$h,$draw){$b=[Drawing.Bitmap]::new($w,$h);$g=[Drawing.Graphics]::FromImage($b);& $draw $g;$g.Dispose();$b.Save("$files/$name",[Drawing.Imaging.ImageFormat]::Png);$b.Dispose()}
Picture 'cat.png' 600 400 {param($g)$g.Clear([Drawing.Color]::FromArgb(70,100,150));$g.FillRectangle([Drawing.Brushes]::DarkGreen,0,260,600,140);$g.FillEllipse([Drawing.Brushes]::Peru,200,120,180,180)}
Picture 'ball.png' 500 500 {param($g)$g.Clear([Drawing.Color]::White);$g.FillEllipse([Drawing.Brushes]::Crimson,150,150,200,200)}
Set-Content "$files/notes.txt" 'Buy milk';Set-Content "$files/film.mp4" 'placeholder';Set-Content "$files/room.blend" 'placeholder'
$env:MEDIA_FILES=$files
function Run($phase,$minutes){
    $env:MEDIA_PHASE=$phase;Push-Location $work
    try{
        Remove-Item verification.txt -ErrorAction Ignore
        $p=Start-Process ./app/DrewOrbit.exe '--verify-typed-paint' -WorkingDirectory $work -PassThru
        if(!$p.WaitForExit($minutes*60000)){$p.Kill($true);"FAIL the trial took more than $minutes minutes"}
        $log=@(Get-Content ./verification.txt -Encoding utf8 -ErrorAction Ignore);$log
        if(!$log -or $log[-1] -ne 'END OF MEDIA TRIAL' -or $log -match '^FAIL'){$script:bad=$true}
    }finally{Pop-Location}
}
$bad=$false
'--- before anything is installed';Run 'missing' 4
foreach($id in 'GIMP.GIMP.3','Meltytech.Shotcut','BlenderFoundation.Blender'){
    winget install --id $id --exact --source winget $(if($id -notlike 'GIMP*'){'--scope','machine'}) --silent --accept-package-agreements --accept-source-agreements --disable-interactivity 2>&1 | Select-Object -Last 1
}
$ff=(Get-Item "$env:ProgramFiles/Shotcut/ffmpeg.exe","$env:LOCALAPPDATA/Programs/Shotcut/ffmpeg.exe" -ErrorAction Ignore | Select-Object -First 1).FullName
if(!$ff){throw 'Shotcut did not install'}
$env:MEDIA_PROBE=Join-Path (Split-Path $ff) 'ffprobe.exe'
& $ff -v error -y -f lavfi -i 'testsrc2=s=640x360:r=30:d=8' -f lavfi -i 'sine=440:d=8' -c:v libx264 -pix_fmt yuv420p -c:a aac "$files/film.mp4"
& $ff -v error -y -f lavfi -i 'smptebars=s=640x360:r=30:d=4' -f lavfi -i 'sine=880:d=4' -c:v libx264 -pix_fmt yuv420p -c:a aac "$files/second.mp4"
$blender=(Get-ChildItem "$env:ProgramFiles/Blender Foundation" -Recurse -Filter blender.exe | Select-Object -First 1).FullName
Remove-Item "$files/room.blend"
& $blender --background --factory-startup --python-expr "import bpy;s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=8;s.render.resolution_x=640;s.render.resolution_y=360;bpy.ops.wm.save_as_mainfile(filepath=r'$files\room.blend')" | Select-Object -Last 1
Get-ChildItem $files | ForEach-Object{"$($_.Name) $($_.Length)"}
'--- with GIMP, Shotcut and Blender';Run 'installed' 15
if($bad){throw 'The media trial has failures'}
