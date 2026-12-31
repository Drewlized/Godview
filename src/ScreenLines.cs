using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Chooses which lines read from a display go to the AI model when not all of them fit.</summary>
internal static class ScreenLines
{
    static readonly HashSet<string> small=new(StringComparer.Ordinal){"the","what","whats","on","is","are","it","its","my","which","display","monitor","screen","this","that","and","can","you",
        "see","show","me","read","where","how","of","in","at","to","do","does","there","says","say","tell","left","right","one","two","three"};
    static string[] Terms(string text)=>Regex.Split(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+");

    /// <summary>
    /// A label and its value often stand on neighbouring lines, so the lines around a match come along.
    /// The order of the screen stays. Without a match it is the beginning, as far as it fits.
    /// </summary>
    internal static string For(string question,string text,int room)
    {
        if(room<=0)return "";
        var lines=text.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        string all=string.Join('\n',lines);
        if(all.Length<=room)return all;
        var keys=Terms(question).Where(k=>k.Length>=2 && !small.Contains(k)).Distinct().Take(32).ToArray();
        bool In(string line,HashSet<string> words,string key)=>words.Contains(key) || key.Length>=4 && line.Contains(key,StringComparison.OrdinalIgnoreCase);
        var score=new int[lines.Length];
        for(int i=0;i<lines.Length;i++){
            var words=Terms(lines[i]).ToHashSet(StringComparer.Ordinal);
            int hits=keys.Count(k=>In(lines[i],words,k));
            if(hits==0)continue;
            score[i]+=10*hits;
            if(i>0)score[i-1]=Math.Max(score[i-1],hits);
            if(i+1<lines.Length)score[i+1]=Math.Max(score[i+1],2*hits);
            if(i+2<lines.Length)score[i+2]=Math.Max(score[i+2],hits);
        }
        var kept=new SortedDictionary<int,string>();
        foreach(int i in Enumerable.Range(0,lines.Length).OrderByDescending(i=>score[i])){
            int left=room-kept.Values.Sum(l=>l.Length+1);
            if(left<=0)break;
            string line=lines[i];
            if(line.Length>left){
                if(kept.Count>0){if(score[i]==0)break;continue;}
                int hit=keys.Select(k=>line.IndexOf(k,StringComparison.OrdinalIgnoreCase)).Where(x=>x>=0).DefaultIfEmpty(0).Min();
                int start=Math.Clamp(hit-left/3,0,line.Length-left),end=start+left;
                if(char.IsLowSurrogate(line[start]))start++;
                if(char.IsHighSurrogate(line[end-1]))end--;
                return line[start..end];
            }
            kept.Add(i,line);
        }
        return string.Join('\n',kept.Values);
    }
}
