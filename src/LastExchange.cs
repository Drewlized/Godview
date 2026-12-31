using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// How much of the last exchange may explain the next request.
/// An answer often repeats what a page, an email or a picture said. Those words are not the
/// person's own, so they count only when the person points back to them ("play it"), and a
/// number or an address in them never does. Pure code: no model and no window.
/// </summary>
internal static class LastExchange
{
    internal const string Arrow=" → ";
    // Stands where the answer was. A last exchange without any answer reads as an open request to a small model.
    internal const string Unsaid="(answered)";
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex back=new(@"(?<![\p{L}\p{N}])(?:it|its|that|this|those|these|them|they|their|him|his|her|again|same|one|ones|first|second|third|last|latter|former|other|others|both|he|she|there|more|also|too|instead|"+
        @"eso|esa|ese|esto|esta|este|lo|la|los|las|otra vez|isso|isto|novamente|ça|cela|ceci|celui|encore|das|dies(?:e[rsnm]?)?|es|ihn|sie|nochmal|questo|quello|ancora|dat|dit|het|opnieuw)(?![\p{L}\p{N}])",Options);
    // The parts that identify an account, a code, a person or a place on the web.
    static readonly Regex exact=new(@"\S*(?:\p{N}|@|://|\\)\S*",Options);

    internal static bool PointsBack(string request)=>back.IsMatch(request);
    /// <param name="recent">"request → answer", as Popup keeps it.</param>
    /// <param name="plain">The answer came from the model alone. Nothing from a screen was in it.</param>
    internal static string For(string request,string recent,bool plain)
    {
        int at=recent.IndexOf(Arrow,StringComparison.Ordinal);
        if(plain || at<0)return recent;
        string said=recent[..at];
        return PointsBack(request)?said+Arrow+exact.Replace(recent[(at+Arrow.Length)..],"").Trim():said+Arrow+Unsaid;
    }
}
