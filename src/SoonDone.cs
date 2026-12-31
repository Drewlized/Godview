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
    static readonly Regex Name=new(@"^(?:(?:okay|ok|hey|now|so|please|just|godview) )*(?:(?:can|could|would|will) you (?:please |just )*)?(?:open(?: up)?|launch) (?:my |the )?(?<name>[\p{L}\p{N}][\p{L}\p{N}.+# -]{1,30}?)(?: please)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
}
