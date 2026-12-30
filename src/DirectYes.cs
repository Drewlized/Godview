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
    internal static bool Agrees(string reply,string request,string button)
    {
        if(reply.Length>60 || WindowsControl.OnlyAsks(reply))return false;
        var said=Regex.Match(Plain(reply),Lead+"(.+?)(?: (?:please|now|thanks|thank you))*$");
        if(!said.Success)return false;
        if(said.Groups[1].Value==Plain(button))return true;
        // Only the step that was asked for, and only "it" or "them".
        var step=Regex.Match(said.Groups[1].Value,@"^(\p{L}+) (?:it|them|that|this|these|those)$");
        return step.Success && Regex.IsMatch(Plain(request),@"(?:^(?:(?:please|can|could|would|you|just|hey|godview|okay|ok|so|now) )*|\b(?:and|then) )"+step.Groups[1].Value+@"\b");
    }
    /// <summary>It begins with a yes, and then says more.</summary>
    internal static bool AndMore(string reply)=>Regex.IsMatch(Plain(reply),Lead+".");
}
