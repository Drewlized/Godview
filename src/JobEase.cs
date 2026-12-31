using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Living with taught jobs: starting one in other words, another value for one time, and one step that changes.
// Only rules about words are here. Nothing in this file acts, and nothing in it gives a permission.

// "Can you handle the weekly numbers", for a job called "weekly number report". Sure: only small words differ.
// Several: more than one job fits. Said: what the person called it, to know it the next time.
internal sealed record JobGuess(ShownJob? Job,bool Sure,string Said,IReadOnlyList<ShownJob> Several);
internal static class JobCall{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal const int MaxAlso=8;
    static string Words(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant(),@"['’]",""),@"[^\p{L}\p{M}\p{N}]+"," ").Trim();
    static readonly Regex lead=new(@"^(?:please|okay|ok|hey|so|now|then|just|godview|orbit|(?:can|could|would|will) you|i (?:want|need) you to|id like you to|go ahead and|lets|let us|time to) (?=.)",Options);
    static readonly Regex tail=new(@"(?<=.) (?:please|now|for me|again|once more|one more time|today|thanks|thank you|godview|(?:like|as|the way) i showed(?: you)?|i (?:showed|taught) you)$",Options);
    static readonly Regex[] asks=[
        new(@"^(?<do>do|redo|repeat|perform|handle|take care of|go through) (?:(?<mine>my|the|that|our) )?(?<what>.+)$",Options),
        new(@"^(?:run|start|launch|kick off|begin|play back) (?:(?<mine>my|the|that|our) )?(?!an? )(?<what>.+)$",Options),
        new(@"^(?:its |it is )?time for (?:(?<mine>my|the|our) )?(?<what>.+)$",Options),
        new(@"^(?<do>get) (?<mine>my|the|our) (?<what>.+) done$",Options),
        new(@"^i (?:need|want) (?<mine>my|the|our) (?<what>.+)(?<do> done)$",Options),
        new(@"^i (?:need|want) to do (?<mine>my|the|our)(?<do>) (?<what>.+)$",Options),
        new(@"^(?:(?<mine>my|the|that|our) )?(?<what>.+ job)$",Options)];
    static readonly Regex about=new(@"^(?:job|one) (?:for|with|about|called|named|where i|that) (?:my |the )?(?<what>.+)$",Options);
    static readonly HashSet<string> small=[.."a an the my our your of for to in on with and this that these those some it its job jobs thing things stuff usual task routine steps one from".Split(' ')];

    // Cheap, before the saved jobs are read.
    internal static bool Maybe(string text)=>text.Length is >0 and <=120 && Regex.IsMatch(text,@"\b(?:do|redo|repeat|perform|handle|take care of|go through|run|start|launch|kick off|begin|time for|get|need|want|jobs?)\b",Options);
    // "Reports", "reporting" and "report" are one word here.
    static string Stem(string w)=>w.Length<5?w.Length==4 && w[^1]=='s' && w[^2]!='s'?w[..^1]:w:Regex.Replace(w,@"(?:ies)$","y") is var y && y!=w?y:Regex.Replace(w,@"(?<=\w{3})(?:ings?|es(?<=(?:x|ch|sh|ss|z)es)|(?<!s)s|ed)$","") is var s && s.Length>3 && s[^1]==s[^2] && s!=w && s[^1] is not ('s' or 'l')?s[..^1]:s;
    static string[] Content(string text)=>Words(text).Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>!small.Contains(w)).Select(Stem).Distinct().ToArray();
    static bool Like(string a,string b)=>a==b || Math.Min(a.Length,b.Length)>=5 && a[0]==b[0] && !a.Any(char.IsDigit) && !JobRules.Turns(a) && !JobRules.Turns(b) && JobRules.Distance(a,b)==1;
    // 2: the same words. 1: close enough to ask. 0: something else.
    static int Fits(string[] said,string name,bool job){
        var want=Content(name);
        if(said.Length==0 || want.Length==0 || !said.Where(w=>w.Any(char.IsDigit)).Order().SequenceEqual(want.Where(w=>w.Any(char.IsDigit)).Order()))return 0;
        if(said.Length==want.Length && said.All(want.Contains))return 2;
        // "Import" is not another word for "export".
        if(said.Except(want).Concat(want.Except(said)).Any(JobRules.Turns))return 0;
        int shared=said.Count(s=>want.Any(w=>Like(s,w)));
        if(!said.Any(s=>s.Length>2 && want.Any(w=>Like(s,w))))return 0;
        // Without the word "job", every word has to be about it: "do the report on climate change" is not "report".
        if(!job)return shared==said.Length && shared*2>=want.Length?1:0;
        return shared==Math.Min(said.Length,want.Length) && Math.Abs(said.Length-want.Length)<=2?1:0;
    }
    internal static JobGuess? Read(string text,IReadOnlyList<ShownJob> all){
        if(text.Length>120 || all.Count==0 || text.Contains('?') && !Regex.IsMatch(text,@"^\W*(?:please )?(?:can|could|would|will) you\b",Options))return null;
        string q=Words(text);
        for(string before="";before!=q;){before=q;q=tail.Replace(lead.Replace(q,""),"");}
        foreach(var ask in asks){
            if(ask.Match(q) is not {Success:true} m)continue;
            string what=m.Groups["what"].Value;bool job=false;
            if(about.Match(what) is {Success:true} which){what=which.Groups["what"].Value;job=true;}
            if(Regex.Match(what,@"^(?<w>.+?) (?:job|routine|steps)$") is {Success:true} named){what=named.Groups["w"].Value;job=true;}
            if(Regex.IsMatch(what,@"\b(?:dont|not|never|without|except|instead|if|when|step \w+|jobs?)\b"))return null; // "My invoice job for these" says more than which job.
            bool strong=job || m.Groups["do"].Success;
            // "Repeat the email" and "go through this invoice" ask to hear or read it. Without the word "job" that is a question.
            bool plain=job || !Regex.IsMatch(q,@"^(?:repeat|perform|handle|take care of|go through)\b|\b(?:this|that|these|those)\b",Options);
            var said=Content(what);
            var scored=all.Select(j=>(Job:j,Fit:Math.Max(Fits(said,j.Name,job),(j.Also??[]).Select(n=>Words(n)==Words(what)?3:0).DefaultIfEmpty(0).Max()))).Where(x=>x.Fit>0).ToList();
            if(scored.Count==0)return null;
            int best=scored.Max(x=>x.Fit);
            // "Start the music" belongs to the player, also when a job is called "music export".
            if(best<2 && !strong)return null;
            // Without a verb, "search for the report job" could be anything.
            if(best<2 && ask==asks[^1] && !m.Groups["mine"].Success)return null;
            var top=scored.Where(x=>x.Fit==best).Select(x=>x.Job).ToList();
            string called=JobPhrases.Name(what)??"";
            return top.Count>1?new(null,false,called,top.Take(4).ToList()):new(top[0],strong && (best>2 || best==2 && plain),called,[]);
        }
        return null;
    }
    // The job with one more way to say it, or null when there is nothing to add.
    internal static ShownJob? Learn(ShownJob job,string said,IEnumerable<string> names){
        if(JobPhrases.Name(said) is not {} good || Content(good).Length==0 || names.Any(n=>Words(n)==Words(good)) || (job.Also??[]).Any(n=>Words(n)==Words(good)))return null;
        return job with{Also=[..(job.Also??[]).TakeLast(MaxAlso-1),good]};
    }
}

// "The same, but for Friday", "with Friday instead of Thursday", "with 40 in Amount". For one time: the job stays as it was shown.
internal enum JobKind{None,Day,Month,Date,Week,Time,Number}
// Job: with the other value in it. Null with a Why: it can't be told where the value goes. Null without one: nothing here is about it.
internal sealed record JobFit(ShownJob? Job,string Why="",string Ask="");
internal static class JobValue{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly string[] days=["sunday","monday","tuesday","wednesday","thursday","friday","saturday"];
    static readonly string[] months=["january","february","march","april","may","june","july","august","september","october","november","december"];
    const string D=@"(?:sunday|monday|tuesday|wednesday|thursday|friday|saturday|sun|mon|tues?|wed|thu(?:rs?)?|fri|sat)",M=@"(?:january|february|march|april|may|june|july|august|september|october|november|december|jan|feb|mar|apr|jun|jul|aug|sept?|oct|nov|dec)";
    static readonly (JobKind Kind,string Shape)[] shapes=[
        (JobKind.Date,@"\d{4}-\d{2}-\d{2}|\d{1,2}[/.-]\d{1,2}[/.-]\d{2,4}|"+M+@"\.? \d{1,2}(?:st|nd|rd|th)?(?:,? \d{4})?(?!\d)|\d{1,2}(?:st|nd|rd|th)?(?: of)? "+M+@"(?: \d{4})?"),
        (JobKind.Time,@"\d{1,2}:\d{2}(?: ?[ap]\.?m\b\.?)?|\d{1,2} ?[ap]\.?m\b\.?"),(JobKind.Week,@"week \d{1,2}"),
        (JobKind.Day,D+@"|today|tomorrow|yesterday"),(JobKind.Month,M+@"(?: \d{4})?"),(JobKind.Number,@"[$€£]? ?\d+(?:[.,]\d+)*(?: ?%)?")];
    static string Alone(string shape)=>@"(?<![\p{L}\p{M}\p{N}{])(?:"+shape+@")(?![\p{L}\p{M}\p{N}}])";
    static string Trim(string s)=>s.Trim().Trim('"','“','”').Trim();
    // "The same, but for Friday" says the same as "the same for Friday".
    static readonly Regex but=new(@",? ?\b(?:but|only|except)(?: (?:this time|now|just|only))?,? (?=(?:for|with|on|to|using|use|make it|change)\b)",Options);
    internal static string Plain(string text){
        string q=Regex.Replace(Regex.Replace(text.Trim(),@"\s+"," "),@"[.!]+$","");
        if(q.Length>200)return text;
        q=Regex.Replace(q,@",? (?:just )?(?:this time|this once|for once)(?: only)?$","",Options);
        if(but.Match(q) is {Success:true,Index:>0} b && Regex.IsMatch(q[..b.Index],@"\b(?:same|again|job|it|that|this)(?: (?:thing|job|steps|again))?$",Options)){
            string rest=Regex.Replace(q[(b.Index+b.Length)..],@"^(?:use|using|make it|change it to|on|to) ","with ",Options);
            if(Regex.Match(rest,@"^change (?<old>.+?) (?:to|into) (?<new>.+)$",Options) is {Success:true} c)rest="with "+c.Groups["new"].Value+" instead of "+c.Groups["old"].Value;
            string head=q[..b.Index].TrimEnd(',',' ');
            if(Regex.IsMatch(head,@"^(?:(?:please|okay|ok|and|now|then|so),? )*(?:once more|again|(?:the )?same(?: thing| job)?(?: again)?)$",Options))head="the same";
            if(Regex.IsMatch(head,@"^(?:my|the) .+ job$",Options))head="do "+head;
            q=Regex.Replace(head," again$","",Options)+" "+rest;
        }
        return q;
    }
    internal static JobKind Kind(string what){
        foreach(var (kind,shape) in shapes)if(Regex.IsMatch(Trim(what),"^(?:"+shape+")$",Options))return kind;
        return JobKind.None;
    }
    // What a field is for, as its name says.
    static JobKind Meant(string field){
        string f=JobRules.Plain(field);
        return Regex.IsMatch(f,@"\b(?:day|weekday)\b")?JobKind.Day:Regex.IsMatch(f,@"\bmonth\b")?JobKind.Month:Regex.IsMatch(f,@"\bweek\b")?JobKind.Week:Regex.IsMatch(f,@"\b(?:date|when|due|deadline)\b")?JobKind.Date:Regex.IsMatch(f,@"\btime\b")?JobKind.Time:
            Regex.IsMatch(f,@"\b(?:amount|number|quantity|qty|count|total|hours|pages|copies|percent\w*|price)\b")?JobKind.Number:JobKind.None;
    }
    static bool Takes(JobKind field,JobKind value)=>field==value || field==JobKind.Date && value is JobKind.Day or JobKind.Month;
    static bool Named(ShownStep s)=>s.Do is JobDo.Press or JobDo.Open or JobDo.Set;
    static string Text(ShownStep s)=>s.Do==JobDo.Fill?s.Words??"":Named(s)?s.Name:"";
    static ShownStep Put(ShownStep s,string text)=>text==Text(s)?s:s.Do==JobDo.Fill?s with{Words=text}:s with{Name=text,Id=""};
    static string Change(string text,string shape,Func<string,string> to)=>Regex.Replace(text,Alone(shape),m=>to(m.Value),Options);
    // "THU" stays short and in capitals. "Tomorrow" becomes the name of that day where the job shows such a name.
    static string? As(string old,string now,JobKind kind,DateTime today){
        if(kind is not (JobKind.Day or JobKind.Month))return now;
        var list=kind==JobKind.Day?days:months;
        string[] was=old.ToLowerInvariant().Split(' ',2),next=now.ToLowerInvariant().Split(' ',2);
        int Which(string w)=>Array.FindIndex(list,d=>w.Length>=3 && d.StartsWith(w.Length>4 && w!=d?w[..3]:w,StringComparison.Ordinal));
        if(kind==JobKind.Day && next[0] is "today" or "tomorrow" or "yesterday"){
            if(was[0] is "today" or "tomorrow" or "yesterday")return char.IsUpper(old[0])?char.ToUpperInvariant(now[0])+now[1..].ToLowerInvariant():now.ToLowerInvariant();
            next[0]=days[(int)today.AddDays(next[0]=="today"?0:next[0]=="tomorrow"?1:-1).DayOfWeek];
        }else if(was[0] is "today" or "tomorrow" or "yesterday")return char.ToUpperInvariant(now[0])+now[1..];
        int i=Which(next[0]);
        if(i<0)return null;
        string name=was[0].Length<=4 && !list.Contains(was[0]) && list[i].Length>was[0].Length?list[i][..3]:list[i];
        string first=old.Split(' ')[0];
        name=first.Length>1 && first.All(char.IsUpper)?name.ToUpperInvariant():char.IsUpper(first[0])?char.ToUpperInvariant(name[0])+name[1..]:name;
        // "March 2026" for "April" is April of that year.
        string year=next.Length>1?next[1]:was.Length>1?was[1]:"";
        return year.Length==0?name:name+" "+year;
    }
    internal static JobFit Fit(ShownJob job,string what,DateTime today){
        what=Trim(what);
        var steps=job.Steps;
        JobFit Done(IEnumerable<ShownStep> next){
            var list=next.ToList();
            for(int i=0;i<list.Count;i++)if(list[i]!=steps[i] && (list[i].Do==JobDo.Fill && JobRules.PrivateNumber(list[i].Words??"") || JobRules.PrivateText(Text(list[i])) && list[i].Do==JobDo.Fill && list[i].Words!.Any(char.IsLetter) || Named(list[i]) && (JobRules.PrivateName(list[i].Name) || JobRules.Pays(list[i].Name))))return new(null,"I don’t put that in a job.");
            var made=job with{Steps=list};
            return JobRules.Valid(made)?new(made):new(null,"I can’t use “"+what+"” there.");
        }
        // "5" goes into one field. The same number in another field can be about something else.
        JobFit? Twice(IEnumerable<int> at){
            var names=at.Where(i=>steps[i].Do==JobDo.Fill).Select(i=>JobRules.Field(steps[i])).ToList();
            return names.Count<2?null:new(null,"That number is in "+string.Join(" and ",names.Distinct().Take(4))+". Which one should change? Say “the same with "+Regex.Replace(what,@",? (?:instead of|rather than|and not|not) .+$","",Options)+" in "+names[0].Trim('“','”')+"”.");
        }
        // The person says which one.
        if(Regex.Match(what,@"^(?<new>.+?),? (?:instead of|rather than|and not|not) (?<old>.+)$",Options) is {Success:true} swap){
            string now=Trim(swap.Groups["new"].Value),old=Trim(swap.Groups["old"].Value);
            if(!JobRules.Typeable(now))return new(null,"I can’t use that.");
            var kind=Kind(old);bool both=kind!=JobKind.None && kind==Kind(now);
            var next=steps.Select(s=>Put(s,Change(Text(s),Regex.Escape(old),m=>(both?As(m,now,kind,today):null)??now))).ToList();
            // "Thu" on the button is the Thursday that was meant.
            if(next.SequenceEqual(steps) && both)next=steps.Select(s=>Put(s,Change(Text(s),shapes.First(x=>x.Kind==kind).Shape,m=>As(m,old,kind,today) is {} same && same.Equals(m,StringComparison.OrdinalIgnoreCase)?As(m,now,kind,today)??m:m))).ToList();
            if(kind==JobKind.Number && Twice(Enumerable.Range(0,steps.Count).Where(i=>next[i]!=steps[i])) is {} which)return which;
            return next.SequenceEqual(steps)?new(null,"“"+old+"” isn’t in “"+job.Name+"”. Its steps are:\n\n"+JobRules.List(job)):Done(next);
        }
        // "Customer Smith", "40 in Amount".
        var fields=Enumerable.Range(0,steps.Count).Where(i=>steps[i].Do==JobDo.Fill && JobRules.Plain(steps[i].Name).Length>1).ToArray();
        foreach(int i in fields.OrderByDescending(i=>steps[i].Name.Length)){
            string f=string.Join(@"\W+",JobRules.Plain(steps[i].Name).Split(' ').Select(Regex.Escape));
            var m=Regex.Match(what,@"^(?:the |a )?"+f+@"\W*(?: (?:set to|as|to|is))? (?<new>.+)$",Options);
            if(!m.Success)m=Regex.Match(what,@"^(?<new>.+?) (?:in|as|for|into|under) (?:the )?"+f+@"\W*$",Options);
            if(!m.Success)continue;
            if(fields.Count(k=>JobRules.Plain(steps[k].Name)==JobRules.Plain(steps[i].Name))>1)return new(null,"“"+job.Name+"” has more than one field called "+JobRules.Field(steps[i])+". Say “do my "+job.Name+" job” and I’ll ask for each.");
            string value=Trim(m.Groups["new"].Value);
            return JobRules.Typeable(value)?Done(steps.Select((s,k)=>k==i?s with{Words=value}:s)):new(null,"I can’t type that.");
        }
        // A day goes where a day was.
        var said=Kind(what);
        if(said==JobKind.None)return new(null);
        string shape=shapes.First(x=>x.Kind==said).Shape;
        // A number is only one on its own: "Room 12" and "Q3" are names.
        if(said==JobKind.Number)shape="^(?:"+shape+")$";
        // "may" and "sat" in small letters are ordinary words.
        var there=steps.SelectMany(s=>said==JobKind.Number && s.Do!=JobDo.Fill?[]:Regex.Matches(Text(s),said==JobKind.Number?shape:Alone(shape),Options).Select(m=>m.Value)).Where(v=>said is not (JobKind.Day or JobKind.Month) || !char.IsLower(v[0]) || days.Contains(v) || v is "today" or "tomorrow").ToList();
        var kinds=there.GroupBy(v=>said is JobKind.Day or JobKind.Month?(Regex.IsMatch(v,"^(?:today|tomorrow|yesterday)$",Options)?v:v[..3]).ToLowerInvariant():v.ToLowerInvariant()).ToList();
        if(kinds.Count==1){
            string? bad=null;
            var next=steps.Select(s=>{
                if(Text(s).Length==0 || said==JobKind.Number && s.Do!=JobDo.Fill)return s;
                string text=Regex.Replace(Text(s),said==JobKind.Number?shape:Alone(shape),m=>{if(!there.Contains(m.Value))return m.Value;if(As(m.Value,what,said,today) is {} v)return v;bad=m.Value;return m.Value;},Options);
                return Put(s,text);
            }).ToList();
            if(said==JobKind.Number && Twice(Enumerable.Range(0,steps.Count).Where(i=>next[i]!=steps[i])) is {} which)return which;
            var made=bad!=null?new(null,"I can’t use “"+what+"” there."):Done(next);
            // "Call May on Thursday": there it can be a person.
            if(said==JobKind.Month && made.Job!=null && Enumerable.Range(0,steps.Count).Where(i=>next[i]!=steps[i] && steps[i].Do==JobDo.Fill && !Regex.IsMatch(Text(steps[i]).Trim(),"^(?:"+shape+")$",Options)).Take(1).ToArray() is [var text1])
                return made with{Ask="Should I change “"+Text(steps[text1])+"” in "+JobRules.Field(steps[text1])+" to “"+Text(next[text1])+"”?"};
            return made;
        }
        if(kinds.Count>1){
            string a=there[0],b=kinds[1].First();
            return new(null,"“"+job.Name+"” has “"+a+"” and “"+b+"” in it. Which one should change? Say “the same with "+what+" instead of "+a+"”.");
        }
        var takes=fields.Where(i=>Takes(Meant(steps[i].Name),said)).ToArray();
        if(takes.Length==1)return Done(steps.Select((s,k)=>k==takes[0]?s with{Words=what}:s));
        // One field that is about something else. "Friday" can still be a customer, so that is a question.
        var open=fields.Where(i=>steps[i].Words==null).ToArray() is {Length:>0} asking?asking:fields;
        if(open.Length==1 && said!=JobKind.Number && Done(steps.Select((s,k)=>k==open[0]?s with{Words=what}:s)) is {Job:{} maybe})return new(maybe,Ask:"Nothing in “"+job.Name+"” looks like that. Should I put “"+what+"” in "+JobRules.Field(steps[open[0]])+"?");
        return new(null);
    }
}

// "Step 3 should press Export", "remove step 2 from my order job", "let me show you step 4 again".
internal enum JobMend{Press,Type,AskMe,Turn,Mine,Remove,Show}
// Step: from 1. 0: the one where the job waits now. -1: the last one. Job: "" for the job that was just used.
internal sealed record JobFix(JobMend How,int Step,string Text="",string Job="");
internal static class JobFixes{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly string[] counts=["zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen","fourteen","fifteen","sixteen","seventeen","eighteen","nineteen","twenty"];
    static readonly string[] orders=["zeroth","first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth"];
    static readonly string S=@"(?:step (?:number )?(?<n>\d{1,2}|"+string.Join('|',counts.Skip(1))+")|the (?<o>"+string.Join('|',orders.Skip(1))+@"|last|final) step|(?<here>this|that) step)",
        J=@"(?:,? (?:of|in|from|for|on) (?:my |the )?(?<job>.+?) job)?",P=@"^(?:(?:in|for|of|on) (?:my |the )?(?<job>.+?) job,? )?",
        Must=@",? (?:(?:should|must|has to|needs to|is to|ought to) )?(?:now |always |really |rather )?",End=@"(?: (?:instead|now|from now on))*$";
    static readonly Regex lead=new(@"^(?:(?:please|okay|ok|no|actually|so|now|then|and|godview|(?:can|could|would|will) you|i want you to|go ahead and)[, ]+)+",Options);
    static Regex Of(string rest)=>new(P+rest,Options);
    static readonly (JobMend How,Regex Says)[] says=[
        (JobMend.Remove,Of("(?:remove|delete|drop|take out|leave out|get rid of) "+S+J+End)),
        (JobMend.Show,Of("(?:let me (?:show(?: you)?|redo|teach you)|(?:i ?['’]?ll|i will) (?:show you|redo|teach you)|watch me (?:do|redo)|relearn|learn|record|redo) "+S+J+"(?: (?:again|once more|now))*$")),
        (JobMend.Mine,Of("(?:let me|(?:i ?['’]?ll|i will|i want to)) do "+S+J+"(?: myself)?"+End)),
        (JobMend.AskMe,Of(S+J+Must+"ask me(?: .*)?$")),
        (JobMend.AskMe,Of("(?:always )?ask me(?: (?:every|each) time)? (?:in|at|for|on) "+S+J+End)),
        (JobMend.Turn,Of(S+J+Must+"(?:turn|switch|set|be|leave)(?: it)? (?<v>on|off)"+End)),
        (JobMend.Press,Of(S+J+Must+"(?:press|click|choose|select|open|tap)(?: on)? (?<v>.+?)"+End)),
        (JobMend.Type,Of(S+J+Must+"(?:type|write|fill in|put in|enter|say)(?: in)? (?<v>.+?)"+End)),
        (JobMend.Turn,Of("(?:change|make|set|fix) "+S+J+" (?:to |so (?:that )?it )?(?:turn(?:s)?(?: it)? )?(?<v>on|off)"+End)),
        (JobMend.Press,Of("(?:change|make|set|fix) "+S+J+" (?:to |so (?:that )?it )?(?:press(?:es)?|clicks?|chooses?|selects?|opens?|taps?)(?: on)? (?<v>.+?)"+End)),
        (JobMend.Type,Of("(?:change|make|set|fix) "+S+J+" (?:to |so (?:that )?it )?(?:types?|writes?|says?|fills? in|puts? in|enters?)(?: in)? (?<v>.+?)"+End))];
    // Only while a job waits at a step that it couldn't do.
    static readonly Regex called=new(@"^(?:it|that|this|(?:the|that|this) (?:button|link|field|tab|menu|one))(?:['’]?s| is| has been)? (?:now )?(?:called|named|renamed(?: to)?) (?:now )?(?<v>.+?)"+End,Options),other=new(@"^(?:press|click|choose|use) (?<v>.+?) instead$",Options);
    internal static bool Maybe(string text)=>text.Length<=250 && Regex.IsMatch(text,@"\b(?:step|called|named|renamed|instead)\b",Options);
    static string Clean(string v)=>v.Trim().Trim('"','“','”',' ').Trim();
    internal static JobFix? Read(string text,bool waits){
        string q=Regex.Replace(Regex.Replace(text.Trim(),@"\s+"," "),@"[.!]+$","");
        if(q.Length is 0 or >250 || q.EndsWith('?'))return null;
        q=lead.Replace(q,"");
        foreach(var (how,rule) in says){
            if(rule.Match(q) is not {Success:true} m)continue;
            int step=m.Groups["here"].Success?0:m.Groups["o"].Success?m.Groups["o"].Value.ToLowerInvariant() is "last" or "final"?-1:Array.IndexOf(orders,m.Groups["o"].Value.ToLowerInvariant()):
                int.TryParse(m.Groups["n"].Value,out int n)?n:Array.IndexOf(counts,m.Groups["n"].Value.ToLowerInvariant());
            string v=how is JobMend.Press or JobMend.Type or JobMend.Turn?Clean(m.Groups["v"].Value):"";
            // "Press the Export button" names the button "Export".
            if(how==JobMend.Press)v=Clean(Regex.Replace(v,@"^the (?<w>.+?) (?:button|link|tab|menu|option)$|^the button (?<w>.+)$","${w}",Options));
            return v.Length==0 && how is JobMend.Press or JobMend.Type || step==0 && !m.Groups["here"].Success?null:new(how,step,v,m.Groups["job"].Value.Trim());
        }
        if(!waits)return null;
        foreach(var rule in new[]{called,other})if(rule.Match(q) is {Success:true} m && Clean(m.Groups["v"].Value) is {Length:>0} v)return new(JobMend.Press,0,v);
        return null;
    }
    // The step after the change, or why it can't be. At counts from 0.
    internal static (ShownStep? Step,string Why) Mend(ShownJob job,int at,JobFix fix){
        var s=job.Steps[at];
        string step="Step "+(at+1),again=" Say “let me show you step "+(at+1)+"” and do it once.";
        switch(fix.How){
            case JobMend.Mine:return s.Do==JobDo.Yours?(null,step+" is yours already."):Uses(job,at)?(null,Needed(job,at)):(new(JobDo.Yours,s.App,s.AppName,Name:JobRules.Say(s with{Words=null}) is var said?char.ToLowerInvariant(said[0])+said[1..]:""),"");
            case JobMend.AskMe:return s.Do!=JobDo.Fill?(null,step+" doesn’t type anything."):s.Words==null?(null,step+" asks you already."):(s with{Words=null},"");
            case JobMend.Type:
                if(s.Do!=JobDo.Fill)return (null,step+" doesn’t type anything. It is: "+JobRules.Say(s)+"."+again);
                if(!JobRules.Typeable(fix.Text))return (null,"I can type one line of up to "+JobRules.MaxWords+" characters.");
                return JobRules.PrivateText(fix.Text)?(null,"That looks like a password, code or payment detail. I don’t save those."):(s with{Words=fix.Text},"");
            case JobMend.Turn:return s.Do!=JobDo.Set?(null,step+" doesn’t turn anything on or off."):s.On==(fix.Text.ToLowerInvariant()=="on")?(null,step+" does that already."):(s with{On=!s.On},"");
            case JobMend.Press:
                if(fix.Text.Length>120)return (null,"That name is too long.");
                if(JobRules.PrivateName(fix.Text))return (null,"I leave that to you. Say “I’ll do step "+(at+1)+" myself”.");
                if(JobRules.Pays(fix.Text))return (null,"I never pay. Say “I’ll do step "+(at+1)+" myself”.");
                if(s.Do is not (JobDo.Press or JobDo.Open or JobDo.Set or JobDo.Fill) || s.Do==JobDo.Fill && fix.Step!=0)return (null,step+" doesn’t press anything. It is: "+JobRules.Say(s)+"."+again);
                return JobRules.Exact(s.Name)==JobRules.Exact(fix.Text)?(null,step+" does that already."):(s with{Name=fix.Text,Id="",Starts=false},"");
            default:return (null,"");
        }
    }
    // A later step can use the words of this one.
    internal static bool Uses(ShownJob job,int at)=>job.Steps[at].Slot is {Length:>0} slot && job.Steps.Where((_,i)=>i!=at).Any(s=>s.Name.Contains("{"+slot+"}",StringComparison.Ordinal) || s.File?.New.Contains("{"+slot+"}",StringComparison.Ordinal)==true);
    internal static string Needed(ShownJob job,int at){
        string slot="{"+job.Steps[at].Slot+"}";
        int by=job.Steps.FindIndex(s=>s.Name.Contains(slot,StringComparison.Ordinal) || s.File?.New.Contains(slot,StringComparison.Ordinal)==true);
        return "Step "+(by+1)+" needs the words of step "+(at+1)+", so I left it.";
    }
    // What was shown takes the place of one step. Why says when it can't.
    internal static (ShownJob? Job,int Count,string Why) Swap(ShownJob job,int at,IReadOnlyList<ShownStep> shown){
        var old=job.Steps[at];var list=shown.ToList();
        // Being on the page and ending in the app are how it was shown, not what was shown.
        if(old.Do!=JobDo.Go)while(list.Count>1 && list[0].Do==JobDo.Go)list.RemoveAt(0);
        if(old.Do!=JobDo.Show)while(list.Count>1 && list[^1].Do==JobDo.Show)list.RemoveAt(list.Count-1);
        if(list.Count==0 || list.All(s=>s.Do==JobDo.Yours))return (null,0,"I didn’t see a step that I could repeat, so “"+job.Name+"” stays as it was.");
        if(job.Steps.Count-1+list.Count>JobRules.MaxSteps)return (null,0,"That makes the job too long, so it stays as it was.");
        var taken=job.Steps.Where((_,i)=>i!=at).Select(s=>s.Slot).Where(n=>n.Length>0).ToHashSet(StringComparer.Ordinal);
        foreach(string slot in list.Select(s=>s.Slot).Where(n=>n.Length>0).Distinct().ToArray()){
            if(!taken.Contains(slot))continue;
            string fresh=slot;for(int i=2;!taken.Add(fresh);i++)fresh=(slot.Length>20?slot[..20]:slot)+"_"+i;
            list=list.Select(s=>s with{Slot=s.Slot==slot?fresh:s.Slot,Name=s.Name.Replace("{"+slot+"}","{"+fresh+"}"),File=s.File==null?null:s.File with{New=s.File.New.Replace("{"+slot+"}","{"+fresh+"}")}}).ToList();
        }
        if(Uses(job,at)){
            var fills=Enumerable.Range(0,list.Count).Where(i=>list[i].Do==JobDo.Fill).ToArray();
            if(fills.Length!=1 || list[fills[0]].Slot.Length>0)return (null,0,Needed(job,at));
            list[fills[0]]=list[fills[0]] with{Slot=old.Slot};
        }
        var next=job with{Steps=[..job.Steps.Take(at),..list,..job.Steps.Skip(at+1)]};
        if(JobSlots.Files(next).Length>1)return (null,0,"That step used another file than the rest of the job, so “"+job.Name+"” stays as it was.");
        return JobRules.Valid(next)?(next,list.Count,""):(null,0,"I can’t save that step, so “"+job.Name+"” stays as it was.");
    }
}
