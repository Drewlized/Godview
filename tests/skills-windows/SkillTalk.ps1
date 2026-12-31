#Requires -Version 7
# Whole requests for app skills in the shipped GODVIEW, in Chrome or Edge with made-up pages. ONLY for a disposable GitHub computer.
# Changed in this throwaway copy: no administrator check, the window in front is always the browser's, no AI model, no
# sound of other apps, and GODVIEW can't start other programs. A question is answered with yes, and each one is written down.
param([switch]$DisposableSession,[ValidateSet('chrome','msedge')][string]$Browser='chrome')
$ErrorActionPreference='Stop'
if(!$DisposableSession -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Only for a disposable GitHub computer'}
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$work=(New-Item -ItemType Directory "$root/artifacts/talk-$([guid]::NewGuid().ToString('N').Substring(0,10))").FullName
Get-ChildItem "$root/src" -File | Copy-Item -Destination $work
Copy-Item "$root/src/skills" $work -Recurse
Copy-Item "$PSScriptRoot/SkillTalk.cs" $work
$code=@{}
function Set-Once($file,$old,$new){
    if(!$code.ContainsKey($file)){$code[$file]=[IO.File]::ReadAllText("$work/$file")}
    if(($code[$file].Split($old).Count-1) -ne 1){throw "Update the trial: '$old' in $file"}
    $code[$file]=$code[$file].Replace($old,$new)
}
Set-Once 'Popup.cs' 'await TypedPaint();' 'await TalkFlow();'
Set-Once 'Live.cs' 'string streaming=words,decoded="";' 'string streaming=words,decoded=words;'
Set-Once 'VoiceTrust.cs' 'static bool SoundWithin(float[] audio,int late=0)=>' 'static bool SoundWithin(float[] audio,int late=0)=>false;static bool RealSoundWithin(float[] audio,int late=0)=>'
Set-Once 'Desktop.cs' 'public static IntPtr Target(IntPtr previous)' 'public static IntPtr Target(IntPtr previous)=>TalkProbe.Window; static IntPtr RealTarget(IntPtr previous)'
if(Test-Path "$work/WindowInMind.cs"){Set-Once 'WindowInMind.cs' 'internal static nint TargetOrSeen(nint before)' 'internal static nint TargetOrSeen(nint before)=>TalkProbe.Window; static nint RealTargetOrSeen(nint before)'}
Set-Once 'Brain.cs' 'public Task Prepare()=>' 'public Task Prepare()=>Task.CompletedTask;Task RealPrepare()=>'
# Only writes down when each part of a press began.
Set-Once 'FastDesk.cs' 'bool key=step.Do==KnownDo.Key;' 'TalkProbe.Mark("may");bool key=step.Do==KnownDo.Key;'
Set-Once 'FastDesk.cs' 'await host.Checkpoint(token).ConfigureAwait(false);' 'TalkProbe.Mark("uncovered");await host.Checkpoint(token).ConfigureAwait(false);TalkProbe.Mark("checkpoint");'
Set-Once 'FastDesk.cs' 'host.Did?.Invoke(Looking' 'TalkProbe.Mark("sent");host.Did?.Invoke(Looking'
Set-Once 'FastDesk.cs' 'var (page,bar)=BrowserParts(h);' 'TalkProbe.Mark("parts");var (page,bar)=BrowserParts(h);TalkProbe.Mark("parts "+(bar!=null));'
Set-Once 'FastDesk.cs' 'bar.SetFocus();' 'bar.SetFocus();TalkProbe.Mark("focus set");'
Set-Once 'FastLoop.cs' 'using var ears=world.Listen(inbox.Add);' 'TalkProbe.Mark("listen");using var ears=world.Listen(inbox.Add);TalkProbe.Mark("listening");'
Set-Once 'FastLoop.cs' 'bool already=proof.Any && await Holds(proof)!=false;' 'TalkProbe.Mark("judged");bool already=proof.Any && await Holds(proof)!=false;'
Set-Once 'KnownTurn.cs' 'job?.Ready?.Invoke();' 'TalkProbe.Mark("ready?");job?.Ready?.Invoke();TalkProbe.Mark("ready");'
Set-Once 'SkillTurn.cs' 'Flow(traceId,"skill "+skill.Id);' 'Flow(traceId,"skill "+skill.Id);TalkProbe.Skill=skill.Id;'
foreach($f in $code.Keys){[IO.File]::WriteAllText("$work/$f",$code[$f])}
foreach($f in Get-ChildItem $work -File -Filter '*.cs'){
    if($f.Name -in 'SkillTalk.cs'){continue}
    $s=[IO.File]::ReadAllText($f.FullName)
    $s=$s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")')
    $s=[regex]::Replace($s,'(?<![\w.])(?:System\.Diagnostics\.)?Process\.Start\(','TalkProbe.NoStart(')
    [IO.File]::WriteAllText($f.FullName,$s)
}
& "$root/tests/LeaveOutAdminCheck.ps1" $work
dotnet publish "$work/DrewOrbit.csproj" -c Release -r win-x64 --self-contained false -o "$work/app" | Select-String 'error|DrewOrbit ->' | Select-Object -First 20
if($LASTEXITCODE){throw 'Build failed'}
Set-ItemProperty (New-Item -Force 'HKLM:\SOFTWARE\Policies\Microsoft\Edge').PSPath HideFirstRunExperience 1 -Type DWord
$files=(New-Item -ItemType Directory -Force "$env:PUBLIC/Skill talk").FullName
$names='one','two','three','four','five','six','seven','eight','nine'
for($i=1;$i -le 9;$i++){Set-Content -Encoding utf8 "$files/page$i.html" @"
<!doctype html><html lang=en><meta charset=utf-8><title>Page $($names[$i-1])</title><style>body{font:18px sans-serif;height:4000px}#bar{position:fixed;top:0;background:#fff}h1{margin-top:60px}</style>
<div id=bar><p id=z></p><p id=l></p><p id=s>at the top</p></div><h1>Page $($names[$i-1])</h1><p>Pancakes with milk. Pancakes with syrup. Pancakes again.</p><p><a id=a href="page$(($i % 9)+1).html">Onward</a></p>
<script>const n=(+sessionStorage.n||0)+1;sessionStorage.n=n;l.textContent='loaded '+n;const f=()=>z.textContent='zoom '+Math.round(devicePixelRatio*100);f();onresize=f;onscroll=()=>s.textContent=scrollY<5?'at the top':scrollY+innerHeight>document.documentElement.scrollHeight-5?'at the bottom':'between';a.focus()</script></html>
"@}
Set-Content -Encoding utf8 "$files/catch.html" '<!doctype html><meta charset=utf-8><title>Catcher</title><p id=c>nothing yet</p><textarea id=t autofocus>words</textarea><script>t.focus();addEventListener("keydown",e=>{if((e.ctrlKey||e.key[0]=="F")&&!["Control","Shift"].includes(e.key)){e.preventDefault();c.textContent="caught "+e.key}},true)</script>'
$env:TALK_FILES=$files;$env:TALK_BROWSER=$Browser
Push-Location $work
try{
    $p=Start-Process $(if(Test-Path "$work/app/Godview.exe"){"$work/app/Godview.exe"}else{"$work/app/DrewOrbit.exe"}) '--verify-typed-paint' -WorkingDirectory $work -PassThru
    if(!$p.WaitForExit(1200000)){$p.Kill($true);'FAIL the trial took more than 20 minutes'}
    $log=@(Get-Content ./verification.txt -Encoding utf8 -ErrorAction Ignore);$log
    if(!$log -or $log[-1] -ne 'END OF TALK TRIAL' -or $log -match '^FAIL'){throw 'The talk trial has failures'}
}finally{Pop-Location}
