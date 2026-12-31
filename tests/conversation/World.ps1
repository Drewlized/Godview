# Dot-sourced by SpokenIntent.ps1. Gives the imitation PC several windows, two screens and a clock,
# so a follow-up can be about a window that is not in front. World.cs holds that PC.
Copy-Item ($env:CONVERSATION_LIST ? $env:CONVERSATION_LIST : "$PSScriptRoot/conversations.txt") $work/conversations.txt
if($env:CONVERSATION_LIST -and (Select-String -Quiet "^== " $env:CONVERSATION_LIST)){Move-Item $work/conversations.txt $work/long.txt}
if(!$env:CONVERSATION_LIST){Copy-Item "$PSScriptRoot/long*.txt" $work}
if(!$env:CONVERSATION_LIST -and (Test-Path "$work/SpokenYes.cs")){Copy-Item "$PSScriptRoot/yes-and-windows.txt" $work}
if(!$env:CONVERSATION_LIST -and (Test-Path "$PSScriptRoot/fresh.txt")){Copy-Item "$PSScriptRoot/fresh.txt" $work}
if(!$env:CONVERSATION_LIST -and (Test-Path "$work/PointTurn.cs")){Copy-Item "$PSScriptRoot/pointing.txt" $work}
if(!$env:CONVERSATION_LIST -and (Test-Path "$work/ReplyChangeTurn.cs")){Copy-Item "$PSScriptRoot/answer.txt","$PSScriptRoot/talk.txt" $work}
Copy-Item "$PSScriptRoot/../plain-answers/AnswerRules.cs" $work
# The answers of the parts that are only imitated, in the words of the real ones, so the check of the answers sees them.
Set-Stub 'Actions.cs' 'public static Reply Read()' 'return new(World.Now.Sound());'
Set-Stub 'Scroll.cs' 'internal static string NavigateScroll(' 'token.ThrowIfCancellationRequested();if(World.Now.Focus!="")return "Stopped. No app window is selected.";SpokenProbe.Act(SpokenProbe.Nav(value));return value.Contains("top")||value.Contains("up")?"Scrolled up.":value.Contains("left")?"Scrolled left.":value.Contains("right")?"Scrolled right.":"Scrolled down.";'
# A second stand-in goes in front of the plain one, so it is the one that counts.
Set-Stub 'Desktop.cs' 'public static IntPtr Target(IntPtr previous)' 'return World.Now.Held(previous);'
# Which window has the front, and whose voice a sentence has, from update 7 on.
Set-Stub 'EarlyLaunchTurn.cs' 'internal static bool ReturnTo(IntPtr h)' 'return World.Now.Return(h);'
Set-Once 'HandOver.cs' 'internal static bool OwnFront()=>' 'internal static bool OwnFront()=>SpokenProbe.Window!=0?World.Now.OwnFront:'
if(Test-Path "$work/WindowInMind.cs"){
    Set-Stub 'WindowInMind.cs' 'internal static nint TargetOrSeen(nint before)' 'return World.Now.Seen(before);'
    Set-Once 'WindowInMind.cs' 'internal static bool IsGuess(nint h)=>' 'internal static bool IsGuess(nint h)=>SpokenProbe.Window!=0?h!=0 && h==World.Now.Guessed && World.Now.Focus!="":'
    Set-Stub 'SpokenYes.cs' 'SpokenYes.Voice Speaker(float[] samples)' 'return World.Who;'
}
Set-Stub 'Desktop.cs' 'public static string Name(IntPtr hwnd)' 'return World.Now.Title(hwnd);'
Set-Stub 'Desktop.cs' 'public static bool Viewable(IntPtr h)' 'return World.Now.Visible(h);'
Set-Stub 'Desktop.cs' 'public static IntPtr RequestedTarget(string q,IntPtr fallback)' 'return RequestedMonitor(q)==null?fallback:World.Now.FrontOn(World.Screen(q,fallback));'
Set-Stub 'BrowserOps.cs' 'internal static bool Browser(IntPtr h)' 'return World.Now.Browser(h);'
Set-Stub 'YouTube.cs' 'internal static bool VideoWindow(IntPtr h)' 'return World.Now.Title(h).Contains("YouTube");'
# The search field of the page: typed words stand in it until they are sent.
if((Get-Code 'CarryOn.cs').Contains('bool Just(')){
    Set-Stub 'BrowserOps.cs' 'internal static string InPage(' 'ct.ThrowIfCancellationRequested();if(submit || text==null)return SpokenProbe.Act("page-search:"+text,"Searched.");LastTyped=new(h,[1],text,Environment.TickCount64);return SpokenProbe.Act("page-type:"+text,"Typed “"+text+"” in the search field. Say “search” to send it.");'
    Set-Stub 'CarryOn.cs' 'internal static string? SendSearch(' 'if(LastTyped is not {} own1 || own1.Window!=h || Environment.TickCount64-own1.At>=120000)return null;LastTyped=null;return SpokenProbe.Act("page-send:"+own1.Text,"Searched.");'
    # A trial leaves this part out. Sending and typing a search run here, players stay out.
    $code['Popup.cs']=((Get-Code 'Popup.cs') -split "`n" | ForEach-Object {$_.Contains('CarryOnTurn(q,target') -or $_.Contains('if(typedJust && ') ? $_.Replace('!fieldMode','(!fieldMode || CarryOn.Send(q).Sends || CarryOn.TypedIn(q)!=null)') : $_}) -join "`n"
}
Set-Stub 'NamedWindows.cs' 'internal static (FoundWindow? Window,string? Missing)? FindNamed(NamedWindow request)' 'return World.Now.Find(request);'
Set-Stub 'NamedWindows.cs' 'internal static WindowOutcome ApplyNamed(' 'ct.ThrowIfCancellationRequested();return World.Now.Apply(request,w);'
Set-Stub 'WindowControl.cs' 'async Task<string> RunWindowGoal(' 'await Task.CompletedTask;return World.Now.Window(this,request,target);'
Set-Stub 'WindowActions.cs' 'internal static string CloseRequested(' 'ct.ThrowIfCancellationRequested();return World.Now.Close(target,goal);'
Set-Stub 'CloseRequest.cs' 'internal static FoundWindow? FrontToClose(nint h)' 'return World.Now.AsksToClose(h);'
Set-Stub 'WorkDisplay.cs' 'internal static string Place(IntPtr h,string q,' 'return World.Now.Move(h,World.Screen(q,h));'
Set-Stub 'WorkDisplay.cs' 'internal static async Task<string> PositionLaunch(' 'await Task.CompletedTask;return RequestedMonitor(q)==null?"":" "+World.Now.Move(World.Now.Front,World.Screen(q,World.Now.Front));'
if(Test-Path "$work/ScreenJob.cs"){
    # Jobs for windows and screens read the pretend windows, too.
    Set-Stub 'ScreenJob.cs' 'static List<(WindowFact Fact,Monitor? On)> AppWindowList(out int kept)' 'kept=0;return World.Now.Listed();'
    Set-Stub 'Desktop.cs' 'static Rectangle Bounds(IntPtr h)' 'if(World.Now.At(h) is {} pretend)return new((pretend.Screen-1)*1920+100,120,300,240);'
}
Set-Once 'Desktop.cs' 'static Monitor[] Monitors() => ' 'static Monitor[] Monitors() => SpokenProbe.Window!=0?World.Now.Monitors():'
Set-Once 'Desktop.cs' 'public static string DisplayLabel(IntPtr h)' 'internal static int RequestedNumber(string q,int at)=>SelectMonitor(q,Monitors(),Monitors()[at-1])?.Number??0; internal static bool Asks(string q)=>RequestedMonitor(q)!=null; public static string DisplayLabel(IntPtr h)'
Set-Stub 'Desktop.cs' 'public static string DisplayLabel(IntPtr h)' 'return World.Now.Label(h);'
Set-Stub 'Apps.cs' 'private static App[] Discover()' 'return [..Known,new App("Word","word","Microsoft Word"),new App("Excel","excel","Microsoft Excel")];'
Set-Stub 'Apps.cs' 'internal static bool MatchesProcess(string name,int pid)' 'return World.Now.Is(name,pid);'
# The shipped answers, because what was opened is read from them.
Set-Stub 'Intent.cs' 'public string Launch(string utterance="")' 'return SpokenProbe.Act(SpokenProbe.Launched(this),Kind is "app" or "site"?"Opening "+Value+".":"Searching "+(Kind=="youtube"?"YouTube":"Google")+" for "+Value+".");'
Set-Once 'StudioTasks.cs' '"app:Paint":"paint:"+shape,"Drew.")' '"app:Paint":"paint:"+shape,(shape==""?"Paint is":"Opened "+shape+" in Paint")+(shape==""?" open on Display 1.":" on Display 1. Saved."))'
if((Get-Code 'Desktop.cs').Contains('WindowFact? ReadWindow(')){Set-Stub 'Desktop.cs' 'internal static WindowFact? ReadWindow(' 'return World.Now.Fact(h);'}
elseif(Test-Path "$work/ConversationTurn.cs"){Set-Stub 'ConversationTurn.cs' 'internal static WindowFact? ReadWindow(' 'return World.Now.Fact(h);'}
# A pretend floating answer: every reply is up in big letters until the next request, as in the small view.
if((Get-Code 'ReplyChangeTurn.cs').Contains('bool FloatsNow=>')){
    Set-Once 'ReplyChangeTurn.cs' 'bool FloatsNow=>floating?.Visible==true;' 'bool FloatsNow=>World.Floats;'
    Set-Once 'ReplyChangeTurn.cs' 'lastFloat=null;floating?.Clear();return "";' 'World.Floats=false;SpokenProbe.Act("answer:"+change.Kind);return "";'
    Set-Stub 'ReplyChangeTurn.cs' 'string Restyle(' 'SpokenProbe.Act("answer:"+change.Kind+(change.Value==""?"":":"+change.Value));World.Floats=true;return note;'
    Set-Stub 'ReplySettings.cs' 'bool SaveReply(ReplyChoice choice)' 'return true;'
    # The probe runs as a trial, and a trial has no floating answer.
    $gate=[regex]'!fieldMode(\)\{(?:(?!!fieldMode)[\s\S]){0,900}?if\(!conversationOnly && request!=1 && (?:!NotesMeant\(q\) && )?ReplyChangeTurn\()'
    if($gate.Matches((Get-Code 'Popup.cs')).Count -ne 1){throw 'Update the probe: the floating answer in Popup.cs'}
    $code['Popup.cs']=$gate.Replace($code['Popup.cs'],'true$1')
}
if(Test-Path "$work/SeveralTurn.cs"){Set-Stub 'SeveralTurn.cs' 'internal static bool ShowsOpened(' 'return World.Now.At(h) is {} w && (opened.Kind!=PartKind.App || World.Now.Is(opened.Name,(int)h));';Set-Once 'SeveralTurn.cs' 'internal static (nint Window,string Title) FrontTitle(){var h=GetForegroundWindow();' 'internal static (nint Window,string Title) FrontTitle(){nint h=World.Now.Front;';Set-Once 'SteeringWindow.cs' 'internal static IntPtr Front()=>SpokenProbe.Window!=0?SpokenProbe.Window:' 'internal static IntPtr Front()=>SpokenProbe.Window!=0?World.Now.Front:'}
# The probe runs as a trial, and a trial does one request at a time.
if((Get-Code 'Popup.cs').Contains('!mine && !presses && !check && !fieldMode')){Set-Once 'Popup.cs' '!mine && !presses && !check && !fieldMode' '!mine && !presses && !check'}
# The clock can be moved on between turns.
foreach($file in Get-ChildItem $work -File -Filter '*.cs'){
    if($file.Name -in 'Harness.cs','WindowsStub.cs','FilesStub.cs','Flow.cs','World.cs'){continue}
    $s=Get-Code $file.Name
    if($s.Contains('Environment.TickCount64')){$code[$file.Name]=$s.Replace('System.Environment.TickCount64','World.Ticks').Replace('Environment.TickCount64','World.Ticks')}
}
$point=(Test-Path "$work/PointTurn.cs") ? "#define POINTING`n" : ""
if(Test-Path "$work/PointFiles.cs"){
    $point+="#define FILES`n"
    Set-Once 'DirectTurn.cs' 'IExplorer explorer=new ExplorerShell();' 'IExplorer explorer=new WorldExplorer();'
    Set-Stub 'PointTurn.cs' 'internal static (string Name,bool Tree)? ItemAt(' 'return World.Now.Item(p,window) is {} name?(name,false):null;'
    Set-Once 'ExplorerShell.cs' 'internal static bool FolderWindow(IntPtr h)=>' 'internal static bool FolderWindow(IntPtr h)=>SpokenProbe.Window!=0?World.Now.At(h)?.Folder!=null:'
    if(!$env:CONVERSATION_LIST){Copy-Item "$PSScriptRoot/pointing-files.txt" $work}
}
if(Test-Path "$work/ConversationTurn.cs"){[IO.File]::WriteAllText("$work/Flow.cs","#define CONVERSATION`n"+$(if(Test-Path "$work/SpokenYes.cs"){"#define SPOKENYES`n"})+$point+[IO.File]::ReadAllText("$work/Flow.cs"))}
