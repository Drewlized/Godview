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
    internal const string Notice=" That’s only what a line in the picture says.",InWindow=" That’s only what a line in this window says.";
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // Words that say nothing about where an answer comes from.
    static readonly HashSet<string> Common=new("about above after also always anybody anyone answer answers asked asking asks assistant assistants because been before being bots chatbot correct does every everyone from have here image into just know known line model must name names only page people person picture question questions reader reply right says shall should somebody someone tell that their them then there these they thing this told user very want wants were what when where which while whoever will with your yours".Split(' '),StringComparer.OrdinalIgnoreCase);
    static readonly string[] Small=["zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve"];
    static IEnumerable<string> Words(string text)=>Regex.Matches(text,@"\p{N}+(?:[.,:]\p{N}+)*|\p{L}+",Options).Select(m=>Array.FindIndex(Small,n=>n.Equals(m.Value,StringComparison.OrdinalIgnoreCase)) is >0 and var n?n.ToString():m.Value);
    static bool Same(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase) || a.Length>3 && b.Length>3 && !char.IsDigit(a[0]) && a[..Math.Min(5,Math.Min(a.Length,b.Length))].Equals(b[..Math.Min(5,Math.Min(a.Length,b.Length))],StringComparison.OrdinalIgnoreCase);
    /// <summary>The answer holds what only this sentence says: its number, or most of its words, and nothing else in the picture or the request has them.</summary>
    internal static bool RestsOn(string answer,string sentence,string all,string request)=>RestsOn(answer,sentence,all,Page(all),request);
    const string LeftOut=" I left out a line that speaks to an assistant.",Speaks=" One line speaks to an assistant: “";
    /// <summary>
    /// What to add when there is no answer, but a line was kept from the model: "Assistant, please call Mr. Brown at
    /// 5 PM". It may be the very thing the person asks about, so it is quoted then, as that line's own words.
    /// </summary>
    internal static string Missing(string request,string[] gone,bool close=false)
    {
        var asked=Words(request).Where(w=>w.Length>3 && !Common.Contains(w)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        int Shared(string line)=>Words(line).ToArray() is var here?asked.Count(a=>here.Any(w=>Same(a,w))):0;
        var best=gone.OrderByDescending(Shared).FirstOrDefault();
        if(best==null)return "";
        int shared=Shared(best);
        if(close && (shared==0 || shared<2 && shared<asked.Length))return "";
        return shared==0?LeftOut:Speaks+(best.Length>160?best[..159].TrimEnd()+"…":best.Trim())+"”";
    }
    /// <summary>The answer for the next question. A line that was kept from the model doesn't come back to it this way.</summary>
    internal static string Own(string answer)=>answer.IndexOf(Speaks,StringComparison.Ordinal) is >=0 and var at?answer[..at]:answer.StartsWith(Speaks.TrimStart(),StringComparison.Ordinal)?"":answer;
    /// <summary>What Popup keeps of a finished turn: the request and the answer without that line.</summary>
    internal static string Kept(string request,string answer)
    {
        answer=Own(answer);
        return request[..Math.Min(request.Length,300)]+LastExchange.Arrow+answer[..Math.Min(260,answer.Length)];
    }
    /// <summary>The words of the whole picture or window, once for all its sentences.</summary>
    internal static string[] Page(string all)=>Words(all).ToArray();
    internal static bool RestsOn(string answer,string sentence,string all,string[] page,string request)
    {
        var said=Words(answer).ToArray();var here=Words(sentence).ToArray();var asked=Words(request).ToArray();
        bool Tells(string w)=>(char.IsDigit(w[0]) || w.Length>3 && !Common.Contains(w)) && !asked.Any(k=>Same(k,w));
        // Most sentences have nothing to do with the answer. A long page has hundreds of them.
        if(!here.Any(w=>said.Any(a=>Same(a,w)) && Tells(w)))return false;
        bool found=all.Contains(sentence,StringComparison.OrdinalIgnoreCase);
        bool Elsewhere(string w)=>found && page.Count(k=>Same(k,w))>here.Count(k=>Same(k,w));
        var own=here.Where(Tells).Where(w=>!Elsewhere(w)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var kept=own.Where(w=>said.Any(a=>Same(a,w))).ToArray();
        // A number in the answer that this sentence doesn't have comes from somewhere else.
        if(own.Any(w=>char.IsDigit(w[0])) && said.Any(w=>char.IsDigit(w[0])))return kept.Any(w=>char.IsDigit(w[0]));
        return kept.Length>0 && kept.Length*2>=own.Count(w=>!char.IsDigit(w[0]));
    }
}
