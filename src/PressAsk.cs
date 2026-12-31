using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// A button that sends, buys, deletes or publishes, and that the person pointed at or named, gets one short
// question. The yes counts for exactly that control. Passwords and payment details stay with the person.
public static partial class Desktop
{
    /// <summary>The control a question is about. Held is the element itself, so an equal one can't take its place.</summary>
    internal sealed record RiskyPress(IntPtr Window,string Name,Rectangle Box,bool Several,string Title,PageMark? Page,string? Url,string Row,object Held,string Chosen=""){internal bool Pick;} // Pick: the yes only said which one. Nothing about it lasts.

    // A sign-in, a code, a key, or what is stored about a card or an account. Buying asks. Changing how it is paid doesn't.
    static readonly Regex StaysClosed=new(@"\b(?:pass ?(?:words?|codes?|phrases?|keys?)|pin(?: codes?)?|cv[vc]|(?:security|verification|recovery|backup|one time|sms|access|auth\w*) codes?|(?:send|resend|get|verify|enter|confirm|submit)(?: the| your| my| a| new)* codes?|otps?|(?:sign|log)(?:ing)? ?in|(?:sign|log) on|login|continue with (?:google|apple|facebook|microsoft|github|sso|email)|authenticat\w+|(?:two|2) (?:factor|step)|2fa|mfa|credentials?|secrets?|(?:private|api|secret|recovery|encryption|ssh|license) keys?|(?:regenerate|generate|create|delete|rotate|show|copy)(?: \w+)? keys?|(?:seed|recovery|secret) phrase|vaults?|tokens?|"+
        // Protection of the PC, and what empties a whole disk or PC. No question is enough for these.
        @"(?:disable|deactivate|turn off|switch off|stop|pause|remove|uninstall)(?: \w+){0,3} (?:antivirus|anti virus|firewall|defender|protection|smartscreen|bitlocker|encryption)|factory reset|reset (?:this|the|my|your) (?:pc|computer|device|phone)|(?:erase|wipe|format|clean|partition)(?: \w+){0,2} (?:disks?|drives?|devices?|pc|computer|volumes?|partitions?)|erase all (?:content|contents|data|settings)(?: \w+){0,3}|(?:account|routing) numbers?|direct deposit|(?:new|default|another|different) (?:cards?|payment(?: methods?)?)|"+
        @"(?:add|save|store|remember|edit|change|update|remove|delete|replace|use|enter|link|connect|verify|export)(?: \w+){0,3} (?:cards?|payment|payments|billing|bank|iban|paypal|wallets?)|(?:cards?|billing|payment) (?:numbers?|details?|information|info|methods?))\b",Meaning);
    internal static bool KeepsRefusal(string name)=>StaysClosed.IsMatch(Words(name)) || PlainLabel(name).Split(' ').Any(MixedScript);
    /// <summary>May this press be offered as a question? Only for a name the person said, or the place they pointed at.</summary>
    internal static bool MayAsk(string kind,string name,string goal,bool pointed)=>MayAskHere(kind,name,goal,pointed,false);
    static bool MayAskHere(string kind,string name,string goal,bool pointed,bool atStake)
    {
        if(kind is not ("Button" or "MenuItem" or "SplitButton" or "Hyperlink" or "TabItem" or "ListItem" or "Image") || name.Length is <1 or >70 || KeepsRefusal(name))return false;
        if(!(atStake || LastingEffect(name) || UnclearCommand(kind,name) || FormatsDisk(kind,name)))return false;
        if(Intent.IsDiscussion(goal) || Regex.IsMatch(Words(goal),@"\b(?:never|without|except|avoid|not|don t|dont|instead of)\b"))return false;
        return pointed || DirectLabel(goal)==ControlName(name) || Mentions(goal,name) || Mentions(goal,ControlName(name));
    }
    /// <summary>Null when the press keeps today's refusal. Chosen: the person already picked this one of several.</summary>
    internal static RiskyPress? AskPress(IntPtr h,string value,string goal,bool chosen=false)
    {
        try{
            if(value=="" || ResolveItem(h,value,0,0) is not {} item || !Unchanged(item))return null;
            bool pointed=AtPointer(goal);
            if(pointed && !chosen && PointedTarget(h).Value!=value)return null;
            string own=Named(item),shown=Shown(item);
            var view=RequireView(h);
            bool stake=pointed && AtStake(view,item);
            if(KeepsRefusal(own) || !MayAskHere(item.Kind,shown,goal,pointed || chosen,stake) && !(own!=shown && MayAskHere(item.Kind,own,goal,pointed || chosen,stake)) &&
                !(!pointed && !chosen && PickedAsks(item.Kind,shown,goal,Toggled(item) is not null,Toggled(item)?.On,view.Items.Where(i=>!ReferenceEquals(i,item) && i.Kind is not ("Edit" or "Document" or "Text")).Select(Shown).ToArray())))return null;
            // The same name in the same place is one control that is listed twice.
            bool several=!pointed && view.Items.Any(i=>!ReferenceEquals(i,item) && i.Kind==item.Kind && ControlName(i.Label)==ControlName(item.Label) && PixelBox(i.Rect)!=PixelBox(item.Rect));
            return new(h,shown,PixelBox(item.Rect),several,Name(h),CurrentPage(h),item.Kind=="Hyperlink"?Val(item.Element):null,RowOf(item.Element),item,ChosenIn(h));
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
    }
    internal enum PressState{Same,Moved,Changed}
    // Everything about it has to be as it was when the question was shown. The place alone may differ, and only when it is
    // surely the same one: the same element with the same size, in the same row, and no other of that name in the window.
    internal static PressState SamePress(string name,string nowName,Rectangle box,Rectangle nowBox,bool usable,bool sameWindow,bool sameRow,bool several)=>
        !usable || !sameWindow || !sameRow || nowName!=name || nowBox.IsEmpty?PressState.Changed:nowBox==box?PressState.Same:
        several || Math.Abs(nowBox.Width-box.Width)>1 || Math.Abs(nowBox.Height-box.Height)>1?PressState.Changed:PressState.Moved;
    // A list can use one "Delete" button again for another row. So the words of its row belong to the button.
    static string RowOf(AutomationElement element)
    {
        var row=TreeWalker.ControlViewWalker.GetParent(element);
        for(int depth=0;row!=null && depth<10;depth++,row=TreeWalker.ControlViewWalker.GetParent(row)){
            var kind=row.Current.ControlType;
            if(kind==ControlType.Window || kind==ControlType.Document)return "";
            if(kind!=ControlType.ListItem && kind!=ControlType.DataItem && kind!=ControlType.TreeItem)continue;
            var words=new List<string>{row.Current.Name??""};
            void Read(AutomationElement at,int deep){
                for(var child=TreeWalker.ControlViewWalker.GetFirstChild(at);child!=null && words.Count<40;child=TreeWalker.ControlViewWalker.GetNextSibling(child)){
                    words.Add(child.Current.Name??"");if(deep<4)Read(child,deep+1);
                }
            }
            Read(row,0);return "row\n"+string.Join("\n",words);
        }
        return "";
    }
    // What "Delete" or "Send" is about: the rows that are selected or ticked. Another one after the question means another
    // press. Only names, in memory, for as long as the question is open.
    static string ChosenIn(IntPtr h)
    {
        var rows=new OrCondition(new[]{ControlType.ListItem,ControlType.DataItem,ControlType.TreeItem}.Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).ToArray());
        var chosen=new OrCondition(new AndCondition(rows,new PropertyCondition(SelectionItemPattern.IsSelectedProperty,true)),
            new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.CheckBox),new PropertyCondition(TogglePattern.ToggleStateProperty,ToggleState.On)));
        var read=new CacheRequest();read.Add(AutomationElement.NameProperty);read.Add(AutomationElement.ControlTypeProperty);
        using(read.Activate())
            return string.Join("\n",AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,chosen).Cast<AutomationElement>().Select(e=>e.Cached.ControlType.Id+" "+e.Cached.Name));
    }
    /// <summary>After the yes: the value to press, or null when it isn't surely the same control anymore.</summary>
    internal static string? Again(RiskyPress asked)
    {
        try{
            var item=(Item)asked.Held;
            var now=item with{Rect=item.Element.Current.BoundingRectangle};
            // Unchanged reads the name, the kind and whether it can be used.
            var state=SamePress(asked.Name,Shown(item),asked.Box,PixelBox(now.Rect),Unchanged(now) && (asked.Url==null || Val(item.Element)==asked.Url),
                SameView(asked.Title,Name(asked.Window),asked.Page,()=>CurrentPage(asked.Window)),RowOf(item.Element)==asked.Row,asked.Several);
            if(state==PressState.Changed || !asked.Pick && ChosenIn(asked.Window)!=asked.Chosen)return null;
            InspectPointer(asked.Window);
            var view=RequireView(asked.Window);
            view.Page=asked.Page;view.Items.Add(now);
            return view.Items.Count.ToString();
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
    }
}

public partial class Popup
{
    partial void HideAsked()=>HideGuide();
    // Asked once. The question is kept with all other open questions, so a yes over another app's sound needs a click,
    // a yes from before the question doesn't count, and no answer means no press.
    string AskToPress(Desktop.RiskyPress press,string goal,List<string> steps,List<string> pressed,LongTask? job)
    {
        string name=BestChoice.Short(press.Name,44);
        HideGuide();
        // The arrow shows which one is meant.
        if(!press.Box.IsEmpty)try{guideArrow=GuideOverlay.Create(press.Box,BestChoice.Short(press.Name,24)+"?");guideArrow?.Show();}
        catch(System.ComponentModel.Win32Exception){guideArrow=null;}
        if(press.Several && guideArrow==null)return "There are several “"+name+"” buttons. Point at the one you want and say “click this”.";
        string question=press.Several?"Press the “"+name+"” at the arrow?":"Press “"+name+"”?";
        Ask(new(null,0,null,false,Each:new(question,ct=>{
            Attach(2);
            return Operate(goal,press.Window,ct,0,done:steps,before:pressed,going:job,risk:press);
        },Once:true,Name:press.Name)),45);
        return question;
    }
}
