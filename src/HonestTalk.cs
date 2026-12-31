using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The AI model only talks. It can't do anything while it answers, so "I'll turn that up for you" is never true there, and a
/// price, a travel time or a shop around the corner is made up. Those sentences are left out before anybody sees or hears them.
/// </summary>
internal static class HonestTalk
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled;
    internal const string NotDone="I can’t do that from here yet.";
    internal const string NotKnown="I don’t know that right now. Say “google that” and I’ll look it up.";
    internal const string NotTold="I don’t know that about you yet.";
    /// <summary>Why an answer was replaced as a whole. Only Changes is something a search can answer. The person's own life never is.</summary>
    internal enum Why{None,NotDone,Changes,OwnLife}
    internal const string NoCalendar="I can’t see your calendar from here.";
    const string Filler=@"(?:(?:sure(?: thing)?|okay|ok|of course|absolutely|certainly|got it|no problem|alright|all right|great|yes|happy to help|you got it|right away|consider it done|done)\b[,.! –—-]*)";
    const string Do=@"(?:turn|adjust|set|open|close|play|pause|launch|check|search|send|call|text|email|add|schedule|remind|book|order|buy|save|delete|remove|mute|unmute|change|lower|raise|increase|decrease|switch|pull (?:it |that |this )?up|move|update|dim|notify|look (?:that|it|this|up|for|into)|find (?!out)|get (?:that|it|this|those)|start (?!with|by|at|from)|stop|create|take care|do (?:that|it|this))";
    const string Doing=@"(?:turning|adjusting|setting|opening|closing|playing|pausing|launching|checking|searching|sending|calling|adding|scheduling|booking|ordering|saving|deleting|removing|muting|changing|lowering|raising|increasing|decreasing|switching|pulling|moving|updating|looking (?:that|it|this|up|for|into)|finding|starting|working on (?:it|that))";
    const string Did=@"(?:turned|adjusted|set|opened|closed|played|paused|launched|checked|searched|sent|called|added|scheduled|booked|ordered|saved|deleted|removed|muted|changed|lowered|raised|increased|decreased|switched|moved|updated|started|created)";
    static readonly Regex Promise=new($@"^{Filler}*(?:(?:I['’]ll|I will|I['’]m going to|I am going to|let me|allow me to)(?: (?:just|now|go ahead and|quickly|gladly|happily|also|then))* {Do}|(?:I['’]m|I am)(?: (?:just|now|already|currently))* {Doing})\b|\band (?:I['’]ll|I will) (?:\w+ )?{Do}\b",Options);
    static readonly Regex Claim=new($@"^{Filler}*(?:I['’]ve|I have|I)(?: (?:just|now|already))* {Did}\b",Options);
    static readonly Regex Waits=new(@"^(?:(?:please )?(?:just )?(?:say the word|let me know (?:when|if|once)|tell me when|one moment|just a (?:moment|second)|hold on|give me a (?:moment|second)|it (?:should|will) (?:only )?(?:be|take)|(?:is there )?anything else|what else))\b",Options);
    static readonly Regex OnlyFiller=new($"^{Filler}+$",Options);
    // Somebody else's words, or a text the person asked for, may say "I'll call you".
    static readonly Regex Writing=new(@"\b(?:write|draft|compose|poem|story|song about|lyrics|joke|script|translate|rephrase|reword|rewrite|pretend|role ?play|example|caption|speech|dialog(?:ue)?|what (?:should|could|can|do) i (?:say|write|text|answer|reply)|how (?:do|would|should) (?:you|i) (?:say|answer|reply))\b",Options);
    static readonly Regex Past=new(@"\b(?:did|have|has|was|were) (?:you|it|that|i)\b|\bwhat (?:did|have|was)\b",Options);
    const string Money=@"(?:dollars?|bucks|euros?|pounds?|pesos?|yen|yuan|rubles?|rupees?|francs?|won|krona|usd|eur|gbp)";
    static readonly Regex Changing=new($@"\b(?:exchange rate|{Money}\b.{{0,25}}\b(?:to|in|into|worth)\b.{{0,15}}\b{Money}|how many {Money}|(?:stock|share|gas|ticket|bitcoin) prices?|price of|prices? (?:for|at)|how much (?:does|do|is|are|would) .{{2,40}} (?:cost|right now|today)|how long .{{0,30}}\b(?:drive|walk|bus|train|flight|fly|bike|ride|get (?:to|from|there|home))\b|(?:nearest|closest|near me|nearby|around here)|(?:open|closed) (?:now|right now|today|tonight|tomorrow|until|on sundays?)|(?:when|what time) (?:does|do|is) .{{2,40}} (?:open|close|closing|leave|arrive)|weather|forecast|going to rain|traffic|who (?:won|is winning)|the score|flight status)\b",Options);
    static readonly Regex Calendar=new(@"\b(?:on|in|to|from) (?:my|the|our) (?:calendar|schedule|agenda)\b|\b(?:my|do i have (?:any|an?)) (?:appointments?|meetings?|plans)\b|\bwhat do i have (?:to do )?(?:on|today|tomorrow|this)\b",Options);
    // Whether somebody is on leave, has to meet someone or left the keys at work is known to nobody but them.
    static readonly Regex Own=new(@"\b(?:am i (?:on (?:leave|vacation|holiday|call|the list)|off (?:today|tomorrow|on|this|next)|free|busy|late|working|meeting|seeing|supposed to|scheduled|booked|invited)|(?:do|did) (?:i|we) (?:have|need) to (?:work|meet|see|call|visit|pay|text|pick|be|go to work|leave)\b|when (?:do|am|will) (?:i|we) (?:work(?:ing)?|start(?:ing)?|finish(?:ing)?|leav(?:e|ing)|fly(?:ing)?|go(?:ing)? back|get(?:ting)? paid|meet(?:ing)?|get off)\b|(?:when|what time|what day) (?:is|are|was|were|does|did) my (?!tax)|where (?:is|are|did i (?:put|leave|park)) (?:my )?(?:keys?|wallet|phone|bag|car|glasses|passport)|where did i\b|my (?:to[- ]?do|shopping|grocery|task|guest|packing) list)",Options);
    static readonly Regex OwnTold=new($@"^{Filler}*(?:(?:no|yes|well|so)[,. ]+)*(?:(?:I (?:don['’]t |do not |can )?see|you(?:['’]re| are| have| don['’]t have)|it(?:['’]s| is)(?: not)?|that(?:['’]s| is)(?: not)?|there(?:['’]s| is) nothing|nothing)\b.*\b(?:(?:on|in|from) your (?:to[- ]?do list|list|shopping list|calendar|schedule|agenda|inbox)\b(?!['’])|(?:nothing|anything|is|are) (?:else )?(?:scheduled|planned|booked))|you(?:['’]re| are) (?:not )?(?:on (?:leave|vacation|holiday)|scheduled|booked|off (?:today|tomorrow|until|on)|free (?:at|today|tomorrow|until|on))|nothing (?:is )?(?:scheduled|planned|booked))",Options);
    static readonly Regex OwnStart=new(@"^(?:(?:no|yes|well|so)[,. ]+)*(?:n(?:o(?:t(?:h(?:i(?:ng?)?)?)?)?)?|y(?:e?s?|ou?)?|you\b.*|you['’].*|nothing\b.*|it(?:['’]s| is).*|that(?:['’]s| is).*|there(?:['’]s| is).*|i(?: .*)?)$",Options);
    static readonly Regex Unsure=new(@"\b(?:depends|you(?:['’]d| would| probably)? know|haven['’]t told|told me|check (?:your|with)|if you|sounds like)\b|\?\s*$",Options);
    // "What's your name? I'll look up your schedule." waits for what comes next.
    static readonly Regex AsksYou=new(@"^(?:what(?:['’]s| is| are) your\b|where (?:are|do) you\b|(?:what|which) (?:city|town|street|address|zip|area|place|date|time)\b).*\?$",Options);
    static readonly Regex Offer=new($@"^{Filler}*(?:(?:please )?(?:just )?(?:tell|give|send|show|share)\b.{{0,80}}\band I(?:['’]ll| will| can| could)\b|(?:would you like me to|do you want me to|want me to|shall i|should i)(?: (?:also|just|quickly))* {Do}\b|if you (?:tell|give|send|share|let)\b.{{0,80}}\bI(?:['’]ll| will| can| could)\b|I (?:can|could)(?: (?:also|just|quickly))* {Do}\b.*\b(?:for you|if you (?:want|like|tell|give)|once you)\b)",Options);
    static readonly Regex Abilities=new(@"\b(?:what (?:else )?can you|how can you|can you help|who are you|what are you|what do you do|are you able)\b",Options);
    // Acting out a look: "Let me check… nothing scheduled in that slot."
    static readonly Regex Acts=new($@"^{Filler}*(?:let me (?:have a look|take a look|look|check|search|pull)|I['’]m (?:looking|checking|searching)|(?:checking|looking|searching)(?: (?:now|that|it|for that))?\s*(?:…|\.|$))",Options);
    static readonly Regex Found=new(@"^(?:okay[,. ]+|ah[,. ]+|yes[,. ]+|no[,. ]+)*(?:nothing|no (?:results|events|meetings|appointments|entries)|found|I (?:found|see|don['’]t see|can see)|it (?:says|shows|looks)|(?:there(?:['’]s| is| are)|you have) (?:nothing|no|one|two|three|\d))\b",Options);
    static readonly Regex Admits=new(@"\b(?:don['’]t (?:know|have)|do not (?:know|have)|can['’]t|cannot|unable|not (?:sure|able)|no (?:access|live|way to)|isn['’]t something)\b",Options);
    static readonly Regex Named=new(@"\d|\b(?:one|two|three|four|five|six|seven|eight|nine|ten|fifteen|twenty|thirty|forty|fifty|sixty|hundred|thousand|half an hour|an hour)\b|(?<=[a-z,] )[A-Z][a-z]+",RegexOptions.CultureInvariant|RegexOptions.Compiled);
    static readonly Regex Sentence=new(@"(?:[^.?!\n]|[.?!](?=[^\s”""’')]))+(?:[.?!]+[”""’')]*(?:\s+|$)|\n+|$)|[.?!\n]+\s*",RegexOptions.CultureInvariant|RegexOptions.Compiled);

    /// <summary>A price, a rate, a travel time or a place nearby. Nothing of such an answer is shown before it is whole.</summary>
    internal static bool ChangesOften(string request)=>!Writing.IsMatch(request) && !Calendar.IsMatch(request) && !Own.IsMatch(request) && Changing.IsMatch(request);

    /// <summary>What may be shown of an answer so far. It only ever gets longer, because words that were said can't be taken back.</summary>
    /// <param name="seen">The model looked at a picture of the screen, so a price or a date may be on it.</param>
    /// <param name="known">What was said before and what the person had it remember.</param>
    internal static string Shown(string request,string answer,bool finished,bool seen=false,string known="")=>Shown(request,answer,finished,out _,seen,known);
    internal static string Shown(string request,string answer,bool finished,out Why why,bool seen=false,string known="")
    {
        why=Why.None;
        if(answer=="" || Writing.IsMatch(request))return answer;
        bool calendar=!seen && Calendar.IsMatch(request),own=!seen && !calendar && Own.IsMatch(request),ability=Abilities.IsMatch(request),how=Regex.IsMatch(request,@"\bhow (?:do|can|to|would)\b",Options & ~RegexOptions.Compiled),acted=false;
        // Every word waits here: a wrong number is wrong from the first word.
        if(calendar || own || !seen && Changing.IsMatch(request)){
            if(!finished)return "";
            if(!Admits.IsMatch(answer) && !Told(answer,known) && (calendar || own && !Unsure.IsMatch(answer) || !own && Named.IsMatch(answer))){
                why=calendar || own?Why.OwnLife:Why.Changes;
                return calendar?NoCalendar:own?NotTold:NotKnown;
            }
        }
        bool past=Past.IsMatch(request),dropped=false;
        var said=new StringBuilder();string held="";
        var parts=Sentence.Matches(answer).Select(m=>m.Value).ToArray();
        for(int i=0;i<parts.Length;i++){
            string part=parts[i],core=part.Trim();
            bool open=!finished && i==parts.Length-1 && !Regex.IsMatch(part,@"[.?!][”""’')]*\s+$|\n$");
            if(open && Undecided(core,past,!seen))break;
            if(core!="" && !open && (Promise.IsMatch(core) || !past && Claim.IsMatch(core))){dropped=true;acted=!seen && Acts.IsMatch(core);held="";continue;}
            if(core!="" && !open && (!ability && Offer.IsMatch(core) || !seen && Acts.IsMatch(core))){dropped=true;acted=Acts.IsMatch(core);held="";continue;}
            if(!seen && !how && core!="" && !open && OwnTold.IsMatch(core) && !Told(core,known)){dropped=true;why=Why.OwnLife;held="";continue;}
            if(acted && !open && Found.IsMatch(core))continue;
            if(dropped && Waits.IsMatch(core))continue;
            // "Sure!" waits for what comes after it.
            if(OnlyFiller.IsMatch(core) || !seen && !open && AsksYou.IsMatch(core)){held+=part;continue;}
            said.Append(held).Append(part);held="";
        }
        string text=said.ToString();
        if(!finished)return text;
        if(!dropped)return text+held;
        if(text.Trim() is {Length:>0} left){why=Why.None;return left;}
        if(why==Why.OwnLife)return NotTold;
        why=Why.NotDone;return NotDone;
    }
    // A date or a name that somebody told it before is no invention.
    static bool Told(string answer,string known)=>known!="" && Named.Matches(answer).Select(m=>m.Value).Where(x=>x!="I").ToArray() is {Length:>0} facts && facts.All(x=>Regex.IsMatch(known,$@"(?<!\w){Regex.Escape(x)}",Options & ~RegexOptions.Compiled));
    static readonly string[] Starts={"let me ","allow me to ","just say ","just let me ","just a moment","one moment","hold on","give me ","please ","tell me ","say the ","it should ","it will ","sure thing","of course","absolutely","certainly","no problem","all right","alright","right away","consider it done","happy to help","you got it","got it","would you like me ","do you want me ","want me to ","shall i ","should i ","anything else","is there anything ","what else","if you ","checking","looking","searching","found ","nothing ","there is ","there's ","it is ","it's ","it’s ","it says ","it shows ","it looks ","that is ","that's ","that’s ","there’s ","you ","yes,","well,","okay,","what ","which ","where ","send me ","share ","show me "};
    // The sentence that is still being written may yet become a promise.
    static bool Undecided(string core,bool past,bool unseen)
    {
        string rest=Regex.Replace(core,$"^{Filler}+","",Options);
        if(unseen && (OwnStart.IsMatch(rest) || Regex.IsMatch(rest,@"^(?:w(?:h(?:a(?:t.*)?|e(?:r(?:e.*)?)?|i(?:c(?:h.*)?)?)?)?|would.*|want.*|do you.*|shall.*|should.*|is there any.*|anything.*|if.*|(?:yes|no|well|so)\b.*|(?:tell|give|send|show|share)\b.*|checking.*|looking.*|searching.*|found.*|ah.*|okay.*|it (?:says|shows|looks).*)$",Options & ~RegexOptions.Compiled)))return true;
        if(rest.Length<4 || Starts.Any(x=>x.StartsWith(rest,StringComparison.OrdinalIgnoreCase)))return true;
        return Regex.IsMatch(rest,@"^(?:I(?:['’](?:ll|m|ve)?)?\b|let me|allow me|just (?:say|let|a)|one mom|hold|give me|please|tell me|say )",Options) || Regex.IsMatch(rest,@"\band(?: I(?:['’]\w*)?(?: \w+){0,2})?$",Options);
    }
}
