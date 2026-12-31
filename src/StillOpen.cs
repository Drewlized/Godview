using System.Text.RegularExpressions;

namespace DrewOrbit;

// "Set a timer … for ten minutes", "add this song … to my playlist": where, when or what it goes to is missing and may still
// follow after a short pause. Such a beginning waits as long as a long sentence does. It decides nothing else.
internal static class StillOpen{
    static readonly Regex Begun=new(@"^(?:(?:you|and|so|okay|ok|hey|now|then|please|just) )*(?:(?:can|could|would) you (?:please )?)?(?:(?:add|move|put|send|share|copy|drag|attach|forward|email|set|change|rename|remind|schedule|switch|turn|take me)\b(?!.*\b(?:to|in|into|on|onto|off|at|for|with|by|as|here|there|away|back|up|down|left|right|full|louder|quieter|softer|bigger|smaller|half|max|zero|slower|faster|around|user|windows|page|not|\w+ty|ten|percent)\b)(?!.* (?:it|this|that)$)|search (?:youtube|google|amazon|wikipedia|spotify|netflix|the web|the internet)$|(?:what'?s|what is|how'?s|how is) the weather$)",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);
    internal static bool Is(string words)=>Begun.IsMatch(words.Trim().TrimEnd('.','?','!',','));
}
