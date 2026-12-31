# Dot-sourced by SpokenIntent.ps1. The pretend PC of the conversation test, with one of the programs in front and its controls readable.
. "$PSScriptRoot/../conversation/World.ps1"
Copy-Item "$PSScriptRoot/AppScreen.cs" $work
Copy-Item ($env:APP_SCREENS ? $env:APP_SCREENS : "$PSScriptRoot/screens.txt") $work/screens.txt
Copy-Item $env:APP_REQUESTS $work/requests.txt
if(Test-Path "$Source/skills"){Copy-Item "$Source/skills" $work -Recurse}
$flow=[IO.File]::ReadAllText("$work/Flow.cs");$old='async Task Flow(){'
if(($flow -split [regex]::Escape($old)).Count -ne 2){throw 'Update the probe: Flow in World.cs'}
[IO.File]::WriteAllText("$work/Flow.cs",$flow.Replace($old,'async Task Talks(){').Replace('    Win Add(string app,','    internal Win Put(string app,string process)=>Add(app,process,1); Win Add(string app,'))
Set-Stub 'AbilitiesTurn.cs' 'internal static string ProcessOf(IntPtr h)' 'return World.Now.At(h)?.Process??"";'
Set-Stub 'PageApp.cs' 'internal static bool PageApp(IntPtr h)' 'return World.Now.At(h)?.Process is "spotify" or "discord" or "steamwebhelper" or "ms-teams" or "slack" or "whatsapp.root" or "olk" or "epicgameslauncher";'
Set-Stub 'SkillTurn.cs' 'internal static string PageAddress(IntPtr h)' 'return AppScreen.Address;'
Set-Once 'BrowserCommand.cs' 'internal static string RunsAs(IntPtr h)=>' 'internal static string RunsAs(IntPtr h)=>SpokenProbe.Window!=0?World.Now.At(h)?.Process??"":'
Set-Stub 'KeyRequest.cs' 'internal static KeyTarget ReadKeyTarget(nint h)' 'return new(h,1,AppScreen.Named,"1",World.Now.Browser(h),false,false,false,"");'
Set-Stub 'NamedPress.cs' 'internal static NamedControl? FindNamed(' 'return AppScreen.Named1(ask);'
Set-Stub 'NamedPress.cs' 'internal static (string Name,bool? On) SettledState(' 'return AppScreen.After(control,wanted);'
Set-Stub 'MenuPath.cs' 'internal static bool ShowsMenu(' 'return false;'
Set-Stub 'MenuPath.cs' 'async Task<string?> MenuTurn(' 'await Task.CompletedTask;return AppScreen.Menu(ask);'
Set-Stub 'KnownTurn.cs' 'internal async Task<KnownResult> RunKnown(' 'return await AppScreen.Steps(this,goal,window,steps,here,only,token);'
Set-Stub 'Popup.cs' 'async Task<string> Operate(' 'await TaskCheckpoint(token);return AppScreen.Operate(goal,intended);'
Set-Stub 'Popup.cs' 'async Task Review(' 'await Task.CompletedTask;SpokenProbe.Act("ask:"+text);return;'
# The player in front is the one that Windows knows.
Set-Stub 'WindowsDevices.cs' 'internal async Task<string?> Media(' 'await Task.CompletedTask;return World.Now.All.Any(w=>w.Process is "spotify")?SpokenProbe.Act("media:"+request.Action,"Done."):null;'
# VLC's own commands are chosen in its menus. Whether they work is tried on Windows (tests/program-commands).
Set-Stub 'ProgramWork.cs' 'internal static ProgramWay? PlanProgram(' 'return World.Now.At(h)?.Process=="vlc" && MenuWalk.Media(c.Act)?new(h,1,"VLC","vlc",c):null;'
Set-Stub 'ProgramWork.cs' 'internal static string RunProgram(' 'return SpokenProbe.Act("program:"+way.Command.Act,"Done in "+way.App+".");'
# Steam's own pages open by an address. Nothing is started here either.
$stub=[IO.File]::ReadAllText("$work/Harness.cs");$old='internal static System.Diagnostics.Process NoStart(object info)=>'
if(!$stub.Contains($old)){throw 'Update the probe: NoStart'}
[IO.File]::WriteAllText("$work/Harness.cs",$stub.Replace($old,$old+'info is System.Diagnostics.ProcessStartInfo{FileName:var page} && (page.StartsWith("steam://") || page.StartsWith("spotify:"))?AppScreen.Opened(page,Act<System.Diagnostics.Process>("path:"+page,null!)):'))
