using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static string? Dictated(string q){
        var m=Regex.Match(Actions.CommandText(q),@"(?i)^(?:type|dictate|insert)(?: this text| the following| here| this:)?[: ,]+(.{1,800})$");
        if(!m.Success)return null;
        string text=m.Groups[1].Value.Trim();
        // Quotation marks around the whole payload make all of it literal.
        if(SpokenRepair.Unquote(text) is var literal && literal!=text)
            return Regex.IsMatch(literal,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]")?null:literal;
        if(Regex.IsMatch(text,@"(?i)[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]|^(?:this|that|it|something|here)$|\b(?:in|into|on) (?:the |this |my )?(?:\w+ ){0,2}(?:field|editor|box|document|notepad|browser|bar)\b|\band (?:then|click|send|press|submit|hit)\b"))return null;
        return text;
    }
    internal static bool InsertFocused(IntPtr h,string text,CancellationToken ct,bool look=false){
        if(h==0 || GetForegroundWindow()!=h)return false;
        var pid=Check(h);
        if(ProcessName(pid) is "explorer" or "searchhost" or "searchapp" or "startmenuexperiencehost")return false;
        var a=AutomationElement.FocusedElement;
        if(a==null || !InWindow(h,a) || a.Current.IsPassword || a.Current.IsOffscreen || !a.Current.IsEnabled)return false;
        if(a.Current.ControlType!=ControlType.Edit && a.Current.ControlType!=ControlType.Document)return false;
        string label=a.Current.Name??"";
        if(Regex.IsMatch(label,@"(?i)\b(?:password|pin|payment|credit|debit|card|address bar|command|terminal|security|authentication|token|secret|account number)\b"))return false;
        if(PhraseGuard.Secret(label,a.Current.HelpText??"",a.Current.AutomationId??""))return false;
        if(a.TryGetCurrentPattern(ValuePattern.Pattern,out var v)){
            if(((ValuePattern)v).Current.IsReadOnly)return false;
        }else if(a.Current.ControlType!=ControlType.Edit && ProcessName(pid) is not ("notepad" or "winword" or "wordpad"))return false;
        if(a.TryGetCurrentPattern(TextPattern.Pattern,out var pattern) && ((TextPattern)pattern).GetSelection().Any(r=>r.GetText(1).Length>0))return false;
        if(look)return true; // Only asked whether the cursor is in a text box.
        TypeInto(h,a,text,ct,dictatedLabel:label);
        return true;
    }

    // A provider or an input callback can wait while the user switches fields.
    // Check both UIA (including controls sharing one HWND) and the native focus.
    static IntPtr KeyboardFocus(IntPtr h,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        RequireFocus(h);
        var gui=new FocusInfo{Size=Marshal.SizeOf<FocusInfo>()};
        if(!GetGUIThreadInfo(0,ref gui) || gui.Active!=h || gui.Focus==0 || gui.Menu!=0 ||
           GetAncestor(gui.Focus,2)!=h || GetForegroundWindow()!=h)
            throw Error("Focus changed before input.",StopReason.TargetChanged);
        return gui.Focus;
    }
    static void CheckKeyboardTarget(IntPtr h,AutomationElement box,IntPtr expected,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        var current=AutomationElement.FocusedElement;
        if(current==null || !Automation.Compare(box,current) || KeyboardFocus(h,ct)!=expected)
            throw Error("The input field changed.",StopReason.TargetChanged);
        ct.ThrowIfCancellationRequested();
    }
    static void TypeInto(IntPtr h,AutomationElement box,string text,CancellationToken ct,string? dictatedLabel=null,Action? verifyDraft=null){
        var focus=KeyboardFocus(h,ct);
        var kind=new StringBuilder(64);GetClassName(focus,kind,kind.Capacity);
        bool rich=kind.ToString()=="RichEditD2DPT";
        if(!InWindow(h,box) || box.Current.IsPassword || !box.Current.IsEnabled || box.Current.IsOffscreen ||
           (box.TryGetCurrentPattern(ValuePattern.Pattern,out var value) && ((ValuePattern)value).Current.IsReadOnly))
            throw Error("The input field is no longer writable.");
        if(dictatedLabel!=null && (box.Current.Name??"")!=dictatedLabel)throw Error("The input field changed.");
        if(dictatedLabel!=null && box.TryGetCurrentPattern(TextPattern.Pattern,out var pattern) &&
           ((TextPattern)pattern).GetSelection().Any(r=>r.GetText(1).Length>0))
            throw Error("Text was selected before typing.");
        void Ready(){
            ct.ThrowIfCancellationRequested();
            verifyDraft?.Invoke();
            CheckKeyboardTarget(h,box,focus,ct);
        }
        // Windows 11 Notepad can scramble batched keys. Address its verified editor directly.
        if(rich){
            int n=box.Current.NativeWindowHandle;
            if(n!=0 && n!=focus)throw Error("The input field changed.");
            Actions.ReplaceSelection(focus,text,Ready);
        }else{
            var keys=text.SelectMany(ch=>new[]{Key(0,4,ch),Key(0,6,ch)}).ToArray();
            Ready();
            Send(keys);
        }
    }
    [StructLayout(LayoutKind.Sequential)] struct FocusInfo{public int Size,Flags;public IntPtr Active,Focus,Capture,Menu,MoveSize,Caret;public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref FocusInfo info);
    internal static bool AccessibleClick(IntPtr h,Pointing? anchor,CancellationToken ct){
        if(anchor==null || h!=anchor.Window)return false;
        ct.ThrowIfCancellationRequested();Check(h);anchor.CheckClick(h);
        var p=anchor.Cursor;
        AutomationElement? CurrentHit(){
            var hit=ActionUnder(h,p);
            if(anchor.QueuedControl!=null && !anchor.AcceptsControl(hit==null?null:IdentifyControl(hit)))
                throw Error("The control changed. Please point again.");
            return hit;
        }
        var el=CurrentHit();
        if(el==null || el.Current.IsPassword || !el.Current.IsEnabled || el.Current.IsOffscreen)return false;
        var rect=el.Current.BoundingRectangle;var kind=el.Current.ControlType;
        var title=el.Current.Name??"";
        if(LastingEffect(title) || UnclearCommand(kind==ControlType.Hyperlink?"Hyperlink":kind==ControlType.MenuItem?"MenuItem":kind==ControlType.Button || kind==ControlType.Image?"Button":"",title) || Regex.IsMatch(title,@"(?i)\b(?:discard|erase|destroy|order|revoke|reboot|commit|invite|unsubscribe|withdraw|report|like|mail|drop|grant|dismiss|end task)\b"))return false;
        if(kind!=ControlType.Button && kind!=ControlType.Edit && kind!=ControlType.TabItem && kind!=ControlType.MenuItem && kind!=ControlType.Hyperlink && kind!=ControlType.TreeItem && kind!=ControlType.ListItem && kind!=ControlType.ComboBox && kind!=ControlType.Image)return false;
        if(title.Length==0 && kind!=ControlType.Edit)return false;
        ct.ThrowIfCancellationRequested();anchor.CheckClick(h);
        var current=CurrentHit();
        if(current==null || !Automation.Compare(el,current) || current.Current.Name!=title || current.Current.BoundingRectangle!=rect || current.Current.ControlType!=kind)return false;
        ct.ThrowIfCancellationRequested();anchor.CheckClick(h);
        AnnounceIndependent(p,ct,area:rect);
        ct.ThrowIfCancellationRequested();anchor.CheckClick(h);
        // UIA pattern lookup can block. Resolve it before the final hit and queue checks.
        SelectionItemPattern? selection=null;
        InvokePattern? invocation=null;
        if(kind!=ControlType.Edit){
            if(el.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var select))selection=(SelectionItemPattern)select;
            else if(el.TryGetCurrentPattern(InvokePattern.Pattern,out var invoke))invocation=(InvokePattern)invoke;
            else return false;
        }
        ct.ThrowIfCancellationRequested();
        var hit=CurrentHit();
        if(hit==null || !Automation.Compare(el,hit) || hit.Current.Name!=title || hit.Current.BoundingRectangle!=rect ||
            hit.Current.ControlType!=kind || hit.Current.IsPassword || !hit.Current.IsEnabled || hit.Current.IsOffscreen)return false;
        RequireFocus(h);anchor.CheckClick(h);ct.ThrowIfCancellationRequested();
        if(kind==ControlType.Edit){el.SetFocus();return el.Current.HasKeyboardFocus;}
        if(selection!=null)selection.Select();
        else invocation!.Invoke();
        return true;
    }
}


