using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DrewOrbit;

// Usage: SettingsPanel [folder for pictures]
// Opens the real panel with stand-in settings, uses every kind of row, and checks what was set.
static class Program{
    static int passed,failed;
    static void Is(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
    static void Wait(int ms){var f=new DispatcherFrame();var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};t.Tick+=(_,_)=>{t.Stop();f.Continue=false;};t.Start();Dispatcher.PushFrame(f);}
    static IEnumerable<T> All<T>(DependencyObject from) where T:DependencyObject{
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(from);i++){var c=VisualTreeHelper.GetChild(from,i);if(c is T t)yield return t;foreach(var more in All<T>(c))yield return more;}
    }
    static T Named<T>(DependencyObject from,string name) where T:DependencyObject=>All<T>(from).First(x=>AutomationProperties.GetName(x).StartsWith(name));
    static void Press(ButtonBase b)=>b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    static void Picture(SettingsPanel p,string? folder,string name){
        if(folder==null)return;
        var bitmap=new RenderTargetBitmap((int)p.ActualWidth*2,(int)p.ActualHeight*2,192,192,PixelFormats.Pbgra32);
        var back=new DrawingVisual();using(var d=back.RenderOpen())d.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x3d,0x8f,0xc4)),null,new(0,0,p.ActualWidth,p.ActualHeight));
        bitmap.Render(back);bitmap.Render((Visual)p.Content);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=File.Create(Path.Combine(folder,name+".png"));png.Save(file);
    }
    static void Words(){
        foreach(var (say,page) in new[]{("open your settings",""),("Godview settings",""),("Open Godview's settings.",""),("show me your settings please",""),("open the settings panel",""),("could you open your voice settings","Voice"),
            ("open your mouse settings","Mouse"),("open Godview memory settings","Memory"),("show your reply settings","Replies"),("open the settings for Godview",""),("open god view settings",""),("open your microphone settings","Voice"),("open your appearance settings","Look")})
            Is(SettingsWords.Read(say,false) is {Open:true} a && a.Page==page,"opens: "+say);
        foreach(var say in new[]{"open settings","open the settings","show my settings","open mouse settings","open Windows settings","open sound settings","open your phone settings","click settings","open Chrome settings","open the settings tab","how do I change your settings","type open your settings","close it","close settings","close the settings","hide this","open bluetooth settings","open display settings","search for godview settings","settings"})
            Is(SettingsWords.Read(say,false)==null,"left alone: "+say);
        foreach(var say in new[]{"close it","close settings","close the settings","hide the panel","close your settings","close this please"})Is(SettingsWords.Read(say,true) is {Open:false},"closes: "+say);
        foreach(var say in new[]{"close Chrome","close the tab","close the window","close this tab","hide everything"})Is(SettingsWords.Read(say,true)==null,"open, but not about it: "+say);
        Is(SettingsWords.SizeStep(1.65)==3 && SettingsWords.SizeName(3)=="Bigger" && SettingsWords.Times(1)=="1.0×" && SettingsWords.Times(1.25)=="1.25×","names of sizes and speeds");
    }
    static void Keys(){
        foreach(var (mods,key,label) in new (uint,uint,string)[]{(3,0x4F,"Ctrl + Alt + O"),(6,0x20,"Ctrl + Shift + Space"),(2,0x79,"Ctrl + F10"),(5,0x31,"Alt + Shift + 1"),(7,0x47,"Ctrl + Alt + Shift + G")}){
            var k=new OpenShortcut(mods,key);Is(k.Problem()==null && k.Label==label && OpenShortcut.Read(k.Saved)==k,"keys: "+label);
        }
        foreach(var (mods,key) in new (uint,uint)[]{(2,0x43),(0,0x79),(1,0x73),(4,0x41),(8,0x4F),(11,0x4F),(3,0x48),(3,0x4B),(3,0x0D),(3,0x1B),(1,0x20),(3,0x2E)})Is(new OpenShortcut(mods,key).Problem()!=null,$"refused keys {mods}:{key}");
        foreach(var bad in new string?[]{null,"","3","3:","3:79:1","x:y","-3:79","2:67","3: 79"})Is(OpenShortcut.Read(bad)==null,"unreadable keys are ignored: "+bad);
    }
    // Looks with pictures, on a page that opens from another page.
    static void Tiles(SettingsLayout layout,string? folder){
        SettingsPanel.Layout=layout;string at=layout+" tiles";
        string look="b";int made=0,played=0,moves=0;Border? moves1=null;bool sound=true;
        var picks=new LookPicks("Orb","orbs?",()=>Enumerable.Range(0,16).Select(i=>new LookPick(((char)('a'+i)).ToString(),"Look "+i,i==3?"The third one":"",()=>{made++;return new Border{Background=Brushes.SteelBlue,Tag=i};},Accent:i==2?"#FFD23F":"")).ToArray(),()=>look,v=>look=v)
            {Play=_=>played++,Move=(o,on)=>{moves+=on?1:-1;if(on)moves1=(Border)o;},More=[new SwitchRow("Sound",()=>sound,v=>sound=v)]};
        LookChoices.Orb=picks;
        SettingsPage[] pages=[new("Look",()=>look,[new PageRow("Orb",()=>look),new SayRow("“Undo that”","Puts it back.",()=>look=="a"?"First turn on “One”.":"")]),new("Orb",()=>look,[new PicksRow(picks),..picks.More],"Look"),new("Mouse",()=>"",[new GlideRow(()=>.6)])];
        var p=new SettingsPanel(pages,()=>"",false,false,"Look");p.Left=20;p.Top=20;p.Show();Wait(250);
        Is(All<TextBlock>(p).Count(t=>t.Text=="Orb")==1,at+": a page under another one isn't on the front");
        Press(Named<Button>(p,"Orb"));Wait(500);Picture(p,folder,at);
        Is(p.PageName=="Orb",at+": the line opens its page");
        var tiles=All<RadioButton>(p).Where(b=>AutomationProperties.GetName(b).StartsWith("Orb, ")).ToArray();
        Is(tiles.Length==16 && tiles.Single(t=>t.IsChecked==true).Tag as string=="Look 1",at+": the chosen one is marked");
        Is(made is >0 and <16,at+$": only pictures in view are made, {made} of 16");
        Is(moves==0,at+": all pictures stand still");
        tiles[0].RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
        Is(moves==1 && moves1?.Tag is 0,at+": the one under the mouse moves");
        tiles[1].RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
        Is(moves==1 && moves1?.Tag is 1,at+": never two at once");
        tiles[1].RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseLeaveEvent});
        Is(moves==0,at+": and it stops when the mouse leaves");
        tiles[2].IsChecked=true;Wait(50);Is(look=="c",at+": a click chooses");Picture(p,folder,at+" chosen");
        look="a";p.Refresh();Is(tiles[0].IsChecked==true && tiles[2].IsChecked==false,at+": a change by voice shows");
        Press(Named<Button>(p,"Play the chosen"));Is(played==1,at+": plays the chosen one");
        var box=Named<CheckBox>(p,"Sound");box.IsChecked=false;Press(box);Is(!sound,at+": rows below the tiles");
        All<ScrollViewer>(p).First().ScrollToEnd();Wait(500);Is(made>6,at+$": more pictures come into view, {made}");
        Press(Named<Button>(p,"Back"));Wait(50);Is(p.PageName=="Look",at+": back leads to the page above");
        bool Needs()=>All<TextBlock>(p).Any(t=>t.Text.StartsWith("First turn on") && t.IsVisible);
        Is(Needs(),at+": a phrase says what it needs");look="b";p.Refresh();Wait(30);Is(!Needs(),at+": and stops when that is on");
        p.Close();LookChoices.Orb=null;
    }
    static void Switches(){
        bool a=false,b=false;
        NewAbilities.Add(new("One","Says what it does.","first",()=>a,v=>a=v));NewAbilities.Add(new("Two","And this.","",()=>b,v=>b=v));
        Is(NewAbilities.Now()=="All off","new abilities: all off");a=true;Is(NewAbilities.Now()=="1 on","new abilities: one on");
        NewAbilities.Add(new("One","Changed.","first",()=>a,v=>a=v));Is(NewAbilities.All.Count==2,"new abilities: adding twice keeps one");
        Is(NewAbilities.Rows().OfType<SwitchRow>().All(r=>r.AskOn is {Only:false} && r.Hint!=""),"new abilities: each has a sentence and asks before it goes on");
    // As Godview uses it: losing the focus closes it, and closing takes the focus. Without motion both happen in one go.
    static void Focus(){
        foreach(bool still in new[]{true,false}){
            bool closed=false;string fault="";
            var behind=new Window{Width=80,Height=60,Left=0,Top=0};behind.Show();
            var p=new SettingsPanel([new("One",()=>"",[new SwitchRow("One switch",()=>true,_=>{})])],()=>"",false,still);
            p.Deactivated+=(_,_)=>{try{p.Leave();}catch(InvalidOperationException e){fault=e.Message;}};p.Closed+=(_,_)=>closed=true;
            p.Show();p.Activate();Wait(80);
            try{p.Escape();}catch(InvalidOperationException e){fault=e.Message;}
            Wait(400);Is(closed && fault=="","it closes once, "+(still?"without":"with")+" motion "+fault);
            behind.Close();
        }
    }
    }
    [STAThread] static int Main(string[] args){
        string? folder=args.Length>0?Path.GetFullPath(args[0]):null;if(folder!=null)Directory.CreateDirectory(folder);
        Words();Keys();
        // As in the app: what waits goes on in this thread.
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        bool aloud=true,timers=false;string voice="b",pace="Normal",answer="",trouble="";string keys="Ctrl + Alt + O";double speed=1,half=0;int saves=0,ran=0;
        Setting<bool>? later=null;
        SettingsPage[] Pages()=>[
            new("Voice",()=>aloud?"Reads aloud":"Text only",[
                new SwitchRow("Read replies aloud",()=>aloud,v=>aloud=v),
                new ListRow("Voice",()=>Task.FromResult<ListItem[]>([new("a","Bella · US · Female"),new("b","Emma · UK · Female"),new("c","Windows · System")]),()=>voice,v=>voice=v),
                new SliderRow("Talking speed",.85,1.25,.05,SettingsWords.Times,()=>speed,v=>speed=v,()=>saves++),
                new ButtonRow("Speakers and calibration",()=>"Open",()=>ran++,"Also language and learning your voice",true),
                new KeysRow("Shortcut to talk",()=>keys,k=>{if(k.Problem() is string why)trouble=why;else{keys=k.Label;trouble="";}},()=>trouble="missed","Works from any app"),
                new ButtonRow("Hear this voice",()=>ran%2==0?"Play":"Stop",()=>ran++)]),
            new("Mouse",()=>pace,[new GlideRow(()=>.6),new ChoiceRow("Pointer speed",["Slow","Normal","Fast","Instant"],()=>pace,v=>pace=v,"How fast Godview’s own pointer moves when it clicks for you")]),
            new("Replies",()=>answer,[new WordsRow("How to answer","For example: Keep answers brief",160,()=>answer,v=>answer=v,()=>saves++,"For chat and questions about the screen"),new SliderRow("Writing speed",0,1,.5,SettingsWords.Times,()=>half,v=>half=v){Show=()=>later!=null}]),
            new("Timers",()=>"",[new SwitchRow("Keep timers after a restart",()=>later!.Get(),v=>later!.Set(v)){Show=()=>later!=null}])];
        foreach(var layout in new[]{SettingsLayout.List,SettingsLayout.Side})foreach(bool light in new[]{false,true}){
            SettingsPanel.Layout=layout;aloud=true;voice="b";pace="Normal";answer="";speed=1;saves=ran=0;trouble="";later=null;
            string at=layout+(light?" light":" dark");
            var p=new SettingsPanel(Pages(),()=>trouble,light,false);
            bool closed=false;p.Closed+=(_,_)=>closed=true;
            p.Left=20;p.Top=20;p.Show();Wait(350);Picture(p,folder,at+" 1 start");
            Is(p.Width==(layout==SettingsLayout.List?324:436) && p.Height==394,at+": size");
            Is(p.PageName==(layout==SettingsLayout.List?"":"Voice"),at+": first page");
            Is(All<TextBlock>(p).All(t=>t.Text!="Timers"),at+": a page whose feature is missing is hidden");
            foreach(string name in new[]{"Voice","Mouse","Replies"}){
                if(layout==SettingsLayout.List){if(p.PageName!=""){Press(Named<Button>(p,"Back"));Wait(30);}Press(Named<Button>(p,name));}
                else All<RadioButton>(p).First(b=>(b.Tag as string)==name).IsChecked=true;
                Wait(name=="Mouse"?1000:250);Picture(p,folder,at+" "+name);
                Is(p.PageName==name,at+": opens "+name);
                if(name=="Voice"){
                    var box=Named<CheckBox>(p,"Read replies");box.IsChecked=false;Press(box);Is(!aloud,at+": switch");
                    var list=All<ComboBox>(p).Single();Is(((ListItem)list.SelectedItem).Id=="b",at+": the list shows what is set");
                    Is(voice=="b" && saves==0,at+": showing a page changes nothing");
                    list.SelectedIndex=2;Is(voice=="c",at+": list");
                    var slider=All<Slider>(p).Single();slider.Value=1.12;Is(speed==1.1 && slider.Value==1.1 && saves==0,at+": slider snaps");
                    slider.Value=1.2;Wait(500);Is(speed==1.2 && saves==1,at+": the slider saves once, when it rests");
                    speed=.9;p.Refresh();Is(Math.Abs(slider.Value-.9)<1e-9 && saves==1,at+": a change by voice shows");
                    trouble="Could not save settings.";p.Refresh();Wait(50);Picture(p,folder,at+" trouble");Is(All<TextBlock>(p).Any(t=>t.Text==trouble && t.IsVisible),at+": trouble is shown");trouble="";p.Refresh();
                    var play=Named<Button>(p,"Hear this voice");Press(play);Is(ran==1 && (string)play.Content=="Stop",at+": a button that stays");ran=0;
                    var shortcut=Named<Button>(p,"Shortcut");Press(shortcut);Is(p.WaitsForKeys && (string)shortcut.Content=="Press keys…",at+": waits for keys");
                    p.Choose(new(2,0x43));Is(p.WaitsForKeys && keys!="Ctrl + C" && trouble!="",at+": Ctrl + C is refused, and it keeps waiting");
                    p.Choose(new(6,0x47));Is(!p.WaitsForKeys && keys=="Ctrl + Shift + G" && (string)shortcut.Content==keys && trouble=="",at+": new keys");
                    Press(shortcut);p.StopKeys();Is(!p.WaitsForKeys && (string)shortcut.Content=="Ctrl + Shift + G",at+": cancelled keys change nothing");
                }
                if(name=="Mouse"){Named<RadioButton>(p,"Pointer speed, Fast").IsChecked=true;Is(pace=="Fast",at+": choice");}
                if(name=="Replies"){
                    Is(All<Slider>(p).Count()==0,at+": a row whose feature is missing is hidden");
                    All<TextBox>(p).Single().Text="Keep it short";Is(answer=="Keep it short" && saves==1,at+": words");
                }
            }
            p.Go("Voice");Is(saves==2,at+": leaving a page saves the words");
            p.Go("Nothing");Is(p.PageName==(layout==SettingsLayout.List?"":"Voice"),at+": an unknown page opens the start");
            p.Go("Voice");Wait(30);
            Press(Named<Button>(p,"Speakers"));Wait(100);Is(closed && ran==1,at+": a button that opens a window closes the panel first");
            later=new(()=>timers,v=>timers=v);
            p=new SettingsPanel(Pages(),()=>"",light,true,"Timers");closed=false;p.Closed+=(_,_)=>closed=true;p.Show();Wait(50);
            Is(p.PageName=="Timers",at+": the page appears with its feature");
            p.Go("Replies");All<TextBox>(p);Is(All<Slider>(p).Count()<=1,at+": hidden row returns");
            p.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(p)!,0,System.Windows.Input.Key.Escape){RoutedEvent=UIElement.PreviewKeyDownEvent});
            Wait(50);Is(closed,at+": Esc closes");
        }
        foreach(var layout in new[]{SettingsLayout.List,SettingsLayout.Side})Tiles(layout,folder);
        Switches();
        Focus();
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed==0?0:1;
    }
}
