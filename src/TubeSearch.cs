using System;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using System.Text.RegularExpressions;

namespace DrewOrbit;
public static partial class Desktop
{
    static bool SearchName(string label)=>Regex.IsMatch(VideoGoal.Clean(label),
        @"^(?:(?:youtube|video) )?(?:search(?: youtube| videos| query| input| field| box| bar| on youtube)?|buscar(?: en youtube)?|rechercher(?: sur youtube)?|suchen|pesquisar|cerca|検索|搜索|검색)$");
    static bool UsableText(AutomationElement e)=>e.Current.IsEnabled && !e.Current.IsOffscreen &&
        !e.Current.IsPassword && !e.Current.BoundingRectangle.IsEmpty &&
        e.TryGetCurrentPattern(ValuePattern.Pattern,out var p) && !((ValuePattern)p).Current.IsReadOnly;
    static bool ExactFocus(AutomationElement e)=>e.Current.HasKeyboardFocus &&
        AutomationElement.FocusedElement is {} focused && Automation.Compare(e,focused);
    static bool AddressField(IntPtr h,AutomationElement page,AutomationElement e,bool focused=true){
        // Firefox calls its address bar a combo box, and names the search engine in it.
        if(e.Current.ControlType!=ControlType.Edit && e.Current.ControlType!=ControlType.ComboBox || !Regex.IsMatch(e.Current.Name??"",
            @"\A(?:address and search bar|address bar|search or enter address|search with [^\r\n]{1,40} or enter address|search or enter web address|barra de direcciones y de búsqueda)\z",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) || !UsableText(e))return false;
        var rect=e.Current.BoundingRectangle;
        var area=page.Current.BoundingRectangle;
        if(page.Current.ControlType!=ControlType.Document || page.Current.IsOffscreen || area.IsEmpty ||
           area.Width<2 || area.Height<2 || rect.Width<2 || rect.Height<2 || rect.Bottom>area.Top ||
           !Browser(h) || !InWindow(h,page) || !OwnedElement(h,e,true))return false;
        // Keys go to the focus, so exact focus is the proof. Chrome can name another part of its toolbar at that point, and its
        // list of suggestions can lie over it. Without the focus, the point has to answer.
        if(focused)return ExactFocus(e);
        var p=ActionPoint(e);
        return TopAt(p)==h && Receives(e,p);
    }
    static AutomationElement? TubeField(AutomationElement page){
        var fields=Controls(page,ControlType.Edit,ControlType.ComboBox).Where(e=>UsableText(e) &&
            (SearchName(e.Current.Name) || Regex.IsMatch(e.Current.AutomationId,@"(?i)^(search|search_query|searchbox-input|search-input)$"))).ToArray();
        // Chrome may expose both a container and the editable child.
        var edits=fields.Where(e=>e.Current.ControlType==ControlType.Edit).ToArray();
        if(edits.Length>0)fields=edits;
        return fields.Length==0?null:BestField(fields);
    }
    static AutomationElement? SubmitNear(AutomationElement page,AutomationElement field){
        var r=field.Current.BoundingRectangle;
        var buttons=Controls(page,ControlType.Button).Where(b=>{
            if(b.Current.IsOffscreen || !b.Current.IsEnabled || !SearchName(b.Current.Name))return false;
            var a=b.Current.BoundingRectangle;
            return !a.IsEmpty && Math.Abs(a.Top+a.Height/2-r.Top-r.Height/2)<Math.Max(12,r.Height/2)
                && Math.Min(Math.Abs(a.Left-r.Right),Math.Abs(r.Left-a.Right))<Math.Max(80,r.Height*2)
                && b.TryGetCurrentPattern(InvokePattern.Pattern,out _);
        }).ToArray();
        return buttons.Length==1?buttons[0]:null;
    }
    internal static string TubeUrl(string terms)=>"https://www.youtube.com/results?search_query="+Uri.EscapeDataString(terms);
    static void SearchThisTab(IntPtr h,AutomationElement doc,string original,string terms,Action guard,Action<string> report,CancellationToken ct,Action? ownInput){
        var tab=CurrentTabKey(h,doc);
        void Verify(){
            ct.ThrowIfCancellationRequested();guard();RequireFocus(h);
            if(Val(doc)!=original || doc.Current.IsOffscreen || (tab!="" && CurrentTabKey(h,doc)!=tab))
                throw Error("The tab changed. I stopped before submitting.");
        }
        AutomationElement? field=null;
        for(int i=0;i<5;i++){
            Verify();field=TubeField(doc);if(field!=null)break;
            if(ct.WaitHandle.WaitOne(145))ct.ThrowIfCancellationRequested();
        }
        bool address=field==null;
        if(address){
            // Only accept the browser's own editable address bar above this document.
            var bars=Controls(AutomationElement.FromHandle(h),ControlType.Edit)
                .Where(x=>AddressField(h,doc,x,false)).ToArray();
            if(bars.Length!=1)throw Error("The page has no available search field, and I couldn't verify the browser address bar.");
            field=bars[0];
            report("Using the YouTube results address in this tab…");
        }
        var box=field!;
        string value=address?TubeUrl(terms):terms;
        bool Valid(bool focused)=>address?AddressField(h,doc,box,focused):
            UsableText(box) && !Sensitive(box.Current.Name??"") && OwnedElement(h,box,false,doc) && (!focused || ExactFocus(box));
        Verify();
        if(!Valid(false))throw Error("The search field changed.");
        Verify();box.SetFocus();
        for(int i=0;i<8&&!ExactFocus(box);i++)if(ct.WaitHandle.WaitOne(35))ct.ThrowIfCancellationRequested();
        Verify();
        if(!Valid(true))throw Error("The browser didn't focus the search field.");
        ct.ThrowIfCancellationRequested();guard();RequireFocus(h);
        ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).SetValue(value);
        // The browser may still add its own suggestion to an address. A page's field needs no fixed pause.
        ShortPause.Wait(()=>!address && Val(box)==value && Valid(true),125,ct);
        var submit=address?null:SubmitNear(doc,box);
        Verify();
        if(submit!=null && !OwnedElement(h,submit,false,doc))throw Error("The search button changed.");
        if(Val(box)!=value || !Valid(true))throw Error("Search text or focus changed. I didn't submit.");
        ct.ThrowIfCancellationRequested();guard();RequireFocus(h);
        if(submit!=null){Press(submit);return;}
        if(ownInput==null){RequireFocus(h);Send(Key(13),Key(13,2));return;}
        Send(Key(13),Key(13,2));ownInput();
    }
}
