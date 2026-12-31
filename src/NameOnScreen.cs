using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace DrewOrbit;

// "Don't save" takes a request back, and it is also what a button is called. Words that read as
// talk mean a control only while exactly one enabled control in the window has exactly that name.
// The request then becomes: click "Don't save". A name in quotation marks is not read as talk, and
// a press whose request holds "don't" or "not" always asks first. In every other case the words
// stay as they are, so "don't" cancels as before.
public static partial class Desktop {
    const string Pressing=@"(?:click|press|tap|hit|select|choose|pick)(?: on)?";
    static readonly char[] quoteMarks=['"','\u201c','\u201d'];

    // click "Don't save": a name in quotation marks is taken as written, whatever words it holds.
    static string QuotedName(string goal){
        var m=Regex.Match(Actions.CommandText(goal).Trim(),"^"+Pressing+" (?:the )?[\"\u201c]([^\"\u201c\u201d]{2,72})[\"\u201d](?: button| link| tab)?[.!]?$",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return m.Success?Words(m.Groups[1].Value):"";
    }
    // The name for the reply after the press: quoted words as they were written, else the name that was asked for.
    internal static string ClickedName(string goal){
        var m=Regex.Match(goal,"[\"\u201c]([^\"\u201c\u201d]{2,72})[\"\u201d]");
        if(m.Success && QuotedName(goal).Length>0)return m.Groups[1].Value;
        string label=DirectLabel(goal);
        if(label.Length==0)label=LiteralName(goal);
        return label.Length>0?label:AskedLabel(goal);
    }
    // The name these words would be if they are nothing else: "click don't save", or "don't save" alone.
    // Alone, only a name that starts with "don't" counts, and "don't do that" is never a name.
    internal static string NameLikeTalk(string words,out bool alone){
        alone=false;
        if(words.Length>80 || words.IndexOfAny(quoteMarks)>=0 || !Intent.IsDiscussion(words))return "";
        string said=Words(Actions.CommandText(words));
        var m=Regex.Match(said,"^(?:please |just )*"+Pressing+@" (?:the )?(\S+(?: \S+){0,5}?)(?: button| link| tab)?(?: please| for me)?$");
        if(m.Success)return m.Groups[1].Value;
        // Alone, nothing is taken off the words: "don't save now" is not the name "Don't save".
        m=Regex.Match(Words(words),@"^(?:please )?((?:don t|dont|do not)(?: (?!(?:it|that|this|them|me|you|anything|everything)\b)\S+){1,3}?)(?: please)?$");
        alone=m.Success;
        return m.Success?m.Groups[1].Value:"";
    }
    // Speech writes "dont" and "do not" where the button says "Don't".
    static string[] Heard(string name)=>new[]{name,Regex.Replace(name,@"\b(?:dont|do not)\b","don t")}.Distinct().ToArray();

    /// <summary>The label of the one control these words name, among the controls that can be used now. "" when they name none, or more than one.</summary>
    internal static string NamedAmong(string words,IEnumerable<(string Kind,string Label)> usable,IEnumerable<string> unusable){
        string name=NameLikeTalk(words,out bool alone);
        if(name.Length==0)return "";
        bool Same(string label)=>Heard(name).Any(n=>ExactName(n,label));
        var same=usable.Where(c=>Clickable(c.Kind) && Same(c.Label)).Take(2).ToArray();
        // One that is switched off or out of view has the same name: not sure which is meant.
        if(same.Length!=1 || alone && same[0].Kind!="Button" || same[0].Label.IndexOfAny(quoteMarks)>=0 || unusable.Any(Same))return "";
        return same[0].Label;
    }
    /// <summary>The request for that control in this window: click "Don't save". "" leaves the words as they are.</summary>
    internal static string NamedOnScreen(IntPtr h,string words,CancellationToken token=default){
        if(h==IntPtr.Zero || NameLikeTalk(words,out _).Length==0)return "";
        try{
            Inspect(h,token);
            var view=RequireView(h);
            string label=NamedAmong(words,view.Items.Select(i=>(i.Kind,Named(i))),view.Unusable.Select(u=>u.Label));
            if(label.Length==0)return "";
            string request="click \""+label+"\"";
            // The click itself must find the same single control for this request.
            return int.TryParse(ResolveDirectClick(h,request,out _),out int id) && id>=1 && id<=view.Items.Count && Named(view.Items[id-1])==label?request:"";
        }
        catch(OperationCanceledException){throw;}
        catch(Exception){return "";}
    }
}

public partial class Popup {
    // "Don't save" alone means a button only when it cancels nothing. Nothing was going on from the
    // first words of the phrase to its last: no task running, paused or being stopped, no question of
    // GODVIEW's open, no job waiting for its time. The first words can already end a spoken answer, and
    // a task can end by itself while the person talks, so the end of the phrase alone says too little.
    // No correction may have changed the words on the way either.
    // Feed makes one fresh array per endpoint, so the array is the sound. Its first arrival decides:
    // a queued check or a second delivery cannot make later calm count for words that stopped something.
    sealed class Arrival { public bool Calm; }
    readonly ConditionalWeakTable<float[],Arrival> arrivals=new();
    int calmPhrase;
    bool phraseOpen,phraseCalm;
    long phraseHeardAt;
    bool NothingPending=>session==null && mode is 0 or 1 && consent==null && pausedTask==null && possibleStop==null && heardOpen==null && !PickOpen &&
        pendingChoice is not {Expired:false} && numberBoard==null && !waiting.Any && !(windowsOpen!=nothingOpen && Now<windowsOpenUntil);
    void HearCalm(bool final,float[] samples){
        // Words that come more than six seconds after the last ones begin a new phrase, also when the last one never ended.
        if(!phraseOpen || Now-phraseHeardAt>6000){phraseOpen=true;phraseCalm=true;}
        phraseHeardAt=Now;
        phraseCalm&=NothingPending;
        if(!final)return;
        phraseOpen=false;
        if(samples.Length>0 && !arrivals.TryGetValue(samples,out _))arrivals.Add(samples,new Arrival{Calm=phraseCalm});
    }
    void BindCalm(float[] samples)=>calmPhrase=samples.Length>0 && arrivals.TryGetValue(samples,out var arrival) && arrival.Calm?phrase+1:0;
    bool SaidCalmly(string words,int turn)=>turn>0 && turn==calmPhrase && HeardRequest.Same(lastLive,words);
}
