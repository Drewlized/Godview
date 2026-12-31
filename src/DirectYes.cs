using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The stricter yes for files, sheets and documents. "Yes, delete them" after "delete these files" is a yes, and so is
/// "yes, keep both" when the button says so. A reply that names anything else, such as one of the files or a time, is not.
/// </summary>
internal static class DirectYes
{
    const string Lead="^(?:(?:yes|yeah|yep|yup|sure|correct|absolutely|definitely|go ahead(?: and)?) )+(?:(?:please|just) )*";
    static string Plain(string text)=>Regex.Replace(WindowsSettings.Words(text),@"\b(?:erase|remove)\b","delete");
    internal static bool Agrees(string reply,string request,string button,bool sends=false)
    {
        // The question showed the message and who gets it. Nothing else can be meant.
        if(sends && Regex.IsMatch(Plain(reply),"^(?:(?:yes|yeah|yep|yup|okay|ok|sure|please|now|just|go ahead and) )*send (?:it|the (?:email|message|mail)|this)(?: (?:now|please|thanks|thank you))*$"))return !WindowsControl.OnlyAsks(reply);
        if(reply.Length>60 || WindowsControl.OnlyAsks(reply))return false;
        string yes=Plain(reply);
        // "Yeah, go ahead" and "yeah, sure". One of these words alone may only mean that the question was heard.
        if(yes.Contains(' ') && Regex.IsMatch(yes+" ",Lead+"$") || Regex.IsMatch(yes,Lead+"do (?:it|that)(?: (?:please|now|thanks|thank you))*$"))return true;
        // After "everything except this one", "all of them" could mean this one too.
        if(Regex.IsMatch(yes,Lead+"(?:all|both)(?: of (?:them|it|those|these))?(?: please)?$"))return !Regex.IsMatch(Plain(request),@"\b(?:except|but|besides|other than|apart from|without|not)\b");
        var said=Regex.Match(yes,Lead+"(.+?)(?: (?:please|now|thanks|thank you))*$");
        if(!said.Success)return false;
        if(said.Groups[1].Value==Plain(button))return true;
        // Only the step that the question is about, and only "it" or "them".
        var step=Regex.Match(said.Groups[1].Value,@"^(\p{L}+) (?:it|them|that|this|these|those)(?: all)?$");
        return step.Success && Regex.IsMatch(Plain(request),@"^(?:(?:please|can|could|would|you|just|hey|godview|okay|ok|so|now|then) )*"+step.Groups[1].Value+@"\b");
    }
    /// <summary>"Yeah, no" and "yes, but don't delete them".</summary>
    internal static bool Refuses(string reply)=>Regex.IsMatch(Plain(reply),"^(?:(?:yes|yeah|yep|well|okay|ok|actually|but) )*(?:no|nope|nah|never mind|do not|dont|don t)\\b");
    /// <summary>What else is asked in "yes, and close Chrome". Only a request that can't be about the question itself.</summary>
    internal static string? AndThen(string reply)
    {
        var m=Regex.Match(reply.Trim(),@"^(?:(?:yes|yeah|yep|yup)[,. ]+)+(?:please[,. ]+)?and (?:then )?((?:open|close|quit|play|pause|turn (?:on|off|up|down)|mute|unmute|minimi[sz]e|maximi[sz]e) .+?)[.!]*$",RegexOptions.IgnoreCase);
        return m.Success && !Regex.IsMatch(m.Groups[1].Value,@"\b(?:it|its|them|that|this|these|those|one|ones|rest|others?|same|and|but|not|instead|only)\b",RegexOptions.IgnoreCase)?m.Groups[1].Value:null;
    }
    /// <summary>"Undo that" straight after a job.</summary>
    internal static bool TakeBack(string cmd)=>Regex.IsMatch(Plain(cmd),"^(?:(?:please|no|actually|wait|okay|ok|now) )*(?:undo(?: (?:that|it|this|the (?:last|whole) (?:job|thing|action|step)|everything))?|(?:put|move) (?:it|them|that|those|everything) back|take (?:it|that) back|reverse (?:it|that))(?: (?:please|now))*$");
    /// <summary>It begins with a yes, and then says more.</summary>
    internal static bool AndMore(string reply)=>Regex.IsMatch(Plain(reply),Lead+".");
}
