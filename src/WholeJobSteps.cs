using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

// The steps of a whole job that the person did not name word for word: which are ordinary, which are asked each time and which
// are left to the person. And saving under a name, which never replaces a file.
public static partial class Desktop
{
    internal enum JobStep { Go, Ask, Leave }

    /// <summary>One yes for the job covers Go. Ask is asked every time. Leave is never done. It also binds typing to the box that was judged.</summary>
    internal static (JobStep Answer,string Why) JudgeJobStep(IntPtr h,string act,string value,string desc){
        try{
            if(act=="open")return (Apps.NeedsReview(value)?JobStep.Ask:JobStep.Go,"");
            if(act is "switch" or "scroll")return (JobStep.Go,""); // Going on in another app is asked by itself, once for each app.
            var view=RequireView(h);string process=ProcessName(view.Pid);
            if(act=="click"){
                if(ResolveItem(h,value,0,0) is not {} item || !Unchanged(item))return (JobStep.Ask,"no single control");
                // Passwords, sign-ins, cards and the protection of the PC stay with the person here too.
                if(KeepsRefusal(Named(item)))return (JobStep.Leave,$"I leave “{BestChoice.Short(Named(item),44)}” to you.");
                return (LastingEffect(Named(item)) || UnclearCommand(item.Kind,Named(item)) || DraftEvidence.Commit("click",value,Named(item))?JobStep.Ask:JobStep.Go,"");
            }
            if(act is not ("type" or "key"))return (JobStep.Ask,"");
            var f=AutomationElement.FocusedElement;
            if(f==null || !InWindow(h,f) || !f.Current.IsEnabled || f.Current.IsOffscreen)return (JobStep.Leave,"The cursor isn’t in a box I can check.");
            if(f.Current.IsPassword)return (JobStep.Leave,"That’s a password box. I leave those to you.");
            if(Hosts.IsMatch(process))return (JobStep.Leave,"I don’t type or press keys in "+process+".");
            string name=f.Current.Name??"";
            bool address=Browser(h) && Regex.IsMatch(name,"^(?:address and search bar|search or enter (?:web )?address|address field)$",RegexOptions.IgnoreCase);
            // Many lines and no send button behind Enter: an editor, or a box that asks for Enter itself.
            bool page=f.Current.ControlType==ControlType.Document && Editors.IsMatch(process) || Editors.IsMatch(process) && f.Current.ControlType==ControlType.Edit ||
                f.Current is {NativeWindowHandle:not 0} c && c.ClassName.Contains("edit",StringComparison.OrdinalIgnoreCase) && (BoxStyle(c.NativeWindowHandle,-16)&0x1004)==0x1004;
            if(act=="key"){
                string key=value.ToLowerInvariant();
                if(key is "tab" or "shift+tab" or "home" or "end" or "pageup" or "pagedown" or "left" or "right" or "up" or "down" or "ctrl+a" or "ctrl+f")return (JobStep.Go,"");
                return (key=="enter" && (page || address || SearchField(name))?JobStep.Go:JobStep.Ask,"");
            }
            // A search in the address bar goes to the search page. A web address made up by the model does not.
            if(address)return (Regex.IsMatch(value,@"^[\p{L}\p{N} ,'’?-]{2,120}$")?JobStep.Go:JobStep.Ask,"");
            string named=Regex.Replace(Regex.Replace(name+" "+f.Current.HelpText+" "+f.Current.AutomationId,@"(?<=\p{Ll})(?=\p{Lu})"," "),@"[_\-]+"," ");
            if(!page && Protected.IsMatch(named))return (JobStep.Leave,"That box can hold something private, so I leave it to you.");
            // Notepad's page gives no value to read. It is an editor all the same, and nothing is selected in it.
            if(process=="notepad" && f.Current.ControlType==ControlType.Document && !Selected(f) && OrdinaryField(process,name,named,value.Replace("\r","").Replace('\n',' '))){view.ApprovedField=f;return (JobStep.Go,"");}
            if(!OrdinaryField(view.Pid,f,value.Replace("\r","").Replace('\n',' ')))return (JobStep.Ask,$"box {process} {f.Current.ControlType.ProgrammaticName} {(name==""?"without a name":"named")}{(f.TryGetCurrentPattern(TextPattern.Pattern,out var sel) && ((TextPattern)sel).GetSelection().Any(r=>r.GetText(1).Length>0)?" selection":"")}");
            view.ApprovedField=f;
            return (JobStep.Go,"");
        }catch(Exception e)when(TextGone(e)){return (JobStep.Ask,"unread "+e.GetType().Name);}
    }

    static bool Selected(AutomationElement f)=>!f.TryGetCurrentPattern(TextPattern.Pattern,out var words) || ((TextPattern)words).GetSelection().Any(r=>r.GetText(1).Length>0);
    /// <summary>Several lines, only in a box that takes them. Enter never sends anything there.</summary>
    static void TypeLines(IntPtr h,AutomationElement focus,string value,Action before,CancellationToken token){
        if(ReadTextSpot(h) is not {} spot || !Automation.Compare(spot.Field,focus))throw Error("Select an editable text field first.");
        if(spot.Refuse!=null)throw Error(spot.Refuse);
        if(!Editors.IsMatch(spot.Process) && !TakesEnter(spot) && !IsRich(spot.Field.Current.ClassName))throw Error("That box takes only one line.");
        if(spot.Length>0)throw Error("Some text is selected there, and typing would replace it.");
        token.ThrowIfCancellationRequested();RequireFocus(h);before();
        TypeOver(spot,TextEdit.Flat(value));
    }

    /// <summary>The program behind a window. Windows shows many of its own apps through one program, so there the title counts too.</summary>
    internal static string JobApp(IntPtr h){
        try{
            GetWindowThreadProcessId(h,out uint pid);
            string process=pid==0?"":ProcessName(pid);
            return process=="applicationframehost"?Name(h):process;
        }catch(ArgumentException){return "";}
    }
    internal static IntPtr SwitchTo(string value){try{return Resolve(value);}catch(Exception e)when(TextGone(e)){return 0;}}
    /// <summary>The text of the other editor windows, when the request names a note or a document.</summary>
    internal static (IntPtr Window,string Title,string Text)[] NamedNotes(string goal,IntPtr front){
        var asks=WholeJob.Note.Match(goal);
        if(!asks.Success)return [];
        bool word=Regex.IsMatch(asks.Groups["what"].Value,"^(?:document|word)$",RegexOptions.IgnoreCase);
        var found=new List<(IntPtr,string,string)>();
        foreach(var h in Windows()){
            if(h!=front && found.Count<2 && PageWords(h,word) is {Length:>0} text)found.Add((h,Name(h),text));
        }
        return found.ToArray();
    }
    /// <summary>What is written in an editor window. The control list only names the text box. Null in every other app.</summary>
    internal static string? PageWords(IntPtr h,bool word=true){
        try{
            string process=ProcessName(Check(h,true));
            if(!(process=="notepad" || word && Editors.IsMatch(process)))return null;
            var page=AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)));
            if(page==null || page.Current.IsPassword || !page.TryGetCurrentPattern(TextPattern.Pattern,out var words))return null;
            return TextEdit.Flat(((TextPattern)words).DocumentRange.GetText(4000)).Trim();
        }catch(Exception e)when(TextGone(e)){return null;}
    }

    /// <summary>The text of the page in a browser, in the order of the page. The control list is sorted another way, so there a name and its number stand apart.</summary>
    internal static string PageLines(IntPtr h){
        try{
            if(!Browser(h))return "";
            // Only the page itself, never the thousands of controls inside it. That search took longer than the wait on a big page.
            string[] best=[];int looked=0;
            var open=new Queue<AutomationElement>();open.Enqueue(AutomationElement.FromHandle(h));
            while(open.Count>0 && looked++<600){
                var at=open.Dequeue();
                try{
                    if(at.Current.ControlType==ControlType.Document){
                        if(at.Current.IsOffscreen || !at.TryGetCurrentPattern(TextPattern.Pattern,out var words))continue;
                        var lines=((TextPattern)words).DocumentRange.GetText(12000).Split('\r','\n','\t','\ufffc').Select(l=>Regex.Replace(l,@"\s+"," ").Trim()).Where(l=>l!="").ToArray();
                        // A side panel or an empty frame can be a page too, so the longest one counts.
                        if(lines.Sum(l=>l.Length)>best.Sum(l=>l.Length))best=lines;
                        continue;
                    }
                    for(var child=TreeWalker.RawViewWalker.GetFirstChild(at);child!=null;child=TreeWalker.RawViewWalker.GetNextSibling(child))open.Enqueue(child);
                }catch(Exception e)when(TextGone(e)){}
            }
            if(best.Length>1)return string.Join("\n",best.Select(l=>"Text: "+l));
        }catch(Exception e)when(TextGone(e)){}
        return "";
    }
    /// <summary>A very large page doesn't hold up the job.</summary>
    internal static async System.Threading.Tasks.Task<string> ReadPage(IntPtr h,CancellationToken token){
        try{return await System.Threading.Tasks.Task.Run(()=>PageLines(h),token).WaitAsync(TimeSpan.FromSeconds(6),token);}catch(TimeoutException){return "";}
    }
    /// <summary>The one switch with this name in the window. Also gives the view that its number belongs to.</summary>
    internal static (string Id,bool On,object? View)? SwitchNamed(IntPtr h,string name,string goal){
        try{
            InspectFor(h,goal,out var seen);
            var view=RequireView(h);string want=Words(name);
            var found=new List<(string,bool,object?)>();
            for(int i=0;i<view.Items.Count;i++){
                if(Words(view.Items[i].Label)!=want || !view.Items[i].Element.TryGetCurrentPattern(TogglePattern.Pattern,out var t))continue;
                found.Add(((i+1).ToString(),((TogglePattern)t).Current.ToggleState==ToggleState.On,seen.View));
            }
            return found.Count==1?found[0]:null;
        }catch(Exception e)when(TextGone(e)){return null;}
    }
    /// <summary>Whether the window shows this name anywhere. A page that this Windows doesn't have opens the start of Settings instead.</summary>
    internal static bool Shows(IntPtr h,string name){
        try{return AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase))!=null;}catch(Exception e)when(TextGone(e)){return true;}
    }
    /// <summary>A window that a person could still answer.</summary>
    internal static bool StillOpen(nint h)=>IsWindowVisible(h);
    /// <summary>The one empty box for a reply in this window. Null when there is none or more than one.</summary>
    internal static (string Id,string Label,object? View)? AnswerBox(IntPtr h,string goal){
        try{
            InspectFor(h,goal,out var seen);
            var fits=BlankFields(h).Where(b=>WholeJob.AnswerName(b.Label)).ToArray();
            return fits.Length==1?(fits[0].Id,fits[0].Label,seen.View):null;
        }catch(Exception e)when(TextGone(e)){return null;}
    }
    /// <summary>Whether a box in this window holds exactly these words now.</summary>
    internal static bool BoxHolds(IntPtr h,string goal,string text){
        try{
            InspectFor(h,goal,out _);
            return RequireView(h).Items.Any(i=>i.Kind=="Edit" && Val(i.Element).Trim()==text);
        }catch(Exception e)when(TextGone(e)){return false;}
    }
    /// <summary>The buttons and choices of the view that was read last.</summary>
    internal static (string Kind,string Label,string Group)[] Offered(IntPtr h){
        try{
            var items=RequireView(h).Items.Where(i=>i.Kind is "Button" or "CheckBox" or "RadioButton").ToArray();
            // Choices belong together when they lie in the same part of the window. A page often wraps each one by itself, so it looks up to three levels higher.
            string[] Above(AutomationElement e){
                var ids=new List<string>();
                try{for(var up=TreeWalker.ControlViewWalker.GetParent(e);up!=null && ids.Count<3;up=TreeWalker.ControlViewWalker.GetParent(up))ids.Add(string.Join(".",up.GetRuntimeId()));}catch(Exception x)when(TextGone(x)){}
                return [..ids];
            }
            var above=items.Select(i=>i.Kind=="RadioButton"?Above(i.Element):[]).ToArray();
            string Group(int n)=>above[n].FirstOrDefault(id=>above.Where((a,m)=>m!=n && a.Contains(id)).Any())??"";
            return [..items.Select((i,n)=>(i.Kind,Shown(i),Group(n)))];
        }
        catch(Exception e)when(TextGone(e)){return [];}
    }
    /// <summary>The same with their numbers, and whether each is chosen already.</summary>
    internal static WholeJob.Choice[] Choices(IntPtr h){
        try{
            return [..RequireView(h).Items.Select((i,n)=>(Item:i,Id:(n+1).ToString())).Select(x=>{
                bool on=false;
                if(x.Item.Kind is "CheckBox" or "RadioButton")try{on=x.Item.Element.TryGetCurrentPattern(TogglePattern.Pattern,out var t) && ((TogglePattern)t).Current.ToggleState==ToggleState.On || x.Item.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s) && ((SelectionItemPattern)s).Current.IsSelected;}catch(Exception e)when(TextGone(e)){}
                return new WholeJob.Choice(x.Id,x.Item.Kind,Shown(x.Item),on);
            })];
        }
        catch(Exception e)when(TextGone(e)){return [];}
    }
    /// <summary>The window in front stays the same for a moment. While a menu closes or a program ends, Windows changes it by itself.</summary>
    internal static async System.Threading.Tasks.Task FrontSettles(CancellationToken token){
        nint last=GetForegroundWindow();int same=0;
        for(int i=0;i<40 && same<5;i++){
            await System.Threading.Tasks.Task.Delay(40,token);
            nint now=GetForegroundWindow();same=now==last && now!=0?same+1:0;last=now;
        }
    }
    /// <summary>The empty boxes of a form, in order. Read only, private and filled boxes are left out.</summary>
    internal static (string Id,string Label,bool Focused)[] BlankFields(IntPtr h){
        var view=RequireView(h);var blank=new List<(string,string,bool)>();
        for(int i=0;i<view.Items.Count;i++){
            var item=view.Items[i];
            if(item.Kind!="Edit" || string.IsNullOrWhiteSpace(item.Label))continue;
            try{
                var now=item.Element.Current;
                if(now.IsPassword || !now.IsEnabled || !item.Element.TryGetCurrentPattern(ValuePattern.Pattern,out var p) || ((ValuePattern)p).Current is not {IsReadOnly:false,Value:""})continue;
                string named=Regex.Replace(Regex.Replace(now.Name+" "+now.HelpText+" "+now.AutomationId,@"(?<=\p{Ll})(?=\p{Lu})"," "),@"[_\-]+"," ");
                if(!Protected.IsMatch(named))blank.Add(((i+1).ToString(),now.Name??"",now.HasKeyboardFocus));
            }catch(Exception e)when(TextGone(e)){}
        }
        return blank.ToArray();
    }

    static readonly Regex Runs=new(@"\.(?:exe|com|bat|cmd|ps1|psm1|vbs|vbe|js|jse|wsf|wsh|hta|scr|pif|reg|lnk|url|msi|msix|dll|cpl|jar|inf)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>A name that Windows accepts and that can't be run or lead to another folder.</summary>
    internal static bool GoodFileName(string name)=>name.Length is >0 and <=100 && name.Trim()==name && !name.EndsWith('.') && !Regex.IsMatch(name,@"[\\/:*?""<>|\p{Cc}\p{Cf}]") && !Runs.IsMatch(name) &&
        !Regex.IsMatch(name,@"^(?:con|prn|aux|nul|com\d|lpt\d)(?:\.|$)",RegexOptions.IgnoreCase);
    /// <summary>A file that has this name already, with any ending.</summary>
    internal static string? Taken(string folder,string name)=>Directory.EnumerateFileSystemEntries(folder).Select(p=>Path.GetFileName(p)!)
        .FirstOrDefault(f=>f.Equals(name,StringComparison.OrdinalIgnoreCase) || Path.GetFileNameWithoutExtension(f).Equals(name,StringComparison.OrdinalIgnoreCase));
    // Names in quotation marks look the same to the person as names without.
    internal static (string Name,string Path)? SaveFolder(string place,bool picture)=>(place==""?picture?"pictures":"documents":place.ToLowerInvariant()) switch{
        "desktop"=>("Desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)),
        "documents"=>("Documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
        "pictures"=>("Pictures",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
        "downloads"=>("Downloads",Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders","{374DE290-123F-4565-9164-39C4925E467B}",null) as string is {} set?Environment.ExpandEnvironmentVariables(set):
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")),
        _=>null};
    internal static bool Saves(IntPtr h){
        if(h==0)return false;
        GetWindowThreadProcessId(h,out uint pid);
        try{return pid!=0 && ProcessName(pid) is "notepad" or "mspaint" or "winword" or "wordpad" or "excel" or "powerpnt";}catch(ArgumentException){return false;}
    }
    [DllImport("user32.dll",EntryPoint="GetWindow")] static extern IntPtr Related(IntPtr h,uint relation);
    static bool SaveDialogOf(IntPtr h,IntPtr front){
        if(front==0 || front==h || !IsWindowVisible(front))return false;
        var kind=new System.Text.StringBuilder(40);GetClassName(front,kind,kind.Capacity);
        if(kind.ToString()!="#32770")return false;
        GetWindowThreadProcessId(front,out uint a);GetWindowThreadProcessId(h,out uint b);
        // New versions show this window from a helper program. Then it belongs to the app's window.
        return a==b || Related(front,4)==h;
    }
    /// <summary>
    /// Saves the open document. With a name it becomes a new file there, and an existing file is never replaced.
    /// Without a name it is the app's own Save, for a document that has a file already.
    /// </summary>
    static string FocusName(){
        try{return AutomationElement.FocusedElement is {} f?Clean(f.Current.Name??"",40):"";}catch(Exception e)when(TextGone(e)){return "";}
    }
    internal static (bool Saved,string Text) SaveNow(IntPtr h,string name,string place,Action ready,CancellationToken token){
        uint pid=Check(h);string process=ProcessName(pid);
        if(!Saves(h))return (false,"I can save in Notepad, Paint, Word, Excel and PowerPoint for now. Please save this one yourself.");
        string folder="",shown="";
        if(name!=""){
            if(!GoodFileName(name))return (false,$"Windows can’t use “{name}” as a file name. Which name should I use?");
            if(SaveFolder(place,process=="mspaint") is not {} there || !Directory.Exists(there.Path))return (false,"I can’t find that folder. Desktop, Documents, Pictures or Downloads?");
            (shown,folder)=there;
            if(Taken(folder,name) is {} old)return (false,$"There is already a “{old}” in {shown}, and I don’t save over it. Which other name should I use?");
        }
        ready();Focus(h);
        for(int i=0;i<20 && GetForegroundWindow()!=h;i++)if(token.WaitHandle.WaitOne(30))token.ThrowIfCancellationRequested();
        RequireFocus(h);ready();
        if(name=="")Press(83,true);else if(process=="notepad")Press(83,true,true);else Press(123);
        IntPtr dialog=0;
        for(int i=0;i<(name==""?14:60) && dialog==0;i++){
            if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
            var front=GetForegroundWindow();if(SaveDialogOf(h,front))dialog=front;
        }
        // Word, Excel and PowerPoint ask for a name in a window of their own kind, and any question locks the document.
        if(name=="" && dialog==0 && (GetForegroundWindow()!=h || !IsWindowEnabled(h)))return (false,"I pressed Save, and a window opened that wants an answer from you. It isn’t saved yet.");
        if(name=="")return dialog!=0?(false,"This one has no name yet. Type a name in the window that opened, or tell me “save it as” and a name."):
            Name(h).StartsWith('*')?(false,"I pressed Save, but it still shows changes that aren’t saved. Please check it."):(true,process=="notepad"?"Saved it.":"I pressed Save, and nothing was asked.");
        if(dialog==0)return (false,"The save window didn’t open. Nothing was saved.");
        AutomationElement? box=null,save=null;
        for(int i=0;i<30 && (box==null || save==null);i++){
            try{
                var root=AutomationElement.FromHandle(dialog);
                box=root.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"1001"),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)));
                save=root.FindFirst(TreeScope.Children,new AndCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"1"),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)));
            }catch(Exception e)when(TextGone(e)){}
            if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
        }
        if(box==null || save==null || !box.TryGetCurrentPattern(ValuePattern.Pattern,out var words) || !save.TryGetCurrentPattern(InvokePattern.Pattern,out var press))
            return (false,"I opened the save window, but I can’t read it. Please finish it there.");
        string full=Path.Combine(folder,name);
        if(process=="mspaint"){
            // Paint begins in "This PC" on a new account and then refuses every name, also one with a folder. So the window goes to the folder first,
            // through its own address bar (Alt+D), as a person would.
            void Front(){ready();if(GetForegroundWindow()!=dialog)throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);}
            Front();Send(Key(18),Key(68),Key(68,2),Key(18,2));
            AutomationElement? bar=null;
            for(int i=0;i<20 && bar==null;i++){
                if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
                try{if(AutomationElement.FocusedElement is {} f && InWindow(dialog,f) && f.Current.ControlType==ControlType.Edit && !Automation.Compare(f,box))bar=f;}catch(Exception e)when(TextGone(e)){}
            }
            if(bar==null || !bar.TryGetCurrentPattern(ValuePattern.Pattern,out var where))return (false,$"I couldn’t get the save window to {shown}. Please finish it there.");
            Front();((ValuePattern)where).SetValue(folder);
            if(((ValuePattern)where).Current.Value!=folder)return (false,"The save window changed the folder I typed. Please finish it there.");
            Front();Press(13);
            if(token.WaitHandle.WaitOne(900))token.ThrowIfCancellationRequested();
            Front();
        }
        if(process=="notepad"){ready();((ValuePattern)words).SetValue(full);}
        else{
            // Paint shows a name that is set from outside and then saves under its own. Real keys count everywhere.
            ready();if(GetForegroundWindow()!=dialog)throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);
            bool inBox=false;
            for(int i=0;i<40 && !inBox;i++){
                // The window may have built its boxes anew after it went to the other folder.
                if(i>0 && i%10==0)try{
                    if(AutomationElement.FromHandle(dialog).FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"1001"),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))) is {} fresh && fresh.TryGetCurrentPattern(ValuePattern.Pattern,out var p)){box=fresh;words=p;}
                }catch(Exception e)when(TextGone(e)){}
                // Alt and N is the key of this box in every language that Windows' own test computers have. It helps where setting the focus from outside does nothing.
                if(i is 12 or 28){ready();if(GetForegroundWindow()!=dialog)throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);Send(Key(18),Key(78),Key(78,2),Key(18,2));}
                try{
                    if(i%5==0 && i is not (15 or 30))box.SetFocus();
                    if(AutomationElement.FocusedElement is {} f && InWindow(dialog,f))
                        if(Automation.Compare(f,box))inBox=true;
                        else if(f.Current.ControlType==ControlType.Edit && f.Current.AutomationId=="1001" && f.TryGetCurrentPattern(ValuePattern.Pattern,out var own)){box=f;words=own;inBox=true;}
                }catch(Exception e)when(TextGone(e)){}
                if(!inBox && token.WaitHandle.WaitOne(80))token.ThrowIfCancellationRequested();
            }
            if(!inBox)return (false,$"I can’t get into the name box of the save window{(FocusName() is {Length:>0} at?$", “{at}” has the cursor":"")}. Please finish it there.");
            ready();if(GetForegroundWindow()!=dialog)throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);
            Press(65,true);
            Send(full.SelectMany(c=>new[]{Key(0,4,c),Key(0,6,c)}).ToArray());
            for(int i=0;i<15 && ((ValuePattern)words).Current.Value!=full;i++)if(token.WaitHandle.WaitOne(80))token.ThrowIfCancellationRequested();
        }
        if(token.WaitHandle.WaitOne(120))token.ThrowIfCancellationRequested();
        if(((ValuePattern)words).Current.Value!=full)return (false,"The save window changed the name I typed. Please finish it there.");
        ready();
        if(GetForegroundWindow()!=dialog)throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);
        // Once more, right before the button: nobody else made a file with this name.
        if(Taken(folder,name)!=null)return (false,$"A “{name}” just appeared in {shown}, so I didn’t save over it.");
        ((InvokePattern)press).Invoke();
        for(int i=0;i<80;i++){
            if(token.WaitHandle.WaitOne(100))token.ThrowIfCancellationRequested();
            if(!IsWindow(dialog) || !IsWindowVisible(dialog))if(Taken(folder,name) is {} made)return (true,$"Saved it as “{made}” in {shown}.");
            var front=GetForegroundWindow();
            if(i>8 && front!=dialog && SaveDialogOf(dialog,front)){
                string asks="";
                try{asks=string.Join(" ",AutomationElement.FromHandle(front).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text)).Cast<AutomationElement>().Select(t=>t.Current.Name).Where(t=>!string.IsNullOrWhiteSpace(t)));}
                catch(Exception e)when(TextGone(e)){}
                asks=Regex.Replace(Name(front)+": "+asks,@"\s+"," ").Trim(' ',':');
                return (false,"Windows is asking something about saving"+(asks==""?"":$": “{asks[..Math.Min(asks.Length,200)]}”")+". That answer is yours.");
            }
        }
        return (false,$"I pressed Save, but I can’t find “{name}” in {shown}. Please check it.");
    }
}
