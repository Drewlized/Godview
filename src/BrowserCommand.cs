using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>"Open a private window", "bookmark this page" and "print this page": one documented shortcut each.</summary>
internal sealed record BrowserCommand(string Kind,string Browser="")
{
    const string Named="(?:google chrome|chrome|microsoft edge|edge|mozilla firefox|firefox|brave)";
    const string Page="(?:this|the|this current|the current) (?:web ?page|page|website|site|tab|article)";
    // "Add this to my favorites" can mean a shop's or a player's own list, so that needs the word page.
    /// <summary>Only the whole request. "Open YouTube in a private window" names a place and has another route.</summary>
    internal static BrowserCommand? Read(string text)
    {
        if(text.Length>120 || text.IndexOfAny(['"','“','”'])>=0 || WindowsControl.OnlyAsks(text) || Intent.IsDiscussion(text))return null;
        string q=Regex.Replace(WindowsSettings.RequestWords(text),"^(?:(?:can|could|would|will) you|go ahead and|ok|okay|now|orbit|godview) (?:please |just )?","");
        var m=Regex.Match(q,"^(?:(?:(?:open|start|launch|make|create|get|give me|show me|open up|open me)(?: up)? )?(?:a |an |the |another )?(?:new )?(?:(?:private|in private|inprivate|incognito)(?: browsing| browser)?(?: (?<b>"+Named+"))? (?:window|tab|session)|(?<b>"+Named+") (?:private|inprivate|incognito) window)|(?:go|browse|open) (?:incognito|privately)|(?:open|start|go to|switch to) (?:private|incognito|inprivate) (?:mode|browsing))(?: (?:in|on|with|using) (?<b>"+Named+"))?$");
        if(m.Success)return new("private",m.Groups["b"].Value switch{"" =>"",var b when b.Contains("chrome")=>"chrome",var b when b.Contains("edge")=>"msedge",var b when b.Contains("firefox")=>"firefox",_=>"brave"});
        if(Regex.IsMatch(q,"^(?:bookmark (?:"+Page+"|this|it)|favou?rite "+Page+"|(?:add|save|put) "+Page+" (?:to|in|into|as) (?:my |the |a )?(?:bookmarks?|favou?rites?)(?: bar| list)?|(?:make|create|add) a bookmark (?:for|of|to) "+Page+"|make "+Page+" a favou?rite|save "+Page+" for later)$"))return new("bookmark");
        return Regex.IsMatch(q,"^print (?:"+Page+"|this|it)(?: out)?$|^print out "+Page+"$")?new("print"):null;
    }
    /// <summary>Ctrl, perhaps Shift, and this key. From each browser's own help page: Firefox is the one with P for a private window.</summary>
    internal static (char Key,bool Shift)? Shortcut(string kind,string process)=>process is not ("chrome" or "msedge" or "brave" or "firefox")?null:kind switch{
        "private"=>(process=="firefox"?'P':'N',true),
        "bookmark"=>('D',false),
        "print"=>('P',false),
        _=>null};
    /// <summary>What the browser's own box says: "added", "open" or "".</summary>
    internal static string Sign(string kind,string name)
    {
        name=Regex.Replace(name,@"\p{C}+","").Trim();
        if(kind=="print")return Regex.IsMatch(name,@"(?i)^print(?: preview)?$")?"open":"";
        if(Regex.IsMatch(name,@"(?i)^(?:bookmark|favou?rite) (?:added|saved)[.!]?$"))return "added";
        return Regex.IsMatch(name,@"(?i)^(?:add|edit|new) (?:bookmark|favou?rite)$")?"open":"";
    }
    internal static string Reply(string kind,string app,string sign)=>(kind,sign) switch{
        ("bookmark","added")=>$"{app} added this page to your {(app=="Edge"?"favorites":"bookmarks")}.",
        ("bookmark","open")=>$"The {(app=="Edge"?"favorite":"bookmark")} box for this page is open. Check the name and folder there, then save it.",
        ("bookmark",_)=>$"I sent {app}’s bookmark shortcut once, but couldn’t see its box. Check the star in the address bar.",
        ("print","open")=>"The print window is open. I printed nothing. Check the printer there first.",
        ("print",_)=>$"I sent {app}’s print shortcut once, but couldn’t see its print window. I didn’t press Print.",
        ("private","private")=>$"Opened a private window in {app}.",
        ("private","new")=>"A new window opened, but I couldn’t confirm that it’s private. Check it before you browse.",
        _=>$"I sent {app}’s private window shortcut once, but saw no new window. It may be turned off on this PC."};
}

public static partial class Desktop
{
    /// <summary>Sends the shortcut once to this browser. Null for a browser whose shortcut isn't known here.</summary>
    internal static string? RunBrowserCommand(IntPtr h,BrowserCommand command,CancellationToken token,Action guard)
    {
        uint pid=Check(h);
        string process=ProcessName(pid),app=AppLabel(process,Name(h),pid);
        if(BrowserCommand.Shortcut(command.Kind,process) is not {} shortcut)return null;
        BrowserFocus(h,token);
        var idle=Measure();
        var known=command.Kind=="private"?BrowserWindows(process):null;
        // A box that is open already would look like the result.
        if(command.Kind!="private" && CommandSign(h,process,command.Kind)!="")return command.Kind=="print"?"The print window is already open.":"That box is already open.";
        RequireFocus(h);idle.RequireUnchanged();guard();token.ThrowIfCancellationRequested();
        var keys=new List<Input>{Key(17)};
        if(shortcut.Shift)keys.Add(Key(16));
        keys.Add(Key(shortcut.Key));keys.Add(Key(shortcut.Key,2));
        if(shortcut.Shift)keys.Add(Key(16,2));
        keys.Add(Key(17,2));
        try{Send(keys.ToArray());}
        catch{Send(Key(shortcut.Key,2),Key(16,2),Key(17,2));throw;}
        var after=Measure();
        string sign="";
        for(long began=Environment.TickCount64;Environment.TickCount64-began<4500;){
            if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
            // The box or the new window may be in front now. Only the person's own input ends the wait.
            after.RequireInput(Measure(),true);
            try{
                if(known==null){if((sign=CommandSign(h,process,command.Kind))!="")break;continue;}
                var front=GetForegroundWindow();
                if(front==h || known.Contains(front) || !BrowserWindows(process).Contains(front))continue;
                sign="new";
                // The title and the browser's own mark can come a moment later than the window.
                if(PrivateWindow.Judge(process,Name(front),PrivateSigns(front,token))==PrivateWindow.Answer.Private){sign="private";break;}
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException){}
        }
        return BrowserCommand.Reply(command.Kind,app,sign);
    }
    internal static string RunsAs(IntPtr h)=>ProcessName(Check(h));
    internal static bool RunsAs(IntPtr h,string process)=>ProcessName(Check(h))==process;
    static HashSet<IntPtr> BrowserWindows(string process)
    {
        var found=new HashSet<IntPtr>();
        EnumWindows((w,_)=>{
            // A program can close while the list is read.
            try{if(Candidate(w)){GetWindowThreadProcessId(w,out uint owner);if(ProcessName(owner)==process)found.Add(w);}}
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){}
            return true;
        },0);
        return found;
    }
    // The browser puts the cursor in its box, so the box is around the focused control. A page can't
    // pass for it: the walk stops at a web document. Firefox and Chromium print from a page of their own.
    static string CommandSign(IntPtr h,string process,string kind)
    {
        var node=AutomationElement.FocusedElement;
        if(node==null || ProcessName((uint)node.Current.ProcessId)!=process)return "";
        var top=AutomationElement.FromHandle(h);
        for(int i=0;i<16 && node!=null && !Automation.Compare(node,top);i++,node=TreeWalker.ControlViewWalker.GetParent(node)){
            var type=node.Current.ControlType;
            if(type==ControlType.Document && Uri.TryCreate(Val(node),UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" or "file")return "";
            if(type!=ControlType.Button && type!=ControlType.Edit && BrowserCommand.Sign(kind,node.Current.Name??"") is {Length:>0} own)return own;
            // The title can be a line of text at the top of the box.
            if(type==ControlType.Button || type==ControlType.Edit || type==ControlType.ComboBox || type==ControlType.Document)continue;
            foreach(AutomationElement text in node.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text)))
                if(BrowserCommand.Sign(kind,text.Current.Name??"") is {Length:>0} title)return title;
        }
        return "";
    }
}
public partial class Popup
{
    // Null when no browser is in front, so another route can look.
    async Task<string?> BrowserTurn(string q,BrowserCommand command,IntPtr target,CancellationToken token)
    {
        if(!Desktop.Browser(target))return null;
        if(command.Browser!="" && !Desktop.RunsAs(target,command.Browser))return "That browser isn’t in front. Bring it to the front, then ask again.";
        if(Navigate.IsChecked!=true)await Review(q,command.Kind switch{"private"=>"Open a private window?","print"=>"Open the print window?",_=>"Bookmark this page?"},"Continue",token);
        await TaskCheckpoint(token);State(2,"Acting");
        return await Task.Run(()=>Desktop.RunBrowserCommand(target,command,token,RequireReadyToDispatch),token);
    }
}
