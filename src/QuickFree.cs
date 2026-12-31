using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Freer words for questions GODVIEW already answers: "do you know what this song is called" is "what's playing".
/// Every word has to be one of the known ones, or the sentence keeps its usual route.
/// </summary>
internal static class QuickFree
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    static bool Only(string s,string words){var known=words.Split(' ').ToHashSet();return s.Split([' ',','],StringSplitOptions.RemoveEmptyEntries).All(known.Contains);}
    static bool Has(string s,string words)=>Regex.IsMatch(s,@"\b(?:"+words+@")\b",Opt);

    /// <param name="cmd">The person's own words after Actions.CommandText.</param>
    /// <returns>The same question in words that have a fixed answer, or null.</returns>
    internal static string? Usual(string cmd,DateTime now)
    {
        if(cmd.Length is <4 or >120 || Told.Only(cmd))return null;
        string s=Regex.Replace(QuickAnswer.Tidy(cmd),@"\b(what|who|how|when)s\b","$1's",Opt);
        string? old=cmd.Length>90 || Has(s,"don't|not|never|didn't|if i|instead")?null:Playing(s)??Alarms(s)??Clock(s)??Weekday(s,now)??Lists(s);
        return old??(Meanings.Usual(s,now) is {} same && same!=s?same:null);
    }
    // The song itself. Its year, its words and what the person likes are other questions.
    static string? Playing(string s)
    {
        if(!Has(s,"song|track|tune|music|artist|singer|band|sings|singing") || !Has(s,"this|that|playing|listening|hearing|current") || !Regex.IsMatch(s,"^(?:what|which|who|tell|can|could|do|find|identify|name|current|please|i want to know|let me know|give me the name)",Opt))return null;
        if(!Only(s,"what what's which who who's is are the a an this that song track tune music title name names artist singer band sings singing sang playing currently current right now on am i listening to hearing of called it please tell me you know do can could find out identify by and one here want let give at moment being performing plays"))return null;
        if(Regex.IsMatch(s,"^(?:can|could) you do|do (?:the )?name",Opt))return null;
        // "Play that song" and "find music" ask for something else, and "what music do I know" isn't about now.
        if(Has(s,"play|do i") || Regex.IsMatch(s,"^(?:find|give|name)\\b",Opt) && !Has(s,"name|title|artist|singer|what|playing"))return null;
        return Has(s,"who|who's|artist|singer|sings|singing|band") && !Has(s,"name of (?:this|the|that) (?:song|track|tune)|what song|which song")?"who sings this":"what's playing";
    }
    static string? Alarms(string s)=>Has(s,"alarms?") && Regex.IsMatch(s,"^(?:what|what's|when|when's|which|show|list|are|is there|do i|have i|check|tell|read|give|let me (?:see|know|hear|check|look)|how many|my|next|see|alarm status|did i)",Opt) &&
        !Regex.IsMatch(s,@"^what(?:'s| is| are) (?:an? )?alarms?$|^(?:is there|show me|tell me) (?:a|the) (?:song|video|app|clock)\b|^check (?:in|the clock)\b",Opt) &&
        Only(s,"what what's when when's which show list are is there do i have i've any all of my the an a alarm alarms set for today tomorrow tonight check if whether tell me read give let see know how many next upcoming active current currently right now going to go off time times will wake up waking please status did you kept on list scheduled running morning out") && !Regex.IsMatch(s,"^(?:let me|give me an|my alarm)$|^(?:give me|let me) (?:have )?an? alarm|^(?:have|an?) (?:an )?alarm",Opt)?"list my alarms":null;
    // "Boston's current time", "Boston time please".
    static string? Clock(string s)
    {
        var m=Regex.Match(s,@"^(?:(?:what's|what|is|show|tell|give|me|the|current|local|mention|exact|can|you|know|do) )*(?<p>[\p{L}][\p{L} .]{1,28}?)(?:'s)? (?:current |local )*time(?: (?:now|please|right now|at the moment))?$",Opt);
        if(m.Success && QuickPlaces.Known(m.Groups["p"].Value))return "what time is it in "+m.Groups["p"].Value;
        m=Regex.Match(s,@"^(?:(?:what's|what|is|show|tell|give|me|the|a|an|mention|find|display|exact|current|local|present|can|could|may|i|get|have|know|you|do) )*time (?:is it )?(?:now |right now )?(?:in|at) (?<p>[\p{L}][\p{L} .]{1,28}?)(?: (?:now|please|right now|at (?:the|this) moment|currently))?$",Opt);
        return m.Success && QuickPlaces.Known(m.Groups["p"].Value) && s!="what time is it in "+m.Groups["p"].Value?"what time is it in "+m.Groups["p"].Value:null;
    }
    static readonly string[] Ordinals="first second third fourth fifth sixth seventh eighth ninth tenth eleventh twelfth thirteenth fourteenth fifteenth sixteenth seventeenth eighteenth nineteenth twentieth twenty-first twenty-second twenty-third twenty-fourth twenty-fifth twenty-sixth twenty-seventh twenty-eighth twenty-ninth thirtieth thirty-first".Split(' ');
    // "What day is the twenty third" means this month.
    static string? Weekday(string s,DateTime now)
    {
        const string n=@"(?:the )?(?<n>(?:twenty|thirty)[- ][a-z]+|[a-z]+th|first|second|third|\d{1,2}(?:st|nd|rd|th))(?: (?:of )?(?:this|the current) month)?";
        var m=Regex.Match(s,$"^(?:(?:show|tell|give) me |do you know )?(?:what|which) (?:day|weekday)(?: of (?:the )?week)?(?: (?:is|will be|does|it is))?(?: it)?(?: on)? {n}(?: (?:is|is on|fall|falls|fall on|falls on|be))?$|^the (?<n>(?:twenty|thirty)[- ][a-z]+|[a-z]+th|first|third|\\d{{1,2}}(?:st|nd|rd|th))(?: of this month)? is (?:on )?(?:what|which) day(?: of the week)?$",Opt);
        if(!m.Success)return null;
        string word=m.Groups["n"].Value.Replace(' ','-');
        // "The first", asked at the end of a month, is the next one.
        bool past=Has(s,"was|this month");
        int day=char.IsDigit(word[0])?int.Parse(Regex.Match(word,@"^\d+").Value):Array.IndexOf(Ordinals,word)+1;
        var of=day>0 && day<now.Day && !past?new DateTime(now.Year,now.Month,1).AddMonths(1):now;
        return day<1 || day>DateTime.DaysInMonth(of.Year,of.Month)?null:"what day is "+of.ToString("MMMM",System.Globalization.CultureInfo.InvariantCulture)+" "+day;
    }
    static string? Lists(string s)
    {
        if(!Has(s,"lists?"))return null;
        if(Regex.IsMatch(s,"^(?:(?:can you )?(?:tell|show|give) me )?(?:what|which|how many|the names? of (?:all )?|all(?: of)?|name all(?: of)?) ?(?:my |the )?lists?(?: (?:do i have|have i (?:made|created|got)|i have(?: made| created)?|are there|do you have))?$",Opt) && Has(s,"my|i|you"))return "what lists do i have";
        var m=Regex.Match(s,@"^(?:(?:what|which) (?:items|things) (?:are|do i have)|what(?:'s| is| do i have)|(?:tell|show|read) me what(?:'s| is)|(?:list|read|tell me|show me) (?:all )?(?:the |my )?(?:items|things)|run over|remind me what(?:'s| is)) (?:still |left )?(?:(?:on|in|from) )?my (?<n>(?:shopping|grocery|groceries|to[- ]do|task))(?: list)(?: (?:with me|for (?:today|this week|tomorrow|now)))?$",Opt);
        return m.Success?"what's on my "+m.Groups["n"].Value+" list":null;
    }

    /// <summary>"Tell me a joke". A joke about something, or for someone, is the AI model's work.</summary>
    internal static bool Joke(string s)=>!Regex.IsMatch(s,"^(?:can|could|may|shall) i (?:tell|give|share)|^(?:a|an) silly jokes?$",Opt) && (Has(s,"jokes?") || Regex.IsMatch(s,"^(?:please |can you |could you |i need you to )*(?:make me laugh|(?:tell me|say|let me hear|i want to hear) (?:something|anything)(?: (?:you have|you've got|you know))?(?: that's| that is)? (?:really )?(?:funny|hilarious|to make me laugh|that makes me laugh|that will make me laugh))(?: please)?$",Opt)) &&
        Regex.IsMatch(s,"^(?:tell|give|say|share|crack|do you (?:know|have)|got|have you (?:got|heard)|i (?:want|need|would like|could use)|let me hear|let's hear|your|hit me with|i'm in the mood|i am in the mood|what (?:sort|kind) of|what jokes|the|another|a|one more|any|can|could|make|please|joke|hear|know)\\b",Opt) &&
        Only(s,"your that's that will makes got best funniest hilarious great greatest favorite favourite sort kind of what what's jokes lately heard hit with best funny humor mood in i'm am joke thing you've me tell give say share crack do you know have got heard i want need would like could use to hear let me let's us another a an one more any some good funny silly great new random quick joke jokes please can of the day for now today make laugh something with other again")
        && !Regex.IsMatch(s,"^(?:make|use) (?:a |the )?jokes?$",Opt);
    internal static readonly string[] Jokes=[
        "Why did the computer go to the doctor? It had a virus.",
        "Why was the computer cold? It left its Windows open.",
        "What do you call a fish without eyes? A fsh.",
        "Why don’t scientists trust atoms? They make up everything.",
        "I told my PC a joke. It didn’t laugh, but it did process it.",
        "What’s a computer’s favorite snack? Microchips.",
        "Why did the scarecrow win a prize? He was outstanding in his field.",
        "What do you call a bear with no teeth? A gummy bear.",
        "Why did the bicycle fall over? It was two tired.",
        "What did one wall say to the other? I’ll meet you at the corner.",
        "Why can’t a leopard hide? It’s always spotted.",
        "What kind of music do planets like? Neptunes.",
        "Why did the math book look sad? It had too many problems.",
        "How does the ocean say hello? It waves.",
        "Why do bees have sticky hair? They use honeycombs.",
        "What do you call cheese that isn’t yours? Nacho cheese.",
        "Why was the keyboard always tired? It had two shifts a day.",
        "What did the zero say to the eight? Nice belt.",
        "Why did the coffee file a police report? It got mugged.",
        "What do you get when you cross a snowman and a vampire? Frostbite.",
        "Why did the mouse stay home? Nothing clicked that day.",
        "How do trees get online? They log in.",
        "What’s the best thing about Switzerland? I don’t know, but the flag is a big plus.",
        "Why did the cookie go to the nurse? It felt crumby."];
}
