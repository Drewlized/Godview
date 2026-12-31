using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

internal enum CodeAct{Panel,Menu,File,Zoom,Terminal,NewFile}
/// <summary>The few harmless things GODVIEW does in Visual Studio Code, chosen by the person on 2026-12-31: panels, menus, files that are
/// listed, zoom and closing. It never types there and never uses the terminal. Every other request there is refused as before.</summary>
internal sealed record CodeEditor(CodeAct Act,string Name="")
{
    internal static CodeEditor? Read(string q)
    {
        if(q.Length>160 || q.Contains('\n') || Intent.IsDiscussion(q) || WindowsControl.OnlyAsks(q))return null;
        string cmd=Actions.CommandText(q).Trim().TrimEnd('.','!','?',' '),w=WindowsSettings.RequestWords(cmd);
        const string open="(?:open|show(?: me)?|go to|switch to|bring up|click(?: on)?|press)";
        if(Regex.IsMatch(w,$"^(?:{open}|start|make|create|use|focus)(?: up)? (?:the |a |my )?(?:new )?(?:integrated )?terminal(?: (?:menu|panel|window|tab))?$"))return new(CodeAct.Terminal);
        if(Regex.IsMatch(w,"^(?:make|create|start|open) (?:a |another )?(?:new |blank |empty )(?:text )?file$|^new file$"))return new(CodeAct.NewFile);
        var panel=Regex.Match(w,$"^{open} (?:the |my )?(?:(?<v>search|extensions?|source control)(?: (?:panel|view|side ?bar|tab))?|(?<v>explorer|files?|git) (?:panel|view|side ?bar|tab))$");
        if(panel.Success)return new(CodeAct.Panel,panel.Groups["v"].Value switch{"search"=>"Search","extension" or "extensions"=>"Extensions","source control" or "git"=>"Source Control",_=>"Explorer"});
        var menu=Regex.Match(w,"^(?:open|click(?: on)?|show(?: me)?|press) (?:the )?(?<m>file|edit|selection|view|go|run|help) menu$");
        if(menu.Success)return new(CodeAct.Menu,char.ToUpperInvariant(menu.Groups["m"].Value[0])+menu.Groups["m"].Value[1..]);
        if(Regex.IsMatch(w,@"\bzoom\b") && Desktop.ZoomGoal(q) is {} zoom)return new(CodeAct.Zoom,zoom);
        var file=Regex.Match(cmd,@"^(?:open|show(?: me)?|go to|click(?: on)?) (?:the )?(?:file )?(?<f>[^\\/:*?""<>|]{1,80}\.[A-Za-z0-9]{1,10})$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        // A site or a version number isn't a file. Endings that code files have too, such as .py, .rs, .md and .sh, stay files.
        return file.Success && !Regex.IsMatch(file.Groups["f"].Value,@"(?i)\b(?:and|then)\b|\.(?:com|org|net|io|dev|co|uk|edu|gov|ai|app|tv|info|me|eu|de|fr|es|it|nl|us|ca|mx|br|au|jp|in)$|\.\d+$")?new(CodeAct.File,file.Groups["f"].Value.Trim()):null;
    }
    /// <summary>"Search (Ctrl+Shift+F)" and "Explorer (Ctrl+Shift+E) - 1 unsaved file" are the panels Search and Explorer.</summary>
    internal static bool PanelNamed(string shown,string wanted)=>Regex.IsMatch(shown,"^"+Regex.Escape(wanted)+@"(?: \([^)]*\))?(?: - .*)?$",RegexOptions.CultureInvariant);
    /// <summary>The list says "notes.txt" or "notes.txt, Modified".</summary>
    internal static bool FileNamed(string shown,string wanted)=>Regex.IsMatch(shown.Trim(),"^"+Regex.Escape(wanted)+@"(?:,.*| •.*)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>What lies around an entry, from the inside out. The menu bar has to come before any menu.</summary>
    internal static bool InMenuBar(System.Collections.Generic.IEnumerable<string> around)=>around.FirstOrDefault(k=>k is "ControlType.MenuBar" or "ControlType.Menu" or "ControlType.MenuItem")=="ControlType.MenuBar";
    /// <summary>Open files are tabs and the list on the side is a tree. A list can be the suggestions while somebody writes.</summary>
    internal static bool HoldsFile(string kind)=>kind is "ControlType.TabItem" or "ControlType.TreeItem";
    /// <summary>The title begins with the whole name: "app.js - Trial - Visual Studio Code", perhaps after a dot for unsaved work.</summary>
    internal static bool TitleNames(string title,string wanted)=>Regex.IsMatch(title,@"^(?:● ?)?"+Regex.Escape(wanted)+@"(?: \([^)]*\))?(?: [-–—•] |$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
}
public static partial class Desktop
{
    /// <summary>Visual Studio Code itself. Its protected windows, other editors and everything else stay refused.</summary>
    internal static bool CodeWindow(IntPtr h)
    {
        try{return h!=0 && ProcessName(Check(h,true))=="code";}
        catch(Exception e)when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){return false;}
    }
    // Closing is the one ordinary route that may reach Visual Studio Code.
    static uint CheckToClose(IntPtr h)=>Check(h,CodeWindow(h));
    static void RequireCode(IntPtr h,Action guard,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();guard();
        if(!CodeWindow(h))throw Error("The window changed, so I stopped.");
        RequireFocus(h);
    }
    static AutomationElement[] CodeParts(IntPtr h,ControlType kind,Func<string,bool> fits,CancellationToken ct)
    {
        // Its window tells its parts a moment after the first look.
        for(int i=0;;i++){
            var found=Controls(AutomationElement.FromHandle(h),kind).Where(a=>!a.Current.IsOffscreen && a.Current.IsEnabled && fits(a.Current.Name??"")).Take(3).ToArray();
            if(found.Length>0 || i==3)return found;
            if(ct.WaitHandle.WaitOne(300))ct.ThrowIfCancellationRequested();
        }
    }
    static bool InTerminal(AutomationElement? a)
    {
        for(int i=0;i<12 && a!=null;i++,a=TreeWalker.ControlViewWalker.GetParent(a))
            if(a.Current.ControlType!=ControlType.Window && a.Current.ControlType!=ControlType.Document && Regex.IsMatch(a.Current.Name??"",@"(?i)\bterminal\b"))return true;
        return false;
    }
    // "Run" can also be an entry of a menu that is open. Pressing that would do it.
    static bool OnMenuBar(AutomationElement a)
    {
        var around=new System.Collections.Generic.List<string>();
        for(int i=0;i<5 && TreeWalker.ControlViewWalker.GetParent(a) is {} up;i++,a=up)around.Add(up.Current.ControlType.ProgrammaticName);
        return CodeEditor.InMenuBar(around);
    }
    static string ShowPanel(IntPtr h,string name,CancellationToken ct,Action guard)
    {
        static bool Shown(AutomationElement a)=>a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var p) && ((SelectionItemPattern)p).Current.IsSelected;
        var tabs=CodeParts(h,ControlType.TabItem,n=>CodeEditor.PanelNamed(n,name),ct);
        if(tabs.Length!=1)return $"I don’t see one {name} panel in VS Code.";
        // Choosing the open panel again would hide it.
        if(Shown(tabs[0]))return $"The {name} panel is already open.";
        RequireCode(h,guard,ct);
        if(tabs[0].TryGetCurrentPattern(InvokePattern.Pattern,out var press))PressThrough(h,((InvokePattern)press).Invoke,ct);
        else if(tabs[0].TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pick))PressThrough(h,((SelectionItemPattern)pick).Select,ct);
        else return "VS Code doesn’t let me open that panel.";
        return Until(()=>CodeParts(h,ControlType.TabItem,n=>CodeEditor.PanelNamed(n,name),ct).Any(Shown),1500,ct)?$"The {name} panel is open.":$"I chose {name} in VS Code, but couldn’t see it open.";
    }
    internal static string RunCode(IntPtr h,CodeEditor wanted,CancellationToken ct,Action guard)
    {
        const string app="VS Code";
        try{
            RequireCode(h,guard,ct);
            switch(wanted.Act){
                case CodeAct.NewFile:return $"I don’t make files in {app}.";
                case CodeAct.Terminal:return $"I leave the terminal in {app} to you.";
                case CodeAct.Zoom:
                    var focus=AutomationElement.FocusedElement;
                    if(focus==null || InTerminal(focus))return $"The cursor is in the terminal in {app}. I press nothing there.";
                    int key=wanted.Name switch{"zoom in"=>0xBB,"zoom out"=>0xBD,_=>0x60};
                    RequireCode(h,guard,ct);
                    Send(Key(17),Key(key),Key(key,2),Key(17,2));
                    return wanted.Name switch{"zoom in"=>$"I pressed Ctrl+Plus to zoom in in {app}.","zoom out"=>$"I pressed Ctrl+Minus to zoom out in {app}.",_=>$"I set the zoom in {app} back."};
                case CodeAct.Panel:return ShowPanel(h,wanted.Name,ct,guard);
                case CodeAct.Menu:{
                    var menus=CodeParts(h,ControlType.MenuItem,n=>n==wanted.Name,ct).Where(OnMenuBar).ToArray();
                    if(menus.Length!=1)return $"I don’t see a {wanted.Name} menu in {app}. In a narrow window it is under “More”.";
                    int before=Controls(AutomationElement.FromHandle(h),ControlType.MenuItem).Length;
                    RequireCode(h,guard,ct);
                    if(menus[0].TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var open)){
                        if(((ExpandCollapsePattern)open).Current.ExpandCollapseState==ExpandCollapseState.Expanded)return $"The {wanted.Name} menu is already open.";
                        PressThrough(h,((ExpandCollapsePattern)open).Expand,ct);
                    }
                    else if(menus[0].TryGetCurrentPattern(InvokePattern.Pattern,out var press))PressThrough(h,((InvokePattern)press).Invoke,ct);
                    else return $"{app} doesn’t let me open that menu.";
                    return Until(()=>Controls(AutomationElement.FromHandle(h),ControlType.MenuItem).Length>before,1500,ct)?$"The {wanted.Name} menu is open.":$"I asked for the {wanted.Name} menu in {app}, but couldn’t see it open.";
                }
                default:{
                    // Already open files are tabs. Otherwise the file has to be in the list on the side.
                    bool Fits(string n)=>CodeEditor.FileNamed(n,wanted.Name);
                    bool Open()=>CodeEditor.TitleNames(Name(h),wanted.Name);
                    if(Open())return $"“{wanted.Name}” is already open.";
                    // Never a ListItem: the suggestions while somebody writes are those, and they hold file names too.
                    AutomationElement[] Rows()
                    {
                        var all=Controls(AutomationElement.FromHandle(h),ControlType.TabItem,ControlType.TreeItem).Where(a=>CodeEditor.HoldsFile(a.Current.ControlType.ProgrammaticName) && !a.Current.IsOffscreen && a.Current.IsEnabled && Fits(a.Current.Name??"")).ToArray();
                        var tabs=all.Where(a=>a.Current.ControlType==ControlType.TabItem).ToArray();
                        return tabs.Length>0?tabs:all;
                    }
                    var rows=Rows();
                    // Another panel can be in front of the list of files.
                    if(rows.Length==0){
                        ShowPanel(h,"Explorer",ct,guard);
                        Until(()=>(rows=Rows()).Length>0,1500,ct);
                    }
                    if(rows.Length==0)return $"I don’t see “{wanted.Name}” in {app}’s list of files. Open its folder there first.";
                    if(rows.Length>1)return $"I see more than one “{wanted.Name}” in {app}. Click the one you want.";
                    RequireCode(h,guard,ct);
                    if(rows[0].TryGetCurrentPattern(InvokePattern.Pattern,out var press))PressThrough(h,((InvokePattern)press).Invoke,ct);
                    else if(rows[0].TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pick))PressThrough(h,((SelectionItemPattern)pick).Select,ct);
                    else return $"{app} doesn’t let me open that file.";
                    return Until(Open,2500,ct)?$"Opened “{wanted.Name}” in {app}.":$"I chose “{wanted.Name}” in {app}, but couldn’t see it open.";
                }
            }
        }catch(Exception e)when(e is ElementNotAvailableException or COMException){return $"{app} changed while I was looking. Please ask again.";}
    }
}
public partial class Popup
{
    async Task<string?> CodeTurn(string q,IntPtr target,CancellationToken token)
    {
        if(target==0 || CodeEditor.Read(q) is not {} wanted || !await Task.Run(()=>Desktop.CodeWindow(target),token))return null;
        if(wanted.Act==CodeAct.Terminal)return "I leave the terminal in VS Code to you.";
        if(wanted.Act==CodeAct.NewFile)return "I don’t make or write files in VS Code. I can open files and panels there.";
        return await Everyday(q,null,"Do this in VS Code?","Continue",async ct=>{
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            return await Task.Run(()=>Desktop.RunCode(target,wanted,ct,RequireReadyToDispatch),ct);
        },token);
    }
}
