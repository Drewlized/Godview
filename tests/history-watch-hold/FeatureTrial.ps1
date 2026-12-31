#Requires -Version 7
# Drives task history, screen watches and hold to talk through the real Popup, its real
# startup and its real window procedure, on a private desktop with a temporary profile.
# No microphone, speaker, screen capture, model, program, tray icon or shortcut is used:
# those calls are replaced by recorders. Windows encryption and window affinity are real.
param([ValidateSet('All','history','watch','hold','early','bar')][string]$Only='All',[string]$Source,[switch]$Trace,[switch]$Parts)
$ErrorActionPreference='Stop'
$project=(Resolve-Path "$PSScriptRoot/../..").Path
if(!$Source){$Source=Join-Path $project 'src'}
$work=Join-Path $project ('artifacts/feature-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $work | Out-Null
Get-ChildItem -LiteralPath $Source -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/../PrivateDesktop.ps1","$PSScriptRoot/FeatureTrial.cs","$PSScriptRoot/BarTrial.cs" $work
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
    Set-Once 'Popup.cs' '    if(args.Contains("--virtual-pointer-target"))' '    if(args.Contains("--phase")){StartPhase();return;} if(args.Contains("--verify-typed-paint")){try{Feature.Control();}catch(Exception e){File.WriteAllText("trace.txt","controller: "+e);}return;}
    if(args.Contains("--virtual-pointer-target"))'
    $s=Get-Code 'Popup.cs'
    # The trial has no speech models to load after the start.
    # The tray icon comes at once, because the trial looks at it.
    $s=[regex]::Replace($s,'(clock\.Start\(\);)(?<tray>\r?\n\s+_=Dispatcher\.BeginInvoke\(DispatcherPriority\.ContextIdle,MakeTray\);)?\r?\n(?:\s+PrepareMenuLight\(\);\r?\n)?\s+GetReadyToHear\(\);(?:RehearseSoon\(\);)?(?:\r?\n\s+PlayOpeningSoon\(\);)?(?:\r?\n\s+ReportStart\(\);)?',{param($m) $m.Groups['tray'].Success ? 'MakeTray();clock.Start();' : 'clock.Start();'})
    $end=[regex]::Matches($s,'clock\.Start\(\);(\r?\n    \}\r?\n    async Task Prepare\(\))')
    if($end.Count -ne 1){throw 'Update the trial: end of startup'}
    $code['Popup.cs']=$s.Insert($end[0].Groups[1].Index,'await RunPhase();')
    # Shortcuts, tray, notifications and the talk key.
    Set-Once 'Popup.cs' '[DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint code);' 'static bool RegisterHotKey(IntPtr h,int id,uint mods,uint code)=>Feature.Register(id,mods,code);'
    Set-Once 'Popup.cs' '[DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);' 'static bool UnregisterHotKey(IntPtr h,int id)=>Feature.Unregister(id);'
    Set-Once 'StartOrder.cs' 'Icon=ownIcon?.Value??System.Drawing.SystemIcons.Application,Text=Edition.Name' 'Icon=ownIcon?.Value??System.Drawing.SystemIcons.Application,Text="Godview"'
    Set-Once 'StartOrder.cs' 'made.Visible=true;' 'made.Visible=false;'
    Set-Once 'HoldToTalkTurn.cs' '[DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);' 'static short GetAsyncKeyState(int key)=>Feature.Key(key);'
    Set-Once 'CallTurn.cs' 'tray?.ShowBalloonTip(6000,"Godview",message.Length>240?message[..240]+"…":message,Forms.ToolTipIcon.Info)' 'Feature.Balloon(message)'
    # Watch: the reader is supplied by the trial, and waiting runs a hundred times faster.
    Set-Once 'ScreenWatchTurn.cs' 'Desktop.WordsVisible(label,limit.Token)' 'Feature.Read(label,limit.Token)'
    Set-Once 'ScreenWatchTurn.cs' 'await Task.Delay(wait,token)' 'await Feature.Wait(wait,token)'
    $code['ScreenWatchTurn.cs']=(Get-Code 'ScreenWatchTurn.cs').Replace('DateTimeOffset.UtcNow','Feature.Clock')
    # Voice: packets, speech detection and recognition are synthetic. Capture control flow is the shipped code.
    Set-Once 'Voice.cs' 'using var mic = new WaveInEvent {' 'using var mic = new FakeMic {'
    Set-Once 'Voice.cs' 'string model=AssetPath("ggml-silero-v6.2.0.bin");' 'if(Feature.On)return;string model=AssetPath("ggml-silero-v6.2.0.bin");'
    Set-Once 'Voice.cs' 'detector.DetectSpeech(samples.AsSpan(start, count - start))' 'Feature.Speech(samples.AsSpan(start, count - start))'
    Set-Once 'Voice.cs' 'detector.Dispose(); vad.Dispose();' 'detector?.Dispose(); vad?.Dispose();'
    Set-Stub 'Voice.cs' 'internal async Task<string> Decode(float[] data, CancellationToken ct)' 'return await Feature.Decode(data,ct);'
    Set-Stub 'Voice.cs' 'public async Task SpeakAsync(' 'await Task.CompletedTask;throw new InvalidOperationException("The trial never speaks.");'
    Set-Once 'ListeningCue.cs' 'if(token.IsCancellationRequested)return;
            using var output'.Replace("`r",'') 'if(Feature.On || token.IsCancellationRequested)return;
            using var output'
    Set-Stub 'Preferences.cs' 'bool MissingSpeech()' 'return false;'
    # One ordinary window, and input owned by the trial.
    Set-Stub 'Desktop.cs' 'public static IntPtr Target(IntPtr previous)' 'return 4242;'
    if(Test-Path "$work/WindowInMind.cs"){Set-Stub 'WindowInMind.cs' 'internal static nint TargetOrSeen(nint before)' 'return 4242;'}
    Set-Stub 'Desktop.cs' 'public static string Name(IntPtr hwnd)' 'return Feature.Title;'
    Set-Stub 'Desktop.cs' 'public static bool Viewable(IntPtr h)' 'return true;'
    Set-Stub 'Desktop.cs' 'public static IntPtr RequestedTarget(string q,IntPtr fallback)' 'return fallback;'
    Set-Stub 'BrowserOps.cs' 'internal static bool Browser(IntPtr h)' 'return true;'
    Set-Stub 'YouTube.cs' 'internal static bool VideoWindow(IntPtr h)' 'return false;'
    Set-Stub 'Presence.cs' 'internal static Activity Measure()' 'return new(Feature.Input,new Point(5,5),4242);'
    Set-Once 'QuietInput.cs' 'internal static bool InputHeld()=>' 'internal static bool InputHeld()=>!Feature.On && '
    Set-Stub 'PageLinks.cs' 'internal static PageRequest? MatchPageTitle(nint h,string title,CancellationToken ct)' 'return null;'
    # Planning and effects.
    Set-Stub 'Operator.cs' 'public static async Task<Proposal> Next(' 'return await Feature.Next(token);'
    # The second look at a step reads the real window. It has its own tests.
    Set-Stub 'SecondCheckTurn.cs' 'SecondLook(string goal,IntPtr window,' 'await Task.CompletedTask;return (null,false);'
    # Requests in several parts have their own test. -Parts keeps them, and adds the checks where both meet.
    if(!$Parts){Set-Stub 'SeveralTurn.cs' 'async Task<string?> SplitRequest(' 'await Task.CompletedTask;return null;'}
    Set-Stub 'Desktop.cs' 'public static bool Automatic(' 'return true;'
    Set-Stub 'Desktop.cs' 'public static string Describe(IntPtr hwnd' 'return Feature.Describe(action,value);'
    Set-Stub 'Desktop.cs' 'public static void Execute(IntPtr hwnd' 'token.ThrowIfCancellationRequested();checkInput?.Invoke(false);Feature.Act(action+":"+value);return;'
    Set-Stub 'Desktop.cs' 'internal static string? LinkDestination(IntPtr h,string value)' 'return Feature.Link;'
    Set-Stub 'Intent.cs' 'public string Launch(string utterance="")' 'if(!Apps.TakeEarly(Value))Feature.Act("open:"+Value);return "Opening.";'
    Set-Stub 'Apps.cs' 'static void Launch(string exactName)' 'Feature.Act("open:"+exactName);return;'
    Set-Stub 'EarlyLaunchTurn.cs' 'internal static bool ReturnTo(IntPtr h)' 'Feature.Act("return");return true;'
    Set-Stub 'Actions.cs' 'private static void Open(string path)' 'Feature.Act("path:"+path);return;'
    Set-Stub 'WorkDisplay.cs' 'internal static async Task<string> PositionLaunch(' 'await Task.CompletedTask;return "";'
    Set-Stub 'Scroll.cs' 'internal static string NavigateScroll(' 'token.ThrowIfCancellationRequested();Feature.Act(value);return "Scrolled.";'
    # Places on a page: nothing is read and nothing moves.
    if(Test-Path "$work/ScrollPlaceWindow.cs"){
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static bool OwnPlacesIn(nint h)' 'return false;'
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static bool WritingIn(nint h)' 'return false;'
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static string? PlaceEdge(' 'token.ThrowIfCancellationRequested();Feature.Act("scroll "+wish.To);return "At the top.";'
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static async Task<PlaceView?> ReadPlaces(' 'await Task.CompletedTask;return null;'
    }
    Set-Stub 'DirectInput.cs' 'internal static bool InsertFocused(' 'ct.ThrowIfCancellationRequested();Feature.Act("type:"+text);return true;'
    Set-Stub 'WindowControl.cs' 'async Task<string> RunWindowGoal(' 'await Task.CompletedTask;Feature.Act("window:"+request.Kind);return "Done.";'
    Set-Stub 'Brain.cs' 'async Task<string> Generate(' 'await Task.CompletedTask;token.ThrowIfCancellationRequested();return route?Feature.Route:planner!=null?"{}":"Answer.";'
    Set-Once 'Brain.cs' 'public Task Prepare()=>' 'public Task Prepare()=>Feature.On?Task.CompletedTask:'
    foreach($file in Get-ChildItem $work -File -Filter '*.cs'){
        $s=Get-Code $file.Name
        if($file.Name -notin 'FeatureTrial.cs','BarTrial.cs'){
            $s=$s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")')
            $s=[regex]::Replace($s,'(?<![\w.])(?:System\.Diagnostics\.)?Process\.Start\(','Feature.NoStart(')
            $s=$s.Replace("var source=capture=new WaveInEvent{","var source=capture=Feature.NoDevice<WaveInEvent>()??new WaveInEvent{").Replace("using var mic=new WaveInEvent{","using var mic=new FakeMic{").Replace("new WaveOutEvent {","Feature.NoDevice<WaveOutEvent>()??new WaveOutEvent {")
        }
        [IO.File]::WriteAllText($file.FullName,$s)
    }
    Push-Location $work
    try{
        $build=dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o app
        if($LASTEXITCODE){$build | Select-String 'error' | Select-Object -First 20 | Out-Host;throw 'Build failed'}
        $log=@()
        foreach($group in $(if($Parts){'history'}elseif($Only -eq 'All'){'history','watch','hold','early','bar'}else{$Only})){
            Set-Content only.txt $(if($Parts){'history-parts'}else{$group}) -NoNewline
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
    if($work -like "$project*artifacts*feature-*"){Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue}
}
