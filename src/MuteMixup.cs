using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>"Mute this channel", "mute Anna": another thing than your own microphone, whose button in a call is only called Mute.</summary>
internal static class MuteMixup
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Other=new(@"\b(?:un)?mut(?:e|es|ed|ing)\b(?<x>.*)$",Opt),
        // What still leaves it open or means the button itself: "mute it", "mute, please", "mute and deafen", "mute while I eat".
        Nobody=new(@"^(?:(?:it|this|that|button|switch|off|on|my|the|audio|sound|please|now|again|quickly|here|too|thanks|thank you|right away|real quick|discord|teams|zoom|webex|skype|slack|obs)\b ?)*(?:(?:and|or|then|so|because|when|while|if|until|till|for|in|on|before|after|during|but)\b.*)?$",Opt),
        Self=new(@"\b(?:me|myself|mic|mike|microphone)\b",Opt);
    /// <summary>Programs with a switch of their own for the microphone. The one of Windows silences it for all of them, and for GODVIEW.</summary>
    internal static bool HasOwnMic(string process)=>Talks.IsMatch(process) || process=="obs64";
    static readonly Regex Talks=new(@"^(?:discord\w*|teams|ms-teams|zoom|webex\w*|slack|skype|teamspeak\w*|mumble|telegram|whatsapp[\w.]*)$",Opt);
    /// <summary>Messengers, where chats can be muted as well.</summary>
    internal static bool ForChats(string process)=>Regex.IsMatch(process,@"^(?:slack|skype|telegram|whatsapp[\w.]*)$",Opt);
    // "Mute (Ctrl + Shift + M)" is "mute". Kept here, so that the second look needs nothing of the window code.
    static string Bare(string label)=>Regex.Replace(Regex.Replace(Regex.Replace(label,@"[^\p{L}\p{N}]+"," ").Trim(),@" (?:keyboard shortcut )?(?:(?:ctrl|control|alt|shift|windows) )+(?:[a-z0-9]|f\d\d?|space)$","",Opt),@" (?:button|link|menu item|check ?box|option)$","",Opt);
    /// <summary>What was to be muted, when this button would silence the person's own microphone instead. Null when they fit.</summary>
    internal static string? Of(string asked,string process,string label)
    {
        if(!Talks.IsMatch(process) || !Regex.IsMatch(Bare(label),@"^(?:un)?mute(?: (?:my )?(?:mic|microphone|myself|me|audio))?$",Opt))return null;
        if(Other.Match(Regex.Replace(asked,@"\bfor me\b","",Opt)) is not {Success:true} m || Self.IsMatch(m.Groups["x"].Value))return null;
        // "Mute Anna": whatever isn't the person or the microphone is somebody or something else. No list of names could hold them all.
        string x=Regex.Replace(m.Groups["x"].Value,@"[^\p{L}\p{N}'’]+"," ").Trim();
        if(Nobody.IsMatch(x))return null;
        x=Regex.Replace(x,@"^(?:(?:the|this|that|a|an|my|our|all) )+","",Opt);
        x=Regex.Replace(x,@" (?:please|now|for|in|on|and|then|while|until|from|here)\b.*$","",Opt);
        return x is ""?null:x;
    }
}
