using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>How one program does an everyday command: its own menu entry, its own button, or a shortcut known for it.</summary>
internal sealed record ProgramWay(nint Handle,uint Process,string App,string Program,ProgramCommand Command,uint Entry=0,nint Menu=0,int Place=0,string Button="",object? View=null,Chord? Keys=null,string Refusal="",bool Dialog=false);

public static partial class Desktop
{
    [DllImport("user32.dll",EntryPoint="GetMenu")] static extern nint MenuOf(nint h);
    [DllImport("user32.dll",EntryPoint="GetSubMenu")] static extern nint SubMenu(nint menu,int place);
    [DllImport("user32.dll",EntryPoint="GetMenuItemCount")] static extern int MenuCount(nint menu);
    [DllImport("user32.dll",EntryPoint="GetMenuItemID")] static extern uint MenuId(nint menu,int place);
    [DllImport("user32.dll",EntryPoint="GetMenuState")] static extern uint MenuState(nint menu,uint item,uint flags);
    [DllImport("user32.dll",EntryPoint="GetMenuStringW",CharSet=CharSet.Unicode)] static extern int MenuText(nint menu,uint item,StringBuilder text,int length,uint flags);
    [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool PostCommand(nint h,uint message,nint w,nint l);
    [DllImport("user32.dll",EntryPoint="GetWindow")] static extern nint OwnerOf(nint h,uint relation);
    [DllImport("user32.dll",EntryPoint="VkKeyScanW",CharSet=CharSet.Unicode)] static extern short KeyFor(char c);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();

    /// <summary>What an everyday key does instead in this program, or null.</summary>
    internal static string? OtherMeaning(nint h,KeyRequest key,string request)
    {
        if(h==0)return null;
        GetWindowThreadProcessId(h,out uint pid);
        try{return ProgramCommand.OtherMeaning(ProcessName(pid),key,request);}
        catch(Exception e)when(e is ArgumentException or InvalidOperationException){return null;}
    }

    /// <summary>Finds how the program in front does this. Null when that is not known, so another route can try. Nothing is pressed here.</summary>
    internal static ProgramWay? PlanProgram(nint h,ProgramCommand c,CancellationToken ct)
    {
        if(h==0)return null;
        // After a search its small window is in front. The next search belongs to the program behind it.
        if(c.Act==ProgramAct.Find && OwnerOf(h,4) is not 0 and var owner && IsWindowVisible(owner) && Regex.IsMatch(Name(h),"^(?:Find|Replace|Search)\\b"))h=owner;
        uint pid;string process;
        try{
            pid=Check(h);process=ProcessName(pid);
        }catch(Exception e)when(e is InvalidOperationException or ArgumentException){return null;} // Protected, or gone. Its own route says so.
        if(ProgramCommand.OwnRoute(process))return null;
        // Notepad's tab already closes on request elsewhere.
        if(c.Act==ProgramAct.CloseTab && process=="notepad")return null;
        string title=Name(h),app=AppLabel(process,title,pid);
        var way=new ProgramWay(h,pid,app,process,c);
        // A Save as window that is already open only needs the name.
        if(c.Act==ProgramAct.SaveAs && SaveBox(h)!=null)return way with{Dialog=true};
        if(PlanMenuWalk(way,process) is {} walk)return walk;
        if(ProgramCommand.OnlyObs(c.Act))return process=="obs64" && OwnerOf(h,4)==0?FromObs(way):null;
        if(MenuWalk.Media(c.Act) || MenuWalk.Picture(c.Act) || ProgramCommand.OnlyArchiver(c.Act) && process!="7zfm")return null;
        // In a dialog the program's shortcuts are off or mean something else.
        if(OwnerOf(h,4)!=0 || AutomationClass(h)=="#32770")return null;
        if(c.Act==ProgramAct.CountWords)return way with{Refusal=WordCount(h) ?? ""} is {Refusal.Length:>0} counted?counted:null;
        if(c.Act==ProgramAct.Entry){
            if(FromMenu(way) is {} named)return named;
            string office=process=="soffice.bin"?Regex.Match(title,@"[-–—] LibreOffice (Writer|Calc|Impress|Draw)$").Groups[1].Value:"";
            if(MenuWords.Keys(process,office,c.Text) is {} known)return Chord.Read(known) is {} chord && EnglishMenus(h)?way with{Keys=chord}:null;
            return process is "7zfm" or "mspaint"?FromButton(way):null;
        }
        if(c.Act==ProgramAct.CopyAll)return way;
        // Bare "find milk" needs a program that is known to search its text.
        if(FromMenu(way) is {} entry && !(c.Bare && ProgramCommand.Known(process,title,c.Act,false)==null))return entry;
        // Text gets bigger by zooming where text has no size of its own.
        if(process is "notepad" or "notepad++" && c.Act is ProgramAct.TextBigger or ProgramAct.TextSmaller &&
            FromMenu(way with{Command=c with{Act=c.Act==ProgramAct.TextBigger?ProgramAct.ZoomIn:ProgramAct.ZoomOut}}) is {} zoom)return zoom;
        ct.ThrowIfCancellationRequested();
        if(FromButton(way) is {} button)return button;
        bool tabs=c.Act==ProgramAct.NewTab && process=="notepad" && AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem))!=null;
        if(ProgramCommand.Known(process,title,c.Act,tabs) is not {} keys)return null;
        // Programs in another language can use other letters: Spanish LibreOffice opens a new file with the key for bold.
        if(process!="gimp-3" && !EnglishMenus(h))return null;
        // A bracket key sits elsewhere on many keyboards.
        if(keys.Key is 0xDB or 0xDD && KeyFor(keys.Key==0xDB?'[':']')!=keys.Key)return null;
        return way with{Keys=keys};
    }
    static bool EnglishMenus(nint h)=>AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new AndCondition(
        new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem)),
        new OrCondition(new PropertyCondition(AutomationElement.NameProperty,"Edit"),new PropertyCondition(AutomationElement.NameProperty,"File"),new PropertyCondition(AutomationElement.NameProperty,"Home"))))!=null;

    // The menu of an ordinary program can be read without opening it.
    static ProgramWay? FromMenu(ProgramWay way)
    {
        nint bar=MenuOf(way.Handle);
        if(bar==0)return null;
        var found=new List<(nint Menu,int Place,uint Id,string Text)>();int read=0;
        void Walk(nint menu,int depth)
        {
            int count=MenuCount(menu);
            for(int i=0;i<count && read<800;i++){
                read++;
                nint sub=SubMenu(menu,i);
                if(sub!=0){if(depth<4)Walk(sub,depth+1);continue;}
                var text=new StringBuilder(200);
                if(MenuText(menu,(uint)i,text,text.Capacity,0x400)>0 && ProgramCommand.EntryFits(way.Command.Act,text.ToString(),way.Command.Text))found.Add((menu,i,MenuId(menu,i),text.ToString()));
            }
        }
        Walk(bar,0);
        // Two entries of the same name are two commands.
        if(found.Count!=1 || read>=800 || found[0].Id is 0 or uint.MaxValue or >0xFFFF)return null;
        var (at,place,id,label)=found[0];
        RefreshMenu(way.Handle,bar,at);
        uint state=MenuState(at,(uint)place,0x400);
        if(state==uint.MaxValue || MenuId(at,place)!=id)return null;
        if((state&3)!=0)return way with{Refusal=$"“{ProgramCommand.Label(label)}” is turned off in {way.App} right now."};
        if(way.Command.Act is ProgramAct.WrapOn or ProgramAct.WrapOff && (state&8)!=0==(way.Command.Act==ProgramAct.WrapOn))
            return way with{Refusal=way.Command.Act==ProgramAct.WrapOn?"Word wrap is already on.":"Word wrap is already off."};
        return way with{Entry=id,Menu=at,Place=place,Keys=label.Contains('\t')?Chord.Read(label.Split('\t')[1]):null};
    }
    // A program updates ticks and grey entries when a menu is about to open, so tell it that first.
    static void RefreshMenu(nint h,nint bar,nint menu)
    {
        ButtonMessage(h,0x116,bar,0,2,400,out _); // Notepad ticks its entries here.
        for(int i=0;i<MenuCount(bar);i++)
            if(SubMenu(bar,i)==menu)ButtonMessage(h,0x117,menu,i,2,400,out _);
    }
    // Word processors show it themselves: "6 words, 41 characters". The name has to be nothing but the count, because
    // a line of the text can begin the same way: "500 words about my summer".
    internal static string CountIn(string name)=>Regex.Match(name.Trim(),@"^(?:(?<n>\d[\d,. ]{0,12}) words?(?:[,;·|]? *\d[\d,. ]{0,12} characters?(?: \(.{1,40}\))?)?|word count:? (?<n>\d[\d,. ]{0,12})(?: words?)?)[.]?$",RegexOptions.IgnoreCase).Groups["n"].Value.Trim(' ',',','.');
    static string? WordCount(nint h)
    {
        var kinds=new[]{ControlType.Text,ControlType.Button,ControlType.StatusBar,ControlType.Edit,ControlType.Custom}.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray();
        var found=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new OrCondition(kinds)).Cast<AutomationElement>()
            .Select(a=>CountIn(a.Current.Name??"")).Where(n=>n.Length>0).Distinct().Take(2).ToArray();
        return found.Length==1?$"{found[0]} words.":null;
    }
    static ProgramWay? FromButton(ProgramWay way)
    {
        string[] names=way.Command.Act==ProgramAct.Entry?MenuWords.Of(way.Command.Text)?.Buttons??[]:ProgramCommand.ButtonNames(way.Command.Act);
        if(names.Length==0)return null;
        View view;
        // A window that can't be read, or changed meanwhile, has no button to offer. Nothing was pressed.
        try{InspectFor(way.Handle,"click "+names[0],out _);view=RequireView(way.Handle);}
        catch(Exception e)when((e is InvalidOperationException or ElementNotAvailableException) && e is not InputTakeoverException){return null;}
        var found=view.Items.Where(i=>i.Kind is "Button" or "SplitButton" or "CheckBox" or "RadioButton" or "MenuItem" && names.Contains(ProgramCommand.Label(Named(i)))).ToArray();
        // LibreOffice answers so slowly that the time for reading runs out before its last toolbar.
        if(found.Length==0 && view.Cut)found=LateButtons(way.Handle,view,names);
        if(ProgramCommand.Switches(way.Command.Act) && found.Length>0){
            var on=found.Select(i=>SwitchedOn(i.Element)).ToArray();
            // Pressing it again would turn it off.
            if(on.Contains(true) && !on.Contains(false))return way with{Refusal="It already is."};
        }
        return found.Length==1?way with{Button=(view.Items.IndexOf(found[0])+1).ToString(),View=view}:null;
    }
    // One question for all buttons at once instead of one for each part of the window.
    static Item[] LateButtons(nint h,View view,string[] names)
    {
        var cache=new CacheRequest();
        foreach(var property in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty,SelectionItemPattern.IsSelectedProperty})cache.Add(property);
        var kinds=new[]{ControlType.Button,ControlType.SplitButton,ControlType.CheckBox,ControlType.RadioButton,ControlType.MenuItem}.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray();
        var late=new List<Item>();
        try{
            using(cache.Activate())
                foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(new OrCondition(kinds),
                    new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new PropertyCondition(AutomationElement.IsEnabledProperty,true)))){
                    var c=a.Cached;string label=Clean(c.Name??"",72);
                    if(c.BoundingRectangle.IsEmpty || !names.Contains(ProgramCommand.Label(label)))continue;
                    late.Add(new(a,c.ControlType.ProgrammaticName.Replace("ControlType.",""),label,c.BoundingRectangle){ObservedName=c.Name??""});
                }
            // The same window as before, or there is nothing to offer.
            if(!ReferenceEquals(view,RequireView(h)))return [];
        }catch(Exception e)when((e is InvalidOperationException or ElementNotAvailableException or COMException) && e is not InputTakeoverException){return [];}
        view.Items.AddRange(late);
        return late.ToArray();
    }
    // OBS has an "Add" in each of its panels, and turns "Start Recording" into "Stop Recording" while it records.
    static ProgramWay? FromObs(ProgramWay way)
    {
        var act=way.Command.Act;View view;
        try{InspectFor(way.Handle,"click add",out _);view=RequireView(way.Handle);}
        catch(Exception e)when((e is InvalidOperationException or ElementNotAvailableException) && e is not InputTakeoverException){return null;}
        Item[] Buttons(string name)=>view.Items.Where(i=>i.Kind=="Button" && ProgramCommand.Label(Named(i))==name).ToArray();
        if(act==ProgramAct.PauseRecording){
            var pause=Buttons("pause recording");
            return pause.Length==1?way with{Button=(view.Items.IndexOf(pause[0])+1).ToString(),View=view}:
                Buttons("unpause recording").Length==1?way with{Refusal="The recording is already paused."}:
                Buttons("start recording").Length==1?way with{Refusal="OBS isn’t recording right now."}:null;
        }
        if(act is ProgramAct.StopRecording or ProgramAct.StopStreaming){
            string what=act==ProgramAct.StopRecording?"recording":"streaming";
            // While it runs, its own button is found by name as before.
            return Buttons("stop "+what).Length==0 && Buttons("start "+what).Length==1?way with{Refusal=$"OBS isn’t {what} right now."}:null;
        }
        string panel=act==ProgramAct.AddScene?"Scenes":"Sources";
        try{
            var add=Buttons("add").Where(i=>{
                var node=i.Element;
                for(int up=0;up<6 && (node=TreeWalker.ControlViewWalker.GetParent(node))!=null;up++)if(node.Current.Name is {Length:>0} name && node.Current.ControlType==ControlType.Pane)return name==panel;
                return false;
            }).ToArray();
            return add.Length==1?way with{Button=(view.Items.IndexOf(add[0])+1).ToString(),View=view}:null;
        }catch(ElementNotAvailableException){return null;}
    }
    static bool? SwitchedOn(AutomationElement a)
    {
        try{
            if(a.TryGetCurrentPattern(TogglePattern.Pattern,out var t))return ((TogglePattern)t).Current.ToggleState==ToggleState.On;
            if(a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s))return ((SelectionItemPattern)s).Current.IsSelected;
        }catch(ElementNotAvailableException){}
        return OlderState(a);
    }
    [StructLayout(LayoutKind.Sequential)] struct OlderPoint{public int X,Y;}
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromPoint(OlderPoint at,[MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible? found,[MarshalAs(UnmanagedType.Struct)] out object child);
    // LibreOffice says only through the older interface whether Bold is pressed. The part at that place has to have the same name.
    static bool? OlderState(AutomationElement a)
    {
        try{
            var box=a.Current.BoundingRectangle;string name=a.Current.Name??"";
            if(name.Length==0 || box.IsEmpty || a.Current.IsOffscreen)return null;
            var at=new OlderPoint{X=(int)(box.Left+box.Width/2),Y=(int)(box.Top+box.Height/2)};
            if(AccessibleObjectFromPoint(at,out var part,out object child)!=0 || part==null || part.get_accName(child??=0)!=name)return null;
            return part.get_accState(child) is int state?(state&0x18)!=0:null; // Pressed or ticked.
        }catch(Exception e)when(e is ElementNotAvailableException or COMException or ArgumentException or NotImplementedException or InvalidCastException){return null;}
    }
    static bool? SwitchState(nint h,ProgramAct act)
    {
        var states=new List<bool>();
        foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new OrCondition(new[]{ControlType.Button,ControlType.SplitButton,ControlType.CheckBox,ControlType.RadioButton}.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray())))
            if(ProgramCommand.ButtonNames(act).Contains(ProgramCommand.Label(a.Current.Name??"")) && SwitchedOn(a) is bool on)states.Add(on);
        return states.Count==0 || states.Distinct().Count()>1?null:states[0];
    }
    static int? ZoomLevel(nint h)
    {
        var kinds=new[]{ControlType.Text,ControlType.Edit,ControlType.Button,ControlType.StatusBar}.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray();
        var names=new List<string>();
        foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new OrCondition(kinds)))names.Add(a.Current.Name??"");
        return ProgramCommand.Percent(names);
    }
    static bool Until(Func<bool> done,int ms,CancellationToken ct)
    {
        for(long end=Environment.TickCount64+ms;;){
            ct.ThrowIfCancellationRequested();
            try{if(done())return true;}catch(Exception e)when(Unreadable(e)){}
            if(Environment.TickCount64>=end)return false;
            ct.WaitHandle.WaitOne(50);
        }
    }
    // Another window of the same program that came forward.
    static nint Opened(ProgramWay way)
    {
        nint front=GetForegroundWindow();
        if(front==0 || front==way.Handle)return 0;
        GetWindowThreadProcessId(front,out uint pid);
        return pid==way.Process?front:0;
    }
    // The last look before a key: the same window, no password box, nobody typing.
    static void PressChord(nint h,uint process,Chord keys,CancellationToken ct,Action guard)
    {
        Focus(h);
        if(Check(h)!=process)throw Error("The window changed. I pressed nothing.");
        var focus=AutomationElement.FocusedElement;
        if(focus!=null && InWindow(h,focus) && focus.Current.IsPassword)throw Error("That’s a password box. I leave those to you.");
        guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
        int extended=keys.Key is 33 or 34 or 35 or 36 or 0x6F?1:0;
        var all=new List<Input>();
        if(keys.Ctrl)all.Add(Key(17));if(keys.Alt)all.Add(Key(18));if(keys.Shift)all.Add(Key(16));
        all.Add(Key(keys.Key,extended));all.Add(Key(keys.Key,extended|2));
        if(keys.Shift)all.Add(Key(16,2));if(keys.Alt)all.Add(Key(18,2));if(keys.Ctrl)all.Add(Key(17,2));
        Send(all.ToArray());
    }
    static void Start(ProgramWay way,CancellationToken ct,Action guard)
    {
        if(way.Button.Length>0){
            guard();
            Execute(way.Handle,"click",way.Button,0,0,ct,true,expectedView:way.View);
            return;
        }
        if(way.Keys is {} keys){PressChord(way.Handle,way.Process,keys,ct,guard);return;}
        Focus(way.Handle);guard();ct.ThrowIfCancellationRequested();RequireFocus(way.Handle);
        // The entry has to be the one that was read.
        var text=new StringBuilder(200);
        MenuText(way.Menu,(uint)way.Place,text,text.Capacity,0x400);
        if(Check(way.Handle)!=way.Process || MenuId(way.Menu,way.Place)!=way.Entry || !ProgramCommand.EntryFits(way.Command.Act,text.ToString(),way.Command.Text))throw Error("That menu changed. I pressed nothing.");
        // The message a program gets when somebody picks the entry.
        if(!PostCommand(way.Handle,0x111,(nint)way.Entry,0))throw Error("Windows blocked that menu entry.");
    }

    internal static string RunProgram(ProgramWay way,CancellationToken ct,Action guard)
    {
        if(way.Refusal.Length>0)return way.Refusal;
        nint h=way.Handle;var act=way.Command.Act;
        if(PlanMenuWalk(way,way.Program)!=null)return WalkMenus(way,ct,guard);
        if(act==ProgramAct.CopyAll)return CopyAll(way,ct,guard);
        if(act==ProgramAct.Find)return FindText(way,ct,guard);
        bool zooms=act is ProgramAct.ZoomIn or ProgramAct.ZoomOut or ProgramAct.ZoomReset || way.Program is "notepad" or "notepad++" && act is ProgramAct.TextBigger or ProgramAct.TextSmaller;
        int? level=zooms?ZoomLevel(h):null;
        if(ProgramCommand.Switches(act) && SwitchState(h,act)==true)return "It already is.";
        string title=Name(h);
        Start(way,ct,guard);
        string how=way.Keys is {} k?"pressed "+k.Name:way.Button.Length>0?"pressed the button":"used the menu entry";
        bool more=act is ProgramAct.ZoomIn or ProgramAct.TextBigger;
        bool seen=false;
        if(zooms)seen=level is {} before && Until(()=>ZoomLevel(h) is {} now && (act==ProgramAct.ZoomReset?now==100:more?now>before:now<before),900,ct);
        else if(ProgramCommand.Switches(act))seen=Until(()=>SwitchState(h,act)==true,900,ct);
        else if(act is ProgramAct.WrapOn or ProgramAct.WrapOff)seen=Until(()=>{RefreshMenu(h,MenuOf(h),way.Menu);return (MenuState(way.Menu,(uint)way.Place,0x400) is var s && s!=uint.MaxValue && ((s&8)!=0)==(act==ProgramAct.WrapOn));},900,ct);
        else if(act is ProgramAct.Print or ProgramAct.ExportPdf or ProgramAct.Export){
            string word=act==ProgramAct.Print?"print":"export|pdf|save";
            seen=Until(()=>Opened(way) is not 0 and var w && Regex.IsMatch(Name(w),$@"(?i)\b(?:{word})"),2500,ct);
        }
        else if(act==ProgramAct.Entry)return MenuWords.Said(way.Command.Text,way.App,MenuWords.Of(way.Command.Text) is {Window:true} or {Key:"save all"} && Until(()=>Opened(way)!=0,2500,ct));
        else if(act==ProgramAct.SaveKind)return Until(()=>Opened(way)!=0,2500,ct)?$"The save window is open. Choose {way.Command.Text} as the kind of file there.":$"I asked {way.App} for its save window, but couldn’t see it.";
        else if(act==ProgramAct.PauseRecording)return Until(()=>FromObs(way) is {Refusal:"The recording is already paused."},1500,ct)?"The recording is paused.":"I pressed Pause Recording in OBS, but couldn’t check the result.";
        else if(act==ProgramAct.AddScene)seen=Until(()=>Opened(way) is not 0 and var w && Regex.IsMatch(Name(w),"(?i)scene"),2500,ct);
        else if(act==ProgramAct.AddSource)seen=Until(()=>Opened(way)!=0 || OpenMenus(way.Process).Length>0,2500,ct);
        else if(act is ProgramAct.InsertTable or ProgramAct.InsertLink){
            string word=act==ProgramAct.InsertTable?"table":"(?:hyper)?link";
            seen=Until(()=>Opened(way) is not 0 and var w && Regex.IsMatch(Name(w),$@"(?i)\b{word}\b"),2500,ct);
        }
        else if(act is ProgramAct.NewTab or ProgramAct.NewFile or ProgramAct.NewPicture or ProgramAct.CloseTab){
            // A question about unsaved work also opens a window. That one belongs to the person.
            Until(()=>Opened(way)!=0 || Name(h)!=title,1500,ct);
            nint other=Opened(way);
            if(other!=0 && (OwnerOf(other,4)!=0 || AutomationClass(other)=="#32770"))return $"{way.App} opened a window with a question. I left the answer to you.";
            seen=other!=0 && act!=ProgramAct.CloseTab || other==0 && Name(h)!=title;
        }
        else if(act==ProgramAct.UpFolder && Until(()=>Name(h)!=title,1500,ct))return $"Went up to {Name(h)}.";
        else if(act==ProgramAct.Extract && Until(()=>Opened(way)!=0,2500,ct))return $"{way.App} asks where to put the files. Choose there.";
        else if(act==ProgramAct.SortBy)return $"I chose “{way.Command.Text}” in {way.App}’s sort menu.";
        if(act is ProgramAct.TextBigger or ProgramAct.TextSmaller && !zooms)return $"I {how} in {way.App} to make the selected text {(more?"bigger":"smaller")}. I couldn’t check the result.";
        return ProgramCommand.Said(act,way.App,seen,how);
    }
    static string CopyAll(ProgramWay way,CancellationToken ct,Action guard)
    {
        uint before=GetClipboardSequenceNumber();
        PressChord(way.Handle,way.Process,new("Ctrl+A",'A',true),ct,guard);
        if(ct.WaitHandle.WaitOne(150))ct.ThrowIfCancellationRequested();
        PressChord(way.Handle,way.Process,new("Ctrl+C",'C',true),ct,guard);
        return Until(()=>GetClipboardSequenceNumber()!=before,1200,ct)?$"Selected everything in {way.App} and copied it.":
            $"I pressed Ctrl+A and Ctrl+C in {way.App}, but nothing new was copied.";
    }

    static string FindText(ProgramWay way,CancellationToken ct,Action guard)
    {
        var was=AutomationElement.FocusedElement;
        Start(way,ct,guard);
        AutomationElement? box=null;nint place=0;
        Until(()=>{
            nint front=Opened(way) is not 0 and var w?w:way.Handle;
            var a=AutomationElement.FocusedElement;
            if(a==null || GetForegroundWindow()!=front || !InWindow(front,a) || a.Current.IsPassword || a.Current.ControlType!=ControlType.Edit && a.Current.ControlType!=ControlType.ComboBox)return false;
            // The document itself also takes words. Only a box that is called find, or sits in something called find, counts.
            // The cursor has to move there. A note in a window whose title begins with "Find" is not a search box.
            // A search box that was open already keeps the cursor. It counts when it sits in something called find.
            bool same=was!=null && front==way.Handle && Automation.Compare(was,a);
            var node=a;
            for(int i=0;i<4 && node!=null;i++,node=TreeWalker.ControlViewWalker.GetParent(node)){
                if(front==way.Handle && (node.Current.ControlType==ControlType.Window || node.Current.NativeWindowHandle==(int)way.Handle))return false;
                if(!(same && i==0) && Regex.IsMatch(node.Current.Name??"",@"(?i)^(?:find|search)\b") && (node.Current.ControlType!=ControlType.Document)){box=a;place=front;return true;}
                if(node.Current.ControlType==ControlType.Document)return false;
            }
            return false;
        },2000,ct);
        if(box==null)return $"I asked {way.App} to open its search, but couldn’t see the box for the words. You can type there.";
        guard();ct.ThrowIfCancellationRequested();RequireFocus(place);
        if(!Automation.Compare(box,AutomationElement.FocusedElement))throw Error("Focus changed before typing.");
        TypeOver(way.Command.Text);
        if(!Until(()=>Shows(box,way.Command.Text),900,ct))return $"I typed “{way.Command.Text}” in the search of {way.App}, but couldn’t check it.";
        // In these three, Enter in that box finds the next place and changes nothing.
        if(way.Program is not ("notepad" or "notepad++" or "soffice.bin"))return $"“{way.Command.Text}” is in the search of {way.App}.";
        guard();ct.ThrowIfCancellationRequested();RequireFocus(place);
        if(!Automation.Compare(box,AutomationElement.FocusedElement))throw Error("Focus changed before searching.");
        Send(Key(13),Key(13,2));
        return Until(()=>Selected(way.Handle,way.Command.Text),700,ct)?$"Found “{way.Command.Text}” in {way.App}.":$"I searched {way.App} for “{way.Command.Text}”.";
    }
    static void TypeOver(string text)
    {
        var keys=new List<Input>{Key(17),Key(65),Key(65,2),Key(17,2)};
        foreach(char ch in text){keys.Add(Key(0,4,ch));keys.Add(Key(0,6,ch));}
        Send(keys.ToArray());
    }
    static bool Shows(AutomationElement box,string text)=>box.TryGetCurrentPattern(ValuePattern.Pattern,out var p) && ((ValuePattern)p).Current.Value==text;
    static bool Selected(nint h,string text)
    {
        var paper=AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)));
        return paper!=null && paper.TryGetCurrentPattern(TextPattern.Pattern,out var p) && ((TextPattern)p).GetSelection().Any(r=>r.GetText(text.Length+2).Trim().Equals(text,StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Where a Save as window stands: the name is in, and Save was pressed, is refused, or waits for an answer.</summary>
    internal sealed record SaveStep(string Text,nint Window=0,bool Asks=false);
    // The name box and Save button of the Windows Save as window. The numbers are the same in every language.
    static AutomationElement? SaveBox(nint h)
    {
        if(h==0 || AutomationClass(h)!="#32770")return null;
        var root=AutomationElement.FromHandle(h);
        var box=root.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
            new OrCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"1001"),new PropertyCondition(AutomationElement.NameProperty,"File name:"))));
        return box!=null && !box.Current.IsPassword && SaveButton(h)!=null?box:null;
    }
    static AutomationElement? SaveButton(nint h)
    {
        var b=AutomationElement.FromHandle(h).FindFirst(TreeScope.Children,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new PropertyCondition(AutomationElement.AutomationIdProperty,"1")));
        return b!=null && Words(b.Current.Name??"")=="save"?b:null;
    }
    // The folder that the window shows. Null when it can't be told for certain.
    static string? SaveFolder(nint h)
    {
        foreach(AutomationElement bar in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ToolBar)))
            if(Regex.Match(bar.Current.Name??"","^Address: (.+)$") is {Success:true} m)return FolderPath(m.Groups[1].Value.Trim());
        return null;
    }
    static string? FolderPath(string shown)
    {
        string? path=shown switch{
            "Documents"=>Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Desktop"=>Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "Pictures"=>Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"Music"=>Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            "Videos"=>Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"Downloads"=>PcFiles.Downloads(),
            _=>Path.IsPathFullyQualified(shown)?shown:null};
        return path is {Length:>0} && Directory.Exists(path)?path:null;
    }
    static string[]? FilesIn(string? folder)
    {
        if(folder==null)return null;
        try{return Directory.EnumerateFileSystemEntries(folder).Select(f=>Path.GetFileName(f)!).ToArray();}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){return null;}
    }
    internal static SaveStep SaveAs(ProgramWay way,CancellationToken ct,Action guard)
    {
        if(way.Refusal.Length>0)return new(way.Refusal);
        nint window=way.Handle;
        if(!way.Dialog){
            Start(way,ct,guard);
            window=0;
            if(!Until(()=>(window=Opened(way))!=0 && SaveBox(window)!=null,5000,ct))
                return new(window!=0?$"{way.App} opened a window, but I couldn’t find its file name box. You can type “{way.Command.Text}” there.":$"I asked {way.App} for its Save as window, but couldn’t see one. Nothing is saved yet.");
        }
        var box=SaveBox(window) ?? throw Error("The Save as window changed. Nothing is saved.");
        guard();ct.ThrowIfCancellationRequested();Focus(window);RequireFocus(window);
        if(!box.Current.HasKeyboardFocus)box.SetFocus();
        if(!Until(()=>box.Current.HasKeyboardFocus,600,ct))return new("The Save as window is open, but the cursor didn’t go into the name box. You can type the name there.");
        if(way.Command.Place.Length>0){
            // A whole folder path in the name box, and Enter, goes to that folder. It saves nothing.
            if(FolderPath(way.Command.Place) is not {} place)return new($"I couldn’t find your {way.Command.Place} folder, so I saved nothing. The Save as window is open.");
            if(SaveFolder(window)!=place){
                guard();RequireFocus(window);TypeOver(place);
                if(!Until(()=>Shows(box,place),1200,ct))return new($"I couldn’t go to {way.Command.Place} in the Save as window, so I saved nothing.");
                guard();ct.ThrowIfCancellationRequested();RequireFocus(window);
                if(!box.Current.HasKeyboardFocus || !Directory.Exists(place))return new("The Save as window changed. Nothing is saved.");
                Send(Key(13),Key(13,2));
                if(!Until(()=>SaveFolder(window)==place,3000,ct))return new($"I couldn’t see the Save as window go to {way.Command.Place}, so I saved nothing.");
                box=SaveBox(window) ?? throw Error("The Save as window changed. Nothing is saved.");
                if(!box.Current.HasKeyboardFocus)box.SetFocus();
                if(!Until(()=>box.Current.HasKeyboardFocus,600,ct))return new($"The Save as window is at {way.Command.Place}, but the cursor didn’t go into the name box. You can type the name there.");
            }
        }
        guard();RequireFocus(window);
        TypeOver(way.Command.Text);
        if(!Until(()=>Shows(box,way.Command.Text),1200,ct))return new($"I typed “{way.Command.Text}” in the Save as window, but couldn’t check it, so I didn’t press Save.");
        return FinishSave(window,way.Process,way.Command.Text,false,ct,guard);
    }
    /// <summary>Presses Save only for a name that is still free. When the folder can't be read, that is a question first.</summary>
    internal static SaveStep FinishSave(nint window,uint process,string name,bool agreed,CancellationToken ct,Action guard)
    {
        if(!IsWindowVisible(window) || SaveBox(window) is not {} box || Check(window)!=process || !Shows(box,name))return new("The Save as window changed, so I didn’t press Save.");
        string? folder=SaveFolder(window);
        var files=FilesIn(folder);
        string where=folder==null?"":" in "+(Path.GetFileName(folder.TrimEnd('\\')) is {Length:>0} leaf?leaf:folder);
        if(files!=null && ProgramCommand.Taken(files,name))return new($"There is already something called “{name}”{where}. I didn’t press Save. Which other name should I use? Say “save this as” and the name.");
        if(files==null && !agreed)return new($"“{name}” is filled in, but I can’t check whether that name is already used in this folder. Should I press Save?",window,true);
        Focus(window);RequireFocus(window);
        var button=SaveButton(window);
        if(button==null || !button.Current.IsEnabled)return new($"“{name}” is filled in, but I couldn’t press Save.");
        void Last(){
            guard();ct.ThrowIfCancellationRequested();RequireFocus(window);
            if(!Shows(box,name) || SaveFolder(window)!=folder || FilesIn(folder) is {} now && ProgramCommand.Taken(now,name))throw Error("The name or folder changed, so I didn’t press Save.");
        }
        if(!NativeButton(window,button,ct,Last)){
            if(!button.TryGetCurrentPattern(InvokePattern.Pattern,out var press))return new($"“{name}” is filled in, but I couldn’t press Save.");
            Last();PressThrough(window,((InvokePattern)press).Invoke,ct);
        }
        if(folder!=null && Until(()=>FilesIn(folder) is {} now && ProgramCommand.Taken(now,name),5000,ct))return new($"Saved as “{name}”{where}.");
        nint front=GetForegroundWindow();
        GetWindowThreadProcessId(front,out uint owner);
        return new(owner==process && AutomationClass(front)=="#32770"?"The program is asking something before it saves. I left the answer to you.":$"I pressed Save for “{name}”, but couldn’t check that the file is there.");
    }
}

public partial class Popup
{
    /// <summary>Everyday commands in a program without a route of its own. Null when it is not known how that program does it.</summary>
    async System.Threading.Tasks.Task<string?> ProgramTurn(string q,IntPtr target,CancellationToken token)
    {
        if(target==0 || ProgramCommand.Read(q) is not {} command)return null;
        // "Find budget report" can also be about a file on this PC.
        if(command.Bare && FileRequest.Read(q,false,DateTime.Now)!=null)return null;
        if(await System.Threading.Tasks.Task.Run(()=>Desktop.PlanProgram(target,command,token),token) is not {} way)return null;
        return await Everyday(q,null,$"Do this in {way.App}?","Continue",async ct=>{
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            if(command.Act!=ProgramAct.SaveAs)return await System.Threading.Tasks.Task.Run(()=>Desktop.RunProgram(way,ct,RequireReadyToDispatch),ct);
            var step=await System.Threading.Tasks.Task.Run(()=>Desktop.SaveAs(way,ct,RequireReadyToDispatch),ct);
            if(step.Asks)Ask(new(null,0,null,false,Each:new(step.Text,async yes=>{
                await TaskCheckpoint(yes);RequireReadyToDispatch();State(2,"Acting");
                return (await System.Threading.Tasks.Task.Run(()=>Desktop.FinishSave(step.Window,way.Process,command.Text,true,yes,RequireReadyToDispatch),yes)).Text;
            })),45);
            return step.Text;
        },token);
    }
}
