using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// Double-click, right-click and drag. Only on controls that were read from the window, never on bare coordinates.
public static partial class Desktop
{
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);

    // Every step asks what is in front. The same moment is used to see whether the person may have said stop.
    sealed class WindowsMouse(Action? ready):IMouseWire
    {
        // Windows reports and takes the physical buttons, so a left-handed mouse needs the other one.
        readonly bool swapped=GetSystemMetrics(23)!=0;
        bool Physical(bool right)=>right!=swapped;
        int Code(bool right)=>Physical(right)?2:1;
        public Point? Where()=>GetCursorPos(out var p)?p:null;
        public bool Down(bool right)=>GetAsyncKeyState(Code(right))<0;
        public bool Others(bool? holding){
            int own=holding is bool right?Code(right):0;
            for(int key=1;key<=254;key++)
                if(key!=own && GetAsyncKeyState(key)<0)return true;
            return false;
        }
        public nint Front(){ready?.Invoke();return GetForegroundWindow();}
        public bool Send(Point? to,bool? press,bool right){
            var inputs=new List<Input>(2);
            if(to is {} p){
                var (x,y)=MouseGesture.Absolute(p,new(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79)));
                // Move, absolute, over all displays, and every point on its own.
                inputs.Add(new Input{MouseX=x,MouseY=y,MouseFlags=0x1|0x8000|0x4000|0x2000});
                ear?.Tally.Own(p);
            }
            if(press is bool down)inputs.Add(Mouse(Physical(right)?(down?0x8:0x10):(down?0x2:0x4)));
            return inputs.Count==0 || SendInput((uint)inputs.Count,inputs.ToArray(),40)==inputs.Count;
        }
        public void Wait(int ms)=>Thread.Sleep(ms);
        public long Now=>Environment.TickCount64;
        MouseEar? ear;
        public IDisposable? Listen(Point at){Helper.Ready();return ear=MouseEar.Start(at);}
        public void Guard(MouseGuard.Hold? hold)=>Helper.Tell(hold);
        public Point? Taken()=>ear?.Tally.Taken;
        public bool Pressed(bool right)=>ear?.Tally.Pressed(Physical(right)?2:1)==true;
        [StructLayout(LayoutKind.Sequential)] struct ThreadState{public int Size,Flags;public nint Active,Focus,Capture,Menu,MoveSize,Caret;public int Left,Top,Right,Bottom;}
        [DllImport("user32.dll",EntryPoint="GetGUIThreadInfo")] static extern bool ReadThread(uint thread,ref ThreadState state);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="GetClassNameW")] static extern int KindOf(nint h,System.Text.StringBuilder name,int n);
        // Windows' own drag holds the mouse with a hidden window of its own in the program where it began.
        public bool Dragging(nint window){
            var from=source!=0?source:window;var state=new ThreadState{Size=Marshal.SizeOf<ThreadState>()};
            if(from==0 || !ReadThread(GetWindowThreadProcessId(from,out _),ref state) || state.Capture==0)return false;
            var kind=new System.Text.StringBuilder(64);KindOf(state.Capture,kind,64);
            MouseTrace?.Invoke("drag held by "+kind);
            return kind.ToString()=="CLIPBRDWNDCLASS";
        }
        [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool Post(nint h,uint message,nint a,nint b);
        nint source; // The exact part that was pressed. Its own thread runs the drag.
        public nint Under(Point p){
            var top=TopAt(p);
            if(source==0)source=WindowFromPoint(p);
            return top;
        }
        // Windows' own drag looks for this message itself, wherever the keyboard is.
        public void Cancel(nint window){
            var to=source!=0 && GetAncestor(source,2)==window?source:window;
            if(to==0)return;
            Post(to,0x100,27,0x00010001);Post(to,0x101,27,unchecked((nint)0xC0010001));
        }
    }

    /// <summary>What the helper does: it waits for the pipe to close and lets go of what was still held.</summary>
    internal static void GuardMouse(){if(MouseGuard.Listen(Console.In) is {} held)MouseGuard.LetGo(new WindowsMouse(null),held);}

    /// <summary>Starts the helper when a gesture begins and lets it end 20 seconds after the last one. Without a helper everything else goes on as before.</summary>
    static class Helper
    {
        static readonly object gate=new();
        static System.Diagnostics.Process? helper;static Task? starting;static long used;
        // A slow drag can take longer than this. Its helper stays, because its end means "let go".
        static bool held;
        static readonly Timer rest=new(_=>{lock(gate)if(helper!=null && !held && Environment.TickCount64-used>=20_000)End();},null,5000,5000);
        internal static void Ready(){
            // Only GODVIEW itself can be the helper. In a test another program would be started.
            if(Environment.ProcessPath is not {} own || !Path.GetFileNameWithoutExtension(own).Equals(typeof(Desktop).Assembly.GetName().Name,StringComparison.OrdinalIgnoreCase))return;
            lock(gate){
                used=Environment.TickCount64;
                if(starting is {IsCompleted:false} || helper is {HasExited:false})return;
                starting=Task.Run(()=>{
                    try{
                        var made=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(own,MouseGuard.Argument){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
                        lock(gate){helper?.Dispose();helper=made;used=Environment.TickCount64;}
                    }catch(Exception e)when(e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException){}
                });
            }
            GC.KeepAlive(rest);
        }
        internal static void Tell(MouseGuard.Hold? hold){
            try{
                if(hold!=null)starting?.Wait(400);
                System.Diagnostics.Process? to;lock(gate){to=helper;used=Environment.TickCount64;held=hold!=null;}
                if(to==null)return;
                // A helper that hangs must never hold up the mouse.
                if(!Task.Run(()=>{to.StandardInput.WriteLine(MouseGuard.Say(hold));to.StandardInput.Flush();}).Wait(200))Drop(to);
            }catch(Exception e)when(e is AggregateException or InvalidOperationException or IOException){System.Diagnostics.Process? bad;lock(gate)bad=helper;if(bad!=null)Drop(bad);}
        }
        // Ended, not only forgotten: a late "hold" would stay with it, and closing its pipe means "let go".
        static void Drop(System.Diagnostics.Process which){
            lock(gate)if(helper==which)helper=null;
            try{which.Kill();}catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            which.Dispose();
        }
        static void End(){try{helper!.StandardInput.Close();}catch(Exception e)when(e is InvalidOperationException or IOException){}helper?.Dispose();helper=null;}
    }

    /// <summary>
    /// Hears the person's own mouse while GODVIEW holds it, for a few seconds at most. Windows only sends a copy of each movement here.
    /// It is not a hook: nothing waits for it, so it can't slow the mouse down or lock it. Without it, the position is still checked at every step.
    /// </summary>
    sealed class MouseEar:IDisposable
    {
        internal readonly MouseTally Tally;
        readonly Thread thread;readonly ManualResetEventSlim ready=new();
        uint id;volatile bool heard,gone;
        static readonly object one=new();static MouseEar? newest;
        MouseEar(Point at){
            Tally=new(at);
            thread=new(Run){IsBackground=true,Priority=ThreadPriority.AboveNormal,Name="Mouse takeover"};
        }
        internal static MouseEar? Start(Point at){
            var ear=new MouseEar(at);
            ear.thread.Start();
            if(ear.ready.Wait(500) && ear.heard)return ear;
            ear.Dispose();return null;
        }
        void Run(){
            id=GetCurrentThreadId();Interlocked.MemoryBarrier();
            var window=new Window(this);
            try{
                window.CreateHandle(new(){Caption="Godview mouse takeover",Parent=-3}); // Never on the screen.
                lock(one){
                    heard=RegisterRawInputDevices([new(){Page=1,Usage=2,Flags=0x100,Target=window.Handle}],1,Marshal.SizeOf<RawDevice>());
                    if(heard)newest=this;
                }
                ready.Set();
                while(heard && !gone && GetMessage(out var m,0,0,0)>0)DispatchMessage(ref m);
            }
            // Without this, a fault here would end all of GODVIEW. The position is still checked at every step.
            catch(Exception e){System.Diagnostics.Debug.WriteLine(e);heard=false;}
            finally{
                ready.Set();
                // A listener that ends late must not switch off the one after it.
                lock(one)if(newest==this){newest=null;RegisterRawInputDevices([new(){Page=1,Usage=2,Flags=1}],1,Marshal.SizeOf<RawDevice>());}
                try{window.DestroyHandle();}catch(Exception e){System.Diagnostics.Debug.WriteLine(e);}
            }
        }
        // What GODVIEW sends has no device and names a place. The person's mouse has a device, or says how far it went.
        void Hear(nint input){
            var data=new byte[96];int size=data.Length;
            if(GetRawInputData(input,0x10000003,data,ref size,24)<48 || BitConverter.ToInt32(data,0)!=0)return;
            bool device=BitConverter.ToInt64(data,8)!=0,place=(BitConverter.ToUInt16(data,24)&1)!=0;
            int buttons=BitConverter.ToUInt16(data,28),dx=BitConverter.ToInt32(data,36),dy=BitConverter.ToInt32(data,40);
            // A pen or a remote desktop names a place too. The check of the position sees those.
            if(place)dx=dy=0;
            if(dx!=0 || dy!=0 || device && buttons!=0)Tally.Theirs(dx,dy,device && buttons!=0,((buttons&3)!=0?1:0)|((buttons&12)!=0?2:0));
        }
        public void Dispose(){
            // On a busy PC the thread may not have begun yet. It would listen for good then, because nobody ends it a second time.
            gone=true;Interlocked.MemoryBarrier();
            if(id!=0)PostThreadMessage(id,0x12,0,0);
            thread.Join(300);
        }
        sealed class Window(MouseEar ear):System.Windows.Forms.NativeWindow
        {
            protected override void WndProc(ref System.Windows.Forms.Message m){
                if(m.Msg==0xFF)ear.Hear(m.LParam);
                base.WndProc(ref m);
            }
        }
        [StructLayout(LayoutKind.Sequential)] struct RawDevice{public ushort Page,Usage;public uint Flags;public nint Target;}
        [StructLayout(LayoutKind.Sequential)] struct ThreadMessage{public nint Window;public uint Id;public nint A,B;public uint Time;public Point At;public uint More;}
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RawDevice[] devices,int count,int size);
        [DllImport("user32.dll")] static extern int GetRawInputData(nint input,uint command,byte[] data,ref int size,int header);
        [DllImport("user32.dll")] static extern int GetMessage(out ThreadMessage m,nint h,uint first,uint last);
        [DllImport("user32.dll")] static extern nint DispatchMessage(ref ThreadMessage m);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread,uint message,nint a,nint b);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    }

    static bool MouseKind(string act,Item item)=>act switch{
        // A second click on a button would press it twice.
        "double"=>item.Kind is "ListItem" or "DataItem" or "TreeItem" or "Edit" or "Document" or "Image" or "Custom" || item.Cell,
        "right"=>item.Kind is not ("MenuItem" or "ScrollBar" or "Thumb" or "Menu"),
        _=>item.Kind is "ListItem" or "DataItem" or "TreeItem" or "TabItem" or "Image" or "Custom" or "Button" or "Hyperlink" || item.Cell
    };
    static bool DropKind(Item item)=>item.Kind is "ListItem" or "DataItem" or "TreeItem" or "TabItem" or "Custom" or "List" or "Tree" or "DataGrid" or "Table" or "Image" or "Edit" or "Document" or "Button" or "Hyperlink" || item.Cell;
    // Full match first. A file name may be said without its ending.
    static Item[] Called(View view,string name,Func<Item,bool> fits){
        foreach(string spelling in MouseWords.Spellings(name)){
            string wanted=Words(spelling);
            if(wanted.Length==0)continue;
            bool Whole(Item i)=>Words(Named(i))==wanted;
            bool Stem(Item i)=>MouseWords.Extension(Named(i)) is {Length:>0} ext && Words(Named(i)[..^(ext.Length+1)])==wanted;
            foreach(var same in new Func<Item,bool>[]{Whole,Stem}){
                var found=view.Items.Where(i=>fits(i) && same(i)).ToArray();
                if(found.Length>0)return Single(found);
            }
            // "a.txt" is called "a" in File Explorer. The file itself must have exactly the name that was said.
            if(MouseWords.Extension(spelling) is {Length:>0} hidden && ProcessName(view.Pid)=="explorer"){
                string bare=Words(spelling.Trim()[..^(hidden.Length+1)]);
                var found=view.Items.Where(i=>fits(i) && Words(Named(i))==bare && ExplorerEntry(view,i) is {} real && Words(Path.GetFileName(real))==wanted).ToArray();
                if(found.Length>0)return Single(found);
            }
        }
        return [];
    }
    static class Memo{internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<View,string> explorerFolders=new();}
    /// <summary>The full path of an item in the folder that File Explorer shows. Null in a search, for This PC, and when more than one file fits.</summary>
    static string? ExplorerEntry(View view,Item item){
        if(item.Kind is not ("ListItem" or "DataItem"))return null;
        try{
            string folder=Memo.explorerFolders.GetValue(view,v=>ExplorerFolder(v.Window)??"");
            string name=Named(item).Trim();
            if(folder=="" || name=="" || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return null;
            // Hidden files are included, so two files that look alike are never taken for one.
            return MouseWords.RealName(name,Directory.EnumerateFileSystemEntries(folder,name+"*",new EnumerationOptions{AttributesToSkip=0}).Select(p=>Path.GetFileName(p)!)) is {} real?Path.Combine(folder,real):null;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException){return null;}
    }
    static string? ExplorerFolder(IntPtr h){
        try{
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
            var tabs=new List<(string,string)>();
            foreach(dynamic window in shell.Windows()){
                if((long)window.HWND!=h.ToInt64())continue;
                dynamic view=window.Document;
                tabs.Add(((string)view.Folder.Title,(string)view.Folder.Self.Path));
            }
            int at=tabs.Count==0?-1:VisibleExplorerTab(Name(h),tabs.ToArray());
            string path=at<0?"":tabs[at].Item2;
            return Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\") && Directory.Exists(path)?path:null;
        }catch(Exception e)when(e is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or ArgumentNullException or UnauthorizedAccessException){return null;}
    }
    // A row and the picture or cell inside it are one thing. Keep the outer one.
    static Item[] Single(Item[] found)=>found.Length<2?found:
        found.Where(i=>!found.Any(o=>!ReferenceEquals(o,i) && o.Rect.Contains(i.Rect) && (o.Rect!=i.Rect || Array.IndexOf(found,o)<Array.IndexOf(found,i)))).ToArray();

    /// <summary>The first step of "double-click X" and the like, straight from the person's words. Null leaves it to the planner.</summary>
    internal static Proposal? DirectMouse(IntPtr h,MouseWords words){
        var view=RequireView(h);
        string Id(Item i)=>(view.Items.IndexOf(i)+1).ToString();
        Proposal Ask(string why)=>new("stop",why,0,0);
        string Many(string name)=>$"I see more than one “{Clean(name,60)}” here. Which one do you mean?";
        if(words.Pointed && words.Act!="drag"){
            string id=PointedTarget(h).Value;
            return id==""?Ask("I can’t tell which item is under your mouse. Point at it, or say its name."):new(words.Act,id,0,0);
        }
        if(words.Act!="drag"){
            var found=Called(view,words.Name,i=>MouseKind(words.Act,i));
            return found.Length switch{0=>null,1=>new(words.Act,Id(found[0]),0,0),_=>Ask(Many(words.Name))};
        }
        (string From,string To,Item[] Source,Item[] Target)? best=null;
        foreach(var (from,to) in words.Drops){
            if(to=="")return Ask("Which place should I drop it on? Say its name.");
            var source=from==""?PointedTarget(h).Value is {Length:>0} under && int.TryParse(under,out int n)?[view.Items[n-1]]:[]:Called(view,from,i=>MouseKind("drag",i));
            var target=Called(view,to,DropKind).Where(t=>!source.Any(s=>ReferenceEquals(s,t))).ToArray();
            if(source.Length==0 || target.Length==0)continue;
            if(best!=null)return Ask("I can read that in two ways. Which item should I drag, and onto what?");
            best=(from,to,source,target);
        }
        if(best is not {} b)return null;
        if(b.Source.Length>1)return Ask(Many(b.From));
        if(b.Target.Length>1)return Ask(Many(b.To));
        return new("drag",Id(b.Source[0]),0,0){To=Id(b.Target[0])};
    }

    static string Without(string label)=>MouseWords.Extension(label) is {Length:>0} ext?label[..^(ext.Length+1)]:label;
    static bool SaidName(string goal,Item item)=>Mentions(goal,Named(item)) || Mentions(goal,Without(Named(item)));
    /// <summary>
    /// What a mouse step needs before it may run. Auto: the person named exactly this, and it is easily reversed.
    /// Ask: a card with a click. Refuse: it isn't done at all.
    /// </summary>
    internal sealed record MouseVerdict(bool Auto,string? Ask=null,string? Refuse=null,string Place="");
    internal static MouseVerdict JudgeMouse(IntPtr h,string act,string value,string to,string goal,MouseWords? words){
        var view=RequireView(h);
        MouseVerdict No(string why)=>new(false,Refuse:why);
        if(ResolveItem(h,value,0,0) is not {} item)return No("I need a control that I can read for that. I left your mouse alone.");
        if(!MouseKind(act,item))return No(act=="double"?"I only double-click files, items and text, not buttons.":"I can’t "+(act=="drag"?"drag":"right-click")+" that kind of control.");
        bool explorer=ProcessName(view.Pid)=="explorer";
        bool pointed=words is {Pointed:true} && act==words.Act && PointedTarget(h).Value==value;
        bool named=pointed || SaidName(goal,item) || words!=null && words.Act==act && act!="drag" && Called(view,words.Name,i=>MouseKind(act,i)) is [var only] && ReferenceEquals(only,item);
        string? file=explorer?ExplorerEntry(view,item):null;
        string label=Clean(file!=null?Path.GetFileName(file):Shown(item),60);
        named|=file!=null && Mentions(goal,Path.GetFileName(file));
        if(act=="right")return named?new(true):new(false,Ask:$"Right-click “{label}”? You didn’t name it.");
        if(act=="double"){
            if(item.Kind is "Edit" or "Document")return named?new(true):new(false,Ask:$"Double-click in “{label}”?");
            // In File Explorer only the file itself counts. The name on the screen can hide its ending.
            bool? shows=!explorer?MouseWords.OnlyShows(Named(item)):file==null?null:Directory.Exists(file)?true:MouseWords.OnlyShows(file);
            if(explorer && shows==null && (item.Kind=="TreeItem" || IsFolder(item)))shows=true;
            if(shows==false || shows==null && explorer)
                return new(false,Ask:$"Open “{label}”? "+(shows==false?"It could start a program.":"I can’t tell whether it is a folder, a file or a program."));
            if(LastingEffect(Shown(item)) || UnclearCommand(item.Kind,Shown(item)))return new(false,Ask:$"Double-click “{label}”? That could have a lasting effect.");
            return named?new(true):new(false,Ask:$"Open “{label}”? You didn’t name it.");
        }
        if(!int.TryParse(to,out _) || ResolveItem(h,to,0,0) is not {} target || ReferenceEquals(target,item))return No("Which place should I drop it on? Say its name.");
        if(!DropKind(target))return No("I can’t drop anything there.");
        string? into=explorer?ExplorerEntry(view,target):null;
        bool folder=into!=null && Directory.Exists(into);
        // One yes covers only this very place.
        string place=Clean(Shown(target),60),spot=target.Kind+" "+place+" "+(into??target.Rect.ToString());
        // Only the person decides where something is dropped, never the planner.
        var spoken=words is {Act:"drag"}?words.Drops.Select(d=>d.To).Where(t=>t!="").ToArray():[];
        bool there=spoken.Length>0?spoken.Any(t=>Called(view,t,DropKind).Any(i=>ReferenceEquals(i,target))):
            MouseWords.NamesPlace(Words(goal),Words(Named(target)));
        if(!there || Words(Named(target)).Length==0)return No($"You didn’t name “{place}” as the place, so I didn’t drop anything. Where should it go?");
        if(view.Items.Count(i=>DropKind(i) && Words(Named(i))==Words(Named(target)))>1)
            return new(false,Ask:$"Drag “{label}” onto “{place}”? I see more than one “{place}” and chose the {target.Kind} one.",Place:spot);
        string warn=LastingEffect(Named(target)) || Regex.IsMatch(Words(Named(target)),@"\b(?:bin|trash|junk|spam|archive|outbox|sent|shared|public|upload|uploads)\b")?" That could have a lasting effect.":"";
        if(target.Kind is "Edit" or "Document" or "Button" or "Hyperlink" && warn=="")warn=" It may do something with it right away.";
        // "All of them except beach": which ones stay is the person's to say.
        if(MouseWords.LeavesOut(goal))return new(false,Ask:$"Drag “{label}” onto “{place}”? You said that something should stay.");
        if(explorer && into!=null && !folder)return new(false,Ask:$"Drop “{label}” on “{Clean(Path.GetFileName(into),60)}”? That is not a folder. It could open or start something.");
        if(folder){
            if(StartsAlone(into!))warn=" What is in there starts together with Windows.";
            else if(CloudOf(into!) is {} cloud && (file==null || CloudOf(file)!=cloud))warn=" That folder is copied to the internet.";
            else if(MouseWords.SendsAway(Words(Path.GetFileName(into!))))warn=" That folder may be shared or copied to the internet.";
            else if(file!=null && Path.Exists(Path.Combine(into!,Path.GetFileName(file))))return new(false,Ask:$"Drag “{label}” onto “{place}”? Something with that name is already there.");
        }
        else if(explorer && warn=="")warn=" I can’t tell where that leads.";
        // Another program does what it likes with a drop, and nothing on the disk or on the screen says so before.
        else if(warn=="")warn=Shares.IsMatch(ProcessName(view.Pid)) || MouseWords.SendsAway(Words(Named(target)))?" It may send or share it right away.":" I can’t tell what this program does with it.";
        if(warn!="" || !named)return new(false,Ask:$"Drag “{label}” onto “{place}”?{warn}{(named?"":" You didn’t name that item.")}",Place:warn=="" || warn.EndsWith("does with it.")?spot:"");
        return new(true,Place:spot);
    }
    // Dropping something on a row of these can send it to a person or to a site.
    static readonly Regex Shares=new(@"^(?:whatsapp.*|telegram|discord|slack|ms-?teams|teams|signal|messenger|skype|zoom|outlook|olk|hxoutlook|thunderbird|chrome|msedge|brave|opera|vivaldi|firefox)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool Within(string path,string? parent)=>!string.IsNullOrEmpty(parent) && (path.TrimEnd('\\')+"\\").StartsWith(parent.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
    static bool StartsAlone(string path)=>Within(path,Environment.GetFolderPath(Environment.SpecialFolder.Startup)) || Within(path,Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
    static string? CloudOf(string path)=>new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial"}.Select(Environment.GetEnvironmentVariable)
        .Concat(new[]{"OneDrive","Dropbox","Google Drive","iCloudDrive"}.Select(n=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),n))).FirstOrDefault(p=>Within(path,p));

    /// <summary>A file on its way into a folder in File Explorer. The disk says whether it arrived, not the look of the window.</summary>
    internal sealed record DropWatch(string File,string Folder,DropWatch.Stamp? Before=null)
    {
        internal readonly record struct Stamp(DateTime Written,DateTime Created,long Size);
        internal static Stamp? Read(string path){var f=new FileInfo(path);return f.Exists?new(f.LastWriteTimeUtc,f.CreationTimeUtc,f.Length):null;}
        internal string Name=>Path.GetFileName(File);
        string Arrival=>Path.Combine(Folder,Name);
        string To=>$" into “{Path.GetFileName(Folder)}”.";
        /// <summary>One sentence with what really happened, or null when it can't be confirmed, or not yet.</summary>
        internal string? Look(){
            if(!Path.Exists(Arrival))return null;
            if(!Path.Exists(File))return $"Moved “{Name}”"+To;
            // Both are there. That is a finished copy only when it is new and nobody is writing it any more.
            if(Directory.Exists(Arrival))return Before==null && Whole(File,Arrival)?$"Copied “{Name}”"+To:null;
            if(Before is {} old && Read(Arrival) is {} now && now==old)return null;
            try{using var whole=new FileStream(Arrival,FileMode.Open,FileAccess.Read,FileShare.Read);}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){return null;}
            return Read(File)?.Size==Read(Arrival)?.Size?$"Copied “{Name}”"+To:null;
        }
    }
    // A folder that is still being copied is there from the first moment. Every file must be there, and nobody may be writing it.
    static bool Whole(string from,string to){
        try{
            int n=0;
            foreach(string file in Directory.EnumerateFiles(from,"*",SearchOption.AllDirectories)){
                if(++n>2000)return false;
                var copy=new FileInfo(Path.Combine(to,Path.GetRelativePath(from,file)));
                if(!copy.Exists || copy.Length!=new FileInfo(file).Length)return false;
                using var done=new FileStream(copy.FullName,FileMode.Open,FileAccess.Read,FileShare.Read);
            }
            return Directory.EnumerateDirectories(from,"*",SearchOption.AllDirectories).All(d=>Directory.Exists(Path.Combine(to,Path.GetRelativePath(from,d))));
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}
    }
    /// <summary>Null when this isn't a file and a folder in File Explorer. A name that is already there is remembered, so it isn't taken for the new one.</summary>
    internal static DropWatch? WatchDrop(IntPtr h,string value,string to){
        var view=RequireView(h);
        if(ProcessName(view.Pid)!="explorer" || ResolveItem(h,value,0,0) is not {} item || ResolveItem(h,to,0,0) is not {} target)return null;
        if(ExplorerEntry(view,item) is not {} file || ExplorerEntry(view,target) is not {} folder || !Directory.Exists(folder))return null;
        string there=Path.Combine(folder,Path.GetFileName(file));
        return new(file,folder,!Path.Exists(there)?null:DropWatch.Read(there)??default(DropWatch.Stamp));
    }
    internal static bool InExplorer(IntPtr h)=>ProcessName(RequireView(h).Pid)=="explorer";
    // A press on one of several selected items takes all of them along. The person named one.
    static void OnlyThis(Item item){
        static bool Alone(SelectionItemPattern.SelectionItemPatternInformation now)=>
            !now.IsSelected || now.SelectionContainer is not {} list || !list.TryGetCurrentPattern(SelectionPattern.Pattern,out var all) || ((SelectionPattern)all).Current.GetSelection().Length<2;
        if(!item.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var found))return;
        var pick=(SelectionItemPattern)found;
        if(Alone(pick.Current))return;
        pick.Select();
        for(int i=0;i<20;i++){if(pick.Current.IsSelected && Alone(pick.Current))return;Thread.Sleep(15);}
        throw Error("Several items are selected, and all of them would move. Select only that one, or none, and ask again.");
    }

    // Explorer hides file endings by default, so the name alone can't tell a folder from a program.
    static bool IsFolder(Item item){
        try{
            var type=item.Element.FindFirst(TreeScope.Children,new PropertyCondition(AutomationElement.AutomationIdProperty,"System.ItemTypeText"));
            return type!=null && Val(type).Equals("File folder",StringComparison.OrdinalIgnoreCase);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return false;}
    }

    internal static string DescribeMouse(IntPtr h,string act,string value,string to){
        var item=ResolveItem(h,value,0,0)??throw Error("I need a control that I can read for that.");
        string where=Name(h)+(Monitors().Length>1?" · "+DisplayLabel(h):"");
        if(act!="drag")return $"{(act=="double"?"Double-click":"Right-click")} {item.Kind} “{Shown(item)}” in {where}";
        var target=int.TryParse(to,out _)?ResolveItem(h,to,0,0):null;
        return target==null?throw Error("Which place should I drop it on? Say its name."):$"Drag {item.Kind} “{Shown(item)}” onto {target.Kind} “{Shown(target)}” in {where}";
    }

    // The empty part of a wide row belongs to the list, not to the item. Aim at its picture or name.
    static Point GrabPoint(View view,Item item){
        var r=item.Element.Current.BoundingRectangle;
        if((item.Kind is "ListItem" or "DataItem" or "TreeItem") && r.Width>r.Height*3)
            try{
                var part=TreeWalker.ControlViewWalker.GetFirstChild(item.Element);
                for(int i=0;i<8 && part!=null;i++,part=TreeWalker.ControlViewWalker.GetNextSibling(part)){
                    var c=part.Current;var b=c.BoundingRectangle;
                    if(c.ControlType!=ControlType.Text && c.ControlType!=ControlType.Edit && c.ControlType!=ControlType.Image || c.IsOffscreen || b.IsEmpty || b.Width<4 || b.Height<4 || !r.Contains(b))continue;
                    // A name can be one letter wide while its box is much wider, so aim at the picture before it or at the first letter.
                    double scale=Math.Max(96,view.Dpi)/96d;
                    bool picture=c.ControlType!=ControlType.Image && item.Element.Current.ClassName=="UIItem" && b.Left-r.Left>=18*scale;
                    return new((int)(picture?b.Left-10*scale:b.Left+Math.Min(b.Width/2,(c.ControlType==ControlType.Image?16:5)*scale)),(int)(b.Top+b.Height/2));
                }
            }catch(ElementNotAvailableException){}
        return ActionPoint(item.Element);
    }

    /// <summary>Does one mouse step. Everything is checked again with the mouse in place, and for a drag again before letting go.</summary>
    internal static void MouseAct(IntPtr h,string act,string value,string to,CancellationToken token,Action<bool>? checkInput,object? expectedView,Action? ready=null){
        token.ThrowIfCancellationRequested();
        var view=RequireView(h);
        InspectionGuard.RequireSame(expectedView,view);
        var item=ResolveItem(h,value,0,0,view)??throw Error("I need a control that I can read for that.");
        var target=act=="drag"?ResolveItem(h,to,0,0,view)??throw Error("Which place should I drop it on? Say its name."):null;
        checkInput?.Invoke(false);
        Focus(h);
        bool Still(Item i,Point p)=>ReferenceEquals(view,RequireView(h)) && Unchanged(i) && TopAt(p)==h && Receives(i.Element,p);
        void Require(Item i,Point p){
            if(!Settled(()=>Still(i,p),token))throw Error(Unchanged(i)?Covering(h,p,node:i.Element):"That item moved or changed, so I stopped.");
        }
        if(act=="drag")OnlyThis(item);
        var from=GrabPoint(view,item);
        var end=target==null?from:GrabPoint(view,target);
        Require(item,from);
        if(target!=null)Require(target,end);
        AnnounceIndependent(from,token);
        RequireFocus(h);
        var wire=new WindowsMouse(ready);
        void Check(){RequireFocus(h);Require(item,from);if(target!=null)Require(target,end);}
        if(target==null)MouseGesture.Click(wire,from,act=="double"?2:1,act=="right",Check,token);
        else MouseGesture.Drag(wire,from,end,Check,()=>Task.Run(()=>{
            // The picture that travels with the mouse lets hits through. The place itself must be the one that was named.
            // A list can redraw its rows while something hangs over it, so one wrong look is not the end.
            try{
                for(int i=0;;i++){
                    if(GetForegroundWindow()!=h)return false;
                    if(Still(target,end))return true;
                    if(i is 0 or 5)MouseTrace?.Invoke($"look {i} place unchanged {Unchanged(target)} was {target.Rect} now {target.Element.Current.BoundingRectangle} top {TopAt(end)==h} hit {ReceivesNow(target.Element,end)} at {end}: {HitTrail(end)} · in the row "+string.Join(" ",Enumerable.Range(0,14).Select(n=>end.X-40+n*6).Select(x=>x+(ReceivesNow(target.Element,new(x,end.Y))?"+":"-"))));
                    if(i==9)return false;
                    if(token.WaitHandle.WaitOne(80))return false;
                }
            }
            catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException){return false;}
        }),token);
    }

    /// <summary>File Explorer closes a menu inside a menu again at once, unless the mouse opened it.</summary>
    internal static bool SubmenuNeedsMouse(IntPtr h,string id)=>
        LongerJobs.On && ResolveItem(h,id,0,0) is {Kind:"MenuItem"} item && ProcessName(RequireView(h).Pid)=="explorer" && TopAt(ActionPoint(item.Element))!=h &&
        item.Element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p) && ((ExpandCollapsePattern)p).Current.ExpandCollapseState==ExpandCollapseState.Collapsed;
    /// <summary>One click on an entry that only opens the menu behind it.</summary>
    internal static void OpenSubmenu(IntPtr h,string id,CancellationToken token,Action<bool> checkInput,object? expectedView,Action? ready=null){
        token.ThrowIfCancellationRequested();
        var view=RequireView(h);
        InspectionGuard.RequireSame(expectedView,view);
        var item=ResolveItem(h,id,0,0,view)??throw Error("I need a control that I can read for that.");
        if(item.Kind!="MenuItem")throw Error("That is not a menu.");
        checkInput(false);
        var at=ActionPoint(item.Element);
        void Check(){
            // Bringing the window itself forward would close the menu.
            if(GetForegroundWindow() is var front && front!=h && !MenuOf(h,front))throw Error("The window changed. I stopped.");
            if(!Settled(()=>ReferenceEquals(view,RequireView(h)) && Unchanged(item) && OwnsPoint(h,item,at) && Receives(item.Element,at),token))throw Error("That item moved or changed, so I stopped.");
        }
        Check();
        AnnounceIndependent(at,token);
        MouseGesture.Click(new WindowsMouse(ready),at,1,false,Check,token,stay:true);
    }

    /// <summary>The mouse for live mode, for the window that is in front now. Dispose it after each piece of work.</summary>
    internal static HeldMouse HoldMouse(IntPtr h,CancellationToken token,Action? ready=null,int longestMs=HeldMouse.Longest){
        if(!LongerJobs.On)throw Error("Using your mouse is switched off.");
        RequireFocus(h);
        return new(new WindowsMouse(ready),token,longestMs);
    }

    // The menu after a right-click is a small window of its own. Not every app lists it under the window it belongs to.
    static IntPtr[] OpenMenus(IntPtr h){
        if(!LongerJobs.On && !menusToo)return [];
        var found=new List<IntPtr>();
        EnumWindows((w,_)=>{
            if(MenuOf(h,w))found.Add(w);
            return found.Count<4;
        },IntPtr.Zero);
        return found.ToArray();
    }
    static string HitTrail(Point p){
        var trail=new List<string>();
        try{for(var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));hit!=null && trail.Count<7;hit=TreeWalker.RawViewWalker.GetParent(hit))trail.Add(hit.Current.ControlType.ProgrammaticName[12..]+" "+hit.Current.ClassName);}
        catch(Exception e)when(e is ElementNotAvailableException or COMException){}
        return string.Join(" < ",trail);
    }
    internal static Action<string>? MouseTrace{get;set;} // Only a test listens.
    static bool MenuOf(IntPtr h,IntPtr w){
        if(!PopupOf(h,w) && !LooseMenuOf(h,w))return false;
        var name=new StringBuilder(120);GetClassName(w,name,name.Capacity);
        return Regex.IsMatch(name.ToString(),@"^#32768$|PopupWindowSiteBridge|Xaml_WindowedPopup|DropDown|Menu",RegexOptions.IgnoreCase);
    }
    // The short menu of Windows 11 belongs to no window. It counts for the window whose thread shows it, or for the one in front.
    static bool LooseMenuOf(IntPtr h,IntPtr w){
        if(w==0 || w==h || !IsWindowVisible(w) || GetAncestor(w,3)!=w)return false;
        uint thread=GetWindowThreadProcessId(h,out uint owner),other=GetWindowThreadProcessId(w,out uint pid);
        return pid==owner && (thread==other || GetForegroundWindow()==h);
    }
    /// <summary>The menu that a right-click opened is in front. Bringing the window itself forward would close it.</summary>
    internal static bool FrontIsMenuOf(IntPtr h)=>(LongerJobs.On || menusToo) && MenuOf(h,GetForegroundWindow());
}
