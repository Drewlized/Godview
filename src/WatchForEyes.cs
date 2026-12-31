using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

internal sealed class WatchEyes:IWatchEyes{
    readonly WindowsFiles numbers=new();
    // Another number for the same words in every run, so a key means nothing outside this program.
    static readonly byte[] salt=RandomNumberGenerator.GetBytes(16);
    internal static ulong Key(string words)=>BitConverter.ToUInt64(HMACSHA256.HashData(salt,System.Text.Encoding.UTF8.GetBytes(words)));
    public string DownloadsFolder=>Environment.ExpandEnvironmentVariables(PcFiles.Downloads());

    // Only names, sizes and numbers of what lies directly in the Downloads folder. No file is opened for reading.
    public IReadOnlyList<SeenFile>? Downloads(ISet<string>? known){
        string folder=DownloadsFolder;
        if(!PcFiles.Local(folder) || !Directory.Exists(folder))return null;
        var found=new List<SeenFile>();
        try{
            foreach(var f in new DirectoryInfo(folder).EnumerateFiles("*",new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=0})){
                bool fresh=DownloadWatch.Partial(f.Name) || known!=null && !known.Contains(f.Name);
                found.Add(new(f.Name,f.Length,fresh?numbers.Id(f.FullName):null,fresh && Marked(f.FullName)));
                if(found.Count>=20000)return null;
            }
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){return null;}
        return found;
    }
    static bool Marked(string path){try{return File.Exists(path+":Zone.Identifier");}catch(Exception e) when(e is IOException or ArgumentException or NotSupportedException){return false;}}
    public string? Where(string id)=>numbers.Where(id) is {} path && File.Exists(path)?path:null;

    public (WatchPlace?,WindowSight?,string) Find(WatchAsk ask,IntPtr front,CancellationToken token)=>Desktop.WatchFind(this,ask,front,token);
    public WindowSight Look(WatchPlace place,WatchAsk ask,CancellationToken token)=>Desktop.WatchLook(place,ask,token);
    public bool Show(WatchPlace place){
        if(!Desktop.WatchThere(place) || !Desktop.JobAllowed(place.Window))return false;
        return Desktop.WatchShow(place.Window);
    }

    static readonly string[] media=[..FileRequest.Kinds.Where(k=>k.Kind is "video" or "picture" or "audio file").SelectMany(k=>k.Files.Split(' '))];
    public string? Newest(DateTime since,CancellationToken token){
        string At(Environment.SpecialFolder f)=>Environment.GetFolderPath(f);
        var roots=new[]{At(Environment.SpecialFolder.MyVideos),At(Environment.SpecialFolder.DesktopDirectory),At(Environment.SpecialFolder.MyDocuments),At(Environment.SpecialFolder.MyPictures),At(Environment.SpecialFolder.MyMusic),DownloadsFolder}
            .Where(p=>p.Length>0 && PcFiles.Local(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var (files,partial)=PcFiles.Scan(roots,media,token);
        // Half a look could name the wrong file.
        return partial?null:files.Where(f=>f.Modified>=since.ToLocalTime()).MaxBy(f=>f.Modified)?.Path;
    }
    public string? OpenFolder(string folder){
        if(!PcFiles.Local(folder) || !Directory.Exists(folder))return "That folder isn’t there any more.";
        var explorer=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){UseShellExecute=false};
        explorer.ArgumentList.Add(folder);
        using(Process.Start(explorer)){}
        // Only what can be seen is said to be there.
        for(long end=Environment.TickCount64+4500;Environment.TickCount64<end;System.Threading.Tasks.Task.Delay(200).Wait()){
            nint window=0;
            try{window=DirectTurns.Sta(()=>new ExplorerShell().Views().FirstOrDefault(v=>v.Folder.TrimEnd('\\').Equals(folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))?.Window??0).WaitAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();}
            catch(Exception){} // A window that is still being made can't answer yet.
            if(window!=0)return Desktop.WatchShow(window)?null:"The folder is open, behind your other windows.";
        }
        return "I asked Windows to open the folder, but I can’t see it yet.";
    }
    public string? OpenFile(string path){
        if(!File.Exists(path))return "That file isn’t there any more.";
        var info=new FileInfo(path);
        return new PcFiles().Open(new FoundFile(info.FullName,info.CreationTime,info.LastWriteTime));
    }
}

public static partial class Desktop{
    static uint WatchOwner(IntPtr h){GetWindowThreadProcessId(h,out uint pid);return pid;}
    // Windows can give the number of a closed window to another one.
    internal static bool WatchThere(WatchPlace place)=>IsWindowVisible(place.Window) && WatchOwner(place.Window)==place.Process;

    [DllImport("user32.dll",EntryPoint="SetWindowPos")] static extern bool WatchStack(IntPtr h,IntPtr after,int x,int y,int w,int high,uint flags);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int WatchStyle(IntPtr h,int which);
    // Windows doesn't let a program that the person isn't using take the keyboard. That is right here too: the window
    // then comes into sight above the others, and what the person types stays where it was.
    internal static bool WatchShow(IntPtr h){
        try{Focus(h);return true;}
        catch(Exception e) when(e is not OperationCanceledException && IsWindowVisible(h) && JobAllowed(h)){
            if(IsIconic(h))ShowWindowAsync(h,4);
            const uint still=0x0001|0x0002|0x0010|0x4000; // Same place, same size, not made active, not waited for.
            if((WatchStyle(h,-20)&8)!=0)return WatchStack(h,-1,0,0,0,0,still);
            return WatchStack(h,-1,0,0,0,0,still) && WatchStack(h,-2,0,0,0,0,still);
        }
    }

    // Null when this window may be read. The same guards as for everything else that looks at a window.
    internal static string? ReactRefusal(IntPtr h,CancellationToken token)=>WatchRefusal(h,token);
    static string? WatchRefusal(IntPtr h,CancellationToken token){
        if(JobAppOf(h)==null)return "I can’t find that window.";
        if(!JobAllowed(h))return "I don’t watch that app. It is protected, runs as administrator, or isn’t answering.";
        if(JobPrivateWindow(h,token)==true)return "That is a private browser window, or I can’t tell. I don’t watch those.";
        if(Browser(h) && WatchAddress(h,token) is var address && (address.Length==0 || JobRules.PrivatePage(JobRules.Address(address)) || JobRules.PrivatePage(address)))return "I don’t watch sign-in and payment pages, or a page whose address I can’t read.";
        return null;
    }
    // A browser that nobody asked anything yet gives no address at the first question. It stays unread when none comes.
    static string WatchAddress(IntPtr h,CancellationToken token){
        string address=JobAddress(h);
        for(int i=0;i<5 && address.Length==0;i++){
            if(token.WaitHandle.WaitOne(350))token.ThrowIfCancellationRequested();
            address=JobAddress(h);
        }
        return address;
    }
    internal static (WatchPlace?,WindowSight?,string) WatchFind(IWatchEyes eyes,WatchAsk ask,IntPtr front,CancellationToken token){
        var tries=new List<IntPtr>();
        if(ask.App.Length>0){
            var found=FindNamed(new("show",JobRules.Plain(ask.App)));
            if(found is not {} f)return (null,null,$"I don’t know an app called “{ask.App}”.");
            if(f.Window is not {} w)return (null,null,f.Missing??$"“{ask.App}” isn’t open.");
            tries.Add(w.Handle);
        }else{
            // A chat that carries the name in its title is meant before the window in front.
            if(ask.Who.Length>0)tries.AddRange(Windows().Where(h=>System.Text.RegularExpressions.Regex.IsMatch(Name(h),@"(?i)(?<!\p{L})"+System.Text.RegularExpressions.Regex.Escape(ask.Who)+@"(?!\p{L})") && !WatchPapers(h)).Take(3));
            if(front!=IntPtr.Zero && !tries.Contains(front))tries.Add(front);
        }
        string why=ask.Kind==WatchKind.Reply?"I can’t see a chat. Open it and ask again.":"I can’t see which window you mean. Bring it to the front and ask again.";
        foreach(var h in tries){
            token.ThrowIfCancellationRequested();
            if(WatchRefusal(h,token) is {} no){why=no;continue;}
            var place=new WatchPlace(h,WatchOwner(h),JobAppOf(h)!.Value.App);
            // Browsers and apps made like one start to describe a page only after the first question.
            WindowSight sight=default!;
            for(int i=0;i<4;i++){
                sight=eyes.Look(place,ask,token);
                if(ask.Kind==WatchKind.Reply?sight.Rows is {Count:>0}:sight.Bars>0)break;
                if(token.WaitHandle.WaitOne(350))token.ThrowIfCancellationRequested();
            }
            if(ask.Kind==WatchKind.Reply && sight.Rows is not {Count:>0}){
                why="I can’t see a list of messages in that window. Open the chat, keep it in sight and ask again.";continue;}
            if(ask.Kind==WatchKind.Progress && sight.Bars>1 && WatchTitle.Percent(sight.Title)==null)return (null,null,$"I see {sight.Bars} progress bars there, so I can’t tell which one you mean.");
            return (place,sight,"");
        }
        return (null,null,why);
    }
    // A name in the title of a document or a folder is no chat.
    static bool WatchPapers(IntPtr h){
        try{return ProcessName(WatchOwner(h)) is "winword" or "excel" or "powerpnt" or "explorer" or "notepad" or "acrobat" or "acrord32";}
        catch(Exception e) when(e is ArgumentException or InvalidOperationException){return true;}
    }

    internal static WindowSight WatchLook(WatchPlace place,WatchAsk ask,CancellationToken token){
        var h=place.Window;
        if(!WatchThere(place))return new(false,false);
        string title=Name(h);
        bool person=false;
        try{var now=Measure();person=now.Window==h && unchecked((uint)Environment.TickCount-now.At)<6000;}catch(InputTakeoverException){person=true;}
        var shut=new WindowSight(true,false,title,PersonThere:person);
        if(IsIconic(h) || !JobAllowed(h))return shut;
        try{
            // A tab can lead to another page at any time.
            if(Browser(h) && (JobAddress(h) is not {Length:>0} address || JobRules.PrivatePage(address)))return shut with{Title=""};
            var root=AutomationElement.FromHandle(h);
            return ask.Kind==WatchKind.Reply?shut with{Readable=true,Rows=WatchRows(h,root,ask.Who,token)}:WatchBar(place,root,shut,token);
        }catch(Exception e) when(JobGone(e)){return shut;}
    }
    static CacheRequest WatchCache(params AutomationProperty[] more){
        var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.Full};
        foreach(var p in more.Concat([AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.IsOffscreenProperty]))cache.Add(p);
        return cache;
    }
    static Condition WatchKinds(params ControlType[] kinds)=>kinds.Length==1?new PropertyCondition(AutomationElement.ControlTypeProperty,kinds[0]):new OrCondition(kinds.Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).ToArray());
    const int WatchTail=30;
    // The newest rows of the message list. Their words become numbers here and go no further.
    static List<SeenRow>? WatchRows(IntPtr h,AutomationElement root,string who,CancellationToken token){
        var start=Browser(h)?WebPage(h):root;
        var cache=WatchCache();
        List<AutomationElement> rows;
        using(cache.Activate()){
            var lists=start.FindAll(TreeScope.Descendants,WatchKinds(ControlType.List,ControlType.DataGrid,ControlType.Table)).Cast<AutomationElement>()
                .Where(e=>!e.Cached.IsOffscreen && !e.Cached.BoundingRectangle.IsEmpty)
                .OrderByDescending(e=>System.Text.RegularExpressions.Regex.IsMatch(e.Cached.Name??"",@"(?i)\b(?:messages?|conversation|chat (?:log|history)|timeline)\b")).ThenByDescending(e=>e.Cached.BoundingRectangle.Width*e.Cached.BoundingRectangle.Height).Take(4).ToArray();
            rows=[];
            foreach(var list in lists){
                token.ThrowIfCancellationRequested();
                rows=list.FindAll(TreeScope.Children,WatchKinds(ControlType.ListItem,ControlType.DataItem,ControlType.Group)).Cast<AutomationElement>().ToList();
                if(rows.Count>0)break;
            }
            // Some pages have rows without a list around them.
            if(rows.Count==0)rows=start.FindAll(TreeScope.Descendants,WatchKinds(ControlType.DataItem)).Cast<AutomationElement>().ToList();
            var seen=new List<SeenRow>();
            foreach(var row in rows.TakeLast(WatchTail)){
                token.ThrowIfCancellationRequested();
                string text=row.Cached.Name??"";
                if(text.Trim().Length==0)text=string.Join("\n",row.FindAll(TreeScope.Descendants,WatchKinds(ControlType.Text)).Cast<AutomationElement>().Take(10).Select(t=>t.Cached.Name??""));
                if(text.Trim().Length==0 || WatchTitle.Typing(text))continue;
                string lasting=WatchTitle.Lasting(text);
                seen.Add(new(WatchEyes.Key(lasting.Length>0?lasting:"·"),WatchTitle.Own(text,who)));
            }
            return seen;
        }
    }
    static WindowSight WatchBar(WatchPlace place,AutomationElement root,WindowSight sight,CancellationToken token){
        using(WatchCache(AutomationElement.RuntimeIdProperty).Activate()){
            var all=root.FindAll(TreeScope.Descendants,WatchKinds(ControlType.ProgressBar,ControlType.Text)).Cast<AutomationElement>().Where(e=>!e.Cached.IsOffscreen).Take(600).ToArray();
            token.ThrowIfCancellationRequested();
            var bars=all.Where(e=>e.Cached.ControlType==ControlType.ProgressBar).ToArray();
            static string Id(AutomationElement e)=>string.Join(".",(int[])e.GetCachedPropertyValue(AutomationElement.RuntimeIdProperty));
            // The bar that was there at the start. A second one that turns up later is another job.
            var bar=bars.FirstOrDefault(b=>place.Bar!="" && Id(b)==place.Bar)??(bars.Length==1?bars[0]:null);
            if(bar!=null)place.Bar=Id(bar);
            double? value=null;
            if(bar!=null && bar.TryGetCurrentPattern(RangeValuePattern.Pattern,out var p)){
                var c=((RangeValuePattern)p).Current;
                if(c.Maximum>c.Minimum && double.IsFinite(c.Value))value=(c.Value-c.Minimum)*100/(c.Maximum-c.Minimum);
            }
            return sight with{Readable=true,Bar=value,Bars=bars.Length,DoneWord=all.Any(e=>e.Cached.ControlType==ControlType.Text && WatchTitle.Done(e.Cached.Name??"")),
                More=all.Any(e=>e.Cached.ControlType==ControlType.Text && WatchTitle.MoreToCome(e.Cached.Name??""))};
        }
    }
}
