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
        var opened=panel=new SettingsPanel(PanelPages(),PanelTrouble,BarLook.Light,ReducedMotion,page);
        opened.Leaving+=()=>panelLeft=Now;
        opened.Fresh+=()=>panelTrouble="";
        opened.SourceInitialized+=(_,_)=>PlacePanel(opened);
        opened.DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(()=>PlacePanel(opened));
        // While it listens, Godview's own overlays can take the focus right after a voice opened the
        // panel. That is not a click elsewhere. WatchPanel still closes it on the next real one.
        long openedAt=Now;
        opened.Deactivated+=(_,_)=>{if(!opened.Dropped && Now-openedAt>1000)opened.Leave();};
        opened.Closed+=(_,_)=>{
            if(panel==opened){panel=null;panelWatch.Stop();}
        };
        opened.Show();PlacePanel(opened);opened.Activate();
        panelWatch.Start();
    }
    void PlacePanel(Window opened){
        nint h=new WindowInteropHelper(opened).Handle;
        var area=dockLast is {} last && DockArea.Of(last.area.Monitor) is {} here?here:DockArea.GetCursorPos(out var p)?DockArea.At(p):null;
        if(h==0 || area is not {} on)return;
        var (box,_)=on.Place(opened.Width,opened.Height,true,SettingsPanel.Gap);
        DockMove(h,0,box.X,box.Y,box.Width,box.Height,0x214);
    }
    // Windows may refuse to give the panel the focus. A press elsewhere then closes it from here.
    void WatchPanel(){
        if(panel is not {Going:false} open || open.IsActive || open.Dropped)return;
        if(new[]{1,2,4}.All(key=>GetAsyncKeyState(key)>=0) || !DockArea.GetCursorPos(out var p))return;
        WindowOwner(WindowUnder(p),out uint process);
        if(process!=(uint)Environment.ProcessId)open.Leave();
    }
    // Runs first for every request. Anything that is not about the panel closes it, so it is
    // never in the way of the request.
    string? PanelTurn(string said,string q){
        var ask=SettingsWords.Read(said,PanelOpen)??SettingsWords.Read(q,PanelOpen);
        if(ask==null){panel?.Leave(true);return null;}
        if(!ask.Open){
            if(!PanelOpen)return "Settings are not open.";
            bool mine=panel!.IsActive;panel.Leave();
            if(mine && previous!=0)GiveFocus(previous);
            return "Closed.";
        }
        // That page shows every saved line. An unknown voice gets only the front page with their number.
        bool hold=ask.Page=="Memory" && strangerAsked;
        ShowPanel(hold?"":ask.Page);
        return PanelOpen?hold?"Here are my settings. Click Memory to see what I saved.":"Here are my settings.":"I can’t open settings right now.";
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
        var later=ComingSettings.ReplyStyle;
        SettingsPage[] all=[
            new("Replies",()=>later!=null?later.Get()+(ComingSettings.ReplySize is {} s?", "+SettingsWords.SizeName(SettingsWords.SizeStep(s.Get())).ToLowerInvariant():""):ReplyStyle.Text.Trim(),[
                new ChoiceRow("Style",["Trail","Ink"],()=>ComingSettings.ReplyStyle!.Get(),v=>ComingSettings.ReplyStyle!.Set(v)){Show=()=>ComingSettings.ReplyStyle!=null},
                new SliderRow("Text size",0,4,1,SettingsWords.SizeName,()=>SettingsWords.SizeStep(ComingSettings.ReplySize!.Get()),v=>ComingSettings.ReplySize!.Set(SettingsWords.Sizes[(int)v])){Show=()=>ComingSettings.ReplySize!=null},
                new SliderRow("Writing speed",.25,2,.05,SettingsWords.Times,()=>ComingSettings.WritingSpeed!.Get(),v=>ComingSettings.WritingSpeed!.Set(v)){Show=()=>ComingSettings.WritingSpeed!=null},
                new WordsRow("How to answer","For example: Keep answers brief",ReplyStyle.MaxLength,()=>ReplyStyle.Text,v=>ReplyStyle.Text=v,Keep,"For chat and questions about the screen")]),
            new("Voice",()=>Speak.IsChecked==true?"Reads aloud":"Text only",[
                new SwitchRow("Read replies aloud",()=>Speak.IsChecked==true,v=>{if(v!=(Speak.IsChecked==true))Audio(this,new());}),
                new ListRow("Voice",()=>Task.FromResult(Voice.Voices.Where(Voice.IsVoiceAvailable).Select(v=>new ListItem(v,v)).ToArray()),()=>voice.Selected,ChooseVoice),
                new SliderRow("Talking volume",ChangeByVoice.Quietest,100,5,v=>v.ToString("0")+"%",()=>voice.Loudness,v=>voice.Loudness=(int)v,Keep),
                new SliderRow("Talking speed",Speed.Minimum,Speed.Maximum,Speed.TickFrequency,SettingsWords.Times,()=>voice.Speed,v=>Speed.Value=v,Keep),
                new ButtonRow("Hear this voice",()=>preview!=null?"Stop":"Play",()=>_=HearVoice()),
                new ListRow("Microphone",AudioSetup.Microphones,()=>AudioSetup.SavedMicrophone,id=>{
                    // Listening goes on with the new microphone. It never stops without a word.
                    panelTrouble=AudioSetup.ChooseMicrophone(voice,id)?"":"The audio settings could not be changed. Open Speakers and calibration to see why.";
                    if(panelTrouble=="")ListenAgain();
                }),
                new ButtonRow("Test how well it hears you",()=>"Start",()=>ComingSettings.MicrophoneTest!(),"About 5 minutes",true){Show=()=>ComingSettings.MicrophoneTest!=null},
                new SwitchRow("Keep listening",()=>Follow.IsChecked==true,v=>{Follow.IsChecked=v;Keep();RefreshSpeechStatus();},"The microphone stays on until you stop it"),
                new SwitchRow("Sound when it listens",()=>ListeningCue.Enabled,on=>panelTrouble=AudioSetup.ChooseCue(voice,on)?"":"The audio settings could not be changed. Open Speakers and calibration to see why."),
                new ButtonRow("Speakers and calibration",()=>"Open",()=>ShowAudio(false),"Also language and learning your voice",true),
                new ButtonRow("Speech models",()=>"Open",()=>ShowAudio(true),speechSetupNeeded?"Some are missing":"Ready",true)]),
            new("Mouse",()=>Desktop.Pace.ToString(),[
                new GlideRow(()=>Desktop.Pace switch{PointerPace.Slow=>1.1,PointerPace.Normal=>.6,PointerPace.Fast=>.3,_=>0}),
                new ChoiceRow("Pointer speed",Enum.GetNames<PointerPace>(),()=>Desktop.Pace.ToString(),v=>{if(PointerPaceRequest.Saved(v) is {} pace)SavePace(pace);},"How fast Godview’s own pointer moves when it clicks for you")]),
            MemoryPage(),
            new("Look",()=>ListenEdges.IsChecked==true?"Glow on":"Glow off",[
                ..BarRows(),
                new SwitchRow("Glow while listening",()=>ListenEdges.IsChecked==true,v=>{ListenEdges.IsChecked=v;Look();},"A thin light around the screen"),
                new SwitchRow("Moving glow",()=>AnimateEdges.IsChecked==true,v=>{AnimateEdges.IsChecked=v;Look();},"A steady glow uses less of the graphics card"),
                new SwitchRow("Less motion",()=>Motion.IsChecked==true,v=>{Motion.IsChecked=v;Look();}),
                new SwitchRow("Follow the Windows animation setting",()=>FollowWindowsMotion.IsChecked==true,v=>FollowWindowsMotion.IsChecked=v),
                new ButtonRow("Orb, colors and bar shape",()=>"Open",()=>FullMenu(2),Leaves:true)]),
            new("More",()=>"",[
                new SwitchRow("Keep the bar on top",()=>Pin.IsChecked==true,v=>{Pin.IsChecked=Topmost=v;Keep();}),
                new KeysRow("Shortcut to talk",()=>hot?combo:"Not set",ChooseShortcut,()=>panelTrouble="Those keys never reached me, so another program probably uses them. "+StillOpens+" Try others.","Works from any app"),
                new SwitchRow("Act without asking each time",()=>Navigate.IsChecked==true,v=>{Navigate.IsChecked=v;Keep();},"Risky steps still ask"),
                new SwitchRow("Keep timers after a restart",()=>ComingSettings.KeepTimers!.Get(),v=>ComingSettings.KeepTimers!.Set(v)){Show=()=>ComingSettings.KeepTimers!=null},
                new ButtonRow("Hand tracking",()=>"Open",()=>Camera(this,new()),"Uses the camera",true),
                new SwitchRow("Very large AI for hard questions",()=>brain.LargeAllowed,v=>{brain.LargeAllowed=v;Keep();ModelInfo();},"27B. Needs a lot of memory and its own download"),
                new ButtonRow("AI model",()=>"Open",()=>FullMenu(3),brain.Profile=="Manual"?brain.Model:brain.Profile,true),
                new ButtonRow("Updates",()=>"Check",()=>{Caption("Checking for Godview updates…");CheckGodviewUpdates(new System.Windows.Controls.Button(),new());},Leaves:true),
                new ButtonRow("Recent activity",()=>"Show",()=>RecentActivity(this,new()),Leaves:true),
                new ButtonRow("Full menu",()=>"Open",()=>FullMenu(),"Typing, reading a window and everything else",true),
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
    // The new microphone takes over at once. A job that is running goes on.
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
