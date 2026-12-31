using System.Text.RegularExpressions;

namespace DrewOrbit;

// "Scroll down." or "Open Spotify." is whole, and doing it a moment too soon harms nothing. Such a request ends after a
// short rest, when the careful reader and Smart Turn both have it finished. It doesn't wait for the live reader's last
// word, which comes up to a second late. Closing, deleting, sending, typing and everything longer end as before.
internal static class SoonDone{
    // How long it must have been quiet, in samples.
    internal const int Rest=9600;
    // How sure Smart Turn must be that the person has finished.
    internal const float Sure=.8f;
    const string Some=@"(?: (?:a (?:little|bit|little bit|tiny bit)|some))?";
    static readonly Regex Whole=new(@"^(?:(?:okay|ok|hey|now|so|and|then|please|just|godview) )*(?:(?:can|could|would|will) you (?:please |just )*)?(?:"+
        @"scroll (?:up|down)"+Some+
        @"|go (?:back|forward)|(?:refresh|reload)(?: (?:the|this) page)?"+
        @"|(?:un)?mute(?: (?:the |my )?(?:sound|volume|audio|music|computer|pc))?"+
        @"|(?:turn (?:the |my )?(?:volume|sound|music) (?:up|down)|turn (?:up|down) (?:the |my )?(?:volume|sound|music)|volume (?:up|down)|turn it (?:up|down))"+Some+
        @"|(?:minimi[sz]e|maximi[sz]e) (?:this|the) window|(?:go to the )?(?:next|previous) tab|open (?:a )?new tab"+
        @"|(?:pause|resume) (?:the |this |my )?(?:music|video|song)|(?:next|skip|previous) (?:this |the )?(?:song|track)"+
        @"|what time is it|what(?:'s| is) the (?:time|date)"+
        @"|open (?:my |the )?(?:settings|downloads|documents|file explorer)"+
        @")(?: please)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
    /// <param name="app">True when exactly one app or website has this name and no other name goes on from it.</param>
    internal static bool Is(string careful,System.Func<string,bool> app){
        string text=Regex.Replace(careful.Replace('’','\'').Replace(",",""),@"\s+"," ").Trim();
        // One sentence only. "Open Spotify..." trails off, and the person may go on.
        if(text.Length is 0 or >80 || text.EndsWith("..") || text.EndsWith('…'))return false;
        text=text.TrimEnd('.','!','?',' ');
        if(text.IndexOfAny(['.','!','?',';',':'])>=0 && !Name.IsMatch(text))return false;
        return Whole.IsMatch(text) || Name.Match(text) is {Success:true} m && app(m.Groups["name"].Value);
    }
    // "Play some music on YouTube.", "Search Google for the weather in Miami.": anything can stand in the middle, so they end
    // soon only when the place or the day that people add after a pause is there already. "Play some music." and "Search for
    // flights." wait as before: most people who stop there go on with "on YouTube" or "to Lisbon".
    // "What's the weather today" waits too: "in Miami" often comes after a pause, and the answer would be for the wrong place.
    internal const float Surer=.9f;
    static readonly Regex Look=new(@"^(?:(?:okay|ok|hey|now|so|please|just|godview) )*(?:(?:can|could|would|will) you (?:please |just )*)?(?:"+
        @"(?:play|show me|find|search|google|look up|look for|watch) .*\S on (?:youtube|spotify|netflix|google|amazon|reddit|wikipedia|google maps|the web|the internet)"+
        @"|(?:search|google|look up|look for|find|show me) .*\S (?:near me|near here|nearby)"+
        @"|(?:(?:search|google|look up|show me|check|tell me) .*|what(?:'s| is) |)\bthe weather in \S+(?: \S+)?"+
        @")(?: please)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
    // One of these makes it more than looking, turns it around or leaves its end open.
    static readonly Regex More=new(@"\b(?:close|delete|remove|clear|uninstall|install|exit|quit|shut|restart|send|submit|post|publish|type|write|enter|paste|email|message|text|reply|say|buy|order|pay|book|call|remind|reminder|timer|alarm|stop|cancel|save|move|rename|click|press|don't|not|never|no|wait|actually|when|if|until|unless|after|before|while|then|share|upload|and (?!roll\b|cheese\b|chips\b|blues\b|white\b))\b|\b(?:in|on|the|a|my|this|new|san|los|las|saint|st|santa|north|south|east|west|rio|rio de|buenos|kuala|hong|cape|palm|salt|salt lake|abu|tel|el|la|le|de|fort|long|costa|puerto|ho chi|baton|and|or|for|to|at|of|with)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
    static bool Looks(string careful){
        string text=Regex.Replace(careful.Replace('’','\'').Replace(",",""),@"\s+"," ").Trim();
        if(text.Length is 0 or >100 || text.EndsWith("..") || text.EndsWith('…'))return false;
        text=text.TrimEnd('.','!','?',' ');
        return text.IndexOfAny(['.','!','?',';',':'])<0 && !More.IsMatch(text) && Look.IsMatch(text);
    }
    /// <summary>How sure Smart Turn must be to end soon after these words. Above 1 when they end as before.</summary>
    internal static float After(string careful,System.Func<string,bool> app)=>Is(careful,app)?Sure:Looks(careful)?Surer:2;
    static readonly Regex Name=new(@"^(?:(?:okay|ok|hey|now|so|please|just|godview) )*(?:(?:can|could|would|will) you (?:please |just )*)?(?:open(?: up)?|launch) (?:my |the )?(?<name>[\p{L}\p{N}][\p{L}\p{N}.+# -]{1,30}?)(?: please)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
}
