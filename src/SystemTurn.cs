using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using History=Windows.ApplicationModel.DataTransfer.Clipboard;
using ClipItem=Windows.ApplicationModel.DataTransfer.ClipboardHistoryItem;
using ClipStatus=Windows.ApplicationModel.DataTransfer.ClipboardHistoryItemsResultStatus;
using ClipSet=Windows.ApplicationModel.DataTransfer.SetHistoryItemAsContentStatus;

namespace DrewOrbit;

public partial class Popup
{
    // Null when this is no job in Windows itself.
    async Task<string?> SystemTurn(string q,IntPtr target,CancellationToken token)
    {
        if(SystemJob.Read(q) is not {} job)return null;
        // On a page, "make everything bigger" is the page.
        // In Word or a drawing it is what is selected there.
        if(job.What=="bare" && (Desktop.Browser(target) || Desktop.MakesTitles(target)))return null;
        // "Switch the music to jazz" names no device, and "put the title on the left and the chart on the right" no window.
        if(!await Task.Run(()=>SystemJobs.Fits(job,q),token))return null;
        // "Open the headphones" on a shop page is a link.
        if(job is {Kind:SystemJob.Do.Sound,Action:"use"} && System.Text.RegularExpressions.Regex.IsMatch(q,"^(?:please )?(?:open|go to) ",System.Text.RegularExpressions.RegexOptions.IgnoreCase) && Desktop.Browser(target))return null;
        // On a page with a film, "change the resolution to 1080p" is about the film.
        if(job is {Kind:SystemJob.Do.Mode,Action:"size"} && !SystemJob.SaysScreen(q) && Desktop.Browser(target))return null;
        if(job.Reads)return await RunSystem(job,q,target,token);
        // A film can say "mute my microphone", but it can't answer the question.
        string? question=job is {Kind:SystemJob.Do.Power,Action:"screen off"} && SystemJobs.RestsWhenDark()?"Turn the screen off? This PC may go to rest then, and I can’t hear you until you wake it.":job.Question;
        return await Everyday(q,question,job.Summary,"Continue",ct=>RunSystem(job,q,target,ct),token);
    }
    /// <summary>The only place that runs these jobs. A test that must not change Windows replaces it.</summary>
    async Task<string> RunSystem(SystemJob job,string q,IntPtr target,CancellationToken token)
    {
        await TaskCheckpoint(token);if(!job.Reads)RequireReadyToDispatch();
        State(2,job.Reads?"Looking":"Changing Windows");
        Task<string> Do(Func<string> work)=>Task.Run(work,token);
        switch(job.Kind){
            case SystemJob.Do.Sound or SystemJob.Do.Mic:return await Do(()=>SystemJobs.Sound(job,token));
            case SystemJob.Do.Night:return await Do(()=>SystemJobs.Night(job.Action,token));
            case SystemJob.Do.Quiet:return await Do(()=>SystemJobs.Quiet(job.Action,token));
            case SystemJob.Do.Look:return await Do(()=>SystemJobs.Look(job.Action,token));
            case SystemJob.Do.Files:return await Do(()=>SystemJobs.Files(job.Action,token));
            case SystemJob.Do.Taskbar:return await Do(()=>SystemJobs.Taskbar(job.Action,token));
            case SystemJob.Do.Awake:return SystemJobs.Awake(job.Action=="on");
            // A new choice of screens is what counts now. The one on trial must not come back over it.
            case SystemJob.Do.Displays when job.Action is not ("list" or "second"):screenTrials.End("screens");return await Do(()=>SystemJobs.Displays(job.Action,token));
            case SystemJob.Do.Displays:return job.Action=="list"?Desktop.ScreenList():await OtherScreen(token);
            case SystemJob.Do.Mode:return await ScreenMode(job,target,token);
            case SystemJob.Do.Default:return await Do(()=>SystemJobs.Default(job));
            case SystemJob.Do.Wifi:return await Do(()=>job.Action=="read"?SystemJobs.Internet():SystemJobs.Wifi(job,token));
            case SystemJob.Do.Bluetooth:return await SystemJobs.Bluetooth(token);
            case SystemJob.Do.Snap or SystemJob.Do.Pair:return await Rearranging(target,token,()=>Do(()=>Desktop.SnapJob(job,target,token,RequireReadyToDispatch)));
            case SystemJob.Do.Desktops:return await Do(()=>Desktop.DesktopJob(job,token,RequireReadyToDispatch));
            case SystemJob.Do.Scale:string screen=Desktop.ScreenOf(target);return await Do(()=>SystemJobs.Scale(job,screen,token));
            case SystemJob.Do.Power:return await Do(()=>SystemJobs.ScreenOff(token));
            case SystemJob.Do.Panel:return await Do(()=>Desktop.Panel(job.Action,token,RequireReadyToDispatch));
            case SystemJob.Do.Clipboard:return await ClipboardJob(job,q,target,token);
            default:return await ShotJob(job,target,token);
        }
    }

    // A size the screen can't really show would leave the person in the dark, so it goes back by itself.
    readonly ScreenTrials screenTrials=new();
    async Task<string> ScreenMode(SystemJob job,IntPtr target,CancellationToken token)
    {
        string device=Desktop.ScreenOf(target);
        if(job.Reads)return (await Task.Run(()=>SystemJobs.Mode(job,device,token),token)).Item2;
        // The size before may still be on trial. Its way back must not come over the new one.
        bool open=screenTrials.End(device),changed=false;string said;
        try{(changed,said)=await Task.Run(()=>SystemJobs.Mode(job,device,token),token);}
        finally{if(open && !changed)SystemJobs.Back(device);}
        return changed?OnTrial(device,said,()=>SystemJobs.Back(device),()=>SystemJobs.Keep(device)):open?said+" The size that you tried went back too.":said;
    }
    // The other screen can be switched off itself, and then nobody sees anything.
    async Task<string> OtherScreen(CancellationToken token)
    {
        var (said,undo)=await Task.Run(()=>SystemJobs.OnlyOther(token),token);
        return undo==null?said:OnTrial("screens",said,undo,()=>true);
    }
    string OnTrial(string device,string said,Action back,Func<bool> keep)
    {
        // A second try on the same screen gets its own 20 seconds.
        var trial=screenTrials.Start(device,back,20000);
        string question=said+" Keep it? Without a yes it goes back in 20 seconds.";
        Ask(new(null,0,null,false,Each:new(question,_=>{
            if(!trial.End())return Task.FromResult("The screen went back already. Ask again to try once more.");
            return Task.FromResult(keep()?"Kept.":"I couldn’t save it. It goes back when you restart.");
        },Back:()=>{if(trial.End())back();return "Okay. The screen goes back.";},Harmless:true)),19);
        return question;
    }

    async Task<string> ClipboardJob(SystemJob job,string q,IntPtr target,CancellationToken token)
    {
        // What was copied stays out of the next request to a model.
        windowsPrivate=true;
        if(await ClipboardWork.Run(job,token) is {} said)return said;
        if(job.Action=="show")return await Task.Run(()=>Desktop.Panel("clipboard",token,RequireReadyToDispatch),token);
        // The clipboard is handed over a moment later.
        await Task.Delay(120,token);
        return await KeyTurn(q,new("Ctrl+V",'V',true),target,token);
    }

    async Task<string> ShotJob(SystemJob job,IntPtr target,CancellationToken token)
    {
        switch(job.Action){
            case "area":return await PartOfScreen(target,token);
            case "record":return await Task.Run(()=>Desktop.Panel("record",token,RequireReadyToDispatch),token);
            case "folder" or "last":
                string pictures=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                string[] places=[Path.Combine(pictures,Edition.Pictures),Path.Combine(pictures,"Screenshots")];
                var last=places.Where(Directory.Exists).SelectMany(p=>new DirectoryInfo(p).EnumerateFiles("*.png")).Where(f=>f.DirectoryName!.EndsWith("Screenshots",StringComparison.OrdinalIgnoreCase) || f.Name.StartsWith("Screenshot",StringComparison.Ordinal)).MaxBy(f=>f.LastWriteTimeUtc);
                if(last==null)return "I found no screenshot.";
                string open=job.Action=="last"?last.FullName:last.DirectoryName!;
                using(var p=Process.Start(new ProcessStartInfo(open){UseShellExecute=true}))return job.Action=="last"?"Opening your last screenshot, from "+last.LastWriteTime.ToString("t")+".":"Opening the screenshots folder.";
        }
        if(job.Action=="window" && target==0)return "Click the window you mean first, then ask again.";
        string said=await Uncovered(target,token,()=>Desktop.Shot(job.Action=="window"?"window":job.What,target,token));
        if(job.What!="copy" || !said.StartsWith("Saved ",StringComparison.Ordinal))return said;
        string file=said[(said.IndexOf(" to ",StringComparison.Ordinal)+4)..];
        return CopyPicture(file)?"Copied the screenshot. It’s also saved in "+Path.GetDirectoryName(file)+".":said+". The clipboard didn’t take it.";
    }
    async Task<string> PartOfScreen(IntPtr target,CancellationToken token)
    {
        var (screens,place)=await Uncovered(target,token,()=>Desktop.AllScreens(token));
        using(screens){
            Caption("Drag over the part you want.");
            if(await AreaPick.Pick(screens,place,token) is not {} part)return "Okay. I didn’t take a picture.";
            string file=await Task.Run(()=>Desktop.SavePart(screens,part),token),size=$"{part.Width} × {part.Height}",where=Path.GetDirectoryName(file)!;
            return CopyPicture(file)?$"Copied that part, {size}. It’s also saved in {where}.":$"Saved that part, {size}, in {where}. The clipboard didn’t take it.";
        }
    }
    static bool CopyPicture(string file)
    {
        var picture=new System.Windows.Media.Imaging.BitmapImage();
        picture.BeginInit();picture.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;picture.UriSource=new(file);picture.EndInit();picture.Freeze();
        // Another program can hold the clipboard for a moment.
        // Windows can send the clipboard to the person's other devices. A picture of the screen stays on this one.
        var data=new System.Windows.DataObject();
        data.SetImage(picture);data.SetData("CanUploadToCloudClipboard",new MemoryStream(new byte[4]));
        try{System.Windows.Clipboard.SetDataObject(data,true);return System.Windows.Clipboard.ContainsImage();}
        catch(System.Runtime.InteropServices.ExternalException){return false;}
    }
}

/// <summary>The clipboard and its history, on the app's own thread.</summary>
internal static class ClipboardWork
{
    const string ClipKey=@"Software\Microsoft\Clipboard";
    static bool Marked()
    {
        var data=System.Windows.Clipboard.GetDataObject();
        if(data==null)return false;
        if(data.GetDataPresent(CopyText.Excluded))return true;
        return data.GetDataPresent("CanIncludeInClipboardHistory") && (data.GetData("CanIncludeInClipboardHistory") is not MemoryStream may || may.ReadByte()==0);
    }
    /// <summary>Null when the next step is the list on the screen, or the paste.</summary>
    internal static async Task<string?> Run(SystemJob job,CancellationToken token)
    {
        const string off="Clipboard history isn’t on. Say “turn on clipboard history”. It keeps only what you copy after that.";
        switch(job.Action){
            case "read":
                // Password managers mark what they copy.
                if(Marked())return "The clipboard holds something that looks private, so I won’t read it out.";
                if(System.Windows.Clipboard.ContainsText()){
                    string text=System.Windows.Clipboard.GetText().Trim();
                    return PrivateText.KeepOffClipboardHistory(text)?"The clipboard holds something that looks private, so I won’t read it out.":"The clipboard holds: “"+(text.Length>300?text[..299]+"…":text)+"”";
                }
                if(System.Windows.Clipboard.ContainsFileDropList())return $"The clipboard holds {System.Windows.Clipboard.GetFileDropList().Count} files.";
                return System.Windows.Clipboard.ContainsImage()?"The clipboard holds a picture.":"The clipboard is empty.";
            case "clear":
                System.Windows.Clipboard.Clear();
                return System.Windows.Clipboard.GetDataObject()?.GetFormats().Length>0?"The clipboard didn’t clear. Another app may be using it.":"The clipboard is cleared.";
            case "on" or "off":
                bool on=job.Action=="on";
                if(History.IsHistoryEnabled()==on)return on?"Clipboard history is on already.":"Clipboard history is off already.";
                using(var key=Registry.CurrentUser.CreateSubKey(ClipKey))key.SetValue("EnableClipboardHistory",on?1:0,RegistryValueKind.DWord);
                for(int i=0;i<25 && History.IsHistoryEnabled()!=on;i++)await Task.Delay(60,token);
                return History.IsHistoryEnabled()!=on?"Clipboard history didn’t change. Your workplace may decide this setting.":on?"Clipboard history is on. Say “show my clipboard history” to see what you copied.":"Clipboard history is off.";
        }
        if(!History.IsHistoryEnabled())return off;
        if(job.Action=="show")return null;
        if(job.Action=="clear all")return History.ClearHistory()?"The clipboard history is cleared. Pinned items stay.":"Windows didn’t clear the clipboard history.";
        var got=await History.GetHistoryItemsAsync().AsTask(token);
        if(got.Status!=ClipStatus.Success)return "Windows didn’t let me read the clipboard history. Say “show my clipboard history” and pick it there.";
        IReadOnlyList<ClipItem> items=got.Items;
        if(items.Count<job.Amount)return items.Count==0?"The clipboard history doesn’t hold anything yet.":$"The clipboard history doesn’t go back that far. It has only {items.Count}.";
        if(History.SetHistoryItemAsContent(items[job.Amount-1])!=ClipSet.Success)return "Windows didn’t let me take that one from the clipboard history.";
        return null;
    }
}

public static partial class Desktop
{
    internal static nint[] FolderWindows()=>Windows().Where(FolderWindow).ToArray();
    internal static string ScreenOf(nint h)=>(h!=0 && Viewable(h)?Dominant(Monitors(),Bounds(h)):null)?.Device ?? Monitors().First(m=>m.Primary).Device;
    internal static string ScreenList()
    {
        var all=Monitors();
        return (all.Length==1?"One screen: ":all.Length+" screens: ")+SystemPick.Names(all.Select(m=>$"display {m.Number}, {m.Bounds.Width} by {m.Bounds.Height}"+(m.Primary && all.Length>1?" (main)":"")))+".";
    }

    // ---- Halves, corners, side by side ----
    // The visible frame. The window itself reaches a few invisible pixels further.
    static Rectangle Frame(nint h)=>DwmFrame(h,9,out var r,System.Runtime.InteropServices.Marshal.SizeOf<Rect>())==0?Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom):Bounds(h);
    internal static bool IsOpen(string app)=>FindNamed(new("show",app)) is {Window:not null};
    internal static string SnapJob(SystemJob job,nint target,CancellationToken ct,Action guard)
    {
        (nint H,string Name)? Named(string app)=>FindNamed(new("show",app)) is {Window:{} w}?(w.Handle,w.Name):null;
        if(job.Kind==SystemJob.Do.Snap){
            nint h=target;string name="the window";
            if(job.What!=""){
                if(Named(job.What) is not {} found)return "I don’t see "+job.What+" open.";
                (h,name)=found;
            }
            if(h==0 || !Candidate(h))return "Click the window you mean first, then ask again.";
            var area=System.Windows.Forms.Screen.FromHandle(h).WorkingArea;
            string? wrong=PutAt(h,area,job.Action,ct,guard);
            return wrong??(job.Action=="center"?"Centered "+name+".":char.ToUpperInvariant(name[0])+name[1..]+$" is on the {job.Action}{(job.Action.Contains(' ')?"":" half")}.");
        }
        (nint H,string Name) a,b;
        if(job.Action=="last"){
            var two=Windows().Where(h=>!IsIconic(h) && (NativeStyle(h,-16)&0x20000)!=0).Take(2).ToArray();
            if(two.Length<2)return "I need two open windows for that.";
            // The one in front goes to the left.
            if(two.Contains(target) && two[0]!=target)Array.Reverse(two);
            a=(two[0],ShortTitle(Name(two[0])));b=(two[1],ShortTitle(Name(two[1])));
        }else{
            string[] apps=job.What.Split('|');
            if(Named(apps[0]) is not {} left)return "I don’t see "+apps[0]+" open, so I moved nothing.";
            if(Named(apps[1]) is not {} right)return "I don’t see "+apps[1]+" open, so I moved nothing.";
            if(left.H==right.H)return "Those are the same window, so I moved nothing.";
            (a,b)=(left,right);
        }
        // Both or none: one of them can be a window that I may not touch.
        Check(a.H);Check(b.H);
        var work=System.Windows.Forms.Screen.FromHandle(a.H).WorkingArea;
        if(PutAt(b.H,work,"right",ct,guard) is {} second)return second;
        if(PutAt(a.H,work,"left",ct,guard) is {} first)return first;
        return $"{a.Name} is on the left, {b.Name} on the right.";
    }
    static string? PutAt(nint h,Rectangle work,string at,CancellationToken ct,Action guard)
    {
        Check(h);guard();ct.ThrowIfCancellationRequested();
        if(FillsScreen(h))return "That window is in full screen. Leave full screen first.";
        if(IsIconic(h) || IsZoomed(h)){
            ShowWindowAsync(h,9);
            // A window that was maximized before it was minimized comes back maximized.
            if(!Until(()=>!IsIconic(h),900,ct))return "Windows didn’t restore that window.";
            if(IsZoomed(h)){ShowWindowAsync(h,9);if(!Until(()=>!IsZoomed(h),900,ct))return "Windows didn’t restore that window.";}
            if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();
        }
        var want=SystemPick.Spot(work,at,Frame(h).Size);
        bool Seen(out bool fits){var (moved,all)=SystemPick.Placed(want,Frame(h),work);fits=all;return moved;}
        // Twice, because the edges can change on a screen with another scale.
        for(int i=0;i<2;i++){
            var outer=Bounds(h);var frame=Frame(h);
            SetWindowPos(h,0,want.X-(frame.X-outer.X),want.Y-(frame.Y-outer.Y),want.Width+outer.Width-frame.Width,want.Height+outer.Height-frame.Height,0x20);
            if(Until(()=>Seen(out bool fits) && fits,350,ct))break;
        }
        bool ok=Seen(out bool exact);
        SetForegroundWindow(h);
        return !ok?ShortTitle(Name(h))+" didn’t move there.":exact || at=="center"?null:ShortTitle(Name(h))+" is there, but it can’t get that small.";
    }

    // ---- Windows' own panels and desktops. The keys go to Windows, so no app gets them. ----
    static void WindowsKeys(CancellationToken ct,Action guard,params int[] keys)
    {
        if(InputHeld())throw new InputTakeoverException(StopReasons.Held(HeldKey()),StopReason.HeldKey);
        guard();ct.ThrowIfCancellationRequested();
        // The arrows are extended keys, and so is the Windows key.
        static int Extra(int key)=>key is >=33 and <=40 or 0x5B?1:0;
        Input[] up=keys.Reverse().Select(k=>Key(k,Extra(k)|2)).ToArray();
        try{Send([..keys.Select(k=>Key(k,Extra(k))),..up]);}catch{Send(up);throw;}
    }
    internal static string Panel(string name,CancellationToken ct,Action guard)
    {
        nint before=GetForegroundWindow();
        void Open(string address){guard();using var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address){UseShellExecute=true});}
        switch(name){
            case "notifications" or "clear notifications":WindowsKeys(ct,guard,0x5B,'N');break;
            case "quick":WindowsKeys(ct,guard,0x5B,'A');break;
            case "start":WindowsKeys(ct,guard,0x5B);break;
            case "clipboard":WindowsKeys(ct,guard,0x5B,'V');break;
            case "networks":Open("ms-availablenetworks:");break;
            case "record":Open("ms-screenclip:?type=recording");break;
            default:Open("ms-settings:bluetooth");return "I can’t connect or disconnect a Bluetooth device by myself yet, so I opened the list. The button is next to its name, and Add device is for a new one.";
        }
        // The clipboard list leaves the keyboard where it was.
        bool snip=name=="record";
        bool Shown()=>name=="clear notifications"?NotesPanel(GetForegroundWindow()):snip?PanelWindow("snippingtool","screenclippinghost"):GetForegroundWindow() is var now && now!=0 && now!=before || name=="clipboard" && PanelWindow("textinputhost");
        // Its tool may have to start first.
        bool seen=Until(Shown,snip?6000:2500,ct);
        if(name=="clear notifications" && seen)return ClearNotes(GetForegroundWindow(),ct,guard);
        if(name=="clear notifications")return "I didn’t see your notifications open, so I cleared nothing.";
        return (name,seen) switch{
            ("notifications",true)=>"Here are your notifications.",("quick",true)=>"Here are the quick settings.",("start",true)=>"The start menu is open.",("clipboard",true)=>"Here’s your clipboard history. Click one to paste it.",
            ("networks",true)=>"Here are the networks. Type a password yourself.",("record",true)=>"Drag over the part to record, then press Start.",
            _=>"I asked Windows for it, but I didn’t see it open."};
    }
    // Windows gives no other program a direct way to clear them, so its own button is pressed.
    // Another program can come to the front in that moment, and "Clear all filters" there is something else.
    static bool NotesPanel(nint h)
    {
        if(h==0 || h!=GetForegroundWindow())return false;
        GetWindowThreadProcessId(h,out uint pid);
        try{return ProcessName(pid) is "shellexperiencehost" or "shellhost";}catch(Exception e)when(Unreadable(e)){return false;}
    }
    static string ClearNotes(nint panel,CancellationToken ct,Action guard)
    {
        if(!NotesPanel(panel))return "I didn’t see your notifications open, so I cleared nothing.";
        System.Windows.Automation.AutomationElement? Button()
        {
            try{
                foreach(var b in Controls(System.Windows.Automation.AutomationElement.FromHandle(panel),System.Windows.Automation.ControlType.Button))
                    if(b.Current.IsEnabled && !b.Current.IsOffscreen && (b.Current.Name.Trim() is "Clear all" or "Clear all notifications" || b.Current.AutomationId.StartsWith("ClearAll",StringComparison.Ordinal)))return b;
            }catch(System.Windows.Automation.ElementNotAvailableException){}
            return null;
        }
        System.Windows.Automation.AutomationElement? found=null;
        string said="";
        if(Until(()=>(found=Button())!=null,1200,ct)){
            guard();ct.ThrowIfCancellationRequested();
            if(!NotesPanel(panel))return "Another window came to the front, so I cleared nothing.";
            ((System.Windows.Automation.InvokePattern)found!.GetCurrentPattern(System.Windows.Automation.InvokePattern.Pattern)).Invoke();
            said=Until(()=>!IsWindowVisible(panel) || Button()==null,2000,ct)?"Your notifications are cleared.":"I pressed “Clear all”, but the notifications didn’t go away.";
        }
        else try{
            bool none=Controls(System.Windows.Automation.AutomationElement.FromHandle(panel),System.Windows.Automation.ControlType.Text).Any(t=>System.Text.RegularExpressions.Regex.IsMatch(t.Current.Name,"^no (?:new )?notifications",System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            said=none?"There are no notifications to clear.":"I didn’t find the button to clear them.";
        }catch(System.Windows.Automation.ElementNotAvailableException){said="I didn’t find the button to clear them.";}
        if(GetForegroundWindow()==panel){guard();SendEscape(ct);}
        return said;
    }
    static bool PanelWindow(params string[] owners)
    {
        // Windows leaves some of its own windows out of the list, but not out of the front.
        string Owner(nint h){GetWindowThreadProcessId(h,out uint pid);try{return ProcessName(pid).ToLowerInvariant();}catch(Exception e)when(Unreadable(e)){return "";}}
        if(GetForegroundWindow() is var front && front!=0 && owners.Contains(Owner(front)))return true;
        bool found=false;
        EnumWindows((h,_)=>{
            if(!IsWindowVisible(h) || DwmGetWindowAttribute(h,14,out int cloaked,4)!=0 || cloaked!=0)return true;
            GetWindowThreadProcessId(h,out uint pid);
            try{found=owners.Contains(ProcessName(pid).ToLowerInvariant()) && Bounds(h) is {Width:>200,Height:>200};}catch(Exception e)when(Unreadable(e)){}
            return !found;
        },0);
        return found;
    }
    internal static (int At,int Count) DesktopNow()
    {
        const string place=@"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
        using var key=Registry.CurrentUser.OpenSubKey(place);
        byte[]? now=key?.GetValue("CurrentVirtualDesktop") as byte[];
        if(now==null){
            // Windows 10 keeps it for each sign-in.
            using var session=Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\{System.Diagnostics.Process.GetCurrentProcess().SessionId}\VirtualDesktops");
            now=session?.GetValue("CurrentVirtualDesktop") as byte[];
        }
        return SystemPick.Desktop(key?.GetValue("VirtualDesktopIDs") as byte[],now);
    }
    internal static string DesktopJob(SystemJob job,CancellationToken ct,Action guard)
    {
        var (at,count)=DesktopNow();
        string Where(){var (a,n)=DesktopNow();return a>0?$"desktop {a} of {n}":"another desktop";}
        switch(job.Action){
            case "read":return count==1?"There is one desktop.":at>0?$"This is desktop {at} of {count}.":$"There are {count} desktops.";
            case "view" or "carry":
                nint front=GetForegroundWindow();
                WindowsKeys(ct,guard,0x5B,9);
                bool open=Until(()=>GetForegroundWindow() is var now && now!=0 && now!=front,1500,ct);
                return !open?"I asked Windows for the overview, but I didn’t see it open.":job.Action=="view"?"Here are your windows and desktops.":"Windows doesn’t let me move another app’s window to a desktop. I opened the overview: drag it onto the desktop you want.";
            case "new":
                WindowsKeys(ct,guard,0x5B,17,'D');
                return Until(()=>DesktopNow() is var after && after.Count>count && after.At>0 && after.At!=at,2500,ct)?"You’re on a new desktop, "+Where()+". Say “go to the previous desktop” to go back.":"I asked for a new desktop, but I didn’t see one.";
            case "close":
                if(count<2)return "I can’t close the only desktop.";
                WindowsKeys(ct,guard,0x5B,17,0x73);
                return Until(()=>DesktopNow().Count<count,2500,ct)?"Closed that desktop. Its windows are on "+Where()+".":"The desktop didn’t close.";
        }
        if(count<2)return "There isn’t another desktop. Say “make a new desktop”.";
        int want=job.Action=="go"?job.Amount:job.Action=="next"?at+1:at-1;
        if(at>0 && want>count)return job.Action=="go"?$"There isn’t a desktop {want}, only {count}.":"There isn’t a desktop after this one.";
        if(at>0 && want<1)return "There isn’t a desktop before this one.";
        if(at==0)return "I can’t tell which desktop this is. Say “show all my desktops” and pick one.";
        if(want==at)return $"You’re on desktop {at} already.";
        for(int step=at;step!=want;){
            int next=step+(want>step?1:-1);
            WindowsKeys(ct,guard,0x5B,17,want>step?39:37);
            if(!Until(()=>DesktopNow().At==next,2000,ct))return "The desktop didn’t change. This is "+Where()+".";
            step=next;
        }
        return "This is "+Where()+".";
    }
}
