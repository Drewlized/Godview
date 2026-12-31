using System.Text.RegularExpressions;

namespace DrewOrbit;

// "Set a timer … for ten minutes", "add this song … to my playlist": where, when or what it goes to is missing and may still
// follow after a pause. How long to wait for it, in samples. It decides nothing else, and a whole request never waits.
internal static class StillOpen{
    const RegexOptions Fast=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled;
    const string Before=@"^(?:(?:you|and|so|okay|ok|hey|now|then|please|just|godview),? )*(?:(?:can|could|would|will) you (?:please )?)?";
    // Its place, time or value is there already, or it means what was said before.
    const string Whole=@"(?!.*\b(?:to|in|into|on|onto|off|at|for|with|by|as|here|there|away|back|up|down|left|right|full|louder|quieter|softer|bigger|smaller|half|max|zero|slower|faster|around|user|windows|page|not|\w+ty|two|three|ten|percent)\b)(?!.*\d)(?!.* (?:it|this|that|them|these|those)$)";
    // Nobody means these without the rest, so there is time to think.
    static readonly Regex Never=new(Before+@"(?:(?:move|put|drag|attach|set|change|rename|remind|schedule|switch|turn|take me|forward)\b"+Whole+@"|search (?:youtube|google|amazon|wikipedia|spotify|netflix|the web|the internet)$|add an? (?:reminder|event|appointment|meeting|alarm|timer)$)",Fast);
    // These can be whole. A short wait is all they get.
    static readonly Regex Maybe=new(Before+@"(?:(?:add|send|share|copy|email)\b"+Whole+@"|(?:what'?s|what is|how'?s|how is) the weather$)",Fast);
    // Short, but nothing is missing.
    static readonly Regex Done=new(@"^(?:please )?(?:copy (?:all|everything|(?:the|this) (?:text|link|page|picture|image))|switch (?:the )?(?:tabs?|cameras?|accounts?)|share (?:my|the) screen|add (?:a )?bookmark)$",Fast);
    // The sentence itself stops in the middle.
    static readonly Regex Middle=new(@"^(?!.*\b(?:what|who|whom|where|which|how|that'?s)\b).*\b(?:and|or|the|a|an|to|with|for|from|my|your|of|um|uh)$",Fast);
    static readonly Regex Searching=new(@"\w\W+(?:um+|uh+|erm)\W*$",Fast);
    const string Um=@"(?:\W*\b(?:um+|uh+|erm))+\W*$";
    static readonly Regex Halting=new(@"^\W*(?:(?:no|oh|okay|ok|please|just|hey|godview)\W+)*(?:stop|cancel|abort|halt|quiet|never ?mind)(?:\W+(?:it|that|this|now|please|stop|everything))*"+Um,Fast);
    static readonly Regex Answering=new(@"^\W*(?:(?:yes|yeah|yep|yup|sure|okay|ok|no|nope|nah|wait|hold on|hang on|don'?t|do it|go ahead|please|it|that)\W*)+"+Um,Fast);
    internal static int Wait(string words){
        // Nobody ends with "um". The word they look for can take longer.
        // A stop never waits for it. A yes or a no waits no longer than before: "yes, um, no" has to end before it counts.
        if(Halting.IsMatch(words))return 0;
        if(Searching.IsMatch(words) && !Answering.IsMatch(words))return 40000;
        bool asked=words.TrimEnd().EndsWith('?');
        words=words.Trim().TrimEnd('.','?','!',',','\u2026');
        return words.Length==0 || Done.IsMatch(words)?0:Never.IsMatch(words) || !asked && words.Contains(' ') && Middle.IsMatch(words)?24000:Maybe.IsMatch(words)?12000:0;
    }
    // The longer wait can join a "stop" to the beginning: "Send the photo … stop". It is meant as a stop, and nothing was done yet.
    // "Add another stop" and "change the bus stop" are requests. There only a pause that was written down counts.
    static readonly Regex Ending=new(@"^(?<begun>.+?)(?<pause>[.,;:!?\u2026-]*)\s+(?:(?:no|oh|wait|please|okay|ok)[,.]?\s+)*(?<stop>stop(?: (?:it|that|now|please|stop))*|cancel(?: (?:it|that))?|never ?mind|hold on)[.!]*$",Fast);
    static readonly Regex Place=new(@"\b(?:a|an|the|another|bus|train|tram|metro|pit|full|next|last|first|every)$|\b(?:add|move|set|change|rename)\b",Fast);
    /// <summary>Only for a sentence that has ended. "Send the photo stop" can go on with "sign to mom".</summary>
    internal static bool Stopped(string words)=>words.Length<=120 && Ending.Match(words.Trim()) is {Success:true} m && m.Groups["begun"].Value is var begun &&
        (Never.IsMatch(begun) || Maybe.IsMatch(begun) || Middle.IsMatch(begun) && m.Groups["pause"].Length>0) &&
        (m.Groups["pause"].Length>0 || !m.Groups["stop"].Value.Equals("stop",System.StringComparison.OrdinalIgnoreCase) || !Place.IsMatch(begun));
}
