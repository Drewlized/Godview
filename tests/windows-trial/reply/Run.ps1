#Requires -Version 7
# Records the floating reply of the real app over a made-up desktop. Only for a disposable GitHub computer.
# Three scratch passes: "hidden" keeps the app's protection from screen copies and checks it. "Trail" and "Ink" switch
# only that protection off, because otherwise nothing could record the reply. The source is not changed.
param([string[]]$Modes=@('keep','kept','hidden','Trail','Ink'))
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub computer'}
$root=(Resolve-Path "$PSScriptRoot/../../..").Path;$work="$env:RUNNER_TEMP/reply";$bad=$false
$null=New-Item -ItemType Directory -Force $work
Copy-Item "$root/src" "$work/src" -Recurse -Force;Copy-Item "$PSScriptRoot/ReplyDemo.cs.txt" "$work/src/ReplyDemo.cs"
function Once($file,$old,$new,$times=1){
  $s=Get-Content -Raw "$work/src/$file";if(($s.Split($old).Count-1) -ne $times){throw "Update Run.ps1: $old in $file"}
  Set-Content -NoNewline -Encoding utf8 "$work/src/$file" $s.Replace($old,$new)
}
Once 'LabelSurface.cs' 'SetWindowDisplayAffinity(Handle,17)' 'SetWindowDisplayAffinity(Handle,ReplyDemo.Affinity)' 3
# Only lets the recording ask whether a reply is still being written.
Once 'FloatingReply.cs' '    internal bool Visible=>Now.Visible;' '    internal bool Writing=>Ask(s=>s.Writing);internal Rectangle? CrossAt=>Ask(s=>s.CrossAt);internal bool Drawn=>Ask(s=>s.Drawn);internal (int Page,int Of,string Words) PageNow=>Ask(s=>s.PageNow);internal bool Visible=>Now.Visible;'
Once 'ReplyStage.cs' '    internal void HideCross()' '    internal bool Drawn=>plate.Visible || dot.Visible || marks.Visible;internal Rectangle? CrossAt=>cross.Visible?cross.Bounds:null;internal (int Page,int Of,string Words) PageNow=>(page+1,pages.Length,pages.Length==0?"":string.Join(" ",pages[page].Select(r=>r.Text)));
    internal void HideCross()'
Once 'OwnOverlay.cs' 'affinity==0x11 &&' '(affinity==0x11 || ReplyDemo.Seen) &&'
Once 'Popup.cs' '    if(args.Contains("--virtual-pointer-target"))' '    if(ReplyDemo.Backdrop(args))return;if(ReplyDemo.Out!=null)ReplyDemo.Motion();
    if(args.Contains("--virtual-pointer-target"))'
Once 'Popup.cs' 'Loaded+=Start;' 'Loaded+=Start;if(ReplyDemo.Out!=null)Loaded+=(_,_)=>ReplyDemoRun();'
# Every window here belongs to an administrator, and the reply rightly stays off those. Only that check is off, in this copy.
Once 'Desktop.cs' 'out int elevated,4,out _) && elevated==0' 'out int elevated,4,out _) && elevated>=0'
Once 'WindowReason.cs' 'elevated!=0?Refusal.Administrator' 'elevated<0?Refusal.Administrator'
dotnet publish "$work/src/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -o "$work/app" -v q
if($LASTEXITCODE){throw 'Build failed'}
try{Set-DisplayResolution -Width 1280 -Height 720 -Force}catch{"Kept the display size: $_"}
(New-Object -ComObject Shell.Application).MinimizeAll();Start-Sleep 1
$back=Start-Process "$work/app/DrewOrbit.exe" '--reply-backdrop' -PassThru;Start-Sleep 4
pip install -q imageio-ffmpeg;$ff=python -c "import imageio_ffmpeg;print(imageio_ffmpeg.get_ffmpeg_exe())"
try{
  foreach($mode in $Modes){
    $env:REPLYDEMO=(New-Item -ItemType Directory -Force "$work/$mode").FullName;$env:REPLYDEMO_MODE=$mode;$tape=$null
    if($mode -in 'Trail','Ink','extra'){
      $i=[Diagnostics.ProcessStartInfo]::new($ff);$i.UseShellExecute=$false;$i.RedirectStandardInput=$true
      foreach($x in '-y','-loglevel','error','-f','gdigrab','-draw_mouse','0','-framerate','60','-i','desktop','-c:v','libx264','-preset','ultrafast','-crf','14','-threads','1',"$work/$mode/raw.mkv"){$i.ArgumentList.Add($x)}
      $tape=[Diagnostics.Process]::Start($i)
    }
    $app=Start-Process "$work/app/DrewOrbit.exe" '--open' -PassThru
    if(!$app.WaitForExit($(if($mode -eq 'extra'){420000}else{180000}))){$app.Kill();Write-Host "FAIL $mode took too long";$bad=$true}
    if($tape){$tape.StandardInput.Write('q');$tape.StandardInput.Close();if(!$tape.WaitForExit(30000)){$tape.Kill()}}
    Write-Host "===== $mode";$text=@(Get-Content "$work/$mode/log.txt" -Encoding utf8);$text;if($text[-1] -ne 'PASS reply demo'){$bad=$true}
    if($mode -eq 'kept'){Remove-Item "$env:LOCALAPPDATA/Drew Orbit/preferences.json" -ErrorAction SilentlyContinue}
    if($tape){python "$PSScriptRoot/video.py" $ff "$work/$mode/raw.mkv" "$work/$mode.mp4" $mode;if($LASTEXITCODE){Write-Host "FAIL no video of $mode";$bad=$true}}
    if(Test-Path "$work/$mode/last-page.png"){Write-Host "FILE-BEGIN last-page.png";$d=[Convert]::ToBase64String([IO.File]::ReadAllBytes("$work/$mode/last-page.png"));for($n=0;$n -lt $d.Length;$n+=4000){Write-Host $d.Substring($n,[Math]::Min(4000,$d.Length-$n))};Write-Host 'FILE-END'}
  }
}finally{$env:REPLYDEMO=$null;Stop-Process -Id $back.Id -ErrorAction SilentlyContinue}
if($bad){exit 1}
