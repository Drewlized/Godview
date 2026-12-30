using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Parse only explicit local search verbs. Never interpret a display name
// inside a quoted page query or a dictation command as a capture instruction.
internal sealed record ScreenLookup(string Label,string? Scope){
    const string Verb=@"^(?:find|locate|show me|look for|where is|where s|point to|highlight) (?:the (?:words?|text|title) )?";
    // Keep generic numbered controls and screen-description requests on their existing routes.
    const string LocalVerb=@"^(?:(?:find|locate|look for) (?:the (?:words?|text|title) )?|(?:show me|where is|where s|point to|highlight) the (?:words?|text|title) )";
    const string Device=@"(?:monitor|display|screen)";
    const string Number=@"(?:[0-9]+|one|two|three|four|five|six|seven|eight)";
    const string Id=@"(?:number\s*|#\s*)?(?<id>"+Number+@")";
    const string Join=@"(?:,\s*(?:and )?| and | (?<alternative>or) | & )";
    const string Numbered=Device+@"s?\s*"+Id+@"(?:"+Join+@"(?:"+Device+@"s?\s*)?"+Id+@")*";
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex NumberList=new("^"+Numbered+"$",Options);
    static readonly Regex Local=new(LocalVerb+@"(?<label>.+?) (?:anywhere )?(?:on|in|across) (?:the |my )?(?<scope>(?:"+Numbered+
        @"|(?:first|second|third|fourth|primary|main|middle|center|centre|left|right|leftmost|rightmost|portrait|vertical|top|bottom) "+Device+@"))$",
        Options);
    static readonly Regex All=new(Verb+@"(?<label>.+?) (?:anywhere )?(?:on|across|in) (?:all |all of )?(?:my |the )?(?:three |3 )?(?:screens?|monitors?|displays?|desktop)$",
        Options);
    // Resolve all explicit numbers before any capture. "Or" needs a choice.
    internal static string[] Targets(string scope){
        var list=NumberList.Match(scope);
        if(!list.Success)return [scope];
        if(list.Groups["alternative"].Success)return [];
        return list.Groups["id"].Captures.Select(id=>"display "+id.Value).ToArray();
    }

    internal static ScreenLookup? Parse(string cmd){
        var m=Local.Match(cmd);
        if(m.Success)return new(m.Groups["label"].Value,m.Groups["scope"].Value);
        m=All.Match(cmd);
        return m.Success?new(m.Groups["label"].Value,null):null;
    }
}
