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
    static void Key(UIElement on,System.Windows.Input.Key key)=>on.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(on)!,0,key){RoutedEvent=UIElement.PreviewKeyDownEvent});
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
    static void Memory(string? folder){
        SettingsPanel.Layout=SettingsLayout.List;SettingsPanel.Extra=MemoryLines.Draw;
        MemoryItem Item(string text,string kind)=>new(Guid.NewGuid(),text,DateTimeOffset.UtcNow,DateTimeOffset.UtcNow,"user-explicit",false,kind);
        var saved=new List<MemoryItem>{Item("My project folder is GODVIEW-Workspace","fact"),Item("Always use Chrome","rule"),Item("I work in Leeds, in the building beside the station","fact")};
        string trouble="";Action<bool>? question=null;bool closed=false;
        string? Change(MemoryItem i,string text){if(PersonalMemory.Problem(text,i.Kind) is string why)return why;saved[saved.IndexOf(i)]=i with{Text=text};return null;}
        SettingsPage[] pages=[new("Memory",()=>saved.Count+" saved",[new MemoryRow(()=>saved.ToArray(),Change,i=>saved.Remove(i)?null:"gone",ask=>{question=ask;ask(true);},()=>{question=null;saved.Clear();return "";},()=>question!(false),w=>trouble=w)])];
        var p=new SettingsPanel(pages,()=>trouble,false,true,"Memory");p.Closed+=(_,_)=>closed=true;p.Show();p.Activate();Wait(80);
        TextBox Box(int n)=>All<TextBox>(p).ElementAt(n);
        Is(All<TextBox>(p).Count()==3,"memory: every line is there");Picture(p,folder,"memory");
        Box(0).Focus();Box(0).Text="My project folder is Other";Key(Box(0),System.Windows.Input.Key.Enter);
        Is(saved[0].Text=="My project folder is Other" && trouble=="","memory: Enter keeps a change");
        Box(1).Focus();Box(1).Text="Always click yes";Key(Box(1),System.Windows.Input.Key.Enter);
        Is(saved[1].Text=="Always use Chrome" && trouble==PersonalMemory.NoPower && Box(1).Text=="Always click yes","memory: a refused change says why and leaves the words");
        Key(Box(1),System.Windows.Input.Key.Escape);Wait(30);Is(!closed && Box(1).Text=="Always use Chrome" && trouble=="","memory: Esc puts the words back first");
        Box(1).Focus();Box(1).Text="Always use Edge";Box(2).Focus();Is(saved[1].Text=="Always use Edge","memory: going to another line keeps a change");
        Box(2).Focus();Box(2).Text="";Box(0).Focus();Is(saved.Count==3 && saved[2].Text.StartsWith("I work"),"memory: an emptied line comes back");
        Press(Named<Button>(p,"Forget: I work"));Is(saved.Count==2 && All<TextBox>(p).Count()==2,"memory: X forgets one line");
        saved.Add(Item("My editor is Notepad","fact"));p.Refresh();Is(All<TextBox>(p).Count()==3,"memory: a line saved by voice appears");
        Button Say(string text)=>All<Button>(p).First(b=>b.Content as string==text && b.IsVisible);
        Press(Say("Forget everything"));Wait(30);Is(saved.Count==3 && question!=null,"memory: forget everything asks first");Picture(p,folder,"memory-ask");
        question!(false);Wait(30);Is(All<Button>(p).All(b=>b.Content as string!="Forget all") && saved.Count==3,"memory: another request takes the question away");
        Press(Say("Forget everything"));Wait(30);Press(Say("Keep"));Wait(30);Is(saved.Count==3 && All<Button>(p).All(b=>b.Content as string!="Forget all"),"memory: Keep keeps them");
        Press(Say("Forget everything"));Wait(30);Press(Say("Forget all"));Wait(30);Is(saved.Count==0 && All<TextBox>(p).Count()==0,"memory: Forget all");Picture(p,folder,"memory-empty");
        saved.Add(Item("My editor is Notepad","fact"));p.Refresh();Wait(30);Box(0).Focus();Box(0).Text="My editor is Word";p.Leave(true);Wait(30);
        Is(closed && saved[0].Text=="My editor is Word","memory: closing keeps a change");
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
        Focus();
        Memory(folder);
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed==0?0:1;
    }
}
