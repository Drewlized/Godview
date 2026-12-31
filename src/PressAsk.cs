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
    internal sealed record RiskyPress(IntPtr Window,string Name,Rectangle Box,bool Several,string Title,PageMark? Page,string? Url,object Held);

    // A sign-in, a code, a key, or what is stored about a card or an account. Buying asks. Changing how it is paid doesn't.
    static readonly Regex StaysClosed=new(@"\b(?:pass ?(?:words?|codes?|phrases?|keys?)|pin(?: codes?)?|cv[vc]|(?:security|verification|recovery|backup|one time|sms|access|auth\w*) codes?|(?:send|resend|get|verify|enter|confirm|submit)(?: the| your| my| a| new)* codes?|(?:sign|log)(?:ing)? ?in|sign on|login|authenticate|two (?:factor|step)|2fa|mfa|credentials?|(?:private|api|secret|recovery|encryption|ssh|license) keys?|seed phrase|tokens?|"+
        @"(?:add|save|store|remember|edit|change|update|remove|delete|replace|use|enter|link|connect|verify)(?: \w+){0,3} (?:cards?|payment|payments|billing|bank|iban|paypal|wallets?)|(?:cards?|billing|payment) (?:numbers?|details?|information|info|methods?))\b",Meaning);
    internal static bool KeepsRefusal(string name)=>StaysClosed.IsMatch(Words(name)) || PlainLabel(name).Split(' ').Any(MixedScript);
    /// <summary>May this press be offered as a question? Only for a name the person said, or the place they pointed at.</summary>
    internal static bool MayAsk(string kind,string name,string goal,bool pointed)
    {
        if(kind is not ("Button" or "MenuItem" or "SplitButton" or "Hyperlink" or "TabItem" or "ListItem" or "Image") || name.Length is <1 or >70 || KeepsRefusal(name))return false;
        if(!(LastingEffect(name) || UnclearCommand(kind,name) || FormatsDisk(kind,name)))return false;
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
            if(KeepsRefusal(own) || !MayAsk(item.Kind,shown,goal,pointed || chosen) && !(own!=shown && MayAsk(item.Kind,own,goal,pointed || chosen)))return null;
            var view=RequireView(h);
            // The same name in the same place is one control that is listed twice.
            bool several=!pointed && view.Items.Any(i=>!ReferenceEquals(i,item) && i.Kind==item.Kind && ControlName(i.Label)==ControlName(item.Label) && PixelBox(i.Rect)!=PixelBox(item.Rect));
            return new(h,shown,PixelBox(item.Rect),several,Name(h),CurrentPage(h),item.Kind=="Hyperlink"?Val(item.Element):null,item);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
    }
    internal enum PressState{Same,Moved,Changed}
    // Everything about it has to be as it was when the question was shown. Another place is a new question.
    internal static PressState SamePress(string name,string nowName,Rectangle box,Rectangle nowBox,bool usable,bool sameWindow)=>
        !usable || !sameWindow || nowName!=name || nowBox.IsEmpty?PressState.Changed:nowBox!=box?PressState.Moved:PressState.Same;
    /// <summary>After the yes: the value to press, or where the same control is now, or neither when it changed.</summary>
    internal static (string? Value,RiskyPress? Moved) Again(RiskyPress asked)
    {
        try{
            var item=(Item)asked.Held;var c=item.Element.Current;
            var moved=item with{Rect=c.BoundingRectangle};
            // Unchanged reads the name, the kind and whether it can be used.
            var state=SamePress(asked.Name,Shown(item),asked.Box,PixelBox(moved.Rect),Unchanged(moved) && (asked.Url==null || Val(item.Element)==asked.Url),
                SameView(asked.Title,Name(asked.Window),asked.Page,()=>CurrentPage(asked.Window)));
            if(state==PressState.Changed)return (null,null);
            if(state==PressState.Moved)return (null,asked with{Box=PixelBox(moved.Rect),Held=moved});
            InspectPointer(asked.Window);
            var view=RequireView(asked.Window);
            view.Page=asked.Page;view.Items.Add(moved);
            return (view.Items.Count.ToString(),null);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return (null,null);}
    }
}

public partial class Popup
{
    partial void HideAsked()=>HideGuide();
    // The question is kept with all other open questions, so a yes over another app's sound needs a click,
    // a yes from before the question doesn't count, and no answer means no press.
    string AskToPress(Desktop.RiskyPress press,string goal,List<string> steps,List<string> pressed,bool moved=false)
    {
        string name=BestChoice.Short(press.Name,44);
        HideGuide();
        // The arrow shows which one is meant.
        if(!press.Box.IsEmpty)try{guideArrow=GuideOverlay.Create(press.Box,BestChoice.Short(press.Name,24)+"?");guideArrow?.Show();}
        catch(System.ComponentModel.Win32Exception){guideArrow=null;}
        if(press.Several && guideArrow==null)return "There are several “"+name+"” buttons. Point at the one you want and say “click this”.";
        string question=moved?"“"+name+"” moved. Press it where it is now?":press.Several?"Press the “"+name+"” at the arrow?":"Press “"+name+"”?";
        Ask(new(null,0,null,false,Each:new(question,ct=>{
            Attach(2);
            return Operate(goal,press.Window,ct,0,done:steps,before:pressed,agreed:press);
        })),45);
        return question;
    }
}
