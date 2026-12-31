using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>
/// The way through the menus of a program that gives Windows no names for its buttons. Keys are the underlined letters of the menus.
/// Every step is checked: a menu has to open for each letter but the last, and all of them have to close after the last.
/// Letters go to an open menu and never into a document, which a plain shortcut such as P for GIMP's paintbrush could.
/// </summary>
internal sealed record MenuWalk(string Keys,string Menu,string Entry)
{
    // GIMP 3's own menu files. P is shared with another tool in that menu, so GIMP only marks the first, which is the paintbrush.
    internal static MenuWalk? Gimp(ProgramCommand c)=>(c.Act,c.Text) switch{
        (ProgramAct.ZoomIn,_)=>new("VZI","View","Zoom In"),
        (ProgramAct.ZoomOut,_)=>new("VZO","View","Zoom Out"),
        (ProgramAct.BlackAndWhite,_)=>new("IMG","Image","Grayscale"),
        (ProgramAct.FlipAcross,_)=>new("ITH","Image","Flip Horizontally"),
        (ProgramAct.FlipDown,_)=>new("ITV","Image","Flip Vertically"),
        (ProgramAct.Tool,"paintbrush")=>new("TPP\r","Tools","Paintbrush"),
        (ProgramAct.Tool,"eraser")=>new("TPE","Tools","Eraser"),
        (ProgramAct.Tool,"pencil")=>new("TPN","Tools","Pencil"),
        (ProgramAct.Tool,"bucket fill")=>new("TPB","Tools","Bucket Fill"),
        (ProgramAct.Entry,var key)=>MenuWords.Gimp(key),
        (ProgramAct.Menu,var name)=>name switch{"filters"=>new("R","Filters",""),"file" or "edit" or "select" or "view" or "image" or "layer" or "colors" or "tools" or "windows" or "help"=>new(name[..1].ToUpperInvariant(),char.ToUpperInvariant(name[0])+name[1..],""),_=>null},
        _=>null};
    /// <summary>VLC tells the names of its entries once a menu is open. They also say whether it plays: the entry is Pause while it does and Play while it doesn't.</summary>
    internal static MenuWalk[] Vlc(ProgramAct act,string text="")=>act switch{
        ProgramAct.Entry=>MenuWords.Vlc(text),
        ProgramAct.Pause=>[new("L","Playback","pause")],ProgramAct.Play=>[new("L","Playback","play")],
        ProgramAct.StopPlaying=>[new("L","Playback","stop")],ProgramAct.NextItem=>[new("L","Playback","next")],ProgramAct.PreviousItem=>[new("L","Playback","previous")],
        // Without a video only the window itself can fill the screen.
        ProgramAct.FullScreen=>[new("V","Video","fullscreen"),new("I","View","fullscreen interface")],
        ProgramAct.Playlist=>[new("I","View","playlist")],
        _=>[]};
    internal static bool Media(ProgramAct act)=>act is ProgramAct.Pause or ProgramAct.Play or ProgramAct.StopPlaying or ProgramAct.NextItem or ProgramAct.PreviousItem or
        ProgramAct.FullScreen or ProgramAct.LeaveFullScreen or ProgramAct.Playlist or ProgramAct.Repeat;
    internal static bool Picture(ProgramAct act)=>act is ProgramAct.BlackAndWhite or ProgramAct.FlipAcross or ProgramAct.FlipDown or ProgramAct.Tool or ProgramAct.Menu;
    /// <summary>
    /// Whether GIMP's menus are English, decided the way GIMP itself does: its own setting first, then these variables, then the language of Windows.
    /// Its entries can't be read, and in another language the same letter can be another entry. In doubt this says no.
    /// </summary>
    internal static bool GimpEnglish(IEnumerable<string> settings,IEnumerable<string?> variables,int windows)
    {
        static bool English(string language)=>Regex.IsMatch(language,"(?i)^(?:en(?:[_.@-].*)?|c(?:\\..*)?|posix)$");
        var own=settings.Select(text=>Regex.Matches(text,@"(?m)^\s*\(language\s+""([^""]*)""\s*\)").LastOrDefault()?.Groups[1].Value??"").ToArray();
        if(own.Any(l=>l!="" && !English(l)))return false;
        if(own.Length>0 && own.All(l=>l!=""))return true;
        var set=variables.Where(v=>!string.IsNullOrEmpty(v)).ToArray();
        // LANGUAGE can list several, and the first one counts.
        return set.Length>0?set.All(v=>English(v!.Split(':')[0])):(windows&0x3FF)==9;
    }
    /// <summary>"Pause Space", "Media Alt+M" and "Playlist Ctrl+L" carry the key behind the name.</summary>
    internal static string Label(string name)=>ProgramCommand.Label(Regex.Replace(name,@"\s+(?:(?:Ctrl|Alt|Shift)\+\S.*|F\d{1,2}|Space|Esc|[A-Z])$",""));
}

public static partial class Desktop
{
    [StructLayout(LayoutKind.Sequential)] struct WalkBox{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] struct WalkScreen{public int Size;public WalkBox Whole,Work;public int Flags;}
    [DllImport("user32.dll",EntryPoint="GetWindowRect")] static extern bool WalkRect(nint h,out WalkBox box);
    [DllImport("user32.dll",EntryPoint="MonitorFromWindow")] static extern nint WalkMonitor(nint h,uint flags);
    [DllImport("user32.dll",EntryPoint="GetMonitorInfoW")] static extern bool WalkInfo(nint monitor,ref WalkScreen info);

    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int WalkStyle(nint h,int which);

    static nint[] WindowsOfProcess(uint process)
    {
        var all=new List<nint>();
        EnumWindows((h,_)=>{
            if(IsWindowVisible(h)){GetWindowThreadProcessId(h,out uint pid);if(pid==process)all.Add(h);}
            return true;
        },IntPtr.Zero);
        return all.ToArray();
    }
    // A menu is a small window of its own. The words in its class are those of the two toolkits, GTK and Qt.
    static nint[] OpenMenus(uint process)=>WindowsOfProcess(process).Where(h=>Regex.IsMatch(AutomationClass(h),"^gdk(?:Window|Surface)Temp|QWindow(?:Popup|ToolTip)")&&!AutomationClass(h).Contains("ToolTip")).ToArray();
    static bool CoversScreen(nint h)
    {
        var info=new WalkScreen{Size=Marshal.SizeOf<WalkScreen>()};
        // A maximized window with a hidden taskbar covers the screen too, but it keeps its title bar.
        return (WalkStyle(h,-16)&0xC00000)!=0xC00000 && WalkRect(h,out var r) && WalkInfo(WalkMonitor(h,2),ref info) && r.Left<=info.Whole.Left && r.Top<=info.Whole.Top && r.Right>=info.Whole.Right && r.Bottom>=info.Whole.Bottom;
    }
    static bool FillsAny(uint process)=>WindowsOfProcess(process).Any(CoversScreen);
    // A menu opened with the keyboard can become the window in front. It still belongs to the program.
    static bool MenuInFront(ProgramWay way)=>GetForegroundWindow() is var front && (front==way.Handle || OpenMenus(way.Process).Contains(front));
    static void RequireMenu(ProgramWay way){if(!MenuInFront(way))RequireFocus(way.Handle);}
    // Only while a menu is open. Without one, Escape means something else.
    static void CloseMenus(ProgramWay way,nint[] before)
    {
        for(int i=0;i<5 && MenuInFront(way) && OpenMenus(way.Process).Except(before).Any();i++){SendEscape();Thread.Sleep(120);}
    }
    static void MenuKey(ProgramWay way,char key,CancellationToken ct,Action guard)
    {
        guard();ct.ThrowIfCancellationRequested();RequireMenu(way);
        Send(Key(key),Key(key,2));
    }

    /// <summary>Programs whose buttons have no names. Null when this program or request is not one of them.</summary>
    static ProgramWay? PlanMenuWalk(ProgramWay way,string process)=>process switch{
        "vlc" when MenuWalk.Media(way.Command.Act) || way.Command.Act==ProgramAct.Entry && MenuWords.Vlc(way.Command.Text).Length>0=>way,
        "gimp-3" when MenuWalk.Gimp(way.Command)!=null && EnglishGimp()=>way,
        _=>null};
    [DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();
    static bool EnglishGimp()
    {
        // Its settings are somewhere else then.
        if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GIMP3_DIRECTORY")))return false;
        try{
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"GIMP");
            var files=Directory.Exists(folder)?Directory.GetDirectories(folder,"3.*").Select(d=>Path.Combine(d,"gimprc")).Where(File.Exists).Select(File.ReadAllText).ToArray():[];
            return MenuWalk.GimpEnglish(files,new[]{"LANGUAGE","LC_ALL","LC_MESSAGES","LANG"}.Select(Environment.GetEnvironmentVariable),GetUserDefaultUILanguage());
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}
    }

    static string WalkMenus(ProgramWay way,CancellationToken ct,Action guard)=>way.Program=="vlc"?WalkVlc(way,ct,guard):WalkGimp(way,MenuWalk.Gimp(way.Command)!,ct,guard);

    static string WalkGimp(ProgramWay way,MenuWalk walk,CancellationToken ct,Action guard)
    {
        string title=Name(way.Handle);
        // The same letters mean other things in a window of its own, such as the start or welcome window.
        if(!title.Contains("GIMP") && title!="GNU Image Manipulation Program" || Regex.IsMatch(title,"(?i)^(?:GIMP Startup|Welcome to)"))return "GIMP is showing another window in front. Close that one first, then ask again.";
        bool picture=title!="GNU Image Manipulation Program";
        if(!picture && way.Command.Act is not (ProgramAct.Menu or ProgramAct.Tool))return "There’s no picture open in GIMP yet.";
        if(way.Command.Act==ProgramAct.BlackAndWhite && Regex.IsMatch(title,@"(?i)\(gr[ae]y"))return "It’s already black and white.";
        var before=OpenMenus(way.Process);
        PressChord(way.Handle,way.Process,new("Alt+"+walk.Keys[0],walk.Keys[0],Alt:true),ct,guard);
        if(!Until(()=>OpenMenus(way.Process).Except(before).Any(),1500,ct))return $"I asked GIMP for its {walk.Menu} menu, but it didn’t open.";
        if(walk.Keys.Length==1)return $"The {walk.Menu} menu is open.";
        try{
            for(int i=1;i<walk.Keys.Length;i++){
                int open=OpenMenus(way.Process).Except(before).Count();
                // A mark without a choice: Enter takes it. When the letter chose already, no menu is left and Enter must not be pressed.
                if(open==0)break;
                MenuKey(way,walk.Keys[i],ct,guard);
                bool last=i>=walk.Keys.TrimEnd('\r').Length-1;
                if(!last && !Until(()=>OpenMenus(way.Process).Except(before).Count()>open,1200,ct))return $"I couldn’t find “{walk.Entry}” in GIMP’s {walk.Menu} menu, so I changed nothing.";
                if(last)Until(()=>!OpenMenus(way.Process).Except(before).Any(),walk.Keys.EndsWith('\r') && i<walk.Keys.Length-1?500:1500,ct);
            }
            if(OpenMenus(way.Process).Except(before).Any())return $"“{walk.Entry}” can’t be chosen in GIMP right now, so I changed nothing.";
        }finally{CloseMenus(way,before);}
        if(way.Command.Act==ProgramAct.BlackAndWhite && Until(()=>Regex.IsMatch(Name(way.Handle),@"(?i)\(gr[ae]y"),2500,ct))return "The picture is black and white now.";
        // GIMP puts a star before the name of a picture that has changed.
        if(way.Command.Act is ProgramAct.FlipAcross or ProgramAct.FlipDown && !title.StartsWith('*') && Until(()=>Name(way.Handle).StartsWith('*'),2500,ct))return "Flipped the picture.";
        return $"I chose “{walk.Entry}” in GIMP’s {walk.Menu} menu.";
    }

    static string WalkVlc(ProgramWay way,CancellationToken ct,Action guard)
    {
        var act=way.Command.Act;
        if(act==ProgramAct.LeaveFullScreen){
            if(!FillsAny(way.Process))return "VLC isn’t full screen.";
            guard();ct.ThrowIfCancellationRequested();RequireFocus(way.Handle);
            SendEscape(ct);
            if(Until(()=>!FillsAny(way.Process),1200,ct))return "VLC is no longer full screen.";
            // A window made full screen from the View menu has its own key.
            guard();ct.ThrowIfCancellationRequested();RequireFocus(way.Handle);
            Send(Key(122),Key(122,2));
            return Until(()=>!FillsAny(way.Process),1200,ct)?"VLC is no longer full screen.":"I pressed Escape and F11 in VLC, but it still fills the screen.";
        }
        if(act==ProgramAct.Repeat){
            // A letter would go into the playlist's search box.
            if(AutomationElement.FocusedElement is {} focus && focus.Current.ControlType==ControlType.Edit)return "The cursor is in a text box in VLC, so I pressed nothing.";
            guard();ct.ThrowIfCancellationRequested();RequireFocus(way.Handle);
            Send(Key('L'),Key('L',2));
            return "I pressed L in VLC. It steps from repeat all to repeat one to off.";
        }
        if(act==ProgramAct.FullScreen && FillsAny(way.Process))return "VLC is already full screen.";
        if(act==ProgramAct.Playlist && PlaylistShown(way.Handle))return "The playlist is already open.";
        string title=Name(way.Handle);
        string answer="I couldn’t find that in VLC’s menus.";
        foreach(var walk in MenuWalk.Vlc(act,way.Command.Text)){
            var before=OpenMenus(way.Process);
            PressChord(way.Handle,way.Process,new("Alt+"+walk.Keys,walk.Keys[0],Alt:true),ct,guard);
            nint menu=0;AutomationElement[] items=[];
            // The names come a moment after the window.
            Until(()=>{
                menu=OpenMenus(way.Process).Except(before).FirstOrDefault();
                if(menu==0)return false;
                items=AutomationElement.FromHandle(menu).FindAll(TreeScope.Subtree,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem)).Cast<AutomationElement>().ToArray();
                return items.Length>0;
            },1800,ct);
            try{
                if(items.Length==0){answer=$"I asked VLC for its {walk.Menu} menu, but couldn’t read it.";continue;}
                // The entry for a video can also be chosen while a song plays. Then nothing would happen.
                if(walk.Entry=="fullscreen" && !items.Any(i=>MenuWalk.Label(i.Current.Name??"")=="video track" && i.Current.IsEnabled))continue;
                var found=items.Where(i=>MenuWalk.Label(i.Current.Name??"")==walk.Entry).ToArray();
                if(found.Length==0){
                    string other=act==ProgramAct.Pause?"play":act==ProgramAct.Play?"pause":"";
                    if(other!="" && items.Any(i=>MenuWalk.Label(i.Current.Name??"")==other))return act==ProgramAct.Pause?"VLC isn’t playing right now.":"VLC is already playing.";
                    continue;
                }
                if(found.Length>1)continue;
                if(!found[0].Current.IsEnabled){answer=act==ProgramAct.StopPlaying?"Nothing is playing in VLC.":$"“{walk.Entry}” is turned off in VLC right now.";continue;}
                if(!found[0].TryGetCurrentPattern(InvokePattern.Pattern,out var press)){answer=$"VLC doesn’t let me choose “{walk.Entry}” in its {walk.Menu} menu.";continue;}
                guard();ct.ThrowIfCancellationRequested();RequireMenu(way);
                ((InvokePattern)press).Invoke();
            }finally{Until(()=>!OpenMenus(way.Process).Except(before).Any(),400,default);CloseMenus(way,before);}
            string chose=$"I chose “{walk.Entry}” in VLC’s {walk.Menu} menu";
            return act switch{
                ProgramAct.StopPlaying=>Until(()=>Name(way.Handle)=="VLC media player",1500,ct)?"Stopped.":chose+".",
                ProgramAct.FullScreen=>Until(()=>FillsAny(way.Process),2000,ct)?"VLC is full screen.":chose+", but it doesn’t fill the screen.",
                ProgramAct.Playlist=>Until(()=>PlaylistShown(way.Handle),1500,ct)?"The playlist is open.":chose+".",
                ProgramAct.NextItem or ProgramAct.PreviousItem=>Until(()=>Name(way.Handle)!=title,1500,ct)?$"Now playing {Regex.Replace(Name(way.Handle),@" - VLC media player$","")}.":chose+".",
                _=>chose+"."};
        }
        return answer;
    }
    static bool PlaylistShown(nint h)
    {
        foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Tree),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.List))))
            if(!a.Current.IsOffscreen && a.Current.BoundingRectangle is {IsEmpty:false,Height:>60})return true;
        return false;
    }
}
