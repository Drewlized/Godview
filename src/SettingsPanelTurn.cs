using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Point=System.Drawing.Point;

namespace DrewOrbit;

/// <summary>The small settings panel. It opens only when asked, in the lower right corner, and
/// closes on a click anywhere else. Every row uses the same control or value as the full menu,
/// so both always agree and nothing is saved twice.</summary>
public partial class Popup
{
    [DllImport("user32.dll",EntryPoint="WindowFromPoint")] static extern nint WindowUnder(Point p);
    [DllImport("user32.dll",EntryPoint="GetWindowThreadProcessId")] static extern uint WindowOwner(nint h,out uint process);
    [DllImport("user32.dll",EntryPoint="SetForegroundWindow")] static extern bool GiveFocus(nint h);
    SettingsPanel? panel;
    long panelLeft=-1000;
    string panelTrouble="";
    readonly DispatcherTimer panelWatch=new(){Interval=TimeSpan.FromMilliseconds(50)};
    bool PanelOpen=>panel is {Going:false};

    void SetupPanel(){
        // A right-click on the bar opens settings. Its old menu stays on the tray icon.
        Pill.ContextMenuOpening+=(_,e)=>{e.Handled=true;ShowPanel();};
        panelWatch.Tick+=(_,_)=>WatchPanel();
        // An open panel must never keep a closed Godview running.
        Closing+=(_,_)=>panel?.Leave(true);
        Closed+=(_,_)=>{panelWatch.Stop();panel?.Leave(true);};
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)panel?.Leave(true);};
    }
    // Pressing the button already closed an open panel, because the click was outside it.
    void TogglePanel(object? s,RoutedEventArgs e){if(PanelOpen)panel!.Leave();else if(Now-panelLeft>400)ShowPanel();}
    void ShowPanel(string page=""){
        if(modal || check || fieldMode)return;
        if(mode==4){Caption("Answer the question first.");return;}
        if(PanelOpen){panel!.Go(page);panel.Activate();return;}
        panel?.Leave(true);
        if(Options.IsVisible)CloseOptions();
        if(Options.IsVisible)return; // It couldn't save and says why.
        if(!IsVisible)ShowBar();
        // The app the person was in stays the one that requests are about.
        previous=Desktop.Target(previous);
        panelTrouble="";
        var opened=panel=new SettingsPanel(PanelPages(),PanelTrouble,false,ReducedMotion,page);
        opened.Leaving+=()=>panelLeft=Now;
        opened.Fresh+=()=>panelTrouble="";
        // Its own size. Windows changes Width and Height when the panel goes to a display of another size.
        panelSize=new(opened.Width,opened.Height);
        opened.SourceInitialized+=(_,_)=>PlacePanel(opened);
        opened.DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(()=>PlacePanel(opened));
        opened.Deactivated+=(_,_)=>{if(!opened.Dropped)opened.Leave();};
        opened.Closed+=(_,_)=>{
            if(panel==opened){panel=null;panelWatch.Stop();}
        };
        opened.Show();PlacePanel(opened);opened.Activate();
        if(!GraphicsGuard.Paused)Gpu.ReadAll();
        panelWatch.Start();
    }
    System.Windows.Size panelSize;
    void PlacePanel(Window opened){
        nint h=new WindowInteropHelper(opened).Handle;
        var area=dockLast is {} last && DockArea.Of(last.area.Monitor) is {} here?here:DockArea.GetCursorPos(out var p)?DockArea.At(p):null;
        if(h==0 || area is not {} on)return;
        var (box,fit)=on.Place(panelSize.Width,panelSize.Height,true,SettingsPanel.Gap);
        if(opened.Content is FrameworkElement all)all.LayoutTransform=fit<1?new System.Windows.Media.ScaleTransform(fit,fit):System.Windows.Media.Transform.Identity;
        DockMove(h,0,box.X,box.Y,box.Width,box.Height,0x214);
        waitBoard?.Corner();
    }
    // Windows may refuse to give the panel the focus. A press elsewhere then closes it from here.
    void WatchPanel(){
        if(panel is not {Going:false} open || open.IsActive || open.Dropped)return;
        if(new[]{1,2,4}.All(key=>GetAsyncKeyState(key)>=0) || !DockArea.GetCursorPos(out var p))return;
        WindowOwner(WindowUnder(p),out uint process);
        if(process!=(uint)Environment.ProcessId)open.Leave();
    }
    // Runs first for every request. The panel stays open for a change of a setting. Any other request closes it
    // right after this, so it is never in the way.
    string? PanelTurn(string said,string q){
        var ask=SettingsWords.Read(said,PanelOpen)??SettingsWords.Read(q,PanelOpen);
        if(ask==null)return null;
        if(!ask.Open){
            if(!PanelOpen)return "Settings are not open.";
            bool mine=panel!.IsActive;panel.Leave();
            if(mine && previous!=0)GiveFocus(previous);
            return "Closed.";
        }
        ShowPanel(ask.Page);
        return PanelOpen?"Here are my settings.":"I can’t open settings right now.";
    }

    string PanelTrouble()=>panelTrouble!=""?panelTrouble:SettingsStatus.Text;
    void Keep(){MarkPreferenceRecoveryAuthorized();Save();}
    void Look(){StyleChanged(this,new());}
    void FullMenu(int page=-1){
        Reveal(false);
        if(page<0)return;
        if(!Options.IsVisible)Settings(this,new());
        if(Options.IsVisible)Switch(page);
    }
    SettingsPage[] PanelPages(){
        LookPicks answers=new("Answer style","answer styles?|style of (?:your |the )?answers|floating answers?",AnswerLooks.All,()=>replyChoice.Look,v=>{SaveReply(replyChoice with{Look=v});SampleSoon();}){Move=AnswerLooks.Move};
        var looks=LookChoices.All.ToArray();
        string Chosen(LookPicks kind)=>kind.All().FirstOrDefault(o=>o.Id==kind.Get())?.Name??"";
        SettingsPage[] all=[
            new("Answers",()=>replyChoice.Look+", "+SettingsWords.SizeName(SettingsWords.SizeStep(replyChoice.Size)).ToLowerInvariant(),[
                new PicksRow(answers),
                new SliderRow("Answer size",0,4,1,SettingsWords.SizeName,()=>SettingsWords.SizeStep(replyChoice.Size),v=>{SaveReply(replyChoice with{Size=SettingsWords.Sizes[(int)v]});SampleSoon();}){Words="size of (?:your |the )?answers|text size of (?:your |the )?answers|answer text"},
                new SliderRow("Writing speed",DrewOrbit.ReplyStyle.Slowest,DrewOrbit.ReplyStyle.Fastest,.05,SettingsWords.Times,()=>replyChoice.Speed,v=>{replyChoice=ReplyChoice.Checked(replyChoice with{Speed=v});ShowReplyChoice();SampleSoon();}){Words="speed of (?:your |the )?writing|speed you write"},
                new WordsRow("How to answer","For example: Keep answers brief",ReplyStyle.MaxLength,()=>ReplyStyle.Text,v=>ReplyStyle.Text=v,Keep,"For chat and questions about the screen")]),
            new("Voice",()=>Speak.IsChecked==true?"Reads aloud":"Text only",[
                new SwitchRow("Read replies aloud",()=>Speak.IsChecked==true,v=>{if(v!=(Speak.IsChecked==true))Audio(this,new());}){Words="reading (?:replies |answers )?(?:aloud|out loud)"},
                new ListRow("Voice",()=>Task.FromResult(Voice.Voices.Where(Voice.IsVoiceAvailable).Select(v=>new ListItem(v,v)).ToArray()),()=>voice.Selected,ChooseVoice),
                new SliderRow("Talking volume",ChangeByVoice.Quietest,100,5,v=>v.ToString("0")+"%",()=>voice.Loudness,v=>voice.Loudness=(int)v,Keep),
                new SliderRow("Talking speed",Speed.Minimum,Speed.Maximum,Speed.TickFrequency,SettingsWords.Times,()=>voice.Speed,v=>Speed.Value=v,Keep){Words="voice speed|speech speed"},
                new ButtonRow("Hear this voice",()=>preview!=null?"Stop":"Play",()=>_=HearVoice()){Words="how you sound|your voice sample|(?:this|your) voice"},
                new ListRow("Microphone",AudioSetup.Microphones,()=>AudioSetup.SavedMicrophone,id=>{
                    // Listening goes on with the new microphone. It never stops without a word.
                    panelTrouble=Listens(id)?"":AudioTrouble;
                }),
                new ButtonRow("Test how well it hears you",()=>"Start",()=>ComingSettings.MicrophoneTest!(),"About 5 minutes",true){Show=()=>ComingSettings.MicrophoneTest!=null,Words="microphone test|hearing test"},
                new SwitchRow("Keep listening",()=>Follow.IsChecked==true,v=>{Follow.IsChecked=v;Keep();RefreshSpeechStatus();},"The microphone stays on until you stop it"){Words="always listening|listening all the time",
                    AskOn=new("Keep listening? The microphone then stays on until you stop it.","Keep listening",true)},
                new SwitchRow("Sound when it listens",()=>ListeningCue.Enabled,on=>panelTrouble=AudioSetup.ChooseCue(voice,on)?"":AudioTrouble){Words="listening sound|beep|chime"},
                new ButtonRow("Speakers and calibration",()=>"Open",()=>ShowAudio(false),"Also language and learning your voice",true){Words="speakers? (?:settings|and calibration)|voice training|audio settings"},
                new ButtonRow("Speech models",()=>"Open",()=>ShowAudio(true),speechSetupNeeded?"Some are missing":"Ready",true){Words="speech models?"}]),
            new("Mouse",()=>Desktop.Pace.ToString(),[
                new GlideRow(()=>Desktop.Pace switch{PointerPace.Slow=>1.1,PointerPace.Normal=>.6,PointerPace.Fast=>.3,_=>0}),
                new ChoiceRow("Pointer speed",Enum.GetNames<PointerPace>(),()=>Desktop.Pace.ToString(),v=>{if(PointerPaceRequest.Saved(v) is {} pace)SavePace(pace);},"How fast Godview’s own pointer moves when it clicks for you"){Words="(?:mouse|cursor) speed"}]),
            new("Look",()=>looks.Length>0?Chosen(looks[0]):ListenEdges.IsChecked==true?"Glow on":"Glow off",[
                ..looks.Select(kind=>new PageRow(kind.Name,()=>Chosen(kind))),
                new SwitchRow("Glow while listening",()=>ListenEdges.IsChecked==true,v=>{ListenEdges.IsChecked=v;Look();},"A thin light around the screen"){Words="glow|listening glow|edge glow|screen glow"},
                new SwitchRow("Moving glow",()=>AnimateEdges.IsChecked==true,v=>{AnimateEdges.IsChecked=v;Look();},"A steady glow uses less of the graphics card"),
                new SwitchRow("Less motion",()=>Motion.IsChecked==true,v=>{Motion.IsChecked=v;Look();}){Words="reduced motion"},
                new SwitchRow("Follow the Windows animation setting",()=>FollowWindowsMotion.IsChecked==true,v=>FollowWindowsMotion.IsChecked=v){Words="following (?:the )?windows animations?(?: setting)?"},
                new ButtonRow("Colors and bar shape",()=>"Open",()=>FullMenu(2),Leaves:true){Words="colors?(?: and bar shape)?|bar shapes?"}]),
            ..looks.Select(kind=>new SettingsPage(kind.Name,()=>Chosen(kind),[new PicksRow(kind),..kind.More],"Look")),
            new("New abilities",NewAbilities.Now,NewAbilities.Rows()),
            new("More",()=>"",[
                new SwitchRow("Keep the bar on top",()=>Pin.IsChecked==true,v=>{Pin.IsChecked=Topmost=v;Keep();}){Words="keeping the bar on top|bar on top"},
                new KeysRow("Shortcut to talk",()=>hot?combo:"Not set",ChooseShortcut,()=>panelTrouble="Those keys never reached me, so another program probably uses them. "+StillOpens+" Try others.","Works from any app"),
                new SwitchRow("Act without asking each time",()=>Navigate.IsChecked==true,v=>{Navigate.IsChecked=v;Keep();},"Risky steps still ask"){Words="acting without asking(?: each time)?",
                    AskOn=new("Act without asking each time? I’ll click, type and open things right away when you ask. Risky steps still ask.","Allow",true)},
                new SwitchRow("Keep timers after a restart",()=>ComingSettings.KeepTimers!.Get(),v=>ComingSettings.KeepTimers!.Set(v)){Show=()=>ComingSettings.KeepTimers!=null,Words="keeping timers(?: after a restart)?"},
                new SwitchRow("Remember what I ask you to",()=>!memoryOff,UseMemory,"Off: nothing new is kept, and nothing kept is used"){Words="memory",
                    AskOn=new("Turn on my memory? I keep only what you ask me to remember.","Turn on")},
                new ButtonRow("Memory and rules",()=>"Open",()=>OpenMemory(this,new()),"See and delete what I keep because you asked",true){Words="memory|memory window|rules"},
                new ButtonRow("Taught jobs",()=>"Open",()=>OpenJobs(),"See, rename or delete what you showed once",true){Show=()=>NewParts.Jobs,Words="taught jobs? (?:list|window)|list of taught jobs"},
                new ButtonRow("Hand tracking",()=>"Open",()=>Camera(this,new()),"Uses the camera",true),
                new SwitchRow("Very large AI for hard questions",()=>brain.LargeAllowed,v=>{AllowLarge(v);ModelInfo();},"27B, its own download. Fills most of a 16 GB graphics card"){Words="very large (?:ai|model)|large (?:ai|model)",
                    AskOn=new("Use the very large AI for hard questions? It needs about 14 GB of disk and most of a 16 GB graphics card, and only answers if it’s on this PC.","Use it",true)},
                new ButtonRow("AI model",()=>"Open",()=>FullMenu(3),brain.Profile=="Manual"?brain.Model:brain.Profile,true){Words="ai models?|models? page"},
                new ButtonRow("Godview updates",()=>"Check",()=>{Caption("Checking for Godview updates…");CheckGodviewUpdates(new System.Windows.Controls.Button(),new());},Leaves:true){Words="(?:a )?new versions?(?: of (?:you|godview))?"},
                new ButtonRow("Recent activity",()=>"Show",()=>RecentActivity(this,new()),Leaves:true){Words="recent activity|activity"},
                new ButtonRow("Full menu",()=>"Open",()=>FullMenu(),"Typing, reading a window and everything else",true){Words="(?:full|big) (?:menu|window)"},
                new ButtonRow("Hide Godview",()=>"Hide",()=>TaskAction("--hide"),"It stays in the tray",true),
                new ButtonRow("Quit Godview",()=>"Quit",Close,Leaves:true)])];
        return all;
    }
    // Id 1 is the shortcut from the start, id 4 the other one. The new keys are taken before the
    // old ones are given up, so there is always a shortcut that works.
    int openKeyId=1;
    string? savedShortcut;
    string StillOpens=>hot?combo+" still works.":"";
    bool TakeShortcut(OpenShortcut keys){
        if(hot && combo==keys.Label)return true;
        int next=openKeyId==1?4:1;
        if(!RegisterHotKey(handle,next,keys.Mods|0x4000,keys.Key))return false;
        if(hot)UnregisterHotKey(handle,openKeyId);
        openKeyId=next;hot=true;combo=keys.Label;
        return true;
    }
    void ChooseShortcut(OpenShortcut keys){
        if(keys.Problem() is string why){panelTrouble=why;return;}
        if(!TakeShortcut(keys)){panelTrouble="Another program already uses "+keys.Label+". "+StillOpens+" Try others.";return;}
        savedShortcut=keys.Saved;panelTrouble="";
        MarkPreferenceRecoveryAuthorized();
        if(!Save())panelTrouble="It works now, but I couldn’t save it, so it lasts until Godview closes.";
        HotHint.Text=combo;KeyChip.Visibility=VisibleIf(true);RefreshPill();
    }
    void RestoreShortcut(Pref p){
        savedShortcut=p.OpenKeys;
        if(check || fieldMode || OpenShortcut.Read(savedShortcut) is not {} keys || TakeShortcut(keys))return;
        // Keep the choice for next time. The other program may be gone by then.
        shortcutNotice="Another program uses "+keys.Label+(hot?", so "+combo+" opens me for now.":", so no shortcut opens me right now.");
    }
    string? shortcutNotice;
    void ChooseVoice(string name){
        if(name==voice.Selected || !Voice.IsVoiceAvailable(name))return;
        StopSample();
        voice.Selected=savedVoiceIdentity=name;savedVoiceUnavailable=false;
        Keep();FilterVoices(this,new());
    }
    void ListenAgain(){
        if(!Live)return;
        if(session!=null && mode is 2 or 3 or 4 && !hold.Active){TurnMicOff("");BeginLive(true);}
        else{StopSession();BeginLive();}
    }
    async Task HearVoice(){
        var sample=PreviewVoiceAsync();
        panel?.Refresh();
        await sample;
        panelTrouble=VoiceStatus.Text.StartsWith("Preview failed",StringComparison.Ordinal)?VoiceStatus.Text:"";
        panel?.Refresh();
    }
}
