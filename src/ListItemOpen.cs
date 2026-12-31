using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>"Open notes.txt", "open the recipes folder", "expand photos": one item the program in front shows in a list or tree.</summary>
/// <param name="Name">The name without "folder" or "file". Empty when those words belong to the name, as in "the new folder".</param>
/// <param name="Whole">Everything that was said after the verb. An item can be called "Recipes folder" or "My notes".</param>
/// <param name="Clear">An item is meant and no app or website: the name has a file ending, or the words say file or folder.</param>
internal sealed record ListItemRequest(string Name,string Whole,string Kind,bool Expand,bool Clear)
{
    // Without a file ending these point at something instead of naming it.
    const string Pointing=@"^(?:this|that|it|its|these|those|them|here|there|an?|any|another|new|selected|highlighted|current|same|first|second|third|fourth|last|latest|next|previous|other|containing|parent|all|everything|one|something|right|wrong|whole)\b";
    // Windows' own folders have a route that works from everywhere.
    const string Main=@"(?i)^(?:downloads?|documents?|desktop|pictures|photos|music|videos)$";
    // "Amazon.com" is a website before it is a file.
    const string Site="^(?:com|org|net|io|ai|tv|co|uk|edu|gov|app|dev|de|fr|es|it|nl|eu|us|ca|me|so|gg|fm|ly|be|info|biz|shop|store|online|site|xyz)$";
    // Opening one of these can run something, or leads to something else that does.
    static readonly HashSet<string> programs=new(("exe com bat cmd ps1 ps1xml ps2 psm1 psd1 psc1 vb vbs vbe js jse mjs ws wsf wsh wsc msi msp mst msix msixbundle appx appxbundle appinstaller application appref-ms "+
        "lnk url website scr pif cpl msc reg hta jar jnlp py pyw pyz rb pl sh bash dll ocx sys inf ahk au3 gadget scf sct settingcontent-ms library-ms search-ms iso img vhd vhdx diagcab diagpkg chm hlp xll rdp theme themepack msu wsb iqy slk vsix docm dotm xlsm xltm xlam xlsb pptm potm ppam ppsm sldm one library-ms pyzw msh inx isu job").Split(' '),StringComparer.OrdinalIgnoreCase);

    internal static ListItemRequest? Read(string text)
    {
        if(text.Length>200 || Intent.IsDiscussion(text) || Regex.IsMatch(text,@"(?i)\b(?:never|don['’]?t|do not)\b"))return null;
        var m=Regex.Match(Actions.CommandText(text),@"(?i)^(?<verb>open|expand|double[- ]click(?: on)?) (?<article>(?:the |my )?)(?<rest>.+)$");
        if(!m.Success)return null;
        // Speech writes the ending as a word: "notes dot txt".
        string whole=Regex.Replace(m.Groups["rest"].Value.Trim().Trim('"','“','”').Trim(),@"(?i) dot ([a-z0-9]{1,5})(?= file$|$)",".$1"),name=whole,kind="";
        if(whole.Length is 0 or >160 || Regex.IsMatch(whole,@"[\p{Cc}\p{Cf}\\/:*?<>|]"))return null;
        var after=Regex.Match(whole,@"(?i)^(?<name>.+) (?<kind>folder|directory|file)$");
        var before=Regex.Match(whole,@"(?i)^(?<kind>folder|directory|file) (?:called |named )?(?<name>.+)$");
        if((after.Success?after:before) is {Success:true} said){name=said.Groups["name"].Value.Trim('"','“','”',' ');kind=said.Groups["kind"].Value.ToLowerInvariant()=="file"?"file":"folder";}
        string ending=Ending(name);
        if(ending==""){
            if(Regex.IsMatch(whole,@"(?i)^(?:this|that|its?|these|those|an?|any|another|all)\b"))return null;
            if(Regex.IsMatch(name,"(?i)"+Pointing))name="";
        }
        if(name.Length<2 && kind=="")return null;
        return new(name,m.Groups["article"].Value+whole,kind,m.Groups["verb"].Value.StartsWith("e",StringComparison.OrdinalIgnoreCase),
            ending!="" && !Regex.IsMatch(ending,"(?i)"+Site) || kind!="" && !Regex.IsMatch(name,Main));
    }
    /// <summary>The file ending without its dot, or "". A number such as "v1.2" is no ending.</summary>
    internal static string Ending(string name)=>Regex.Match(name,@"(?i)(?<=[^\s.]\.)(?=[a-z0-9-]*[a-z])[a-z0-9-]{1,18}$").Value;
    static string Stem(string name)=>Ending(name) is {Length:>0} e?name[..^(e.Length+1)]:name;
    // The way Windows reads the ending, from the whole name: "setup .exe" and "invoice..exe" are programs.
    internal static bool Runs(string file)=>programs.Contains(System.IO.Path.GetExtension(file.Trim().TrimEnd(' ','.')).TrimStart('.').Trim());

    /// <summary>2 for the exact name, 1 when only the ending or a symbol is left out, 0 for another item. Folder is null when nobody says.</summary>
    internal static int Fit(ListItemRequest wanted,string file,bool? folder)
    {
        if(file.Length==0)return 0;
        // "The new folder" can be called "New folder", and "my notes" can be "My notes.txt".
        string bare=Regex.Replace(wanted.Whole,"(?i)^(?:the|my) ","");
        int all=Math.Max(Same(wanted.Whole,file),Same(bare,file));
        if(all==0 && wanted.Kind=="" && folder!=true && Ending(file)!="" && Ending(wanted.Whole)=="")all=Math.Min(1,Same(wanted.Whole,Stem(file)));
        if(all==2 || wanted.Name=="")return all;
        int whole=Same(wanted.Name,file);
        bool ending=Ending(file)!="";
        if(wanted.Kind=="folder" && (folder==false || folder==null && ending && whole<2) || wanted.Kind=="file" && folder==true)return 0;
        if(whole>0)return whole;
        if(all>0)return all;
        // A folder has no ending to leave out.
        return folder!=true && ending && Ending(wanted.Name)=="" && Same(wanted.Name,Stem(file))>0?1:0;
    }
    static int Same(string said,string name)=>said.Trim().Equals(name.Trim(),StringComparison.OrdinalIgnoreCase)?2:Desktop.SameName(said,name)?1:0;
    /// <summary>The one item that is meant. Empty means none, more than one means the person has to choose.</summary>
    internal static int[] Pick(ListItemRequest wanted,IReadOnlyList<(string File,bool? Folder)> items)
    {
        var fits=items.Select((x,i)=>(i,fit:Fit(wanted,x.File,x.Folder))).Where(x=>x.fit>0).ToArray();
        // "The pictures file" beside a folder "pictures" is pictures.zip.
        if(wanted.Kind=="file" && fits.Where(x=>Ending(items[x.i].File)!="" || items[x.i].Folder==false).ToArray() is {Length:>0} files)fits=files;
        int best=fits.Length==0?0:fits.Max(x=>x.fit);
        return fits.Where(x=>x.fit==best).Select(x=>x.i).ToArray();
    }
    /// <summary>A row in Explorer can leave out the ending that was said. Its real name is looked up before it counts.</summary>
    internal static bool MayBe(ListItemRequest wanted,string label)=>Fit(wanted,label,null)>0 || Fit(wanted,label,true)>0 ||
        Ending(wanted.Name)!="" && (Same(Stem(wanted.Name),label)>0 || Same(Stem(wanted.Whole),label)>0);

    /// <summary>In a file dialog Enter presses its main button. "" opens at once, "no" does nothing, anything else is asked.</summary>
    internal static string InDialog(string button,bool website,bool folder,string file)
    {
        if(folder)return "";
        string word=button.Replace("&","").Trim();
        // Save, or a button nobody knows: Enter could write over the file.
        if(!Regex.IsMatch(word,"(?i)^(?:open|import|insert|select|choose|load|add|play|attach|upload|send|share)\\b") || Regex.IsMatch(word,"(?i)\\bfolder\\b"))return "no";
        return website || Regex.IsMatch(word,"(?i)^(?:attach|upload|send|share)")?$"Give “{file}” to {(website?"this website":"the program")}? It may be sent right away.":"";
    }
    internal static string? Question(string file,bool? folder,bool hidden,string whole="")=>
        folder!=true && Runs(whole==""?file:whole)?$"“{file}” can run a program or a script. Open it?":
        // Explorer can hide the ending, and then a program looks like a document.
        hidden && folder==null?$"I can’t see what kind of file “{file}” is. It could be a program. Open it?":null;

    /// <summary>What was seen after opening. Nothing seen is never called opened.</summary>
    internal static string Line(string name,string seen,string front="")=>seen switch{
        "expanded" or "title" or "list" or "closed"=>$"Opened “{name}”.",
        "front" when front.Contains(Stem(name),StringComparison.OrdinalIgnoreCase)=>$"Opened “{name}”.",
        "front"=>$"I opened “{name}”. “{front}” came to the front.",
        "message"=>$"I tried to open “{name}”, and a message came up: “{front}”.",
        _=>$"I asked the program to open “{name}”, but I saw no change yet."};
}

public static partial class Desktop
{
    // Same words, and any symbol that was said has to be there: "C#" is not "C++".
    internal static bool SameName(string said,string name)=>Words(said) is {Length:>0} words && words==Words(name) && SameMarks(said,name);

    [DllImport("user32.dll",EntryPoint="GetWindow")] static extern IntPtr OwnerWindow(IntPtr h,uint relation); // 4 is the owner.
    sealed record ListRow(AutomationElement Element,string Label,System.Windows.Rect Rect,bool Tree);
    /// <summary>One item that was found, or a reply when it can't be chosen. Looking changes nothing.</summary>
    internal sealed class ListItemLook
    {
        internal IntPtr Window;internal string Title="",File="";internal string? Question,Reply;internal bool Explorer,Expand;
        internal AutomationElement? Element;internal bool Tree;internal string Label="";
        internal bool SameAs(ListItemLook other)=>Window==other.Window && File==other.File && Label==other.Label && Title==other.Title && Tree==other.Tree && Question==other.Question &&
            Element!=null && other.Element!=null && Automation.Compare(Element,other.Element);
    }
    static ListRow[] ListRows(IntPtr h)
    {
        var cache=new CacheRequest();
        foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.ControlTypeProperty})cache.Add(p);
        using(cache.Activate())
            return AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(
                new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new PropertyCondition(AutomationElement.IsEnabledProperty,true),
                new OrCondition(new[]{ControlType.ListItem,ControlType.DataItem,ControlType.TreeItem}.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray())))
                .Cast<AutomationElement>().Where(a=>!string.IsNullOrWhiteSpace(a.Cached.Name) && !a.Cached.BoundingRectangle.IsEmpty)
                .Select(a=>new ListRow(a,a.Cached.Name.Trim(),a.Cached.BoundingRectangle,a.Cached.ControlType==ControlType.TreeItem)).ToArray();
    }
    internal static ListItemLook? LookForListItem(IntPtr h,ListItemRequest wanted,CancellationToken ct)
    {
        ListItemLook? found;
        try{found=FindListItem(h,wanted,ct);}
        catch(Exception e)when(e is ElementNotAvailableException or COMException or InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){return null;}
        // Development tools, terminals and system windows say no here, also when the item is there.
        if(found is {Reply:null})Check(h);
        return found;
    }
    static ListItemLook? FindListItem(IntPtr h,ListItemRequest wanted,CancellationToken ct)
    {
        if(h==0 || !Viewable(h))return null;
        GetWindowThreadProcessId(h,out uint pid);
        string process=ProcessName(pid),type=AutomationClass(h);
        bool dialog=type=="#32770",website=Browser(h);
        // A web page has its own routes. The Start menu and search only list programs.
        if(website && !dialog || process is "searchhost" or "searchapp" or "startmenuexperiencehost" or "shellexperiencehost")return null;
        bool explorer=process=="explorer" && type=="CabinetWClass";
        var rows=ListRows(h).Where(r=>explorer?ListItemRequest.MayBe(wanted,r.Label):ListItemRequest.Fit(wanted,r.Label,r.Tree && explorer?true:null)>0).ToArray();
        ct.ThrowIfCancellationRequested();
        ListItemLook Say(string reply)=>new(){Window=h,Reply=reply};
        // The list shows what is in the open folder. The tree beside it repeats some of those names.
        foreach(bool tree in new[]{false,true}){
            var part=rows.Where(r=>r.Tree==tree).ToArray();
            // A row can hold a cell of its own kind with the same name and place.
            if(!tree)part=part.Where(r=>!part.Any(o=>o!=r && o.Label==r.Label && o.Rect!=r.Rect && o.Rect.Contains(r.Rect))).ToArray();
            if(part.Length==0 || wanted.Expand && !tree || dialog && tree)continue;
            if(part.Length>12)return Say("I see many items with that name. Say “show numbers” to choose.");
            var real=explorer && !tree?InFolder(h,part.Select(r=>r.Label).ToArray(),ListItemRequest.Ending(wanted.Name),ct):null;
            var items=part.Select((r,i)=>explorer && tree?(r.Label,true):real?[i] is {} x?(x.File,x.Folder):(File:r.Label,Folder:(bool?)null)).ToArray();
            var picked=ListItemRequest.Pick(wanted,items);
            if(picked.Length==0)continue;
            if(picked.Length>1){
                var names=picked.Select(i=>Clean(items[i].File,60)).Distinct().Take(3).ToArray();
                return Say(names.Length>1?"Which one do you mean: "+string.Join(" or ",names.Select(n=>"“"+n+"”"))+"?":$"I see more than one “{names[0]}” here. Say “show numbers” to choose.");
            }
            var row=part[picked[0]];var (file,folder)=items[picked[0]];
            if(!InWindow(h,row.Element))return null;
            // In other programs a list can hold commands. Only a plain name is opened there.
            if(!explorer && !dialog && !wanted.Clear && ListItemRequest.Ending(file)=="" && (LastingEffect(file) || UnclearCommand("Button",file)))return null;
            var look=new ListItemLook{Window=h,Title=Name(h),File=Clean(file,90),Label=row.Label,Element=row.Element,Tree=tree,Explorer=explorer,Expand=wanted.Expand};
            look.Question=ListItemRequest.Question(look.File,folder,explorer,file);
            if(dialog || !explorer && OwnerWindow(h,4)!=0){
                // In any other dialog Enter can press a button that has nothing to do with the list.
                if(!InShellView(h,row.Element))return !dialog && CanOpenItself(row)?look:null;
                string step=ListItemRequest.InDialog(MainButton(h),website,SaysFolder(row),look.File);
                if(step=="no")return Say($"This window can save over “{look.File}”, so I didn’t choose it.");
                if(step!="")look.Question??=step;
            }
            return look;
        }
        return null;
    }
    // The bridge for classic lists answers Invoke with a mouse click of its own. Those rows get Enter instead.
    static bool CanInvoke(AutomationElement a)=>a.Current.FrameworkId!="Win32" && !a.TryGetCurrentPattern(TogglePattern.Pattern,out _) && a.TryGetCurrentPattern(InvokePattern.Pattern,out _);
    static bool CanOpenItself(ListRow row)=>CanInvoke(row.Element) || row.Tree && row.Element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out _);
    static bool InShellView(IntPtr h,AutomationElement item)
    {
        var node=TreeWalker.RawViewWalker.GetParent(item);
        for(int i=0;i<24 && node!=null && node.Current.NativeWindowHandle!=h.ToInt64();i++,node=TreeWalker.RawViewWalker.GetParent(node))
            if(node.Current.ClassName is "SHELLDLL_DefView" or "UIItemsView")return true;
        return false;
    }
    // Every classic dialog gives its OK button the number 1.
    static string MainButton(IntPtr h)=>Controls(AutomationElement.FromHandle(h),ControlType.Button)
        .Where(b=>b.Current.AutomationId=="1" && !b.Current.IsOffscreen).Select(b=>b.Current.Name??"").Take(2).ToArray() is [var one]?one:"";
    // The Type column of the row, when the view shows it. A name can't pretend to be it.
    static bool SaysFolder(ListRow row)
    {
        foreach(AutomationElement cell in row.Element.FindAll(TreeScope.Children,Condition.TrueCondition))
            if((cell.Current.AutomationId=="System.ItemTypeText" || Regex.IsMatch(cell.Current.Name??"","^Type$")) && Val(cell)=="File folder")return true;
        return false;
    }
    // The real names behind rows in the visible Explorer tab. Null for a row nobody can tell for sure.
    static (string File,bool? Folder)?[]? InFolder(IntPtr h,string[] labels,string ending,CancellationToken ct)
    {
        try{
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;
            var tabs=new List<(string,string)>();var folders=new List<object>();
            foreach(dynamic? window in shell.Windows()){
                if(window is null || (long)window.HWND!=h.ToInt64())continue;
                dynamic folder=((dynamic)window).Document.Folder;
                folders.Add((object)folder);tabs.Add(((string)folder.Title,(string)folder.Self.Path));
            }
            if(folders.Count==0 || VisibleExplorerTab(Name(h),tabs.ToArray()) is var tab && tab<0)return null;
            dynamic open=folders[tab]!;
            static (string File,bool? Folder) Read(dynamic item){
                string path=item.Path,file=System.IO.Path.GetFileName(path.TrimEnd('\\'));
                bool link=item.IsLink,isFolder=item.IsFolder;
                // Windows calls a zip file a folder too. A shortcut can lead to a program.
                if(link)return (ListItemRequest.Runs(file)?file:file+".lnk",false);
                if(file.Length==0 || file.StartsWith("::",StringComparison.Ordinal))file=(string)item.Name;
                isFolder&=ListItemRequest.Ending(file)=="" || System.IO.Directory.Exists(path);
                return (isFolder?(string)item.Name:file,isFolder);
            }
            var found=new (string,bool?)?[labels.Length];
            for(int i=0;i<labels.Length;i++)
                foreach(string name in ending==""?new[]{labels[i]}:new[]{labels[i],labels[i]+"."+ending}){
                    ct.ThrowIfCancellationRequested();
                    if((object?)open.ParseName(name) is not {} entry)continue;
                    dynamic item=entry;
                    if((string)item.Name==labels[i]){found[i]=Read(item);break;}
                }
            if(found.All(f=>f!=null))return found;
            // The ending is hidden, so ParseName doesn't know the row. Look through the folder.
            var time=Stopwatch.StartNew();
            var seen=new Dictionary<string,(string,bool?)?>();
            foreach(object entry in open.Items()){
                dynamic item=entry;
                if(time.ElapsedMilliseconds>1500)return found;
                ct.ThrowIfCancellationRequested();
                string name=item.Name;
                if(Array.IndexOf(labels,name)>=0)seen[name]=seen.ContainsKey(name)?null:Read(item);
            }
            for(int i=0;i<labels.Length;i++)found[i]??=seen.GetValueOrDefault(labels[i]);
            return found;
        }catch(Exception e)when(e is COMException or InvalidCastException or ArgumentException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){return null;}
    }

    static string RowNames(IntPtr h){
        try{return string.Join('\n',ListRows(h).Take(300).Select(r=>r.Label));}
        catch(Exception e)when(e is ElementNotAvailableException or COMException or InvalidOperationException or ArgumentException){return "";}
    }
    /// <summary>Opens the item once, in the way the program offers, and says what was seen after it.</summary>
    internal static string OpenListItem(ListItemLook look,CancellationToken ct,Action guard,Action? sent=null)
    {
        var h=look.Window;var a=look.Element!;
        // A typed request leaves this app in front. Any other window means the person moved on.
        var front=GetForegroundWindow();GetWindowThreadProcessId(front,out uint owner);
        if(front!=h && owner!=Environment.ProcessId)throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);
        try{
            bool Still()=>Name(h)==look.Title && a.Current.IsEnabled && !a.Current.IsOffscreen && !a.Current.IsPassword && (a.Current.Name??"").Trim()==look.Label && InWindow(h,a);
            ct.ThrowIfCancellationRequested();guard();
            Check(h);Focus(h);RequireFocus(h);
            string rows=RowNames(h);
            if(!Still())return "The list changed, so I opened nothing. Please ask again.";
            void Ready(){ct.ThrowIfCancellationRequested();guard();Check(h);RequireFocus(h);}
            // In Explorer's own tree, opening means showing the folder, not its branches.
            if(look.Tree && (!look.Explorer || look.Expand) && a.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p) && ((ExpandCollapsePattern)p).Current.ExpandCollapseState!=ExpandCollapseState.LeafNode){
                var branch=(ExpandCollapsePattern)p;
                if(branch.Current.ExpandCollapseState==ExpandCollapseState.Expanded)return $"“{look.File}” is already open.";
                Ready();branch.Expand();
                return ListItemRequest.Line(look.File,SpinWait.SpinUntil(()=>ct.IsCancellationRequested || branch.Current.ExpandCollapseState==ExpandCollapseState.Expanded,1500) && !ct.IsCancellationRequested?"expanded":"");
            }
            if(look.Expand)return $"“{look.File}” has nothing to expand.";
            if(CanInvoke(a)){
                Ready();((InvokePattern)a.GetCurrentPattern(InvokePattern.Pattern)).Invoke();sent?.Invoke();
                return Opened(look,rows,ct);
            }
            if(!a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s))return $"I found “{look.File}”, but the program gives me no way to open it.";
            var selection=(SelectionItemPattern)s;
            Ready();selection.Select();
            if(!SpinWait.SpinUntil(()=>ct.IsCancellationRequested || selection.Current.IsSelected,1200))return $"I couldn’t select “{look.File}”, so I opened nothing.";
            bool Focused()=>AutomationElement.FocusedElement is {} f && Automation.Compare(f,a);
            if(!SpinWait.SpinUntil(()=>ct.IsCancellationRequested || Focused(),250)){Ready();a.SetFocus();}
            if(!SpinWait.SpinUntil(()=>ct.IsCancellationRequested || Focused(),1000))return $"I selected “{look.File}”, but the keyboard isn’t on it, so I didn’t open it.";
            // Enter opens everything that is selected, so it has to be this one item.
            bool Alone()=>selection.Current.IsSelected && selection.Current.SelectionContainer is {} list && list.TryGetCurrentPattern(SelectionPattern.Pattern,out var all) &&
                ((SelectionPattern)all).Current.GetSelection() is [var one] && Automation.Compare(one,a);
            if(!Alone())return $"I couldn’t make sure that only “{look.File}” is selected, so I didn’t open it.";
            var idle=Measure();
            Ready();
            if(!Still() || !Alone() || !Focused())return "The list changed, so I opened nothing. Please ask again.";
            idle.RequireUnchanged();RequireFocus(h);
            Send(Key(13),Key(13,2));sent?.Invoke();
            return Opened(look,rows,ct);
        }catch(ElementNotAvailableException){return "The list changed while I was working. Check it before you ask again.";}
    }
    static string Opened(ListItemLook look,string rows,CancellationToken ct)
    {
        var h=look.Window;
        var time=Stopwatch.StartNew();
        while(time.ElapsedMilliseconds<5000){
            if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();
            var front=GetForegroundWindow();GetWindowThreadProcessId(front,out uint owner);
            // A dialog that took the file closes.
            if(!IsWindowVisible(h))return ListItemRequest.Line(look.File,"closed");
            if(front!=0 && front!=h && owner!=Environment.ProcessId && Name(front) is {Length:>0} title)
                return ListItemRequest.Line(look.File,OwnerWindow(front,4)==h || AutomationClass(front)=="#32770"?"message":"front",title);
            if(Name(h)!=look.Title)return ListItemRequest.Line(look.File,"title");
            if(RowNames(h) is {Length:>0} now && now!=rows)return ListItemRequest.Line(look.File,"list");
        }
        return ListItemRequest.Line(look.File,"");
    }
}

public partial class Popup
{
    // Null when the program in front shows no such item, so every other route keeps its turn.
    async Task<string?> ListItemTurn(string q,bool clear,IntPtr target,CancellationToken token)
    {
        if(target==0 || ListItemRequest.Read(q) is not {} wanted || wanted.Clear!=clear)return null;
        async Task<Desktop.ListItemLook?> Look(CancellationToken ct){
            try{return await Task.Run(()=>Desktop.LookForListItem(target,wanted,ct),ct).WaitAsync(TimeSpan.FromSeconds(4),ct);}
            catch(TimeoutException){return null;}
        }
        if(await Look(token) is not {} seen)return null;
        if(seen.Reply!=null)return seen.Reply;
        return await Everyday(q,seen.Question,"Open “"+seen.File+"”?","Open",async ct=>{
            await TaskCheckpoint(ct);
            // A yes counts for the item that was asked about, not for another one with its name.
            var now=seen.Question==null?seen:await Look(ct);
            if(now==null || seen.Question!=null && !now.SameAs(seen))return "The list changed, so I opened nothing. Please ask again.";
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            return await Task.Run(()=>Desktop.OpenListItem(now,ct,RequireReadyToDispatch),ct);
        },token);
    }
}
