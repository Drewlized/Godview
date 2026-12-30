using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum CarryKind{Date,Time,Amount,Number,Email,Phone,Link,Text}
// One value to look for. Optional ones may be missing without a question.
internal sealed record Blank(CarryKind Kind,string Label="",bool Optional=false);

// What to read, in which window, and where it goes. It is made from the person's
// words alone, before any window is read, and can't be changed afterwards. No
// model takes part. A request it does not fully understand gives no plan.
internal sealed record CrossPlan
{
    internal string Source{get;private init;}="";
    internal string SourceDisplay{get;private init;}="";
    internal ImmutableArray<Blank> Blanks{get;private init;}=[];
    // Empty for a question. Only the later drafting patch uses a destination.
    internal string Destination{get;private init;}="";
    internal string DestinationDisplay{get;private init;}="";
    internal string Title{get;private init;}="";
    internal bool ReadsOnly=>Destination.Length==0;
    CrossPlan(){}
    public override string ToString()=>"plan with "+Blanks.Length+" blanks";

    // Other is a question about a named window that no plan covers.
    internal enum Kind{None,Plan,Secret,Other}
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static bool Is(string text,string pattern)=>Regex.IsMatch(text,pattern,Options);
    static readonly string Slot=string.Join("|","(?:due |start |end |departure |arrival |delivery )?(?:dates?|times?)","day","deadline","due date","total(?: amount| price| cost)?","amount(?: due)?","price","cost","balance",
        "e-?mail address","phone(?: number)?","telephone number","link","url","web address","number","code","password","passcode","pin","cvv","address","name","subject","room","location");
    static readonly Regex Named=new("^(?:(?:the|a|an|my|its|their|this|that) )?(?:(?<label>[\\p{L}\\p{N}'& -]{1,50}?) )??(?<slot>"+Slot+")$",Options);
    const string Display=@"(?: (?<place>(?:on|from) (?:the |my )?(?:(?:left|right|middle|center|top|bottom|main|primary|second|third|other|first) (?:screen|display|monitor)|(?:screen|display|monitor) (?:\d|one|two|three|four))))?";
    const string Secret=@"\b(?:passwords?|passcodes?|pins?(?! (?:badges?|boards?|cushions?|it|this|that)\b)|pin (?:code|number)|cvv|cvc|(?:security|verification|one-?time|login|log-?in|sign-?in|2fa|otp|authentication|auth|access|recovery|backup) (?:codes?|number)|(?:credit |debit |bank )?card number|social security(?: number)?|ssn)\b";

    internal static Kind Read(string request,out CrossPlan? plan){
        plan=null;
        string q=Regex.Replace(request.Trim().Replace('\u2019','\''),@"\s+"," ").TrimEnd('.','?','!',' ');
        q=Regex.Replace(q,@"^(?:(?:hey|ok|okay|please|now) |(?:can|could|would|will) you (?:please )?)+","",Options);
        q=Regex.Replace(q,@",? please$","",Options);
        if(q.Length is 0 or >300)return Kind.None;
        // Told not to, only talking about it, or a second job in the same request.
        if(Is(q,@"\b(?:don't|dont|do not|doesn't|never|without|instead of|except|unless|if)\b") || Is(q,@"^(?:how (?:do|can|would|should|to)|why|should|what (?:happens|would|if)|is it|are you able)\b") ||
           Is(q,@"(?:\b(?:and|then|also)\b|[,;]) (?:then |also )?(?:open|close|click|press|send|e-?mail (?:it|this|him|her|them)|forward|reply|share|post|publish|delete|remove|buy|pay|order|save|submit|book|invite|tell|call|go|switch|search|play|print|download|install|add|put|copy|paste|write|type|move)\b"))return Kind.None;

        var m=Regex.Match(q,@"^(?:what(?:'s| is| are|s)?|which|find|get|read|read me|tell me|show me|give me|look up) (?<slots>.+?)(?: (?:is|are))?(?: (?:written|shown|listed|given|mentioned))? (?:in|on|from|inside|at) (?<source>.+?)"+Display+"$",Options);
        for(;m.Success;m=Longer(q,m,"slots")){
            if(SourceOf(m.Groups["source"].Value) is not {} source)continue;
            var kind=Slots(m.Groups["slots"].Value,out var blanks);
            if(kind==Kind.Secret){plan=new(){Source=source,SourceDisplay=m.Groups["place"].Value};return kind;}
            if(kind==Kind.None)continue;
            plan=new(){Source=source,SourceDisplay=m.Groups["place"].Value,Blanks=blanks};
            return Kind.Plan;
        }
        m=Regex.Match(q,@"^(?:(?<when>when(?:'s| is| are| does| do))|(?<much>how much (?:is|are|does|do|was))|(?<day>what (?:date|day) (?:is|are|does|do))|(?<hour>what time (?:is|are|does|do))) (?<about>.+?)(?: (?:start|begin|due|happen|cost))?,? (?:in|on|from|according to) (?<source>.+?)"+Display+"$",Options);
        for(;m.Success;m=Longer(q,m,"about")){
            if(SourceOf(m.Groups["source"].Value) is not {} source)continue;
            string about=Clean(m.Groups["about"].Value);
            if(Is(about,Secret)){plan=new(){Source=source,SourceDisplay=m.Groups["place"].Value};return Kind.Secret;}
            if(Is(about,@"^(?:it|this|that|they|these|those)\b"))continue;
            plan=new(){Source=source,SourceDisplay=m.Groups["place"].Value,Blanks=m.Groups["much"].Success?[new(CarryKind.Amount,about)]:
                m.Groups["day"].Success?[new(CarryKind.Date,about)]:m.Groups["hour"].Success?[new(CarryKind.Time,about)]:[new(CarryKind.Date,about),new(CarryKind.Time,about,true)]};
            return Kind.Plan;
        }
        const string Verb=@"^(?:add|put|copy|enter|insert|type|write|move|bring|carry|paste) (?<what>.+?)";
        foreach(string form in new[]{Verb+@" (?:from|in) (?<source>.+?) (?:to|into|in|onto) (?<dest>.+?)"+Display+"$",Verb+@" (?:to|into|in|onto) (?<dest>.+?) from (?<source>.+?)$"})
            foreach(var fit in Splits(q,form)){
                var (from,fromPlace)=Place(fit.Groups["source"].Value);
                var (into,intoPlace)=Place(fit.Groups["dest"].Value);
                if(fit.Groups["place"].Success)intoPlace=fit.Groups["place"].Value;
                if(SourceOf(from) is not {} source || !WindowChoice.Names(into) || Is(into,@"\b(?:to|into|from|and)\b"))continue;
                string what=fit.Groups["what"].Value,title="";
                var kind=Slots(what,out var blanks);
                if(kind==Kind.Secret)return kind;
                if(kind==Kind.None){
                    // "The dentist appointment" into a calendar: the title is the
                    // person's own, and the window gives the date and time.
                    if(!Is(into,@"\bcalendar\b") || !Is(what,@"^(?:the|my|this|that|a|an) [\p{L}\p{N}'& -]{3,80}$") || Is(what,@"\b(?:and|or)\b|^(?:this|that) (?:one|text|page)$"))continue;
                    title=Clean(what);title=char.ToUpperInvariant(title[0])+title[1..];
                    blanks=[new(CarryKind.Date,Clean(what)),new(CarryKind.Time,Clean(what),true)];
                }
                plan=new(){Source=source,SourceDisplay=fromPlace,Blanks=blanks,Destination=Clean(into),DestinationDisplay=intoPlace,Title=title};
                return Kind.Plan;
            }
        m=Regex.Match(q,@"^(?:(?:what|who|whom|which|where|when|how many|how much|is there|are there|does|did)\b.*? (?:in|on|from|inside) |who (?:sent|wrote|made) )(?<source>(?:the|my) .+?)"+Display+"$",Options);
        // Only a kind of window, as in "the Outlook email". "What's new in Chrome" is no such question.
        if(m.Success && !Is(q,@"\b(?:should|could|can|would) (?:i|you|we)\b|\bnew in\b") && SourceOf(m.Groups["source"].Value) is {} named && Is(named,@"\b(?:e-?mail|message|inbox|calendar|document|spreadsheet|sheet|pdf|window|page)$")){
            plan=new(){Source=named,SourceDisplay=m.Groups["place"].Value};
            return Kind.Other;
        }
        return Kind.None;
    }
    // A short word such as "in" can appear twice. Try the later splits too.
    static Match Longer(string q,Match last,string first){
        string head=q[..last.Groups[first].Index];
        int next=last.Groups["source"].Index;
        var m=Regex.Match(q[next..],@"\b(?:in|on|from|inside|at|according to) (?<source>.+?)"+Display+"$",Options);
        if(!m.Success || m.Index==0)return Match.Empty;
        // Rebuild with the longer first part, so that its groups stay readable.
        return Regex.Match(q,"^(?<lead>"+Regex.Escape(head)+")(?<"+first+">"+Regex.Escape(q[last.Groups[first].Index..(next+m.Index)].TrimEnd())+@"),? (?:in|on|from|inside|at|according to) (?<source>.+?)"+Display+"$"+(first=="about"?(Is(head,"^how much")?"(?<much>)":Is(head,"^what (?:date|day)")?"(?<day>)":Is(head,"^what time")?"(?<hour>)":"(?<when>)"):""),Options);
    }
    static IEnumerable<Match> Splits(string q,string form){
        // Every place where the words could divide, shortest first part first.
        for(int least=1;least<q.Length;){
            var m=Regex.Match(q,form.Replace("(?<what>.+?)","(?<what>.{"+least+",}?)"),Options);
            if(!m.Success)yield break;
            yield return m;
            least=m.Groups["what"].Length+1;
        }
    }
    static (string Text,string Place) Place(string text){
        var m=Regex.Match(text,"^(?<text>.+?)"+Display+"$",Options);
        return m.Success?(m.Groups["text"].Value,m.Groups["place"].Value):(text,"");
    }
    // Only a window the person named. "In Spain" is not one.
    static string? SourceOf(string hint)=>hint.Length<=120 && (WindowChoice.Names(hint) || WindowChoice.PointsAtFront(hint)) && !Is(hint,@"\b(?:to|into|in|on|at|from|every|all|any)\b")?hint.Trim():null;
    static string Clean(string text)=>Regex.Replace(text.Trim(),@"^(?:the|my|a|an|this|that) ","",Options);
    static Kind Slots(string text,out ImmutableArray<Blank> blanks){
        blanks=[];
        // An airline or hotel calls its booking number a confirmation code.
        if(Is(Regex.Replace(text,@"\b(?:flight|airline|hotel|booking|reservation|order) confirmation codes?\b","",Options),Secret))return Kind.Secret;
        var found=new List<Blank>();
        string shared="";
        foreach(string part in Regex.Split(text,@"\s*,\s*(?:and\s+)?|\s+and\s+",Options)){
            var m=Named.Match(part.Trim());
            if(!m.Success)return Kind.None;
            string slot=m.Groups["slot"].Value.ToLowerInvariant(),label=m.Groups["label"].Value.Trim();
            if(slot=="code" && !Is(label,@"\b(?:postal|post|zip|area|country|product|item|discount|promo|coupon|booking|reservation|error|dress|tracking|bar|qr)$|\b(?:flight|airline|hotel|booking|reservation|order) confirmation$"))return Kind.Secret;
            CarryKind kind=slot switch{
                "total" or "total amount" or "total price" or "total cost" or "amount" or "amount due" or "price" or "cost" or "balance"=>CarryKind.Amount,
                "email address" or "e-mail address"=>CarryKind.Email,"phone" or "phone number" or "telephone number"=>CarryKind.Phone,
                "link" or "url" or "web address"=>CarryKind.Link,"number" or "code"=>CarryKind.Number,
                "address" or "name" or "subject" or "room" or "location"=>CarryKind.Text,
                _ when slot.Contains("time")=>CarryKind.Time,_=>CarryKind.Date};
            // Bank and identity numbers are treated like passwords.
            if(kind is CarryKind.Number or CarryKind.Text && SecretWords.Identity(label+" "+slot))return Kind.Secret;
            // Words that narrow it down, such as "invoice" or "due".
            string narrow=Regex.Match(slot,@"^(?:due|start|end|departure|arrival|delivery|total)\b|^(?:deadline|balance|address|name|subject|room|location)$").Value;
            label=(label+" "+narrow).Trim();
            if(label.Length==0)label=shared;else shared=label;
            found.Add(new(kind,label));
        }
        if(found.Count is 0 or >6 || found.Distinct().Count()!=found.Count)return Kind.None;
        blanks=[..found];
        return Kind.Plan;
    }
}
