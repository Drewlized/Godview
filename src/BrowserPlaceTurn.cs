using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    // Chrome's own toolbar holds a small document as well, such as the picture beside the address. Only a page has an address.
    static AutomationElement PlacePage(IntPtr h){
        if(!Browser(h))throw Error("I need a browser window.");
        return MainDocument(AutomationElement.FromHandle(h),x=>Val(x).Contains("://",StringComparison.Ordinal))??throw Error("The browser hasn’t shown me this page yet. Try again in a moment.",StopReason.PageNotReady);
    }
    /// <summary>A page of the browser itself, in a new tab, so the page in front stays. The address is typed and read again before Enter.</summary>
    /// <returns>True for exactly that page, false when the browser went to another page of its settings.</returns>
    internal static bool OpenBrowserPlace(IntPtr h,string address,CancellationToken ct,Action guard)
    {
        BrowserFocus(h,ct);
        var idle=Measure();string before=CurrentTabKey(h,PlacePage(h));
        guard();ct.ThrowIfCancellationRequested();RequireFocus(h);idle.RequireUnchanged();
        Send(Key(17),Key(84),Key(84,2),Key(17,2));
        AutomationElement? page=null,field=null;
        for(int i=0;i<30 && field==null;i++){
            if(ct.WaitHandle.WaitOne(100))ct.ThrowIfCancellationRequested();
            RequireFocus(h);
            try{
                page=PlacePage(h);
                if(CurrentTabKey(h,page)!=before && AutomationElement.FocusedElement is {} at && AddressField(h,page,at) && Val(at)=="")field=at;
            }catch(InvalidOperationException){}catch(ElementNotAvailableException){}
        }
        if(field==null || page==null)throw Error("I opened a new tab, but its address bar didn’t answer. Nothing else was changed.");
        guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
        // Delete drops what the browser adds behind the typed address by itself.
        Send([..address.SelectMany(c=>new[]{Key(0,4,c),Key(0,6,c)}),Key(46,1),Key(46,3)]);
        for(int i=0;i<10 && Val(field)!=address;i++)if(ct.WaitHandle.WaitOne(60))ct.ThrowIfCancellationRequested();
        if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();
        RequireFocus(h);
        if(Val(field)!=address || !ExactFocus(field))throw Error("The address in the new tab didn’t match, so I didn’t open it.");
        guard();Send(Key(13),Key(13,2));
        string own=address[..(address.IndexOf("://",StringComparison.Ordinal)+3)];string at2="";
        for(int i=0;i<40;i++){
            if(ct.WaitHandle.WaitOne(150))ct.ThrowIfCancellationRequested();
            RequireFocus(h);
            try{
                at2=Val(PlacePage(h));
                if(at2.StartsWith(address.Split('?')[0],StringComparison.OrdinalIgnoreCase))return true;
            }catch(InvalidOperationException){}catch(ElementNotAvailableException){}
            if(i>15 && at2.StartsWith(own+"settings",StringComparison.OrdinalIgnoreCase))return false;
        }
        throw Error("I couldn’t confirm that the page opened. Look at the new tab.");
    }
    /// <summary>The page in front as a file on the desktop. Never over another file.</summary>
    internal static (string Name,string Path)? SaveSiteShortcut(IntPtr h,Action guard)
    {
        var page=WebPage(h);string address=Val(page);
        if(SiteShortcut.Content(address) is not {} content)return null;
        string folder=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if(folder=="" || !Directory.Exists(folder))return null;
        string name=SiteShortcut.FileName(page.Current.Name??"",new Uri(address).Host);
        for(int i=1;i<50;i++){
            string shown=i==1?name:$"{name} ({i})",path=Path.Combine(folder,shown+".url");
            if(File.Exists(path))continue;
            guard();
            using(var file=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write)))file.Write(content);
            return (shown,path);
        }
        return null;
    }
}
public partial class Popup
{
    // Null when no browser of this kind is in front, so another route can look.
    async Task<string?> BrowserPlaceTurn(string q,IntPtr target,CancellationToken token)
    {
        if(Navigate.IsChecked!=true || PrivateText.Details(q) || Intent.IsDiscussion(System.Text.RegularExpressions.Regex.Replace(q,@"(?i)\bdo.not.track\b","tracking")))return null;
        if(SiteShortcut.Asked(q)){
            if(!await Task.Run(()=>Desktop.Browser(target),token))return null;
            await TaskCheckpoint(token);State(2,"Acting");
            if(await Task.Run(()=>Desktop.SaveSiteShortcut(target,RequireReadyToDispatch),token) is not {} made)return "I can’t make a shortcut to this page.";
            UndoLog.Add(new("copy","saved “"+made.Name+"”",To:made.Path,After:UndoFiles.Stamp(made.Path)));
            return $"I put a shortcut to this page on your desktop. It’s called “{made.Name}”.";
        }
        if(BrowserPlace.Read(q) is not {} place)return null;
        string process=await Task.Run(()=>Desktop.RunsAs(target,"chrome")?"chrome":Desktop.RunsAs(target,"msedge")?"msedge":"",token);
        if(process=="" || place.Browser!="" && place.Browser!=process || place.Address(process) is not {} address)return null;
        await TaskCheckpoint(token);State(2,"Acting");
        bool exact=await Task.Run(()=>Desktop.OpenBrowserPlace(target,address,token,RequireReadyToDispatch),token);
        return place.Reply(process=="chrome"?"Chrome":"Edge",exact);
    }
}
