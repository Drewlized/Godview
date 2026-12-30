using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum MailVerb{Write,Reply,Forward,Send,Find,Count,Open,Read,MarkRead,MarkUnread,Flag,Unflag,Move,Archive,Delete,Agenda,Next,Make,Drop,Invite}
/// <summary>Which messages in the Inbox. Until is not included.</summary>
internal sealed record MailQuery(string From="",string About="",bool Unread=false,bool Files=false,string Day="",DateTime? Since=null,DateTime? Until=null)
{
    internal bool Any=>From!="" || About!="" || Unread || Files || Day!="";
    /// <summary>The filter in Outlook's own language. Nothing in the person's words can end the quotes or act as a wildcard.</summary>
    internal string Filter()
    {
        const string p="urn:schemas:httpmail:";
        static string Safe(string s)=>Regex.Replace(s,"[%_\"\\p{C}]"," ").Trim().Replace("'","''");
        var parts=new List<string>();
        if(Unread)parts.Add($"\"{p}read\" = 0");
        if(From!="")parts.Add($"(\"{p}fromname\" LIKE '%{Safe(From)}%' OR \"{p}fromemail\" LIKE '%{Safe(From)}%')");
        if(About!="")parts.Add($"\"{p}subject\" LIKE '%{Safe(About)}%'");
        if(Files)parts.Add($"\"{p}hasattachment\" = 1");
        // Dates would need UTC and the format of this PC. Outlook's own words for days need neither.
        if(Day!="")parts.Add($"%{(Day=="this week"?"last7days":Day)}(\"{p}datereceived\")%");
        return parts.Count==0?"":"@SQL="+string.Join(" AND ",parts);
    }
    internal bool Holds(DateTime received)=>!(received<Since) && !(received>=Until);
}
internal sealed record MailJob(MailVerb Verb):OfficeJob
{
    internal override FrontApp App=>FrontApp.Outlook;
    internal override bool OnlyReads=>Verb is MailVerb.Find or MailVerb.Count or MailVerb.Read or MailVerb.Agenda or MailVerb.Next;
    internal override bool EndsInText=>Verb is MailVerb.Write or MailVerb.Reply or MailVerb.Forward;
    internal string[] To{get;init;}=[];
    internal string[] Cc{get;init;}=[];
    internal string[] Bcc{get;init;}=[];
    internal string Subject{get;init;}="";
    /// <summary>The person's own words, or the name of a folder or an appointment.</summary>
    internal string Text{get;init;}="";
    internal bool All{get;init;}
    /// <summary>"And send it" was said. It only leads to the question, like any draft.</summary>
    internal bool Wants{get;init;}
    /// <summary>"But don't send it", so there is no question about sending.</summary>
    internal bool Keep{get;init;}
    internal MailQuery? Query{get;init;}
    internal int At{get;init;}
    internal MailWhen When{get;init;}=new();
    internal DateTime From{get;init;}
    internal DateTime Until{get;init;}
    internal string Said{get;init;}="";
}
/// <summary>Reads requests about Outlook. Pure code: it looks at nothing and changes nothing.</summary>
internal static class MailRequest
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Singleline;
    static Match M(string s,string pattern)=>Regex.Match(s,pattern,Options);
    static bool Is(string s,string pattern)=>Regex.IsMatch(s,pattern,Options);
    const string Mail=@"(?:e-?mail|message|mail)",In=@"(?<named> (?:in|with|using|from) (?:my )?(?:microsoft |classic )?outlook)?";
    const string This=@"(?:(?:this|that|the)(?: (?:open|opened|selected|current|highlighted))? "+Mail+")",It="(?:it|this|that|"+This+")";
    // Where the person's own words begin. A bare "that" is only safe after a name.
    const string Strong=@"(?:(?:and )?saying(?: that)?|that says|which says|that reads|(?:and |to )say(?: that)?|(?:and )?(?:tell|telling) (?:him|her|them)(?: that)?|with the (?:text|message|words|body)|: ?)";
    static readonly string Text=$@"(?:(?:,? )?{Strong}[:,]? ?(?<text>\S.*))?$";
    const string Copies=@"(?:,? (?:and )?(?:cc|with cc to|copying|(?:with )?a copy to)[: ] ?(?<cc>.{1,120}?))?(?:,? (?:and )?(?:bcc|with bcc to|blind copy)[: ] ?(?<bcc>.{1,120}?))?";
    const string Subject=@"(?:about|regarding|with (?:the )?subject(?: line)?|subject(?: line)?|titled|with the title)[:,]? (?<subject>.{1,150}?)";

    internal static MailJob? Read(string cmd,FrontApp front,DateTime now)
    {
        string raw=cmd.Trim();
        if(raw.Length is 0 or >4000)return null;
        raw=Regex.Replace(raw,@"^(?:(?:please|just|go ahead and|(?:can|could|would|will) you(?: please)?|i (?:want|need) (?:you )?to|i would like (?:you )?to|i['’]d like (?:you )?to),? )+","",Options);
        string lead=Regex.Replace(raw,@"^(?:in|on|using|with|from) (?:my |the )?(?:microsoft |classic )?outlook,? ","",Options);
        bool named=lead!=raw,here=front==FrontApp.Outlook;
        if(Draft(lead,ref named) is {} draft)return here || named?draft:null;

        string q=Regex.Replace(lead,@"\s+"," ").TrimEnd('!','?','.',' ');
        q=Regex.Replace(q,@",? (?:please|for me|thanks|thank you)$","",Options);
        if(q.Length is 0 or >300)return null;
        string body=Regex.Replace(q,@" (?:in|on|from|with|using) (?:my )?(?:microsoft |classic )?outlook$","",Options);
        body=Regex.Replace(body,@"\b(?:microsoft |classic )?outlook (?=(?:e-?mails?|messages?|inbox|calendar|appointments?|events?|meetings?)\b)","",Options);
        named|=body!=q;
        if(!here && !named)return null;
        if(Is(body,@"\b(?:unless|until|whenever|don['’]?t|do not|never|instead|every|each|(?:bi-?)?weekly|daily|monthly|yearly|repeat(?:ing|s)?|recurring|permanently|forever|if|later)\b|\bin (?:an?|\d+|a few|\w+) (?:seconds?|minutes?|hours?)\b|\band then\b") &&
            !Is(body,@"^(?:make|create|add|set up|schedule|book).*\buntil\b"))return null;
        // "Send it" is about what is in front, so another window in front rules it out.
        if(Is(body,@"^(?:(?:okay|ok|yes),? )?send (?:it|this|that|(?:this|that|the|my) (?:"+Mail+@"|draft|reply))(?: now| off)?$"))return here?new(MailVerb.Send):null;
        return One(body)??Search(body,now)??Calendar(body,now);
    }
    static string Clean(string s)=>Regex.Replace(s.Trim().Trim('"','“','”').Trim(),@"\s+"," ");
    /// <summary>Names or addresses, or null when these are other words. Only Outlook decides who is meant.</summary>
    static string[]? People(string s,bool sure)
    {
        var all=Regex.Split(s.Trim(),@"\s*[,;]\s*(?:and\s+)?|\s+and\s+|\s*&\s*",Options).Select(p=>Regex.Replace(Clean(p),"^the ","",Options)).ToArray();
        foreach(string p in all){
            if(Is(p,@"^[^\s@<>""',;()]+@[^\s@<>""',;()]+\.[^\s@<>""',;().]+$"))continue;
            if(p.Length is 0 or >60 || p.Split(' ').Length>4 || !Is(p,@"^\p{L}[\p{L}\p{M}\p{N}'’. -]*$"))return null;
            if(Is(p,@"\b(?:is|are|was|were|be|been|has|have|had|do|does|did|can|could|should|would|will|to|of|from|for|in|on|at|my|your|his|her|hers|him|their|our|this|that|these|those|it|its|the|them|me|myself|you|us|everyone|everybody|someone|all|please|not|don['’]?t|if|when|how|what|why|who|where|with|about|or|but|so|as|than|address|addresses|accounts?|settings?|inbox|folders?|drafts?|back|again|tomorrow|today|tonight|yesterday|later|now|soon|never|a|an|"+Mail+@"|(?:mon|tues|wednes|thurs|fri|satur|sun)day)\b"))return null;
            if(!sure && !p.Split(' ').All(w=>char.IsUpper(w[0]) || w is "van" or "de" or "der" or "den" or "von" or "da" or "di" or "la" or "le"))return null;
        }
        return all;
    }
    static MailJob? Draft(string q,ref bool named)
    {
        bool wants=false,keep=false;
        string cut=Regex.Replace(q,@"[,.]?\s+(?:and|but)?,?\s*(?:please )?(?:don['’]?t|do not) send (?:it|that|this)(?: yet| now| off)?[.!]*$","",Options);
        if(cut!=q){keep=true;q=cut;}
        else{cut=Regex.Replace(q,@"[,.]?\s+(?:and|then|and then),? (?:please )?send (?:it|that|this)(?: off| now| right away| for me| please)*[.!]*$","",Options);wants=cut!=q;q=cut;}
        // Outlook after the text could be part of it, unless quotes end the text.
        var end=M(q,@"(?<=[""”]) (?:in|with|using) (?:my )?outlook[.!]?$");
        if(end.Success){q=q[..end.Index];named=true;}
        var job=Reply(q,ref named)??Forward(q,ref named)??Write(q,ref named);
        return job==null?null:job with{Wants=wants,Keep=keep};
    }
    static string Words(Match m){string s=m.Groups["text"].Value.Trim();return Is(s,"^[\"“][^\"“”]*[\"”][.!]?$")?s.TrimEnd('.','!')[1..^1].Trim():s;}
    static bool Copied(Match m,out string[] cc,out string[] bcc)
    {
        cc=[];bcc=[];
        if(m.Groups["cc"].Success){if(People(m.Groups["cc"].Value,true) is not {} c)return false;cc=c;}
        if(m.Groups["bcc"].Success){if(People(m.Groups["bcc"].Value,true) is not {} b)return false;bcc=b;}
        return true;
    }
    static MailJob? Reply(string q,ref bool named)
    {
        var m=M(q,@"^(?:(?:write|draft|send|make|create|start) (?:a |an )?(?:reply|response|answer)|reply|respond|(?<answer>answer))(?:(?<all>(?:[ -]| to )(?:all|everyone|everybody))| to (?<who>.{1,60}?)| (?<bare>"+This+"))?"+In+@"(?:(?:,? )?(?:"+Strong+@"|that|with(?= [""“]))[:,]? ?(?<text>\S.*))?[.!]?$");
        if(!m.Success)return null;
        string who=m.Groups["who"].Value;
        bool plain=!m.Groups["who"].Success || Is(who,"^(?:him|her|them|the sender|"+It+")$");
        if(m.Groups["answer"].Success && !m.Groups["who"].Success && !m.Groups["bare"].Success)return null;
        string[] from=[];
        if(!plain){if(People(Regex.Replace(who,"['’]s "+Mail+"$","",Options),true) is not {Length:1} one)return null;from=one;}
        named|=m.Groups["named"].Success;
        return new(MailVerb.Reply){All=m.Groups["all"].Success,To=from,Text=Words(m)};
    }
    static MailJob? Forward(string q,ref bool named)
    {
        var m=M(q,@"^(?:forward "+It+"|send "+This+")"+In+" to (?<to>.{1,200}?)"+In+Copies+Text);
        if(!m.Success || People(m.Groups["to"].Value.TrimEnd('.','!'),true) is not {} to || !Copied(m,out var cc,out var bcc))return null;
        named|=m.Groups["named"].Success;
        return new(MailVerb.Forward){To=to,Cc=cc,Bcc=bcc,Text=Words(m)};
    }
    static MailJob? Write(string q,ref bool named)
    {
        // "Open mail" opens a program, so only "open a new email" is a new message.
        const string start=@"^(?:(?:write|compose|draft|start|create|make|prepare|begin|send)(?: me)? (?:an? |(?=new |"+Mail+@" to ))|open (?:an? )?(?=new ))(?:(?:new|quick|short|blank|empty) )*(?<o>outlook )?(?:draft )?"+Mail+"(?: draft)?(?<o> in outlook)?";
        string after=$"(?:,? {Subject})?"+In+Text;
        string tail=" to (?<to>.{1,200}?)"+In+Copies+after;
        var m=M(q,start+tail);bool sure=m.Success;
        if(!m.Success)sure=(m=M(q,start+$" {Subject} to (?<to>.{{1,200}}?)"+In+Copies+Text)).Success;
        // "Email Dana that I'm late" and "send Dana an email about dinner".
        if(!m.Success || People(m.Groups["to"].Value,true)==null){
            var n=M(q,@"^(?:send|write) (?<to>.{1,100}?) (?:an? )(?:(?:new|quick|short) )*(?<o>outlook )?"+Mail+In+Copies+after);
            if(!n.Success || People(n.Groups["to"].Value,true)==null){n=M(q,"^(?:e-?mail|mail|message|write to) (?<to>.{1,200}?)"+In+Copies+after);sure=n.Groups["text"].Success || n.Groups["subject"].Success;}
            if(!n.Success || People(n.Groups["to"].Value.TrimEnd('.','!'),sure)==null){n=M(q,@"^(?:e-?mail|mail|message|write to) (?<to>.{1,200}?)"+In+Copies+@",? that (?<text>\S.*)$");sure=false;}
            if(n.Success)m=n;
        }
        // An empty message, or one that has no address yet.
        if(!m.Success){m=M(q,start+after);if(!m.Success || Is(q,"^send"))return null;}
        string[] to=[];
        if(m.Groups["to"].Success){if(People(m.Groups["to"].Value.TrimEnd('.','!'),sure) is not {} people)return null;to=people;}
        if(!Copied(m,out var cc,out var bcc))return null;
        string subject=m.Groups["subject"].Value.Trim();
        if(!Is(subject,"^[\"“].*[\"”][.!]?$") && Is(subject,@"^(?:it|this|that|him|her|them)$"))return null;
        named|=m.Groups["named"].Success || m.Groups["o"].Success;
        return new(MailVerb.Write){To=to,Cc=cc,Bcc=bcc,Subject=Clean(subject.TrimEnd('.','!')),Text=Words(m)};
    }

    static readonly string[] Order=["first","second","third","fourth","fifth","sixth"],Counted=["one","two","three","four","five","six"];
    static MailJob? One(string q)
    {
        if(Is(q,@"^(?:read|read out|read me)(?: out)? "+This+@"(?: (?:to me|out loud|aloud|out))*$|^what does "+This+@" say$|^(?:who (?:is|sent|wrote)|who['’]s|what is|what['’]s) "+This+@"(?: (?:from|about))?$"))return new(MailVerb.Read);
        if(Is(q,"^open "+This+"$"))return new(MailVerb.Open);
        var m=M(q,@"^(?:open|show|show me|read)(?: me)? (?:(?:the )?(?<n>first|second|third|fourth|fifth|sixth|\d(?:st|nd|rd|th)) (?:one|"+Mail+@"|result)|(?:"+Mail+@" )?(?:number )?(?<n>[1-6]|one|two|three|four|five|six))$");
        if(m.Success){
            string n=m.Groups["n"].Value.ToLowerInvariant();
            int at=char.IsDigit(n[0])?n[0]-'0':Math.Max(Array.IndexOf(Order,n),Array.IndexOf(Counted,n))+1;
            return at is >0 and <7?new(Is(q,"^read")?MailVerb.Read:MailVerb.Open){At=at}:null;
        }
        m=M(q,@"^mark (?:(?:"+It+") )?(?:as )?(?<un>un)?read$");
        if(m.Success)return new(m.Groups["un"].Success?MailVerb.MarkUnread:MailVerb.MarkRead);
        if(Is(q,"^flag "+It+"$|^(?:mark|put|set|add) (?:a |the )?flag on "+It+"$"))return new(MailVerb.Flag);
        if(Is(q,"^unflag "+It+"$|^(?:remove|clear|take) (?:the |a )?flag (?:from|on|off|of) "+It+"$"))return new(MailVerb.Unflag);
        if(Is(q,"^archive "+It+"$|^(?:move|put) "+This+" (?:to|in|into) (?:the |my )?archive(?: folder)?$"))return new(MailVerb.Archive);
        // "Move it to the trash" is deleting, with its question.
        const string bin="(?:deleted items|trash|bin|recycle bin|garbage)";
        if(Is(q,"^(?:delete|trash|remove) "+It+"$|^(?:move|put|throw) "+It+" (?:to|in|into) (?:the |my )?"+bin+"(?: folder)?$"))return new(MailVerb.Delete);
        // "Move it to the left" is about the window, so this needs the word message or folder.
        m=M(q,"^(?:move|put|file) (?:"+This+"(?: (?:to|into|in|under)) (?:the |my )?(?:folder (?:called |named )?)?(?<f>.{1,60}?)(?: folder)?|"+It+" (?:to|into|in|under) (?:the |my )?(?:folder (?:called |named )?(?<f>.{1,60})|(?<f>.{1,60}?) folder))$");
        if(!m.Success)return null;
        string folder=Clean(m.Groups["f"].Value);
        return folder=="" || Is(folder,@"^(?:(?:the )?(?:left|right|top|bottom|other|next|front|back|center|middle)\b.*|.*\b(?:screen|monitor|window|display|desktop|documents|downloads)|a(?:n|nother)?(?: .*)?|new|next|this|that|it)$")?null:new(MailVerb.Move){Text=folder};
    }

    static MailJob? Search(string q,DateTime now)
    {
        string s=Regex.Replace(q,@"^(?:is|are) there (?:any )?|^(?:do|did) i (?:have|get)(?: any)? |^have i got(?: any)? ","find ",Options);
        var m=M(s,@"^(?:(?<count>how many|count)|(?<one>open|read)(?= (?:the|my) )|find|show(?: me)?|search(?: for)?|look for|list|get(?: me)?|check(?: for)?|what|which|any)(?<mid>(?: (?:all|the|my|any|an?|me|new|unread|unopened|recent|last|latest|newest|most recent|of))*) (?<noun>e-?mails?|messages?|mail)(?<rest>(?: .*)?)$");
        if(!m.Success)return null;
        string mid=m.Groups["mid"].Value,rest=m.Groups["rest"].Value,from="",about="",day="";
        bool unread=Is(mid,"unread|unopened") || Is(mid,@"\bnew\b"),files=false,latest=Is(mid,"last|latest|newest|most recent") && !m.Groups["noun"].Value.EndsWith('s');
        if(m.Groups["one"].Success && !latest)return null;
        const string next=@"(?=$| (?:from|by|about|regarding|with|today|yesterday|this week|that|which|in (?:my|the) inbox|i (?:got|have|received)|do i|did i|are there|is there|have i|received|arrived)\b)";
        while(rest!=""){
            var t=M(rest,@"^ (?:(?:from |that (?:came|arrived) (?:in )?|received |arrived |i (?:got|received) )?(?<day>today|yesterday|this week)|(?:(?:sent )?(?:from|by)) (?<from>\S.{0,60}?)"+next+
                @"|(?:about|regarding|mentioning|with (?:the )?subject|with the title|called) (?<about>\S.{0,80}?)"+next+@"|(?:with|that have|which have) (?:an |any )?(?<files>attachments?|(?:attached )?files?(?: attached)?)|(?:that|which) (?:are|is) (?<unread>unread|new)|in (?:my|the) inbox|do i have|did i (?:get|receive)|have i got|i (?:have|got|received)|are there|is there)(?= |$)");
            if(!t.Success)return null;
            if(t.Groups["day"].Success){if(day!="")return null;day=t.Groups["day"].Value.ToLowerInvariant();}
            if(t.Groups["from"].Success){if(from!="" || People(t.Groups["from"].Value,true) is not {Length:1} who)return null;from=who[0];}
            if(t.Groups["about"].Success){if(about!="")return null;about=Clean(t.Groups["about"].Value);if(about is "" or "it" or "this" or "that")return null;}
            files|=t.Groups["files"].Success;unread|=t.Groups["unread"].Success;rest=rest[t.Length..];
        }
        var today=now.Date;int back=((int)today.DayOfWeek-(int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek+7)%7;
        var query=new MailQuery(from,about,unread,files,day,day switch{"today"=>today,"yesterday"=>today.AddDays(-1),"this week"=>today.AddDays(-back),_=>null},day=="yesterday"?today:day==""?null:today.AddDays(1));
        if(m.Groups["count"].Success)return query.Any?new(MailVerb.Count){Query=query}:null;
        if(latest)return new(m.Groups["one"].Value.ToLowerInvariant() is "read"?MailVerb.Read:m.Groups["one"].Success?MailVerb.Open:MailVerb.Find){Query=query,At=-1};
        return query.Any?new(MailVerb.Find){Query=query}:null;
    }

    static MailJob? Calendar(string q,DateTime now)
    {
        const string thing="(?:appointment|event|meeting|calendar entry|calendar item)";
        if(Is(q,@"^(?:invite|send (?:a |an |the )?(?:meeting |calendar )?(?:invitation|invite)|(?:make|create|send|schedule|set up) (?:a |an )?(?:meeting (?:request|invitation|invite)|calendar invite|invitation))\b"))
            return Is(q,"meeting|calendar|appointment|event|invitation")?new(MailVerb.Invite):null;
        if(Is(q,$@"^(?:what['’]s|what is|when['’]s|when is|tell me|show me|what are the details of) my next {thing}$|^what do i have next$|^(?:what['’]s|what is) next (?:on|in) (?:my |the )?calendar$"))return new(MailVerb.Next);
        var m=M(q,$@"^(?:what['’]s|what is|show me what['’]s|tell me what['’]s) (?:on|in|planned)(?: (?:my |the )?(?:calendar|schedule|agenda))?(?: (?:for|on))? (?<day>{MailTime.DayWords})$");
        if(!m.Success)m=M(q,$@"^what do i have(?: (?:on|planned|scheduled|for|on my calendar|on my calendar for))? (?<day>{MailTime.DayWords})$");
        if(!m.Success)m=M(q,$@"^(?:do i have (?:any |an? )?|what |which |show(?: me)? (?:my |the )?|list (?:my |the )?|are there any |any |how many )(?:{thing}s?|anything on my calendar)(?: (?:do i have|are there|have i got))?(?: (?:for|on))? (?<day>{MailTime.DayWords})$");
        if(!m.Success)m=M(q,@"^(?:what['’]s|what is|show me|read(?: me)?|check|open) (?:on )?my (?:calendar|schedule|agenda)(?: (?:for|on))?(?: (?<day>"+MailTime.DayWords+"))?$");
        if(m.Success && !Is(q,"^open")){
            string said=m.Groups["day"].Success?m.Groups["day"].Value:"today";
            return MailTime.Day(said,now) is {} day?new(MailVerb.Agenda){From=day,Until=day.AddDays(1),Said=said}:null;
        }
        m=M(q,$@"^(?:delete|remove|cancel) (?:my |the |this |that )(?:(?<t>.{{1,60}}?) )?{thing}(?<rest>(?: .*)?)$");
        if(m.Success){
            string rest=m.Groups["rest"].Value.Trim();var when=MailTime.Take(ref rest,now);
            if(when.Unclear!="" || m.Groups["t"].Success && rest!="")return null;
            string t=m.Groups["t"].Success?m.Groups["t"].Value:Regex.Replace(rest,"^(?:called|named|titled|with|about|for) ","",Options);
            if(!m.Groups["t"].Success && rest!="" && t==rest || t=="" && (when.Day!=null || when.At!=null))return null;
            return new(MailVerb.Drop){Text=Is(t,"^(?:open|selected|current|highlighted)$")?"":Clean(t),When=when};
        }
        m=M(q,$@"^(?:make|create|add|set up|schedule|book|put|start)(?: me)? (?:an? )(?:new )?(?<kind>{thing})(?: (?:in|on|to) (?:my |the )?calendar)?(?<rest>(?: .*)?)$");
        string title;
        // "Add a dentist appointment tomorrow at 3"
        if(!m.Success && M(q,$@"^(?:make|create|add|set up|schedule|book)(?: me)? an? (?<t>.{{1,60}}? {thing})(?<rest>(?: .*)?)$") is {Success:true} brief && !Is(brief.Value,@"[""“]|\b(?:to|for|from|in|on|with|about|called|"+Mail+@") .*?"+thing)){
            m=brief;title=m.Groups["rest"].Value.Trim();var on=MailTime.Take(ref title,now);
            return title=="" && on!=new MailWhen()?new(MailVerb.Make){Text=Clean(m.Groups["t"].Value),When=on}:null;
        }
        if(m.Success)title=m.Groups["rest"].Value.Trim();
        else{
            m=M(q,@"^(?:put|add|schedule|enter) (?<t>.{1,120}?) (?:to|on|in|into) (?:my |the )?calendar(?<rest>(?: .*)?)$");
            if(!m.Success)return null;
            title=(m.Groups["t"].Value+m.Groups["rest"].Value).Trim();
            // What an email or the screen says has to be read first, and that is another route.
            if(Is(title,@"^(?:it|this|that|these|those|them)\b|\bfrom (?:this|that|the|my) |\b(?:"+Mail+@"|screen)\b"))return null;
            title=Regex.Replace(title,"^(?:the|my|an?) ","",Options);
        }
        // A name in quotes stays whole, whatever it says.
        var quoted=M(title,"[\"“](?<t>[^\"“”]{1,120})[\"”]");
        if(quoted.Success)title=title.Remove(quoted.Index,quoted.Length).Insert(quoted.Index,"\u0001");
        if(Is(title,@"\b(?:all[- ]day|invit\w+|attendees?)\b"))return Is(title,"invit|attend")?new(MailVerb.Invite):null;
        var at=MailTime.Take(ref title,now);
        string kind=m.Groups["kind"].Value.ToLowerInvariant() is var k && k is "meeting" or "appointment"?char.ToUpperInvariant(k[0])+k[1..]:"";
        bool loose=Is(title,"^(?:with|about) ");
        title=loose && kind!=""?kind+" "+title:Regex.Replace(title,"^(?:called|named|titled|with the (?:title|name)|for|about|to|:) ?","",Options);
        if(quoted.Success)title=title.Replace("\u0001",quoted.Groups["t"].Value);
        return new(MailVerb.Make){Text=Clean(title),When=at};
    }
}

/// <summary>When an appointment is, as far as the words say it. Minutes is 0 when no length was said.</summary>
internal sealed record MailWhen(DateTime? Day=null,TimeSpan? At=null,int Minutes=0,bool Sure=false,string Unclear="")
{
    internal DateTime? Start=>Day is {} d && At is {} t?d+t:null;
    /// <summary>The answer to a question fills in what was missing, and wins where both say something.</summary>
    internal MailWhen With(MailWhen more)=>new(more.Day??Day,more.At??At,more.Minutes>0?more.Minutes:Minutes,more.At!=null?more.Sure:Sure,more.Unclear);
}
/// <summary>Reads days, times and lengths for the calendar. Pure code.</summary>
internal static class MailTime
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly string[] Week=["sunday","monday","tuesday","wednesday","thursday","friday","saturday"];
    static readonly string[] Months=["january","february","march","april","may","june","july","august","september","october","november","december"];
    static readonly string Weekday=string.Join("|",Week),Month=string.Join("|",Months);
    internal static readonly string DayWords=@"(?:(?:the )?day after tomorrow|(?:today|tomorrow|this)(?: (?:morning|afternoon|evening|night))|today|tonight|tomorrow|(?:(?:this|next|coming) )?(?:"+Weekday+")|(?:the )?\\d{1,2}(?:st|nd|rd|th)?(?: of)? (?:"+Month+")(?:,? \\d{4})?|(?:"+Month+") (?:the )?\\d{1,2}(?:st|nd|rd|th)?(?:,? \\d{4})?)";
    const string Digits=@"(?:\d{1,3}|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|fifteen|twenty|thirty|forty(?:[- ]five)?|fifty|sixty|ninety)";
    const string Half=@"(?: ?(?:am|pm|a\.m\.?|p\.m\.?))";
    static string Clock(string tag)=>$@"(?<{tag}>noon|midday|midnight|(?:{Digits})(?::\d\d)?{Half}?(?: o['’]?clock)?)";
    static readonly string End=@"(?=$|[,.]| (?:for|on|until|till|to|and|this|today|tomorrow|tonight|called|named|titled|with|about|next|"+Weekday+"|"+Month+@")\b)";
    static readonly Regex DayPart=new(@"(?<=^| ),?(?:on |for )?(?<day>"+DayWords+@")(?=$|[,.]| )",Options|RegexOptions.RightToLeft);
    static readonly Regex Range=new(@"(?<=^| )(?:from |between )"+Clock("a")+@" (?:to|until|till|and|-) "+Clock("b")+End,Options);
    static readonly Regex Time=new(@"(?<=^| )(?:at "+Clock("a")+@"|(?<a>\d{1,2}(?::\d\d)?"+Half+@"|\d{1,2}:\d\d|noon))(?: (?:to|until|till) "+Clock("b")+")?"+End,Options);
    static readonly Regex Length=new(@"(?<=^| )(?:for |lasting )(?:about )?(?:(?<h>an|"+Digits+@")(?<half> and a half)? hours?(?<half> and a half)?|(?<h30>half an hour|a half hour)|(?<m>"+Digits+@") minutes?)(?=$|[,.]| )",Options);

    /// <summary>One day, or null. "Next Friday" can mean two days, so it is unclear.</summary>
    internal static DateTime? Day(string text,DateTime now)
    {
        string s=Regex.Replace(text.Trim().ToLowerInvariant(),"^(?:on|for|the) ","");
        var today=now.Date;
        if(Regex.IsMatch(s,"^(?:today|tonight|this )") && !Regex.IsMatch(s,"^this (?:"+Weekday+")"))return today;
        if(s=="day after tomorrow")return today.AddDays(2);
        if(s.StartsWith("tomorrow"))return today.AddDays(1);
        if(s.StartsWith("next "))return null;
        int week=Array.IndexOf(Week,s.Split(' ')[^1]);
        if(week>=0)return today.AddDays(((week-(int)today.DayOfWeek+6)%7)+1);
        var m=Regex.Match(s,@"(?<d>\d{1,2})(?:st|nd|rd|th)?(?!\d)");var month=Regex.Match(s,Month);var year=Regex.Match(s,@"\b\d{4}\b");
        if(!m.Success || !month.Success)return null;
        int d=int.Parse(m.Groups["d"].Value),mo=Array.IndexOf(Months,month.Value)+1,y=year.Success?int.Parse(year.Value):today.Year;
        // 29 February may be a year or more away.
        for(int i=0;i<(year.Success?1:9);i++,y++)
            if(y is >1900 and <2200 && d>0 && d<=DateTime.DaysInMonth(y,mo) && (year.Success || new DateTime(y,mo,d)>=today))return new(y,mo,d);
        return null;
    }
    /// <summary>"3", "3:30 pm" or "noon". Without am or pm, 1 to 6 is in the afternoon.</summary>
    static (TimeSpan At,bool Sure)? Hour(string s,bool late=false)
    {
        s=s.Trim().ToLowerInvariant().Replace(".","");
        if(s is "noon" or "midday")return (new(12,0,0),true);
        if(s=="midnight")return (TimeSpan.Zero,true);
        var m=Regex.Match(s,@"^(?<h>[a-z]+?|\d{1,2})(?::(?<m>\d\d))? ?(?<half>am|pm)?(?: o['’]?clock)?$");
        if(!m.Success || ExcelRequest.Number(m.Groups["h"].Value) is not int h)return null;
        int min=m.Groups["m"].Success?int.Parse(m.Groups["m"].Value):0;string half=m.Groups["half"].Value;
        if(min>59 || h>23 || half!="" && h is 0 or >12)return null;
        if(half!="")return (new(h%12+(half=="pm"?12:0),min,0),true);
        return (new(h is >0 and <7 || late && h<12?h+12:h,min,0),h>12 || h==0);
    }
    /// <summary>Takes day, time and length out of the words, and leaves the rest.</summary>
    internal static MailWhen Take(ref string words,DateTime now)
    {
        var when=new MailWhen();string rest=words,unclear="";bool late=false,early=false;
        string? Cut(Regex find,Action<Match> use){var m=find.Match(rest);if(!m.Success)return null;use(m);rest=(rest[..m.Index].TrimEnd()+" "+rest[(m.Index+m.Length)..].TrimStart()).Trim();return m.Value;}
        Cut(Length,m=>when=when with{Minutes=m.Groups["h30"].Success?30:m.Groups["m"].Success?ExcelRequest.Number(m.Groups["m"].Value)??0:
            60*(m.Groups["h"].Value.Equals("an",StringComparison.OrdinalIgnoreCase)?1:ExcelRequest.Number(m.Groups["h"].Value)??0)+(m.Groups["half"].Success?30:0)});
        Cut(DayPart,m=>{
            string day=m.Groups["day"].Value;late=Regex.IsMatch(day,"(?:afternoon|evening|night)$",Options);early=Regex.IsMatch(day,"morning$",Options);
            when=when with{Day=Day(day,now)};if(when.Day==null)unclear=day;
        });
        void At(Match m){
            string a=m.Groups["a"].Value,b=m.Groups["b"].Value;
            if(Hour(a,late) is not {} start)return;
            if(early && !start.Sure && start.At.Hours>12)start=(start.At-TimeSpan.FromHours(12),true);
            if(b!=""){
                if(Hour(b,late) is not {} end)return;
                // In "from 1 to 3 pm" and "from 9 to 11 am" the end says which half of the day is meant.
                if(!start.Sure && end.Sure && b!="noon"){
                    var other=start.At+TimeSpan.FromHours(start.At.Hours<12?12:-12);
                    if(other<end.At && (end.At-other<end.At-start.At || start.At>=end.At))start=(other,true);
                }
                var length=end.At-start.At;
                if(length<=TimeSpan.Zero && !end.Sure)length+=TimeSpan.FromHours(12);
                if(length<=TimeSpan.Zero){unclear=m.Value.Trim();return;}
                when=when with{Minutes=(int)length.TotalMinutes};
            }
            when=when with{At=start.At,Sure=start.Sure || late || early};
        }
        if(Cut(Range,At)==null)Cut(Time,At);
        // "Today at 8", said in the afternoon.
        if(when is {Sure:false,At:{Hours:<12} early2} && when.Day==now.Date && now.Date+early2<now)when=when with{At=early2+TimeSpan.FromHours(12)};
        words=Regex.Replace(rest,@"\s+"," ").Trim(' ',',');
        return when with{Unclear=unclear};
    }
}
