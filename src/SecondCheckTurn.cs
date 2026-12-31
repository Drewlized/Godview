using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Runs SecondCheck on what a model chose, after the fixed rules have let it through.
// A question goes through the existing review, so the same approval and expiry rules apply.
public partial class Popup
{
    // True only while a second-look question is open.
    bool secondLook;
    // The request came while another app played sound.
    bool askedOverSound=false;

    /// <summary>Checks the routed request. Returns what to say when it must not go on, or null.</summary>
    async Task<string?> SecondLook(string q,Intent intent,CancellationToken token,int traceId)
    {
        // Reading, answering and drawing act on nothing. A "view" or "control" step is checked when its control is known.
        if(check || intent.Kind is not ("app" or "site" or "search" or "youtube" or "system" or "navigation") || intent.Value is "time" or "date")return null;
        // With automatic actions off, the ordinary question comes anyway. The same when the fixed rules will refuse.
        bool automatic=Navigate.IsChecked==true && !(intent.Kind=="app" && !Intent.DirectApp(intent.Value) && Apps.NeedsReview(intent.Value) && !Apps.NamedLaunch(intent.Value,q));
        var step=new SecondCheck.Step(intent.Kind=="app"?"open":intent.Kind,intent.Value);
        return (await Object(q,SecondCheck.Examine(q,step,null,LastFor(q),askedOverSound),automatic,token,traceId)).Text;
    }

    /// <summary>Checks one step of a task. Asked is true when the person approved it just now.</summary>
    async Task<(string? Text,bool Asked)> SecondLook(string goal,IntPtr window,string act,string value,List<string> pressed,CancellationToken token,int traceId,bool meant=false,LongTask? whole=null)
    {
        if(check || act is "scroll" or "switch")return (null,false);
        var step=await Task.Run(()=>Desktop.Facts(window,act,value),token);
        token.ThrowIfCancellationRequested();
        var found=SecondCheck.Examine(goal,step,pressed,LastFor(goal),askedOverSound);
        // Its name isn't in the request, and that is why it was picked by meaning. Every other reason still counts.
        if(meant && found.Look==SecondCheck.Look.Ask && found.Why=="untraced" && !askedOverSound)return (null,false);
        // A whole job names more than one app, and one yes covers its ordinary steps.
        if(whole!=null && found.Look==SecondCheck.Look.Ask && (found.Why=="app" && (act=="click" || whole.Notes.Count>0) || found.Why is "untraced" or "inferred" && whole.Allowed))found=new(SecondCheck.Look.Fine);
        var result=await Object(goal,found,true,token,traceId);
        if(act=="click" && result.Text==null)pressed.Add(step.Target);
        return result;
    }

    async Task<(string? Text,bool Asked)> Object(string q,SecondCheck.Finding found,bool ask,CancellationToken token,int traceId)
    {
        if(found.Look==SecondCheck.Look.Fine)return (null,false);
        Flow(traceId,"second look "+found.Look+" "+found.Why); // The reason only. No words from the screen.
        if(found.Look==SecondCheck.Look.Stop)return (found.Text,false);
        if(!ask)return (null,false);
        await Agree(q,found.Text,found.Button,token);
        return (null,true);
    }

    // Returns only after a yes.
    async Task Agree(string q,string text,string button,CancellationToken token)
    {
        DropWindowsQuestion(); // One question at a time, so "yes" can only mean this one.
        secondLook=true;
        try{
            var open=Review(q,text,button,token);
            if(Live){CodeHint.Text=YesHint();Caption(text);}
            await open;
        }finally{secondLook=false;}
    }

    // "Yes" answers this question. Both recognizers must hear it, as for "approve this step".
    bool AnswersSecondLook(string words,float[] samples,CancellationToken token)
    {
        if(!secondLook && !plainReview || mode!=4 || reviewCode==0 || WindowsControl.YesNo(Actions.CommandText(words)) is not bool agreed)return false;
        if(!agreed){EndTurn();State(1,"Listening");Caption("Okay. Nothing was changed.");return true;}
        // Another app's sound could be the one saying yes.
        if(!TrustsVoice(samples,SpeakerFilter.Enabled)){CodeHint.Text=ClickHint;Caption(ClickHint);return true;}
        if(samples.Length>=4800)_=CheckReview("approve this step",HeardYes(Refine(samples,token)),reviewCode,token);
        else Caption("That was too short for me. Say yes once more.");
        return true;
    }
    static async Task<string> HeardYes(Task<string> decode)
    {
        string words=await decode;
        return WindowsControl.YesNo(Actions.CommandText(words))==true?"approve this step":words;
    }
}

public static partial class Desktop
{
    // Read again from the window that is about to get the input, not from the description that was shown.
    internal static SecondCheck.Step Facts(IntPtr h,string act,string value)
    {
        if(act=="open")return new("open",value);
        var view=RequireView(h);
        // The same questions fit any mouse step: was it asked for, forbidden, or meant for another app?
        bool mouse=act is "click" or "double" or "right" or "drag";
        var item=mouse?ResolveItem(h,value,0,0,view):null;
        return new(mouse?"click":act,item==null?value:Shown(item),item?.Kind??"",ProcessName(view.Pid),Name(h));
    }
}
