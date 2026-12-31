using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The AI model says when a job is over, and it can say so too early: before anything was pressed, or with more than was done.
/// This holds its sentence against the list of steps that were really taken. What the steps don't carry is never repeated.
/// Instead the person hears the steps themselves. Words only, so it costs nothing.
/// </summary>
internal static class DoneClaim
{
    /// <param name="Text">What may be said.</param>
    /// <param name="Done">Whether the job may count as finished.</param>
    /// <param name="Acted">False when nothing at all was done.</param>
    internal readonly record struct Verdict(string Text,bool Done,bool Acted=true);
    internal const string Nothing="I didn’t do that. Nothing was pressed or changed.";

    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static bool Is(string text,string form)=>Regex.IsMatch(text,form,Options);
    static string Even(string text)=>text.Replace('’','\'').Trim();

    // "Done.", "Finished", "The task is complete": an end without a result.
    const string Bare=@"^\W*(?:(?:okay|ok|yes|great|all right|sure)\W+)*(?:(?:it|that|this|everything|all|(?:the |your |this )?(?:\w+ )?(?:task|request|goal|action|job|step|command)s?)(?:'s| is| are| was| were| has been| have been)? ?)?(?:(?:now|all|already|successfully) )*(?:done|finished|completed?|successful|success|all set|executed|performed|handled|achieved|accomplished)(?: successfully| now)?\W*$";
    const string Did="opened|closed|clicked|tapped|selected|chose|chosen|pressed|typed|entered|filled|wrote|written|inserted|moved|switched|turned|muted|unmuted|paused|resumed|played|started|stopped|added|removed|deleted|erased|renamed|minimized|maximized|"+
        "restored|scrolled|created|made|cleared|enabled|disabled|activated|deactivated|canceled|cancelled|increased|decreased|lowered|raised|changed|adjusted|updated|set|put|connected|disconnected|locked|unlocked|sent|saved|posted|published|shared|submitted|"+
        "paid|bought|purchased|ordered|booked|reserved|uploaded|downloaded|installed|uninstalled|printed|copied|pasted|dragged|dropped|launched|navigated|went|visited|loaded|refreshed|reloaded|searched|zoomed|checked|unchecked|toggled|subscribed|liked|followed|joined|left";
    const string Lead=@"^\W*(?:(?:okay|ok|yes|great|and|then|also|done)\W+)*";
    static readonly Regex Active=new(Lead+@"(?:(?:i|we|it|you)(?:'ve| have| has)? )?(?:(?:just|now|successfully|also|already) )*(?<did>"+Did+@")\b(?<rest>.*)$",Options);
    static readonly Regex Passive=new(@"^(?<thing>.*?)\b(?:is|are|was|were|has|have|got|'s)(?: (?:now|just|successfully|already|been|being))* (?<did>"+Did+@"|open|on|off|running|playing)\b",Options);
    const string Denies=@"\b(?:not|never|no|nothing|cannot|unable|failed|hasn't|haven't|isn't|aren't|wasn't|weren't|didn't|doesn't|don't|couldn't|can't|won't)\b|n't\b";

    // Results that matter to the person. One of these steps has to have led there. Enter sends too.
    static readonly (string Did,string Step,bool Enter)[] Results=[
        ("sent","sen[dt]|repl(?:y|ied)|forward",true),("posted|published|shared","post|publish|shar|tweet|repl",true),("submitted","submit|send|apply|continue|confirm|sign",true),
        ("saved","sav(?:e|ed|ing)|ctrl\\s*\\+\\s*s|download",false),("deleted|removed|erased|cleared","delet|remov|eras|clear|trash|bin|discard|backspace",false),
        ("paid|bought|purchased|ordered","pay|buy|purchas|order|check\\s*out",true),("booked|reserved","book|reserv|confirm",true),
        ("uploaded","upload|attach|open",true),("downloaded","download|sav|get",false),("installed","install|get|updat",true),("uninstalled","uninstall|remov",true),("printed","print",true)];

    static readonly HashSet<string> Empty=new(("a an the this that these those my your our its it is are was were been be now just for you to of in on at with from into onto up down out off and or then by as i "+
        "successfully correctly already here there new page window tab app application program screen menu button link item option field box list section view one first name text named called titled please again").Split(' '));
    static string[] Words(string text)=>Regex.Matches(text.ToLowerInvariant(),@"[\p{L}\p{N}]+").Select(m=>m.Value).Where(w=>w.Length>1 && !Empty.Contains(w)).ToArray();
    // "photos" and "photo", "settings" and "setting".
    static bool Alike(string a,string b)=>a==b || a.Length>=4 && b.Length>=4 && (a.StartsWith(b[..Math.Min(b.Length,Math.Max(4,b.Length-2))],StringComparison.Ordinal) || b.StartsWith(a[..Math.Max(4,a.Length-2)],StringComparison.Ordinal));

    /// <summary>The person wants something done. "Tell me the total" and "is it on" want an answer, and an answer needs no step.</summary>
    internal static bool Wants(string goal)
    {
        string asked=Regex.Replace(Even(goal),@"^\W*(?:(?:hey|please|okay|ok|so|and|now|just|godview|can you|could you|would you|will you|i (?:want|need) you to)\W+)+","",Options);
        return !Is(asked,@"^(?:tell|read|say|describe|explain|summari[sz]e|count|compare|find out|look up|check|see|what|which|how|who|whose|when|where|why|is|are|does|do|did|has|have|any)\b") && (asked.Length<goal.Trim().Length || !goal.TrimEnd().EndsWith('?'));
    }

    // A request can also ask something: "open the invoice and see if it was paid".
    static readonly Regex Asks=new(@"\b(?:tell me|let me know|find out|figure out|(?:see|check|look|show me|know|say) (?:if|whether|when|what|who|where|why|how|which)|whether|what|who|whose|which|how|why|(?<=\b(?:and|then|,) )(?:when|where|if))\b.*?(?=[,.;]|\band\b|\bthen\b|$)",Options|RegexOptions.Singleline);
    /// <summary>What happened is the answer to a question in the request, and the person did not ask for it to be done.</summary>
    static bool Answers(string goal,string did,string step)=>Asked(goal,did,step)==false;
    /// <summary>In a request with a question: whether the rest of it asks for this to be done. Null without a question.</summary>
    static bool? Asked(string goal,string did,string step)
    {
        string plain=Even(goal);
        return Asks.Match(plain) is not {Success:true} asks?null:Is(plain.Remove(asks.Index,asks.Length),@"(?<!\p{L})(?:"+step+"|"+Regex.Escape(did[..Math.Min(4,did.Length)])+")");
    }

    /// <param name="goal">The person's request, for a question in it.</param>
    /// <param name="order">The person asked for something to be done, not for an answer.</param>
    /// <param name="model">The sentence came from the AI model. Without a step, only the app's own sentences are taken as they are.</param>
    internal static Verdict Check(IReadOnlyList<string> steps,string? claim,bool order,bool model,string goal="")
    {
        string said=(claim??"").Trim(),plain=Even(said);
        bool bare=plain=="" || Is(plain,Bare);
        if(steps.Count==0){
            if(!model)return bare?new(Nothing,false,false):new(said,true);
            // What is there already needed no step. It was only looked at, so it doesn't count as a finished job.
            bool there=Is(plain,@"\balready\b") && !bare && Active.Match(plain) is {Success:false};
            if(there)return new(said,false);
            return bare || Active.IsMatch(plain) || order && !Is(plain,Denies) && Passive.Match(plain) is {Success:true} state && !Answers(goal,state.Groups["did"].Value,"^$")?new(Nothing,false,false):new(said,!order);
        }
        if(bare)return new(Taken(steps),true);
        // Words that were typed are the person's own. "Send me the file" in a letter sends nothing.
        string all=string.Join("\n",steps.Select(t=>t.StartsWith("Type “",StringComparison.Ordinal)?"Type":t));
        var known=steps.SelectMany(Words).ToArray();
        bool enter=steps.Any(s=>Is(s,@"^press (?:ctrl\s*\+\s*)?(?:enter|return)\b"));
        foreach(string part in Clauses(plain)){
            if(Is(part,Denies))continue;
            var active=Active.Match(part);var passive=active.Success?Match.Empty:Passive.Match(part);
            if(!active.Success && !passive.Success)continue;
            // An answer may hold these words too: "2 of 3 files were deleted yesterday".
            string did=(active.Success?active:passive).Groups["did"].Value;
            foreach(var (name,step,sends) in Results){
                if(!active.Success && !order && Asked(goal,did,step)!=true)continue;
                if(Is(did,"^(?:"+name+")$") && !Is(all,@"(?<!\p{L})(?:"+step+")") && !(sends && enter) && (active.Success || !Answers(goal,did,step)))
                    return new(Taken(steps).TrimEnd('.')+$", but I can’t see that it was {did.ToLowerInvariant()}.",false);
            }
            if(!active.Success)continue;
            var about=Words(active.Groups["rest"].Value);
            if(about.Length>0 && about.Count(w=>known.Any(k=>Alike(w,k)))*2<about.Length)return new(Taken(steps),true);
        }
        return new(said,true);
    }
    // Quoted names stay whole.
    static IEnumerable<string> Clauses(string text)
    {
        var quotes=new List<string>();
        string held=Regex.Replace(text,"[“\"][^”\"]*[”\"]",m=>{quotes.Add(m.Value);return "\u0001"+(char)(0xE000+quotes.Count-1);});
        return Regex.Split(held,@"[.;,!]\s+|\s+(?:and|then)\s+(?:then\s+)?",Options).Select(p=>Regex.Replace(p,"\u0001(.)",m=>quotes[m.Groups[1].Value[0]-0xE000])).Where(p=>p.Trim().Length>0);
    }

    /// <summary>What was really done, in everyday words: "I clicked “Settings” and “Dark mode”."</summary>
    internal static string Taken(IReadOnlyList<string> steps)
    {
        if(steps.Count==0)return Nothing;
        var done=steps.Select(One).ToArray();
        if(done.Length>3)return $"I did {done.Length} steps. The last one: I {done[^1]}.";
        for(int i=done.Length-1;i>0;i--)if(done[i].StartsWith("clicked “",StringComparison.Ordinal) && done[i-1].StartsWith("clicked “",StringComparison.Ordinal))done[i]=done[i][8..];
        return "I "+(done.Length==1?done[0]:string.Join(", ",done[..^1])+" and "+done[^1])+".";
    }
    static string Short(string text){text=Regex.Replace(text,@"\s+"," ").Trim();return text.Length<=44?text:text[..43].TrimEnd()+"…";}
    static string One(string step)
    {
        const RegexOptions Lines=Options|RegexOptions.Singleline;
        if(Regex.Match(step,@"^(?<do>Click|Double-click|Right-click) \w+ “(?<name>.*?)”(?: in |$)",Lines) is {Success:true} click)return click.Groups["do"].Value.ToLowerInvariant()+"ed “"+Short(click.Groups["name"].Value)+"”";
        if(Regex.Match(step,@"^Drag \w+ “(?<name>.*?)” onto \w+ “(?<to>.*?)”",Lines) is {Success:true} drag)return $"dragged “{Short(drag.Groups["name"].Value)}” onto “{Short(drag.Groups["to"].Value)}”";
        if(Regex.Match(step,@"^Type “(?<text>.*)” in ",Lines) is {Success:true} type)return "typed “"+Short(type.Groups["text"].Value)+"”";
        if(Regex.Match(step,@"^Press (?<key>[\w+ -]{1,24}?)(?: in |$)",Lines) is {Success:true} key)return "pressed "+key.Groups["key"].Value.Trim();
        if(Regex.Match(step,@"^Scroll (?<way>up|down|left|right)\b",Lines) is {Success:true} scroll)return "scrolled "+scroll.Groups["way"].Value.ToLowerInvariant();
        if(Regex.Match(step,@"^(?<do>Open|Switch to) (?<name>.+?)(?: \(may .*\))?$",Lines) is {Success:true} open)return (open.Groups["do"].Value[0] is 'O' or 'o'?"opened ":"switched to ")+Short(open.Groups["name"].Value);
        return Is(step,"^Click ")?"clicked one spot":Is(step,"^Saved ")?"saved it":"did one step";
    }
}
