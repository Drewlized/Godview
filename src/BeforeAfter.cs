using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// One short sentence that says how things were before a big job, so a surprise is noticed at once. It is added to a reply
/// that is there anyway. It never asks anything itself. "What changed?" gives a few more examples of the last job. Pure code.
/// </summary>
internal static class BeforeAfter
{
    /// <summary>Off unless ORBIT_BEFORE_AFTER is 1.</summary>
    internal static bool On {get;set;}=Environment.GetEnvironmentVariable("ORBIT_BEFORE_AFTER")=="1";
    /// <summary>From here on a job is big: this many places or letters in a text.</summary>
    internal const int Places=3,Letters=200;
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;

    /// <summary>For the end of the reply about a text. Each place is shown with a word on both sides.</summary>
    internal static string Of(string before,TextChange[] changes){
        if(!On || changes.Length==0 || changes.Length<Places && changes.Sum(c=>Math.Max(c.Length,c.New.Length))<Letters)return "";
        // Something that moved, or a part that is gone: how the text begins says most.
        var plain=changes.OrderBy(c=>c.Start).FirstOrDefault(c=>c.Length>0 && c.New!="" && c.Length<=60 && c.New.Length<=60);
        if(plain!=null){
            var (was,now)=Around(before,plain);
            return $" For example, {Quote(was)} is now {Quote(now)}.";
        }
        string after=before;
        foreach(var c in changes.OrderByDescending(c=>c.Start))after=after[..c.Start]+c.New+after[(c.Start+c.Length)..];
        string first=Begin(before),then=Begin(after);
        return first==then || then==""?$" The text had {Words(before)} words and now has {Words(after)}.":$" The text began with {Quote(first)}. Now it begins with {Quote(then)}.";
    }
    /// <summary>"What changed?" or "show me before and after". The whole request must be that.</summary>
    internal static bool Asks(string cmd){
        string q=Regex.Replace(cmd.ToLowerInvariant().Replace("’","'").Replace("'",""),@"[^\p{L}\p{N}]+"," ").Trim();
        q=Regex.Replace(q,@"^(?:(?:okay|ok|so|and|now|wait|please|hey|godview|(?:can|could|would|will) you) )+|(?: (?:please|now|again|for me|godview))+$","");
        return Regex.IsMatch(q,@"^(?:(?:show|tell) me )?(?:(?:the |a )?before and after|what (?:did you|you) (?:just )?(?:change|changed)|what (?:has )?changed|what (?:it|that|they|this) (?:was|were) before|what (?:was|were) (?:it|that|they|this) before|how (?:was|were) (?:it|that|they) before|how (?:it|that|they) (?:was|were) before)$",Options);
    }
    /// <summary>A few examples of a job that is over. Null when nothing in it has a before and an after.</summary>
    internal static string? Tell(UndoJob job){
        var said=new List<string>();var steps=job.Steps;
        foreach(var s in steps.Where(s=>s.Kind=="text" && s.Before!=null && s.After!=null && s.Before!=s.After)){
            var d=TextEdit.Difference(s.Before!,s.After!);
            var (was,now)=Around(s.Before!,d);
            said.Add(was==""?$"{Quote(now)} is new.":now==""?$"{Quote(was)} is gone.":$"{Quote(was)} is now {Quote(now)}.");
        }
        if(said.Count==0)return null;
        return string.Join(" ",said.Take(4))+(said.Count>4?$" {said.Count-4} more changes.":"");
    }

    /// <summary>The changed words with one word on each side, without crossing a line.</summary>
    static (string Was,string Now) Around(string text,TextChange c){
        int left=c.Start,right=c.Start+c.Length;
        // To the ends of the word that changed, then one more word, but never over a line end.
        int Back(int at){while(at>0 && !char.IsWhiteSpace(text[at-1]) && c.Start-at<30)at--;return at;}
        int On(int at){while(at<text.Length && !char.IsWhiteSpace(text[at]) && at-c.Start-c.Length<30)at++;return at;}
        left=Back(left);right=On(right);
        if(left>0 && text[left-1]==' ')left=Back(left-1);
        if(right<text.Length && text[right]==' ')right=On(right+1);
        string lead=text[left..c.Start],tail=text[(c.Start+c.Length)..right];
        return ((lead+text.Substring(c.Start,c.Length)+tail).Trim(),(lead+c.New+tail).Trim());
    }
    static string Begin(string text)=>string.Join(' ',text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Take(4));
    static int Words(string text)=>text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Length;
    static string Quote(string s)=>$"“{TextEdit.Clip(s)}”";
}
