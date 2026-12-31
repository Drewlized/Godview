using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The AI model would have made up a price, a rate or a travel time, so its answer was left out (HonestTalk). The person did ask,
/// and a search page can tell them. This only says which page. It opens nothing for a remark, for words about the person's own life,
/// for words that point at something said before, or while another sound was playing, because the question may come from a TV.
/// </summary>
internal static class AnswerPage
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal const string Say="That changes too often for me to know, so here’s a Google search for it.";
    static bool Has(string s,string words)=>Regex.IsMatch(s,@"\b(?:"+words+@")\b",Opt);

    // What a person earns, owes or asks for, and somebody with a title: a page about a person isn't opened unasked.
    static readonly Regex Somebody=new(@"\b(?:earn(?:s|ing)?|owe[sd]?|owing|pay(?:s|ing)?|paid|wants?(?! to know)|makes?|charges?|salary|wages?|net worth)\b|\b(?:dr|mr|mrs|ms|miss|prof|professor|doctor)\b\.?\s+\p{L}",Opt);
    // "12 Oak Street": where somebody lives.
    static readonly Regex Street=new(@"\b\d{1,5}[a-z]?,? (?:[\p{L}'.-]+ ){1,3}(?:street|st|lane|ln|road|rd|avenue|ave|drive|dr|court|ct|way|place|pl|boulevard|blvd|close|terrace|square|circle|crescent|trail|parkway|highway)\b",Opt);
    // "The plumber", "grandma's house", "the game": only the person knows which one. And a joke is no question.
    static readonly Regex Unnamed=new(@"\b(?:grand\w+|granny|nana|mom|mum|dad|mother|father|parents?|aunt\w*|uncle|cousins?|brothers?|sisters?|wife|husband|boyfriend|girlfriend|kids?'?s?|child(?:ren)?|sons?|daughters?|baby ?sitters?|sitter|nanny|plumbers?|electricians?|cleaners?|landlord|neighbou?rs?|teachers?|boss|friends?)\b|\bthe (?:whole )?(?:thing|stuff|game|match|race|other|rest|house|apartment|flat|party|show|movie|car|job|work|school|office|shop|store|place)\b(?! (?:of|in|at|between)\b)|\b(?:kidding|joking|never ?mind)\b",Opt);
    // "I don't know your location", "I can't look up live prices". Not an answer that only has a "can't" somewhere.
    static readonly Regex Gave=new(@"^(?:(?:sorry|unfortunately|well|hmm)[, ]+(?:but )?)*(?:i['’]m (?:not (?:able|sure)|unable)|i (?:don['’]t|do not|can['’]t|cannot|can not|need (?:to know )?(?:your|more|the exact)))\b|\b(?:i (?:don['’]t|do not) have|without) (?:real-?time|live|access)\b",Opt);
    /// <summary>The answer was left out, or it only says that the model can't know this.</summary>
    internal static bool Missing(string request,string answer,HonestTalk.Why why)=>why==HonestTalk.Why.Changes || why==HonestTalk.Why.None && HonestTalk.ChangesOften(request) && Gave.IsMatch(answer);

    internal static QuickPage? For(string said,bool overSound)
    {
        string s=Regex.Replace(said.Replace('\u2019','\''),@"\s+"," ").Trim().TrimEnd('?','.','!',' ');
        if(overSound || s.Length is <8 or >140 || said.Contains('\n') || s.Split(' ').Length<4)return null;
        if(DrewOrbit.Asked.Of(said) is not (DrewOrbit.Asked.Kind.Question or DrewOrbit.Asked.Kind.Order) &&
            !(DrewOrbit.Asked.Of(said)==DrewOrbit.Asked.Kind.Open && Regex.IsMatch(s,@"^i (?:just |really )?(?:want|wanna|need|would like|'d like)(?: to)? know (?:how|what|when|who|the)\b|^(?:the )?(?:current |latest )?(?:exchange rate|prices? (?:of|for)|cost of|traffic (?:to|from|on|in))\b(?!.*\b(?:is|are|was|were|has|have|went|goes)\b)",Opt)))return null;
        if(PrivateText.Private(s) || Somebody.IsMatch(s) || Street.IsMatch(s) || Unnamed.IsMatch(s))return null;
        string near=Regex.Replace(s,@"\b(?:near|around|close to) (?:me|here|us)\b|^(?:(?:hey|hi|ok|okay|so|and|well|please)[, ]+)*(?:(?:can|could|would|will) you (?:please )?(?:tell me|look up|check|find out)|do you know|tell me|i (?:just |really )?(?:want|wanna|need|would like|'d like)(?: to)? know)\b|\b(?:for|to) me\b|\b(?:can|could|do|should|would) (?:i|we) (?=(?:get|go|drive|walk|take|buy|find|leave|expect)\b)|\b(?:is|does|will|would|do) (?:it|i|you|we) (?:take|have to|need|get)\b|\bis it (?=(?:to|from|going)\b)","",Opt);
        // "How much is it", "how long did she drive", "when does my shop close": nobody else knows what is meant.
        if(Has(near,@"it|that|this|these|those|they|them|he|him|his|she|her|there|here|home|my|mine|our|ours|us|me|we|i|you|your|yours|(?:the|which|this|that|another)(?: \w+)? ones?|did|was|were|had|been"))return null;
        string words=Regex.Replace(s,@"^(?:(?:hey|hi|ok|okay|so|and|well|please|godview)[, ]+)*(?:(?:(?:can|could|would|will) you (?:please )?)?(?:tell me|look up|check|find out)|do you know|i (?:just |really )?(?:want|wanna|need|would like|'d like)(?: to)? know)\s+","",Opt);
        return QuickPage.Find(words) with{Say=Say};
    }
}
