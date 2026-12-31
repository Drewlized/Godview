#Requires -Version 7
# Drives spoken requests through the shipped delivery, parsing and dispatch code on a
# private desktop. Text only: no microphone, no model, no process, no input is used.
param(
    [ValidateSet('Development','Heldout','All')][string]$Set='Development',
    [string]$Phrases="$PSScriptRoot/phrases.tsv",
    [string]$Source,       # another revision's src folder, to compare before and after
    [int]$MaxWrong=-1,     # fail when more wrong actions than this are seen
    [int]$MinPass=-1,
    [string]$Flow,         # a C# file with its own Flow() to run in place of the phrase list
    [string]$World,        # a script that changes the imitation PC further, after the replacements below
    [switch]$Trace
)
$ErrorActionPreference='Stop'
$project=(Resolve-Path "$PSScriptRoot/../..").Path
if(!$Source){$Source=Join-Path $project 'src'}
$work=Join-Path $project ('artifacts/spoken-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $work | Out-Null
Get-ChildItem -LiteralPath $Source -File | Copy-Item -Destination $work
Copy-Item "$PSScriptRoot/../PrivateDesktop.ps1","$PSScriptRoot/Harness.cs" $work
# Hundreds of conversations take a slow PC longer than the usual two and a half minutes.
if($Flow){(Get-Content "$work/PrivateDesktop.ps1" -Raw).Replace('150000','900000') | Set-Content "$work/PrivateDesktop.ps1"}
Get-Content -LiteralPath $Phrases | Where-Object {
    if($_ -match '^#' -or !$_){return $false}
    $held=[int]($_ -split "`t")[0] % 3 -eq 0
    $Set -eq 'All' -or ($Set -eq 'Heldout') -eq $held
} | Set-Content -LiteralPath "$work/phrases.tsv" -Encoding utf8

$code=@{}
function Get-Code($file){if(!$code.ContainsKey($file)){$code[$file]=[IO.File]::ReadAllText("$work/$file")};$code[$file]}
# Every replacement must match exactly once, so a renamed method fails loudly instead of running for real.
function Set-Once($file,$old,$new){
    $s=Get-Code $file;$at=$s.IndexOf($old,[StringComparison]::Ordinal)
    if($at -lt 0 -or $s.IndexOf($old,$at+1,[StringComparison]::Ordinal) -ge 0){throw "Update the probe: '$old' in $file"}
    $code[$file]=$s.Substring(0,$at)+$new+$s.Substring($at+$old.Length)
}
function Set-Stub($file,$signature,$body){
    $s=Get-Code $file;$at=$s.IndexOf($signature,[StringComparison]::Ordinal)
    if($at -lt 0 -or $s.IndexOf($signature,$at+1,[StringComparison]::Ordinal) -ge 0){throw "Update the probe: '$signature' in $file"}
    $open=$s.IndexOf('{',$at+$signature.Length)
    if($s.Substring($at,$open-$at) -match '=>|;'){throw "Not a block body: $signature"}
    $code[$file]=$s.Substring(0,$open+1)+' if(SpokenProbe.Window!=0){'+$body+'} '+$s.Substring($open+1)
}
if($Flow){Copy-Item -LiteralPath $Flow "$work/Flow.cs"}
try{
    Set-Once 'Popup.cs' 'await TypedPaint();' $($Flow ? 'await Flow();' : 'await SpokenIntent();')
    # Radios, screens, players, sound and Settings pages. Revisions from before these requests have none.
    if(Test-Path "$work/WindowsHardware.cs"){
        Copy-Item "$PSScriptRoot/WindowsStub.cs" $work
        Set-Once 'WindowsTurn.cs' 'IWindowsHardware windows=new WindowsHardware();' 'IWindowsHardware windows=new SpokenWindows();'
    }
    # File search reads and opens nothing real.
    if(Test-Path "$work/FileFinder.cs"){
        Copy-Item "$PSScriptRoot/FilesStub.cs" $work
        Set-Once 'FilesTurn.cs' 'IFiles files=new PcFiles();' 'IFiles files=new SpokenFiles();'
    }
    # No key is sent.
    if(Test-Path "$work/KeyRequest.cs"){
        Set-Stub 'KeyRequest.cs' 'internal static KeyTarget ReadKeyTarget(nint h)' 'return new(h,1,"Chrome","1",true,false,false,false,"");'
        Set-Stub 'KeyRequest.cs' 'internal static string PressKey(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act("key:"+key.Said,"Pressed.");'
    }
    if((Get-Code 'Actions.cs').Contains('internal static int Current()')){Set-Stub 'Actions.cs' 'internal static int Current()' 'return 50;'}
    if(Test-Path "$work/CloseRequest.cs"){Set-Stub 'CloseRequest.cs' 'internal static FoundWindow? FrontToClose(nint h)' 'return null;'}
    # History and watch phrases are skipped in this field mode. Let them compete for every request here.
    if((Get-Code 'Popup.cs').Contains('HistoryTurn(ref q)')){
        Set-Once 'Popup.cs' '!fieldMode && !conversationOnly && request!=1 && HistoryTurn' '!conversationOnly && request!=1 && HistoryTurn'
        Set-Once 'Popup.cs' '!fieldMode && !conversationOnly && !discussingName && request!=1 && WatchTurn' '!conversationOnly && !discussingName && request!=1 && WatchTurn'
    }
    # Waiting requests are skipped in this field mode too.
    if(Test-Path "$work/DelayTurn.cs"){
        Set-Once 'Popup.cs' '!fieldMode && !conversationOnly && !discussingName && request!=1 && await DelayTurn' '!conversationOnly && !discussingName && request!=1 && await DelayTurn'
    }
    # Several requests in one sentence are skipped in this field mode too. What a part opened is in front at once.
    if(Test-Path "$work/SeveralTurn.cs"){
        # Every way in that a trial skips, whatever stands before it in the line.
        $s=Get-Code 'Popup.cs';$gate='!check && !fieldMode && !conversationOnly && request==0 && !AssistantAddress.Discussion(q) &&'
        $lines=$s -split "`n";$hits=@(0..($lines.Count-1) | Where-Object {$lines[$_].Contains($gate) -and $lines[$_] -match '!across && !presses' -and $lines[$_] -match '^\s*if\('})
        if($hits.Count -ne 1){throw "Update the probe: several requests in Popup.cs"}
        $lines[$hits[0]]=$lines[$hits[0]].Replace('!check && !fieldMode && ','!check && ');$code['Popup.cs']=$lines -join "`n"
        if((Get-Code 'Popup.cs').Contains('request==0 && !mine && !across && !check && !fieldMode && ')){Set-Once 'Popup.cs' 'request==0 && !mine && !across && !check && !fieldMode && ' 'request==0 && !mine && !across && !check && '}
        Set-Stub 'SeveralTurn.cs' 'internal static bool ShowsOpened(nint h,SentencePart opened,(nint Window,string Title) before)' 'return true;'
        Set-Once 'SteeringWindow.cs' 'internal static IntPtr Front()=>' 'internal static IntPtr Front()=>SpokenProbe.Window!=0?SpokenProbe.Window:'
    }
    # A sentence in parts, everyday words, and the pause in which the bar draws, are skipped in this field mode too.
    foreach($part in @('!mine && !presses && !check','&& !fieldMode'),@('request==0 && !mine && !check',' && !fieldMode'),@('if(!check',' && !fieldMode){State(2,"Thinking");await Dispatcher.Yield'),@('if(!check',' && !fieldMode){await Dispatcher.Yield')){
        $skipped=$part[0]+' '+$part[1].Trim()
        if((Get-Code 'Popup.cs').Contains($skipped)){Set-Once 'Popup.cs' $skipped $skipped.Replace(' && !fieldMode','')}
    }
    # The pointer can't be read on a private desktop, so nothing would ever count as the PC being free.
    if(Test-Path "$work/DelayTurn.cs"){Set-Once 'DelayTurn.cs' 'unchecked((uint)Environment.TickCount-Desktop.Measure().At)>=1000' '(SpokenProbe.Window!=0 || unchecked((uint)Environment.TickCount-Desktop.Measure().At)>=1000)'}
    # Both readings of a spoken sentence agree, as when the recorder heard it well.
    if((Get-Code 'Live.cs').Contains('string streaming=words,decoded="";')){Set-Once 'Live.cs' 'string streaming=words,decoded="";' 'string streaming=words,decoded=SpokenProbe.Window!=0?words:"";'}
    if((Get-Code 'Popup.cs').Contains('PaceTurn(q)')){Set-Once 'Popup.cs' '!fieldMode && !conversationOnly && !discussingName && request!=1 && PaceTurn' '!conversationOnly && !discussingName && request!=1 && PaceTurn'}
    # No other app plays sound here.
    if(Test-Path "$work/VoiceTrust.cs"){
        Set-Once 'VoiceTrust.cs' 'static bool SoundWithin(float[] audio,int late=0)=>' "static bool SoundWithin(float[] audio,int late=0)=>SpokenProbe.Window!=0?SpokenProbe.Sound:"
    }
    # Spotify, Notepad and Word are open on the imitation PC.
    if(Test-Path "$work/NamedWindows.cs"){
        Set-Stub 'NamedWindows.cs' 'internal static (FoundWindow? Window,string? Missing)? FindNamed(NamedWindow request)' 'return request.App.ToLowerInvariant() is "spotify" or "notepad" or "word"?(new FoundWindow(7,1,"x",request.App.ToLowerInvariant(),1,false),null):null;'
        Set-Stub 'NamedWindows.cs' 'internal static WindowOutcome ApplyNamed(' 'ct.ThrowIfCancellationRequested();return new(SpokenProbe.Act("window:"+request.Kind+":"+w.Name,"Done with "+w.Name+"."));'
    }
    # One ordinary browser window, with no page, pointer or video.
    Set-Stub 'Desktop.cs' 'public static IntPtr Target(IntPtr previous)' 'return SpokenProbe.Window;'
    if(Test-Path "$work/WindowInMind.cs"){Set-Stub 'WindowInMind.cs' 'internal static nint TargetOrSeen(nint before)' 'return SpokenProbe.Window;'}
    Set-Stub 'Desktop.cs' 'public static string Name(IntPtr hwnd)' 'return SpokenProbe.Browsing?"Example Domain - Google Chrome":"Notes - Notepad";'
    Set-Stub 'Desktop.cs' 'public static bool Viewable(IntPtr h)' 'return true;'
    Set-Stub 'Desktop.cs' 'public static IntPtr RequestedTarget(string q,IntPtr fallback)' 'return fallback;'
    Set-Stub 'BrowserOps.cs' 'internal static bool Browser(IntPtr h)' 'return SpokenProbe.Browsing;'
    Set-Stub 'OrdinalTabs.cs' 'internal static IntPtr BrowserTarget(IntPtr old)' 'return old;'
    Set-Stub 'YouTube.cs' 'internal static bool VideoWindow(IntPtr h)' 'return false;'
    Set-Stub 'PageLinks.cs' 'internal static PageRequest? MatchPageTitle(nint h,string title,CancellationToken ct)' 'return null;'
    Set-Stub 'PageLinks.cs' 'internal static bool PageAnchor(nint h,Pointing point,CancellationToken ct)' 'return false;'
    Set-Once 'WorkDisplay.cs' 'BrowserFrames()=>Windows()' 'BrowserFrames()=>SpokenProbe.Window!=0?[]:Windows()'
    Set-Stub 'WorkDisplay.cs' 'internal static async Task<string> PositionLaunch(' 'await Task.CompletedTask;return "";'
    # Let a second utterance arrive while the first request waits at its first checkpoint.
    Set-Once 'Live.cs' 'async Task TaskCheckpoint(CancellationToken ct){' 'async Task TaskCheckpoint(CancellationToken ct){await SpokenProbe.Hold(ct);'
    # Effects.
    $switch=(Test-Path "$work/VerticalTabs.cs") ? 'SwitchTab(IntPtr h,int index,TabWay way,CancellationToken ct' : 'ChooseTab(IntPtr h,int index,CancellationToken ct'
    Set-Stub 'OrdinalTabs.cs' "internal static string $switch,bool test=false,Action? before=null)" 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act(SpokenProbe.Tab(index),"Tab.");'
    Set-Stub 'TabFocus.cs' 'internal static string FocusNamedTab(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act("tab-named:"+goal,"Tab.");'
    Set-Stub 'TabWork.cs' 'internal static string RunTabWork(' 'ct.ThrowIfCancellationRequested();SpokenProbe.Act(task.Index==0?"tab-named:"+task.Title:SpokenProbe.Tab(task.Index));if(task.Query!=null)SpokenProbe.Act("page-search:"+task.Query);verified?.Invoke(()=>{});return "Tab.";'
    Set-Stub 'Desktop.cs' 'public static void Navigate(IntPtr h,string value,CancellationToken token)' 'token.ThrowIfCancellationRequested();SpokenProbe.Act(SpokenProbe.Nav(value));return;'
    Set-Stub 'Seen.cs' 'internal static string NavigateSeen(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act(SpokenProbe.Nav(value),"Done.");'
    Set-Stub 'Scroll.cs' 'internal static string NavigateScroll(' 'token.ThrowIfCancellationRequested();return SpokenProbe.Act(SpokenProbe.Nav(value),"Scrolled.");'
    # Places on a page: nothing is read and nothing moves.
    if(Test-Path "$work/ScrollPlaceWindow.cs"){
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static bool OwnPlacesIn(nint h)' 'return false;'
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static bool WritingIn(nint h)' 'return false;'
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static string? PlaceEdge(' 'token.ThrowIfCancellationRequested();return SpokenProbe.Act("nav:scroll "+wish.To,wish.To=="top"?"At the top.":"At the end.");'
        Set-Stub 'ScrollPlaceWindow.cs' 'internal static async Task<PlaceView?> ReadPlaces(' 'await Task.CompletedTask;return null;'
    }
    Set-Stub 'Navigation.cs' 'internal static string FollowResult(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act("page:"+goal,"Done.");'
    Set-Stub 'BrowserToolbar.cs' 'internal static string ToolbarAction(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act("page:"+verb,"Done.");'
    Set-Stub 'WebQuery.cs' 'internal static string GoogleInTab(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act("search:Google:"+text,"Searched.");'
    Set-Stub 'BrowserOps.cs' 'internal static string InPage(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act("page-search:"+text,"Searched.");'
    Set-Stub 'BrowserOps.cs' 'internal static string PickLink(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act("link:"+position,"Opened.");'
    Set-Stub 'Wiki.cs' 'internal static string SearchWiki(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act("search:Wikipedia:"+term,"Searched.");'
    Set-Stub 'PageLinks.cs' 'internal static LinkOutcome UsePage(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act("page-link:"+request.Kind+":"+request.Index+request.Title,new LinkOutcome("Opened.",null));'
    Set-Stub 'WindowActions.cs' 'internal static string CloseRequested(' 'ct.ThrowIfCancellationRequested();return SpokenProbe.Act(goal is "tab" or "browser tab"?"tab:close":"close:"+goal,"Closed.");'
    Set-Stub 'DirectInput.cs' 'internal static bool InsertFocused(' 'ct.ThrowIfCancellationRequested();SpokenProbe.Act("type:"+text);return true;'
    Set-Stub 'DirectInput.cs' 'internal static bool AccessibleClick(' 'SpokenProbe.Act("click");return true;'
    Set-Stub 'WorkDisplay.cs' 'internal static string Place(IntPtr h,string q,' 'return SpokenProbe.Act("place:"+q,"Moved.");'
    Set-Stub 'StudioTasks.cs' 'internal static string PaintWork(' 'return SpokenProbe.Act(shape==""?"app:Paint":"paint:"+shape,"Drew.");'
    Set-Stub 'StudioTasks.cs' 'internal static string Shot(' 'return SpokenProbe.Act("screenshot","Saved.");'
    Set-Stub 'FineControl.cs' 'internal static string SetSlider(' 'return SpokenProbe.Act("slider:"+label+":"+percent,"Moved.");'
    Set-Stub 'CommentDraft.cs' 'internal static string DraftComment(' 'return SpokenProbe.Act("comment:"+text,"Drafted.");'
    Set-Stub 'ExplorerRename.cs' 'async Task<string> RenameFolder(' 'await Task.CompletedTask;return SpokenProbe.Act("rename:"+name,"Renamed.");'
    if(Test-Path "$work/SystemTurn.cs"){Set-Stub 'SystemTurn.cs' 'async Task<string> RunSystem(' 'await Task.CompletedTask;token.ThrowIfCancellationRequested();return SpokenProbe.Act("system:"+job.Kind+":"+job.Action,job is {Kind:SystemJob.Do.Quiet,Action:"on"}?"Do Not Disturb is on.":"Done.");'}
    # A taskbar with four programs and three icons beside the clock. Two more are hidden until somebody opens them.
    if(Test-Path "$work/BarTurn.cs"){
        Set-Stub 'BarTurn.cs' 'internal static List<BarButton> ReadBars(BarRequest.At place)' 'return SpokenProbe.Bar(place==BarRequest.At.Tray).Select(n=>new BarButton(null!,1,new(n,"",place==BarRequest.At.Tray),new(0,0,40,40),!BarRequest.OfWindows(new(n)))).ToList();'
        Set-Stub 'BarTurn.cs' 'internal static bool HiddenOpen()' 'return SpokenProbe.HiddenOpen;'
        Set-Stub 'BarTurn.cs' 'internal static bool ShowHidden(bool show,CancellationToken token,Action ready)' 'token.ThrowIfCancellationRequested();ready();SpokenProbe.HiddenOpen=show;return true;'
        Set-Stub 'BarTurn.cs' 'internal static string PressInBar(' 'token.ThrowIfCancellationRequested();ready();return SpokenProbe.Act((b.Named.Tray?"tray:":"taskbar:")+act+":"+b.Named.Short,"Pressed.");'
    }
    if(Test-Path "$work/NotesTurn.cs"){
        $code['SystemTurn.cs']=(Get-Code 'SystemTurn.cs').Replace('return SpokenProbe.Act("system:"+','if(job.Action=="notifications"){notesAsked=Environment.TickCount64;notesJust=true;}return SpokenProbe.Act("system:"+')
        # The probe runs as a trial, and a trial leaves the notifications alone.
        Set-Once 'Popup.cs' '!fieldMode && !conversationOnly && !discussingName && request!=1 && due==null && await NotesTurn' '!conversationOnly && !discussingName && request!=1 && due==null && await NotesTurn'
        # Three made-up notifications. None of Windows' own is read, cleared or opened.
        Set-Stub 'NotesTurn.cs' 'internal static async Task<Note[]?> Read(' 'await Task.CompletedTask;var now=DateTimeOffset.UtcNow;return [new(1,"Slack","Anna","Lunch at noon?",now.AddMinutes(-9)),new(2,"Discord","Ben","come online",now.AddMinutes(-2)),new(3,"Microsoft Teams","Weekly plan","Moved to Friday",now.AddHours(-3))];'
        Set-Stub 'NotesTurn.cs' 'internal static async Task<int> Remove(' 'await Task.CompletedTask;foreach(var n in notes)SpokenProbe.Act("note:clear:"+n.App);return notes.Count;'
        Set-Stub 'NotesTurn.cs' 'internal static bool OpenNote(' 'return SpokenProbe.Act("note:open:"+note.App,true);'
    }
    Set-Stub 'WindowControl.cs' 'async Task<string> RunWindowGoal(' 'await Task.CompletedTask;return SpokenProbe.Act("window:"+request.Kind,"Done.");'
    Set-Stub 'CopyText.cs' 'internal static string Commit(string text,string message)' 'return SpokenProbe.Act("copy:"+text,message);'
    Set-Stub 'Playback.cs' 'async Task<string> Playback(' 'await TaskCheckpoint(token);return SpokenProbe.Act(SpokenProbe.Video(goal),"Playing.");'
    Set-Stub 'Intent.cs' 'public string Launch(string utterance="")' 'return SpokenProbe.Act(SpokenProbe.Launched(this),"Opening.");'
    Set-Stub 'Apps.cs' 'public static void Open(string exactName)' 'SpokenProbe.Act("app:"+exactName);return;'
    if(Test-Path "$work/QuickDoTurn.cs"){
        # Nothing opens, no list is written and Windows keeps its colors.
        Set-Stub 'QuickDoTurn.cs' 'internal static void OpenPage(string url)' 'SpokenProbe.Act("web:"+url);return;'
        Set-Stub 'PcFacts.cs' 'internal static void Open(string tool)' 'SpokenProbe.Act("app:"+tool);return;'
        Set-Stub 'HalfWindow.cs' 'internal static string HalfWindow(nint h,bool left,CancellationToken ct)' 'return SpokenProbe.Act("window:"+(left?"left":"right")+" half","Done.");'
        Set-Stub 'PcFacts.cs' 'internal static void SetDark(bool dark)' 'SpokenProbe.Act("dark:"+dark);return;'
        Set-Stub 'PcFacts.cs' 'internal static string Read(string fact,nint window,CancellationToken token)' 'return "This PC: "+fact+".";'
        Set-Stub 'ListStore.cs' 'internal bool Ours(ListAsk ask)' 'return ask.Mine || ask.Kind==ListAsk.Do.Add;'
        Set-Stub 'ListStore.cs' 'internal string? Question(ListAsk ask)' 'return ask.Kind==ListAsk.Do.Clear?"Delete the list?":null;'
        Set-Stub 'ListStore.cs' 'internal string Do(ListAsk ask)' 'return SpokenProbe.Act("list:"+ask.Kind+":"+ask.Name+":"+ask.Text,"Done.");'
    }
    Set-Stub 'Actions.cs' 'private static void Open(string path)' 'SpokenProbe.Act(SpokenProbe.Opened(path));return;'
    Set-Once 'Actions.cs' 'public static void Apply(string? mode, int percent) =>' 'public static void Apply(string? mode, int percent) { if(SpokenProbe.Window!=0)SpokenProbe.Act(SpokenProbe.Volume(mode,percent)); else Unused(mode,percent); } static void Unused(string? mode, int percent) =>'
    Set-Stub 'Actions.cs' 'public static Reply Read()' 'return new("Volume.");'
    Set-Stub 'PublicLibrary.cs' 'public static async Task<Entry?> Fetch(' 'await Task.CompletedTask;return null;'
    # Reads of the screen, and everything the language model would decide or answer.
    Set-Stub 'SearchDisplays.cs' 'async Task<string> FindOnDisplays(' 'await Task.CompletedTask;return "Read.";'
    Set-Stub 'ScreenText.cs' 'async Task<string> ReadVisible(' 'await Task.CompletedTask;return "Read.";'
    Set-Stub 'HandsFree.cs' 'async Task<string> Numbers(' 'await Task.CompletedTask;return "Numbers.";'
    Set-Stub 'GuideOverlay.cs' 'async Task<string> PointGuide(' 'await Task.CompletedTask;return "Guide.";'
    Set-Stub 'VisualCards.cs' 'async Task<string> PickVisualCard(' 'await Task.CompletedTask;return SpokenProbe.Model("card:"+goal,"Card.");'
    Set-Stub 'Popup.cs' 'async Task<string> Operate(' 'await TaskCheckpoint(token);return SpokenProbe.Model("operate:"+goal,"Planned.");'
    Set-Stub 'Brain.cs' 'async Task<string> Generate(' 'await Task.CompletedTask;token.ThrowIfCancellationRequested();if(route)return SpokenProbe.Model("route:"+(prompt.Contains("Newest user utterance: ")?prompt[(prompt.LastIndexOf("Newest user utterance: ",StringComparison.Ordinal)+23)..]:"windows "+prompt),SpokenProbe.Proposal);return planner!=null?SpokenProbe.Model("plan","{}"):"Answer.";'
    if((Get-Code 'Brain.cs').Contains('public Task Prepare()=>')){Set-Once 'Brain.cs' 'public Task Prepare()=>' 'public Task Prepare()=>SpokenProbe.Window!=0?Task.CompletedTask:'}
    else{Set-Stub 'Brain.cs' 'public Task Prepare()' 'return Task.CompletedTask;'}
    if($World){. $World}
    # The real model answers the sorting question, on the same imitation PC.
    if($env:ORBIT_TEST_ENGINE){. "$PSScriptRoot/../sorting-lesson/Engine.ps1"}
    foreach($file in Get-ChildItem $work -File -Filter '*.cs'){
        $s=Get-Code $file.Name
        if($file.Name -notin 'Harness.cs','WindowsStub.cs','FilesStub.cs','Flow.cs'){
            $s=$s.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','System.IO.Path.GetFullPath("ONLY-FIXTURE")')
            $s=[regex]::Replace($s,'(?<![\w.])(?:System\.Diagnostics\.)?Process\.Start\(','SpokenProbe.NoStart(')
        }
        [IO.File]::WriteAllText($file.FullName,$s)
    }
    Push-Location $work
    try{
        $build=dotnet publish DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o app
        if($LASTEXITCODE){$build | Select-String 'error' | Select-Object -First 20 | Out-Host;throw 'Build failed'}
        powershell.exe -NoProfile -File ./PrivateDesktop.ps1 | Out-Null
        if($LASTEXITCODE){Get-Content ./run-*/verification.txt -Tail 5 | Out-Host;throw 'Private test desktop failed'}
        $log=@(Get-Content ./run-*/verification.txt)
        if($Flow){
            $log | Write-Output
            if($Trace){Get-Content ./run-*/trace.txt -ErrorAction Ignore}
            if($log[-1] -ne 'END OF FLOW' -or $log -match '^FAIL'){throw 'Flow failed'}
            return
        }
        if($log[-1] -ne 'END OF SPOKEN INTENT'){$log[-1] | Out-Host;throw 'Run incomplete'}
        $rows=$log | Select-Object -SkipLast 1
        $rows | Where-Object {$_ -notmatch '^PASS'} | Sort-Object {('WRONG','MISS','MODEL').IndexOf(($_ -split "`t")[0])} -Stable | Write-Output
        if($Trace){Get-Content ./run-*/trace.txt}
        $count=@{};foreach($name in 'PASS','WRONG','MISS','MODEL'){$count[$name]=@($rows -match "^$name`t").Count}
        "$Set · $($rows.Count) phrases · pass $($count.PASS) · wrong action $($count.WRONG) · missed $($count.MISS) · left to the model $($count.MODEL)"
        if($MaxWrong -ge 0 -and $count.WRONG -gt $MaxWrong){throw "$($count.WRONG) wrong actions, at most $MaxWrong allowed"}
        if($MinPass -ge 0 -and $count.PASS -lt $MinPass){throw "$($count.PASS) passed, at least $MinPass required"}
    }finally{Pop-Location}
}finally{
    # Only this run's own temporary copy.
    if($work -like "$project*artifacts*spoken-*"){Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue}
}
