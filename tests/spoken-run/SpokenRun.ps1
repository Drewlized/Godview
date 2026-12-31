#Requires -Version 7
# Plays recorded speech, at normal speed, into the real app: real packets, speech detection,
# live words, full transcript and decisions. Windows' own voices make the recordings.
# No microphone, speaker, program or AI model is used, and it stays on a private desktop.
# -WordsOnly stops each request once it was taken, so nothing at all is carried out. Then only its words and time count.
# -Models is a folder with GODVIEW's installed voice models. It is only read.
param([Parameter(Mandatory)][string]$Models,[string]$Set='plain',[string]$Source,[double]$Gain=1,[double]$Noise=0.0006,[double]$Behind=0,[switch]$Learn,[switch]$Trace,[switch]$WordsOnly)
$ErrorActionPreference='Stop'
$project=(Resolve-Path "$PSScriptRoot/../..").Path
if(!$Source){$Source=Join-Path $project 'src'}
$work=Join-Path $project ('artifacts/spoken-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $work | Out-Null
Get-ChildItem -LiteralPath $Source -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/../PrivateDesktop.ps1","$PSScriptRoot/../history-watch-hold/FeatureTrial.cs","$PSScriptRoot/../history-watch-hold/BarTrial.cs","$PSScriptRoot/SpokenRun.cs","$PSScriptRoot/FakeWindow.cs" $work
$code=@{}
function Get-Code($file){if(!$code.ContainsKey($file)){$code[$file]=[IO.File]::ReadAllText("$work/$file")};$code[$file]}
# Every replacement must match exactly once, so a renamed call fails loudly instead of running for real.
function Set-Once($file,$old,$new){
    $s=Get-Code $file;$at=$s.IndexOf($old,[StringComparison]::Ordinal)
    if($at -lt 0 -or $s.IndexOf($old,$at+1,[StringComparison]::Ordinal) -ge 0){throw "Update the trial: '$old' in $file"}
    $code[$file]=$s.Substring(0,$at)+$new+$s.Substring($at+$old.Length)
}
function Set-Stub($file,$signature,$body){
    $s=Get-Code $file;$at=$s.IndexOf($signature,[StringComparison]::Ordinal)
    if($at -lt 0 -or $s.IndexOf($signature,$at+1,[StringComparison]::Ordinal) -ge 0){throw "Update the trial: '$signature' in $file"}
    $open=$s.IndexOf('{',$at+$signature.Length)
    if($s.Substring($at,$open-$at) -match '=>|;'){throw "Not a block body: $signature"}
    $code[$file]=$s.Substring(0,$open+1)+' if(Feature.On){'+$body+'} '+$s.Substring($open+1)
}
try{
    Set-Once 'Popup.cs' '    if(args.Contains("--virtual-pointer-target"))' '    if(args.Contains("--fake-window")){FakeWindow.Open();return;} if(args.Contains("--phase")){StartPhase();return;} if(args.Contains("--verify-typed-paint")){try{Feature.Control();}catch(Exception e){File.WriteAllText("trace.txt","controller: "+e);}return;}
    if(args.Contains("--virtual-pointer-target"))'
    $s=Get-Code 'Popup.cs'
    $end=[regex]::Matches($s,'clock\.Start\(\);((?:\r?\n        [^\r\n]*)*\r?\n    \}\r?\n    async Task Prepare\(\))')
    if($end.Count -ne 1){throw 'Update the trial: end of startup'}
    $code['Popup.cs']=$s.Insert($end[0].Groups[1].Index,'await RunPhase();')
    # Shortcuts, tray, notifications and the talk key.
    Set-Once 'Popup.cs' '[DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint code);' 'static bool RegisterHotKey(IntPtr h,int id,uint mods,uint code)=>Feature.Register(id,mods,code);'
    Set-Once 'Popup.cs' '[DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);' 'static bool UnregisterHotKey(IntPtr h,int id)=>Feature.Unregister(id);'
    Set-Once 'StartOrder.cs' 'made.Visible=true;' 'made.Visible=false;'
    Set-Once 'HoldToTalkTurn.cs' '[DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);' 'static short GetAsyncKeyState(int key)=>Feature.Key(key);'
    # The one notification moved to CallTurn.cs later.
    if((Get-Code 'ScreenWatchTurn.cs').Contains('ShowBalloonTip')){Set-Once 'ScreenWatchTurn.cs' 'tray?.ShowBalloonTip(6000,"Godview",message,Forms.ToolTipIcon.Info)' 'Feature.Balloon(message)'}
    else{Set-Once 'CallTurn.cs' 'tray?.ShowBalloonTip(6000,"Godview",message.Length>240?message[..240]+"…":message,Forms.ToolTipIcon.Info)' 'Feature.Balloon(message)'}
    # Watch: the reader is supplied by the trial, and waiting runs a hundred times faster.
    Set-Once 'ScreenWatchTurn.cs' 'Desktop.WordsVisible(label,limit.Token)' 'Feature.Read(label,limit.Token)'
    Set-Once 'ScreenWatchTurn.cs' 'await Task.Delay(wait,token)' 'await Feature.Wait(wait,token)'
    $code['ScreenWatchTurn.cs']=(Get-Code 'ScreenWatchTurn.cs').Replace('DateTimeOffset.UtcNow','Feature.Clock')
    # Voice: packets, speech detection and recognition are synthetic. Capture control flow is the shipped code.
    Set-Once 'Voice.cs' 'using var mic = new WaveInEvent {' 'using var mic = new FakeMic {'
    $code['ModelStore.cs']=[regex]::Replace((Get-Code 'ModelStore.cs'),'(?m)^(\s*internal static (?:readonly )?string ManagedVoiceRoot\s*=>?)[^;]*;',('$1@"'+$Models.Replace('$','$$')+'";'))
    if($code['ModelStore.cs'] -notmatch [regex]::Escape($Models)){throw 'Update the trial: model folder'}
    $f='FeatureTrial.cs';$code[$f]=(Get-Code $f).Replace('case "bar":await BarPhase();break;','case "bar":await BarPhase();break; case "spoken":await SpokenPhase();break;').Replace('("bar","bar",false)}','("bar","bar",false),("spoken","spoken",false)}').Replace('limit.Elapsed<TimeSpan.FromSeconds(75)','limit.Elapsed<TimeSpan.FromSeconds(140)').Replace('total.Elapsed<TimeSpan.FromSeconds(135)','total.Elapsed<TimeSpan.FromSeconds(140)')
    Set-Stub 'Voice.cs' 'public async Task SpeakAsync(' 'await Task.CompletedTask;throw new InvalidOperationException("The trial never speaks.");'
    Set-Once 'ListeningCue.cs' 'if(token.IsCancellationRequested)return;
            using var output'.Replace("`r",'') 'if(Feature.On || token.IsCancellationRequested)return;
            using var output'
    Set-Stub 'Preferences.cs' 'bool MissingSpeech()' 'return false;'
    # One imitation Chrome window is in front. Keys go to it and to nothing else.
    foreach($file in 'Desktop.cs','Popup.cs','Operator.cs'){Set-Once $file '[DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();' 'static IntPtr GetForegroundWindow()=>FakeWindow.Handle;'}
    Set-Once 'Actions.cs' '[DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();' 'private static IntPtr GetForegroundWindow()=>FakeWindow.Handle;'
    Set-Once 'Desktop.cs' '[DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] inputs,int size);' 'static uint SendInput(uint count,Input[] inputs,int size){if(inputs.Any(x=>x.Type!=1))Feature.Act("mouse");else FakeWindow.Keys(inputs.Select(x=>((int)x.Vk,x.KeyFlags)));return count;}'
    Set-Once 'Desktop.cs' '[DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);' 'static short GetAsyncKeyState(int key)=>0;'
    # A private desktop has no readable mouse. This one rests in the corner.
    Set-Once 'Desktop.cs' '[DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);' 'static bool GetCursorPos(out Point p){p=new(5,5);return true;}'
    Set-Stub 'Desktop.cs' 'public static IntPtr RequestedTarget(string q,IntPtr fallback)' 'return fallback;'
    Set-Stub 'Presence.cs' 'internal static Activity Measure()' 'return new(Feature.Input,new Point(5,5),FakeWindow.Handle);'
    Set-Once 'QuietInput.cs' 'internal static bool InputHeld()=>' 'internal static bool InputHeld()=>!Feature.On && '
    # A private desktop has no picture to compare just before the click.
    # Whether another app plays sound is set by the test, not by what this PC happens to play.
    if(Test-Path "$work/VoiceTrust.cs"){Set-Once 'VoiceTrust.cs' 'static bool SoundWithin(float[] audio,int late=0)=>' 'static bool SoundWithin(float[] audio,int late=0)=>WavMic.Behind>0?true:!Feature.On && '}
    # An older version has no step log and no delayed actions. It is only compared with another voice in the room.
    if(!(Test-Path "$work/StepLog.cs")){
        $t=[IO.File]::ReadAllText("$work/SpokenRun.cs");$from=$t.IndexOf('    // The first recording is "Open Notepad."');$to=$t.IndexOf('    // Waits, and puts away any question')
        $t=$t.Remove($from,$to-$from) -replace 'await (StartCases|Leads|Delayed)\(\);',''
        [IO.File]::WriteAllText("$work/SpokenRun.cs",$t)
    }
    # Every time the microphone starts over, and every packet that took long to read.
    if((Get-Content "$work/Live.cs" -Raw).Contains('Flow(phrase,"microphone reconnecting "+ex.GetType().Name);')){Set-Once 'Live.cs' 'Flow(phrase,"microphone reconnecting "+ex.GetType().Name);' 'WavMic.Trouble("microphone starts over: "+ex.Message);Flow(phrase,"microphone reconnecting "+ex.GetType().Name);'}
    $new=(Get-Content "$work/Streaming.cs" -Raw).Contains('feed.Push(pcm);')
    $push=$(if($new){'feed.Push(pcm);'}else{'feed.Push(chunk.pcm);'});$count=$(if($new){'queue.Waiting'}else{'queue.Reader.Count'})
    Set-Once 'Streaming.cs' $push ('{long t0=Environment.TickCount64;'+$push+'t0=Environment.TickCount64-t0;if(t0>400)WavMic.Trouble($"reading took {t0} ms, {'+$count+'} packets wait");}')
    # What it learned about how loud the person is.
    if(Test-Path "$work/HeardOnce.cs"){
        $learnLine=[regex]::Match((Get-Content "$work/HeardOnce.cs" -Raw),'level\.Understood\(samples[^;\r\n]*\);').Value
        if($learnLine){Set-Once 'HeardOnce.cs' $learnLine ($learnLine+'WavMic.Learned($"{level.Loudness(samples):0.00000} usual {level.Usual:0.00000} sure {level.Sure}");')}
    }
    # Whether Windows has the microphone turned down is what the recording says, and not this PC's own microphone.
    if((Get-Content "$work/Live.cs" -Raw).Contains('MicrophoneNow().Level<LowLevel')){
        Set-Once 'Live.cs' 'MicrophoneNow().Level<LowLevel' 'WavMic.Gain<.5f'
        Set-Once 'LowMicrophone.cs' 'MicrophoneNow() is {Level:>=ClearLevel}' 'WavMic.Gain>=.8f'
    }
    # What GODVIEW took as a request, in its own words.
    Set-Once 'Popup.cs' 'TraceStep(fromMic?"speech dispatched":"request");' 'if(fromMic)WavMic.Took(text??"");TraceStep(fromMic?"speech dispatched":"request");if(fromMic && WavMic.WordsOnly){EndTurn();State(1,"Listening");return;}'
    Set-Stub 'PageLinks.cs' 'int[] DispatchPixels()' 'return [0];'
    Set-Stub 'PageLinks.cs' 'internal static PageRequest? MatchPageTitle(nint h,string title,CancellationToken ct)' 'return null;'
    # Planning and effects.
    Set-Stub 'Operator.cs' 'public static async Task<Proposal> Next(' 'Feature.Act("plan");return await Feature.Next(token);'
    Set-Stub 'Desktop.cs' 'public static bool Automatic(' 'return true;'
    Set-Stub 'Desktop.cs' 'public static string Describe(IntPtr hwnd' 'return Feature.Describe(action,value);'
    Set-Stub 'Desktop.cs' 'public static void Execute(IntPtr hwnd' 'token.ThrowIfCancellationRequested();checkInput?.Invoke(false);Feature.Act(action+":"+value);return;'
    Set-Stub 'Desktop.cs' 'internal static string? LinkDestination(IntPtr h,string value)' 'return Feature.Link;'
    Set-Stub 'Intent.cs' 'public string Launch(string utterance="")' 'if(!Apps.TakeEarly(Value))Feature.Act("open:"+Value);return "Opening.";'
    Set-Stub 'Apps.cs' 'static void Launch(string exactName)' 'Feature.Act("open:"+exactName);return;'
    Set-Stub 'EarlyLaunchTurn.cs' 'internal static bool ReturnTo(IntPtr h)' 'Feature.Act("return");return true;'
    Set-Stub 'Actions.cs' 'private static void Open(string path)' 'Feature.Act("path:"+path);return;'
    Set-Stub 'WorkDisplay.cs' 'internal static async Task<string> PositionLaunch(' 'await Task.CompletedTask;return "";'
    # The speakers, screen brightness, Wi-Fi and Bluetooth of this PC are never touched.
    Set-Stub 'Actions.cs' 'private static void WithEndpoint(Action<IEndpoint> use)' 'Feature.Act("sound");return;'
    Set-Stub 'WindowsHardware.cs' 'public async Task<bool> SetRadio(bool wifi,bool on)' 'await Task.CompletedTask;Feature.Act("radio");return true;'
    Set-Once 'WindowsHardware.cs' '[DllImport("dxva2.dll",SetLastError=true)] static extern bool SetMonitorBrightness(IntPtr monitor,uint value);' 'static bool SetMonitorBrightness(IntPtr monitor,uint value){Feature.Act("brightness");return true;}'
    Set-Stub 'Scroll.cs' 'internal static string NavigateScroll(' 'token.ThrowIfCancellationRequested();Feature.Act(value);return "Scrolled.";'
    # Places on a page: nothing is read and nothing moves.
    if(Test-Path "$work/ScrollPlaceWindow.cs"){
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static bool OwnPlacesIn(nint h)' 'return false;'
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static bool WritingIn(nint h)' 'return false;'
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static string? PlaceEdge(' 'token.ThrowIfCancellationRequested();Feature.Act("scroll "+wish.To);return "At the top.";'
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static async Task<PlaceView?> ReadPlaces(' 'await Task.CompletedTask;return null;'
    }
    Set-Stub 'DirectInput.cs' 'internal static bool InsertFocused(' 'ct.ThrowIfCancellationRequested();Feature.Act("type:"+text);return true;'
    Set-Stub 'Brain.cs' 'async Task<string> Generate(' 'await Task.CompletedTask;token.ThrowIfCancellationRequested();Feature.Act(route?"ask-ai-route":planner!=null?"ask-ai-planner":"ask-ai-chat");return route?Feature.Route:planner!=null?"{}":"Answer.";'
    Set-Once 'Brain.cs' 'public Task Prepare()=>' 'public Task Prepare()=>Feature.On?Task.CompletedTask:'
    foreach($file in Get-ChildItem $work -File -Filter '*.cs'){
        $s=Get-Code $file.Name
        if($file.Name -notin 'FeatureTrial.cs','BarTrial.cs','SpokenRun.cs','FakeWindow.cs'){
            $s=$s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")')
            $s=[regex]::Replace($s,'(?<![\w.])(?:System\.Diagnostics\.)?Process\.Start\(','Feature.NoStart(')
            $s=$s.Replace("var source=capture=new WaveInEvent{","var source=capture=Feature.NoDevice<WaveInEvent>()??new WaveInEvent{").Replace("using var mic=new WaveInEvent{","using var mic=new WavMic{").Replace("new WaveOutEvent {","Feature.NoDevice<WaveOutEvent>()??new WaveOutEvent {")
        }
        [IO.File]::WriteAllText($file.FullName,$s)
    }
    Push-Location $work
    try{
        $build=dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o app
        if($LASTEXITCODE){$build | Select-String 'error' | Select-Object -First 20 | Out-Host;throw 'Build failed'}
        # The program had another name before.
        if(!(Test-Path app/Godview.exe)){Copy-Item app/DrewOrbit.exe app/Godview.exe}
        Copy-Item app/Godview.exe app/chrome.exe   # GODVIEW knows a browser by its program name.
        $log=@()
        powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot/MakeSpeech.ps1" -Lines "$PSScriptRoot/$Set.txt" -Out (Join-Path $work 'speech')
        if($LASTEXITCODE){throw 'No speech was made'}
        # A voice in the background, like a video that plays in the room.
        if($Behind){powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot/MakeSpeech.ps1" -Lines "$PSScriptRoot/video.txt" -Out (Join-Path $work 'video');if($LASTEXITCODE){throw 'No speech was made'}}
        $list=@(Get-Content "$PSScriptRoot/$Set.txt" -Encoding utf8 | Where-Object {$_ -and $_[0] -ne '#'})
        Copy-Item "$PSScriptRoot/$Set.txt" lines.txt
        Set-Content settings.txt "$Gain $Noise $Behind $([int]$Learn.IsPresent) $([int]$WordsOnly.IsPresent)" -NoNewline
        $step=$(if($Behind){8}else{14});$parts=for($i=0;$i -lt $list.Count;$i+=$step){"$i"}
        foreach($group in $parts){
            Set-Content only.txt 'spoken' -NoNewline;Set-Content from.txt $group -NoNewline
            $before=@(Get-ChildItem -Directory run-*).FullName
            powershell.exe -NoProfile -File ./PrivateDesktop.ps1 | Out-Null
            $run=Get-ChildItem -Directory run-* | Where-Object FullName -notin $before
            $part=@(Get-Content "$run/verification.txt" -Encoding utf8)
            $log+=$part;$part | Write-Output
            if($Trace -and (Test-Path "$run/trace.txt")){Get-Content "$run/trace.txt" -Encoding utf8}
            if($part[-1] -ne 'END OF FEATURE TRIAL'){throw "Run incomplete: $group"}
        }
        if($Trace){Get-ChildItem run-*/*/*.png | Copy-Item -Destination (New-Item -ItemType Directory -Force (Join-Path $project "artifacts/pictures"))}
        $failed=@($log -match '^FAIL').Count
        "Passed $(@($log -match '^PASS').Count), failed $failed"
        if($failed){exit 1}
    }finally{Pop-Location}
}finally{
    # Only this run's own temporary copy.
    if($work -like "$project*artifacts*spoken-*"){Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue}
}
