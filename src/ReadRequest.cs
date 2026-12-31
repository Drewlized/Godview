using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum ReadKind{Sum,Aloud,Translate,Explain,Error,Find,More}
/// <summary>What is meant: the marked text, one paragraph or message, whatever "this" is, or all of the page or document.</summary>
internal enum ReadWhat{Marked,Piece,This,Whole}

/// <summary>
/// "Summarize this", "read it to me", "translate this page into Spanish", "explain this error", "what does this contract say about
/// refunds": requests about the text in the window in front. They only read. A request that wants something done with the result
/// is left alone, and so is one that brings its own words ("translate good morning into French").
/// </summary>
/// <param name="Language">The language that was asked for, or empty.</param>
/// <param name="About">The question, for Find.</param>
internal sealed record ReadRequest(ReadKind Kind,ReadWhat What,string Language="",string About="",string Style="",bool Sure=true)
{
    internal static bool On=>Environment.GetEnvironmentVariable("ORBIT_READ_PAGES")!="0";
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static bool Is(string q,string pattern)=>Regex.IsMatch(q,pattern,Loose);
    const string Polite=@"^(?:(?:hey|hi|ok|okay|so|and|um+|uh+|now|please|just|quickly|quick|orbit|godview|god view|well|can you|could you|would you|will you|can i get you to|i want you to|i need you to|i'd like you to|i would like you to|help me and|go ahead and)[, ]+)+";
    // Things that hold a text. A video or a meeting has none that stands in the window.
    const string Big=@"(?:(?:web ?)?pages?|web ?sites?|sites?|articles?|blog(?: posts?)?|documents?|docs?|pdfs?(?: files?)?|files?|letters?|e-?mails?|mails?|contracts?|agreements?|leases?|reports?|story|stories|papers?|essays?|chapters?|recipes?|threads?|books?|e-?books?|manuals?|guides?|instructions|terms(?: (?:and|&) conditions| of (?:service|use))?|privacy policy|polic(?:y|ies)|invoices?|resumes?|readme|notes?|slides?|news|post|tab|window|screen|thing)";
    const string Small=@"(?:paragraphs?|sentences?|lines?|passages?|sections?|parts?|selection|(?:selected|highlighted|marked) (?:text|part|words)|messages?|comments?|words?|quotes?|text)";
    const string Obj=@"(?<obj>(?<marked>what i(?:'ve| have)? (?:just )?(?:selected|highlighted|marked)|(?:the|my|this) (?:selection|(?:selected|highlighted|marked) (?:text|part|words|paragraph|passage)))|"+
        @"(?<big>(?:(?:all of |all )?(?:this|that|the|my)|the rest of (?:this|the)) (?:(?:whole|entire|full|open|current|long|complete|word|web|news|online) )*"+Big+@"|(?:all of (?:this|it)|the (?:whole|entire) thing|everything (?:here|on (?:this|the) (?:page|screen))|what(?:'s| is) (?:written )?(?:here|on (?:this|the|my) (?:page|screen))|what i(?:'m| am) (?:looking at|reading)))|"+
        @"(?<small>(?:this|that|the) (?:whole )?"+Small+@")|(?<it>it)|(?<this>this|that|these|those))(?: (?:here|(?:that(?:'s| is) |which is )?(?:in front(?: of me)?|on (?:my|the) screen|open(?: right now)?)|(?:that )?i(?:'m| am| have)? (?:have open|looking at|reading|open)|in front of me|right now))*";
    const string Tongue=@"(?<lang>english|spanish|french|german|italian|portuguese|brazilian portuguese|dutch|polish|russian|ukrainian|turkish|arabic|hebrew|hindi|bengali|urdu|chinese|mandarin|simplified chinese|traditional chinese|cantonese|japanese|korean|vietnamese|thai|indonesian|malay|tagalog|filipino|swedish|norwegian|danish|finnish|greek|czech|slovak|hungarian|romanian|bulgarian|croatian|serbian|swahili|catalan|persian|farsi|haitian creole|latin)";
    const string Styled=@"(?<style>(?:,? (?:(?:in|as|with|using) (?:(?:a|one|two|three|\d) (?:short |single |simple )?(?:sentences?|lines?|words|paragraphs?|few words)|a (?:couple of|few) (?:words|sentences)|(?:very |really )?(?:simple|plain|easy|short|normal|everyday)(?:er)?(?: (?:words|terms|english|language))?|(?:more |full )?detail|short|brief|bullet points|bullets)|briefly|shortly|simply|quickly|in depth|like i'?m (?:five|5|a (?:kid|child|beginner))|for (?:a (?:kid|child|beginner)|dummies)))*)";
    const string Name=@"(?:summary|overview|gist|rundown|recap|tl;? ?dr|short version|key (?:points|facts|takeaways)|main (?:points|ideas?|facts)|important (?:points|parts|bits|stuff)|takeaways|highlights|bottom line)";
    static readonly Regex sum=new(@"^(?:(?:summari[sz]e|recap|condense|sum up|boil down|give me the short version of)(?: "+Obj+@"(?: for me)?)?|sum "+Obj+@" up(?: for me)?|(?:(?:give|get|tell|show|read) me|i need|i want|i'd like|can i (?:get|have)|what(?:'s| is| are|'re)|is there|let me have|do)(?: (?:a|an|the))?(?: (?:quick|short|brief|little|simple|fast|detailed|one[- ]sentence|one[- ]line))* "+Name+@"(?: (?:of|from|for|in|on) "+Obj+@")?|tl;? ?dr(?: (?:of|for) "+Obj+@"|,? please)?|(?:what(?:'s| is)|tell me what) "+Obj+@"(?: (?:is|are))?(?: all| mainly| basically)? (?:about|saying)(?: exactly)?|what does "+Obj+@" say)"+Styled+@"(?: in "+Tongue+@")?"+Styled.Replace("<style>","<more>")+"$",Loose);
    static readonly Regex aloud=new(@"^(?:read|start reading|speak|read back)(?: me)?(?: out(?: loud)?| aloud)? "+Obj+@"(?: (?:out loud|out|aloud|loud))?(?: (?:to|for) me)?(?: (?:out loud|out|aloud|loud))?(?: from (?:the )?(?:start|beginning|top))?$",Loose);
    static readonly Regex translate=new(@"^(?:(?:translate|turn|change|put|convert)(?: me)? "+Obj+@"(?: (?:from \w+ )?(?:in(?:to)?|to) "+Tongue+@"| (?:for|to) me)*|(?:read|show|give|tell)(?: me)? "+Obj+@"(?: (?:to|for) me)? in "+Tongue+@"|what does "+Obj+@" (?:say|mean) in "+Tongue+@"|what(?:'s| is) "+Obj+@" in "+Tongue+@")$",Loose);
    static readonly Regex explain=new(@"^(?:(?:explain|describe|clarify|help me understand|walk me through|make sense of)(?: to me)? "+Obj+@"(?: (?:to|for) me)?|break "+Obj+@" down(?: for me)?|what does "+Obj+@" mean|i (?:don't|do not|can't) (?:understand|get) "+Obj+@")"+Styled+"$",Loose);
    const string Err=@"(?:this|that|the|these|those) (?:(?:\w+ )?(?:error|warning|exception|alert|crash|failure)(?: (?:message|code|text|screen|box|window|pop-?up))?s?|(?:error|warning) code)";
    static readonly Regex error=new(@"^(?:(?:explain|clarify|help me (?:with|understand|fix|solve)|make sense of|look at|translate for me)(?: to me)? "+Err+@"(?: (?:to|for) me)?|what(?:'s| is| does| do| are|'re)(?: the (?:cause|reason|meaning) (?:of|for))? "+Err+@"(?: (?:mean|about|saying|telling me|say|want|trying to (?:say|tell me)))?(?: exactly)?|why (?:am i|do i|did i|are we) (?:getting|get|got|seeing|see|have|having) "+Err+@"|(?:what (?:do|can|should) i do (?:about|with)|how (?:do|can|should) i (?:fix|solve|handle|get rid of)|how to fix|what causes|i (?:don't|do not) (?:understand|get)) "+Err+@")(?: here| on (?:my|the) screen)?"+Styled+"$",Loose);
    const string Doc=@"(?<obj>(?:this|that|the|my) (?:(?:whole|entire|full|open|current|long|word|web|news) )*(?:(?:web ?)?page|web ?site|site|article|blog(?: post)?|document|doc|pdf|file|letter|e-?mail|contract|agreement|lease|report|story|paper|essay|chapter|recipe|thread|book|manual|guide|instructions|terms|privacy policy|policy|invoice))(?: here| i have open| in front of me)?";
    static readonly Regex find=new(@"^(?:what (?:does|do) "+Doc+@" (?:say|tell me|tell us|mention) (?:about|on|regarding) (?<about>.+)|(?:does|do) "+Doc+@" (?:say|mention|talk about|cover|include|explain|tell me|(?:say|have|contain) (?:anything|something) (?:about|on|regarding)) (?<about>.+)|(?:is|are) there (?:anything|something) (?:(?:in|on) "+Doc+@" (?:about|on|regarding) (?<about>.+)|(?:about|on|regarding) (?<about>.+?) (?:in|on) "+Doc+@")|where (?:in|on) "+Doc+@" does it (?:say|mention|talk about) (?<about>.+))$",Loose);
    static readonly Regex inside=new(@"^(?:(?:according to|based on|in|from|on) "+Doc+@",? (?<about>(?:what|when|where|who|whose|which|how|why|is|are|does|do|did|was|were|can|will|has|have)\b.+)|(?<about>(?:what|when|where|who|whose|which|how|why|is|are|does|do|did|was|were|can|will|has|have)\b.+?),? (?:according to|based on|in|from) "+Doc+")$",Loose);
    // About the file, the program or what somebody does with it. Its text doesn't tell.
    static readonly Regex outside=new(@"\b(?:how to|how (?:do|can|should|would) (?:i|we|you)|where (?:do|can|should) i|(?:i|we|you) (?:do|did|have|had|write|wrote|type|typed|change|changed|add|put)|fonts?|pages|words|characters|letters|slides|tabs?|buttons?|links?|icons?|pictures?|photos?|images?|colou?rs?|charts?|tables?|headings?|margins?|cursor|bold|italic|wrong|mistakes?|typos?|errors?|spell\w*|zoom|version|saved?|size|mentioned|listed|going on)\b",Loose);
    static readonly Regex more=new(@"^(?:(?:and )?(?:the )?(?:next|rest)(?: (?:part|page|bit|section))|(?:the )?rest(?: of (?:it|this|that))?|(?:read|translate|show|give|tell)(?: me)? (?:on|more|further|the (?:rest|next (?:part|page|bit|section|paragraph)|remaining (?:part|text))|(?:the )?next(?: (?:part|page|bit))?)(?: (?:of (?:it|this|that)|to me|out loud|aloud))*|(?:keep|continue|go on|carry on|continue with)(?: (?:reading|translating|going|the reading|it|with (?:it|the (?:reading|translation|rest))))*|go on|more)$",Loose);
    /// <summary>"Next page" and "continue" can also be a button of the page, so they read on only right after the reading. "Read on" always does.</summary>
    internal static bool ReadsOn(string q,bool rightAfter)=>rightAfter || Regex.IsMatch(q,@"\b(?:read(?:ing)?|translat\w+|rest|remaining)\b",Loose);
    // Something is to be done with the result, or it is for later. Other routes know such jobs.
    static readonly Regex other=new(@"\b(?:and|then|,) (?:then |also |please |now )*(?:put|write|save|send|copy|paste|e-?mail|open|close|click|press|delete|type|insert|add|make|create|print|share|post|move|turn|play|search|google|remind|reply|translate|note|store|scroll|go|show it|set)\b|\b(?:every (?:time|day|morning)|whenever|later|tomorrow|in \d+ minutes|when(?:ever)? i)\b|\b(?:into|in|to|on) (?:a |an |my |the )?(?:new )?(?:note|notes|notepad|word(?: document)?|excel|clipboard|discord|slack|document|list|mail|email)$",Loose);
    static readonly Regex notText=new(@"\b(?:video|movie|film|clip|meeting|call|conversation|song|podcast|stream|game|picture|photo|image|chart|graph|map|code|function|button|icon|menu|setting|option)\b",Loose);

    internal static ReadRequest? Read(string sentence)
    {
        if(sentence.Length is <3 or >300 || sentence.Any(char.IsControl) || Regex.IsMatch(sentence,"[:\"“”]\\s*\\S"))return null;
        string q=Regex.Replace(sentence.Trim().Replace('’','\'').Replace('‘','\''),@"\s+"," ").TrimEnd('.','!','?','…',' ');
        q=Regex.Replace(q,Polite,"",Loose);
        q=Regex.Replace(q,@"(?:,? (?:please|thanks|thank you|will you|would you|real quick|quickly|if you can|god ?view|now))+$","",Loose);
        if(more.IsMatch(q))return new(ReadKind.More,ReadWhat.Whole);
        if(other.IsMatch(q) || Is(q,@"\b(?:don't (?!understand|get)|do not (?!understand|get)|never|stop|instead of|unless)\b"))return null;
        string Lang(Match m)=>m.Groups["lang"].Value.ToLowerInvariant() is {Length:>0} l?char.ToUpperInvariant(l[0])+l[1..]:"";
        if(error.Match(q) is {Success:true} e)return new(ReadKind.Error,ReadWhat.This,"","",Easy(e));
        if(find.Match(q) is {Success:true} f && f.Groups["about"].Value.Trim() is {Length:>2} about)return new(ReadKind.Find,ReadWhat.Whole,"",Is(q,"^(?:does|do|is|are|where)\\b")?q:"what it says about "+about);
        if(inside.Match(q) is {Success:true} i && i.Groups["about"].Value is var ask && ask.Split(' ').Length>=3 && !outside.IsMatch(ask))return new(ReadKind.Find,ReadWhat.Whole,"",ask,"",false);
        // Mail and news as a whole are a job of their own: they have to be fetched.
        if(notText.IsMatch(q) || Is(q,@"\b(?:my|the|all) (?:new |unread |latest |last )?(?:e-?mails|mails|messages|news|notifications)$"))return null;
        if(translate.Match(q) is {Success:true} t && (Is(q,"^translate") || t.Groups["lang"].Success))return new(ReadKind.Translate,Meant(t),Lang(t));
        if(sum.Match(q) is {Success:true} s){
            // "What does this say" and "what's this about" with nothing named mean the thing at the mouse.
            bool bare=Is(q,"^what|^tell me what") && !s.Groups["big"].Success && !Is(q,Name);
            return new(ReadKind.Sum,bare?ReadWhat.This:s.Groups["obj"].Success?Meant(s):ReadWhat.Whole,Lang(s),"",(Easy(s)+" "+s.Groups["more"].Value+(Is(q,@"\bdetailed\b")?" in detail":Is(q,@"\bone[- ](?:sentence|line)\b")?" in one sentence":"")).Trim(),!bare && !(Is(q,"^what") && s.Groups["obj"].Value.Contains("screen")));
        }
        if(aloud.Match(q) is {Success:true} a)return new(ReadKind.Aloud,Meant(a),Sure:!a.Groups["it"].Success);
        if(explain.Match(q) is {Success:true} x)return new(ReadKind.Explain,Meant(x),"","",Easy(x));
        return null;
    }
    static string Easy(Match m)=>m.Groups["style"].Value.Trim(' ',',');
    static ReadWhat Meant(Match m)=>m.Groups["marked"].Success?ReadWhat.Marked:m.Groups["big"].Success?ReadWhat.Whole:m.Groups["small"].Success?ReadWhat.Piece:ReadWhat.This;
}
