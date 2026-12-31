using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>"Print this page", "bookmark this", "make Chrome full screen", "lock the computer". Refresh is in BrowserToolbar.</summary>
/// <param name="App">Chrome or Edge, when the person named it.</param>
internal sealed record CommonAction(CommonAction.Do Kind,string App="")
{
    internal enum Do{Print,Bookmark,FullScreen,LeaveFullScreen,Lock}

    /// <summary>The whole request has to be one of these. "Print" with anything unknown behind it, such as a number of copies, is not.</summary>
    internal static CommonAction? Read(string text)
    {
        if(text.Length>90 || text.IndexOfAny(['"','“','”','?'])>=0 || WindowsControl.OnlyAsks(text))return null;
        string q=WindowsSettings.RequestWords(text);
        q=Regex.Replace(q,"^(?:(?:can|could|would|will) you|go ahead and|ok|okay|now|orbit|godview) (?:please |just )?","");
        q=Regex.Replace(q,"\\bfullscreen\\b","full screen");
        const string page="(?:(?:this|that|the|my) )?(?:whole |current |web ?)?(?:page|webpage|website|site|tab|article|recipe)";
        const string browser="(?<app>chrome|google chrome|edge|microsoft edge|(?:the |my |this )?browser(?: window)?)";
        if(Regex.IsMatch(q,$"^print(?: (?:it|this|that|{page}|(?:this|that|the|my) (?:file|document|doc|letter|sheet|spreadsheet|presentation|picture|photo|image|email)))?(?: out)?$|^print out (?:this|that|{page}|(?:this|the|my) (?:document|doc|file))$|^(?:open|show|bring up) the print (?:window|dialog|dialogue|menu|preview)$"))return new(Do.Print);
        // "Add this to my favorites" may be the shop's own button.
        if(Regex.IsMatch(q,$"^bookmark(?: (?:it|this|that|{page}))?$|^(?:add|save) (?:it|this|that|{page}) (?:to|in|as) (?:(?:my|the|a) )?bookmarks?(?: bar)?$|^(?:add|save) {page} (?:to|in|as) (?:(?:my|the|a) )?favou?rites?(?: bar)?$|^make (?:this|{page}) a bookmark$|^make {page} a favou?rite$"))return new(Do.Bookmark);
        string App(Match m)=>m.Groups["app"].Value switch{"chrome" or "google chrome"=>"Chrome","edge" or "microsoft edge"=>"Edge",_=>""};
        if(Regex.Match(q,$"^(?:make|turn|put) {browser} (?:in(?:to)? |go )?full screen$|^(?:full screen|expand) {browser}(?: to full screen)?$|^(?:go|switch|put it) (?:in)?to full screen in {browser}$") is {Success:true} full)return new(Do.FullScreen,App(full));
        if(Regex.Match(q,$"^(?:take|get|bring) {browser} out of full screen$|^(?:exit|leave|close|end|stop) full screen (?:in|on|for) {browser}$|^(?:exit|leave|get out of|end) {browser}(?:[’'s ]+)?full screen$") is {Success:true} leave)return new(Do.LeaveFullScreen,App(leave));
        // The PC, by name. "Lock it", "lock the door" and "lock the file" are something else.
        if(Regex.IsMatch(q,"^lock (?:up )?(?:the |my |this )?(?:computer|pc|laptop|desktop|machine|windows|(?:computer |pc |laptop )?screen)$"))return new(Do.Lock);
        return null;
    }
    // Ctrl+P is something else in many other apps, and Ctrl+D deletes a file in File Explorer.
    internal static bool Prints(string app)=>app is "Chrome" or "Edge" or "Firefox" or "Brave" or "Word" or "Excel" or "PowerPoint" or "Notepad" or "WordPad" or "Paint" or "Photos" or "Outlook" or "Acrobat" or "Adobe Acrobat";
    internal static bool Browses(string app)=>app is "Chrome" or "Edge" or "Firefox" or "Brave";
    /// <summary>False when the app in front has its own way to do this, or none. Then the request goes the ordinary way.</summary>
    internal bool Fits(string app)=>Kind switch{Do.Print=>Prints(app),Do.Bookmark=>Browses(app),_=>true};
    // Ctrl+D fills cells or copies a slide in these pages.
    internal static bool OwnKeys(string title)=>Regex.IsMatch(title,@"\bGoogle (?:Sheets|Slides|Docs|Drawings)\b|\b(?:Microsoft )?(?:Excel|PowerPoint|Word)(?: Online| for the web)?(?= [-–—] |$)|\.(?:xls|ppt|doc)[xm]?\b|\b(?:Figma|Canva|Miro)\b",RegexOptions.IgnoreCase);
    /// <summary>Why this can't be done in the app in front, or null.</summary>
    internal string? Not(string app)=>Kind switch{
        Do.Lock or Do.Print=>null,
        _ when !Browses(app)=>"Bring the browser window you want to the front, then ask again.",
        _ when App.Length>0 && App!=app=>$"{app} is in front, not {App}. Bring {App} to the front, then ask again.",
        _=>null};
}

public partial class Popup
{
    async Task<string?> CommonTurn(string q,CommonAction wanted,IntPtr target,CancellationToken token)
    {
        if(wanted.Kind==CommonAction.Do.Lock)
            // With other sound playing, a film may have said it.
            return await Everyday(q,askedOverSound?"Lock this PC?":null,"Lock this PC?","Lock",async ct=>{
                await TaskCheckpoint(ct);RequireReadyToDispatch();
                return Desktop.LockPc()?"Locking the PC.":"Windows didn’t lock the PC.";
            },token);
        if(target==0)return "Click the window you mean first, then ask again.";
        var seen=await Task.Run(()=>Desktop.ReadKeyTarget(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        if(!wanted.Fits(seen.App))return null;
        if(wanted.Not(seen.App) is {} no)return no;
        if(wanted.Kind==CommonAction.Do.Bookmark && CommonAction.OwnKeys(Desktop.Name(target)))return "The bookmark keys do something else on this page, so I pressed nothing.";
        bool leave=wanted.Kind==CommonAction.Do.LeaveFullScreen,screen=leave || wanted.Kind==CommonAction.Do.FullScreen;
        // F11 goes both ways, so look first.
        if(screen && Desktop.FillsScreen(target)!=leave)return leave?seen.App+" isn’t in full screen.":seen.App+" is in full screen already.";
        var key=wanted.Kind switch{CommonAction.Do.Print=>new KeyRequest("Ctrl+P",'P',true),CommonAction.Do.Bookmark=>new KeyRequest("Ctrl+D",'D',true),_=>new KeyRequest("F11",122)};
        string ask=wanted.Kind switch{CommonAction.Do.Print=>$"Open the print window in {seen.App}?",CommonAction.Do.Bookmark=>$"Bookmark this page in {seen.App}?",_=>leave?$"Take {seen.App} out of full screen?":$"Make {seen.App} full screen?"};
        return await Everyday(q,null,ask,"Continue",async ct=>{
            await TaskCheckpoint(ct);State(2,"Acting");
            string said=await Task.Run(()=>Desktop.PressKey(key,seen,false,ct,RequireReadyToDispatch),ct);
            if(!said.StartsWith("Pressed ",StringComparison.Ordinal))return said;
            if(wanted.Kind==CommonAction.Do.Print)return $"I asked {seen.App} for its print window. Nothing prints until you choose Print there.";
            if(wanted.Kind==CommonAction.Do.Bookmark)return $"I pressed the bookmark keys in {seen.App}. It shows where the page is saved.";
            for(int i=0;i<30 && Desktop.FillsScreen(target)==leave;i++)await Task.Delay(50,ct);
            return Desktop.FillsScreen(target)==leave?$"I pressed F11, but {seen.App} didn’t change.":leave?seen.App+" is out of full screen.":seen.App+" is in full screen. Say “take "+seen.App+" out of full screen” to go back.";
        },token);
    }
}

public static partial class Desktop
{
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    internal static bool LockPc()=>LockWorkStation();
    /// <summary>A maximized window leaves the taskbar or sticks out over the edge. Only full screen is exactly the display.</summary>
    internal static bool FillsScreen(nint h)=>GetWindowRect(h,out var r) && Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom)==System.Windows.Forms.Screen.FromHandle(h).Bounds;
}
