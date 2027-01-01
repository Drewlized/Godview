using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop{
    static readonly BoundedReader personalControls=new();
    sealed record PersonalTarget(AutomationElement Element,string Name,string Id,bool Secret,System.Windows.Rect Rect,int[] Runtime,string Destination);

    // Labels are observations. Only the already parsed request may choose an
    // operation. A field marked as a password is located without querying its value.
    static PersonalTarget? FindPersonal(IntPtr window,PersonalIntent request,CancellationToken token){
        var root=AutomationElement.FromHandle(window);
        ControlType[] types=request.Kind=="password"?[ControlType.Edit]:
            [ControlType.Button,ControlType.Hyperlink,ControlType.ListItem,ControlType.DataItem,ControlType.MenuItem,ControlType.TabItem,ControlType.TreeItem];
        Condition kind=types.Length==1?new PropertyCondition(AutomationElement.ControlTypeProperty,types[0]):
            new OrCondition(types.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray());
        var query=new AndCondition(kind,new PropertyCondition(AutomationElement.IsEnabledProperty,true),new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
        var cache=new CacheRequest();
        cache.Add(AutomationElement.ControlTypeProperty);
        cache.Add(AutomationElement.IsPasswordProperty);
        cache.Add(AutomationElement.NameProperty);
        AutomationElementCollection elements;
        using(cache.Activate())elements=root.FindAll(TreeScope.Descendants,query);
        var matches=new List<AutomationElement>();
        var inboxRows=new List<AutomationElement>();
        foreach(AutomationElement element in elements){
            token.ThrowIfCancellationRequested();
            var c=element.Cached;
            if(request.Kind=="password"){
                bool password=request.Value.Contains("password") || request.Value.Contains("passcode");
                if(password?c.IsPassword:!c.IsPassword && Regex.IsMatch(c.Name??"",@"(?i)^(?:otp|verification code|security code|pin|one.time code)(?: field| box)?$"))matches.Add(element);
                continue;
            }
            if(c.IsPassword)continue;
            string label=c.Name??"";
            if(request.Matches(label))matches.Add(element);
            else if(request.Kind=="mail" && (c.ControlType==ControlType.ListItem || c.ControlType==ControlType.DataItem) &&
                !CredentialText.Contains(label) && !Regex.IsMatch(label,@"(?i)\b(?:pinned|sponsored|advertisement)\b")){
                var parent=TreeWalker.ControlViewWalker.GetParent(element);
                if(parent!=null && Regex.IsMatch(parent.Current.Name??"", @"(?i)\b(?:inbox|message list|mail list|email list)\b"))inboxRows.Add(element);
            }
        }
        // An explicit newest row wins. Otherwise use a unique latest timestamp
        // in the inbox. Never assume the first item is newest in a sorted list.
        if(request.Kind=="mail" && matches.Count==0 && inboxRows.Count>0){
            var dated=new List<(AutomationElement Element,DateTime Date)>();
            foreach(var row in inboxRows){
                token.ThrowIfCancellationRequested();
                var stamp=Regex.Match(row.Cached.Name??"", @"(?i)\b(?:\d{1,4}[-/]\d{1,2}[-/]\d{1,4}[, ]+)?\d{1,2}:\d\d(?:\s*[ap]m)?\b");
                if(!stamp.Success || !DateTime.TryParse(stamp.Value,out DateTime at))return null;
                dated.Add((row,at));
            }
            var newest=dated.Max(x=>x.Date);
            matches.AddRange(dated.Where(x=>x.Date==newest).Select(x=>x.Element));
        }
        if(matches.Count!=1)return null;
        var item=matches[0];
        var current=item.Current;
        if(!InWindow(window,item) || current.BoundingRectangle.IsEmpty || current.IsPassword!=item.Cached.IsPassword ||
            !current.IsPassword && current.Name!=item.Cached.Name)return null;
        return new(item,current.IsPassword?"":current.Name??"",current.AutomationId??"",current.IsPassword,current.BoundingRectangle,item.GetRuntimeId(),
            current.ControlType==ControlType.Hyperlink?Val(item):"");
    }

    // This entry point takes original, trusted user input only. It neither
    // plans from a screenshot nor supplies these labels to a model.
    internal static async Task<string?> PersonalAction(IntPtr window,string words,Func<string,Task> confirm,CancellationToken token){
        var request=PersonalIntent.Parse(words);
        if(request==null)return null;
        return await ApplyPersonal(window,request,words,confirm,token,null);
    }
    static async Task<string?> ApplyPersonal(IntPtr window,PersonalIntent request,string words,Func<string,Task> confirm,CancellationToken token,FocusLease? lease){
        if(window==0)return request.Question==null?null:"There’s no active window for that action.";
        token.ThrowIfCancellationRequested();
        uint pid=Check(window);
        string title=Name(window);
        void SameWindow(){
            token.ThrowIfCancellationRequested();
            if(Target(window)!=window || Check(window)!=pid || (lease==null || request.Question!=null) && Name(window)!=title)
                throw Error("The active window changed. Nothing was pressed.");
        }
        if(request.Kind=="close"){
            var privacy=await PrivateCheck(window,ProcessName(pid),"",title,token);
            if(privacy!=PrivateWindow.Answer.Private && !Regex.IsMatch(title,@"(?i)(?:\(incognito\)|\[inprivate\]|- private browsing)$"))
                return "I couldn't identify a private browser window in front.";
            return await Task.Run(()=>{
                SameWindow();
                var root=AutomationElement.FromHandle(window);
                if(!root.TryGetCurrentPattern(WindowPattern.Pattern,out var pattern))return "The window has no close control.";
                SameWindow();
                lease?.BeforeInput();
                ((WindowPattern)pattern).Close();
                return "Requested close.";
            },token);
        }
        if(request.Kind is "scroll" or "type"){
            return await Task.Run<string?>(()=>{
                SameWindow();Focus(window);RequireFocus(window);
                if(request.Kind=="scroll"){
                    var area=Bounds(window);
                    IndependentScroll(window,new Point(area.Left+area.Width/2,area.Top+area.Height/2),request.Value=="up",token);
                    return "Scrolled "+request.Value+".";
                }
                var field=AutomationElement.FocusedElement;
                if(field==null || !InWindow(window,field))return null;
                if(field.Current.IsPassword || CredentialText.Contains(words) ||
                   Regex.IsMatch(field.Current.AutomationId+" "+field.Current.Name,@"(?i)\b(?:otp|passcode|password|verification code|security code|one.time code|pin)\b"))
                    return "Enter the credential directly in the field.";
                if(field.Current.ControlType!=ControlType.Edit && field.Current.ControlType!=ControlType.Document)return null;
                if(request.Value.Length==0 || ProcessName(pid) is "explorer" or "searchhost" or "searchapp" or "startmenuexperiencehost" ||
                    Regex.IsMatch(request.Value,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]|(?i)^\s*(?:javascript|data|file|shell|ms-settings|powershell|cmd|vbscript)\s*:"))return null;
                SameWindow();
                TypeInto(window,field,request.Value,token);
                return "Typed the requested text.";
            },token);
        }
        var target=await personalControls.TryRead<PersonalTarget>(ct=>FindPersonal(window,request,ct)!,TimeSpan.FromSeconds(4),token);
        if(target==null)return request.Question!=null || request.Kind is "mail" or "password"?
            "I couldn't identify one matching control in the active window.":null;
        if(lease==null || request.Question!=null)SameWindow();
        if(request.Question!=null){
            await confirm(request.Question);
            // The user's approval click is expected input. Rebind the input
            // clock, then verify the original window and control again below.
            SameWindow();
            if(lease!=null){
                lease=await Task.Run(()=>new FocusLease(window,token),token);
                await Task.Run(lease.BringForward,token);
            }
        }
        token.ThrowIfCancellationRequested();
        return await Task.Run(()=>{
            // UI Automation invokes only the bound element. Never redirect
            // keyboard or mouse input to activate a control in another window.
            lease?.BeforeInput();
            SameWindow();
            var item=target.Element;
            var c=item.Current;
            if(c.IsPassword!=target.Secret || !c.IsEnabled || c.IsOffscreen || c.BoundingRectangle!=target.Rect ||
               c.AutomationId!=target.Id || !item.GetRuntimeId().SequenceEqual(target.Runtime) || !InWindow(window,item) ||
               !target.Secret && c.Name!=target.Name || c.ControlType==ControlType.Hyperlink && Val(item)!=target.Destination)
                return "The control changed. Nothing was pressed.";
            SameWindow();
            if(request.Kind=="password"){
                item.SetFocus();
                return "Focused the field.";
            }
            if(item.TryGetCurrentPattern(InvokePattern.Pattern,out var invoke)){
                token.ThrowIfCancellationRequested();
                ((InvokePattern)invoke).Invoke();
            }else if(request.Question==null && item.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var select)){
                token.ThrowIfCancellationRequested();
                ((SelectionItemPattern)select).Select();
            }else return "The control didn't expose the requested action.";
            return request.Question==null?"Activated the requested control.":"Pressed the confirmed control.";
        },token);
    }
}
