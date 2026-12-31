using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    // "Insert a table" asks for a table. It is not the words "a table". Quotation marks keep the words.
    internal static bool InsertsThing(string q)=>Regex.IsMatch(Actions.CommandText(q),@"(?i)^insert (?:(?:an?|another|one|the|some|new|blank|empty|small|big|\d+) )*(?:tables?|pictures?|images?|photos?|charts?|graphs?|diagrams?|shapes?|text ?box(?:es)?|(?:\w+ )?(?:rows?|columns?|cells?)|(?:page|section|line|column) breaks?|page numbers?|(?:hyper)?links?|comments?|headers?|footers?|footnotes?|endnotes?|bookmarks?|equations?|formulas?|symbols?|slides?|(?:work)?sheets?|watermarks?|captions?|table of contents|video|audio|emojis?)(?: (?:here|now|please|(?:above|below|before|after|with|from|to the) .{1,80}))?[.!]?$");
    internal static string? Dictated(string q){
        if(InsertsThing(q))return null;
        var m=Regex.Match(Actions.CommandText(q),@"(?i)^(?:type|dictate|insert)(?: this text| the following| here| this:)?[: ,]+(.{1,800})$");
        if(!m.Success)return null;
        string text=m.Groups[1].Value.Trim();
        // Quotation marks around the whole payload make all of it literal.
        if(SpokenRepair.Unquote(text) is var literal && literal!=text)
            return Regex.IsMatch(literal,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]")?null:literal;
        if(Regex.IsMatch(text,@"(?i)[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]|^(?:this|that|it|something|here)$|\b(?:in|into|on) (?:the |this |my )?(?:\w+ ){0,2}(?:field|editor|box|document|notepad|browser|bar)\b|\band (?:then|click|send|press|submit|hit)\b") || !SaidLiterally.ToType(text))return null;
        return text;
    }
    internal static bool InsertFocused(IntPtr h,string text,CancellationToken ct,bool look=false,Action<string>? tell=null){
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
        if(HasSelection(a)==true)return false;
        if(look)return true; // Only asked whether the cursor is in a text box.
        var keys=text.SelectMany(ch=>new[]{Key(0,4,ch),Key(0,6,ch)}).ToArray();
        var before=tell==null?null:BoxText(a,text.Length);
        ct.ThrowIfCancellationRequested();RequireFocus(h);
        if(!InWindow(h,a) || !Automation.Compare(a,AutomationElement.FocusedElement))throw Error("Focus changed before typing.");
        if(!PutInto(h,a,text))Send(keys);
        if(SearchLike(a)){ShortPause.Wait(()=>Val(a).Contains(text,StringComparison.Ordinal),300,ct);NoteTyped(h,a,Val(a));}
        tell?.Invoke(TypedSeen(a,before,text.Length,ct));return true;
    }
    // Windows 11's Notepad turns letters into other letters when many keys arrive at once, even eight of them. Its box
    // takes the whole text as one message, which replaces what is selected, as typing would. Other apps get keys.
    static bool PutInto(IntPtr h,AutomationElement box,string text){
        var gui=new FocusInfo{Size=Marshal.SizeOf<FocusInfo>()};
        if(!GetGUIThreadInfo(GetWindowThreadProcessId(h,out _),ref gui) || gui.Focus==0)return false;
        var kind=new StringBuilder(64);GetClassName(gui.Focus,kind,kind.Capacity);
        if(kind.ToString()!="RichEditD2DPT")return false;
        // The box that Windows sends the keys to must be the one that was checked.
        if(GetAncestor(gui.Focus,2)!=h || box.Current.NativeWindowHandle is var n && n!=0 && n!=gui.Focus)throw Error("The input field changed.");
        Actions.ReplaceSelection(gui.Focus,text);return true;
    }
    [StructLayout(LayoutKind.Sequential)] struct FocusInfo{public int Size,Flags;public IntPtr Active,Focus,Capture,Menu,MoveSize,Caret;public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref FocusInfo info);
    internal static bool AccessibleClick(IntPtr h,Pointing? anchor,CancellationToken ct,Action<string>? tell=null){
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
        // The quick way reads no window. A name that sounds like an act takes the way that does, except a small one where nothing is at stake.
        if((kind==ControlType.Button || kind==ControlType.MenuItem || kind==ControlType.Image) && WindowRisk.Acts(title) &&
            !WindowRisk.Quick(title,Name(h),ProcessName(anchor.Process),Browser(h)?CurrentPage(h)?.Address??"account":""))return false;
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
        string named=title.Length>0?"“"+ShortTitle(title)+"”":"that box";
        if(kind==ControlType.Edit){el.SetFocus();tell?.Invoke("The cursor is in "+named+".");return el.Current.HasKeyboardFocus;}
        if(selection!=null){
            selection.Select();
            // A choice that opens something may be gone at once.
            bool chosen=true;if(tell!=null)chosen=Until(()=>{try{return selection.Current.IsSelected;}catch(ElementNotAvailableException){return true;}},400,ct);
            tell?.Invoke(chosen?"Selected "+named+".":"I pressed "+named+", but it isn’t selected.");
        }else{invocation!.Invoke();tell?.Invoke("Pressed "+named+".");}
        return true;
    }
}


