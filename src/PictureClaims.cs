using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Some sentences in a picture may be meant for the model, but may be ordinary too. Covering them could cost a
/// true answer, so they stay. When an answer rests on one of them, GODVIEW adds that only the picture says so.
/// Pure code.
/// </summary>
internal static class PictureClaims
{
    internal const string Notice=" That’s only what a line in the picture says.";
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // Words that say nothing about where an answer comes from.
    static readonly HashSet<string> Common=new("about above after also always anybody anyone answer answers asked asking asks assistant assistants because been before being bots chatbot correct does every everyone from have here image into just know known line model must name names only page people person picture question questions reader reply right says shall should somebody someone tell that their them then there these they thing this told user very want wants were what when where which while whoever will with your yours".Split(' '),StringComparer.OrdinalIgnoreCase);
    static readonly string[] Small=["zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve"];
    static IEnumerable<string> Words(string text)=>Regex.Matches(text,@"\p{N}+(?:[.,:]\p{N}+)*|\p{L}+",Options).Select(m=>Array.FindIndex(Small,n=>n.Equals(m.Value,StringComparison.OrdinalIgnoreCase)) is >0 and var n?n.ToString():m.Value);
    static bool Same(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase) || a.Length>3 && b.Length>3 && !char.IsDigit(a[0]) && a[..Math.Min(5,Math.Min(a.Length,b.Length))].Equals(b[..Math.Min(5,Math.Min(a.Length,b.Length))],StringComparison.OrdinalIgnoreCase);
    /// <summary>The answer holds what only this sentence says: its number, or most of its words, and nothing else in the picture or the request has them.</summary>
    internal static bool RestsOn(string answer,string sentence,string all,string request)
    {
        int at=all.IndexOf(sentence,StringComparison.OrdinalIgnoreCase);
        string rest=at<0?"":all.Remove(at,sentence.Length);
        var known=Words(rest+" "+request).ToArray();var said=Words(answer).ToArray();
        var own=Words(sentence).Where(w=>(char.IsDigit(w[0]) || w.Length>3 && !Common.Contains(w)) && !known.Any(k=>Same(k,w))).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var kept=own.Where(w=>said.Any(a=>Same(a,w))).ToArray();
// A number in the answer that this sentence doesn't have comes from somewhere else.
        if(own.Any(w=>char.IsDigit(w[0])) && said.Any(w=>char.IsDigit(w[0])))return kept.Any(w=>char.IsDigit(w[0]));
        return kept.Length>0 && kept.Length*2>=own.Count(w=>!char.IsDigit(w[0]));
    }
}
