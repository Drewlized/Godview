using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Short meanings and spelling, from a word list on this PC. The meanings come from WordNet, see wordnet-license.txt.</summary>
internal static class WordMeanings
{
    const RegexOptions Opt=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    // Unpacked once, only after the first question. About five megabytes as text, so it is searched as bytes.
    static readonly Lazy<byte[]> list=new(()=>{
        using var packed=typeof(WordMeanings).Assembly.GetManifestResourceStream("words.br");
        if(packed==null)return [];
        using var open=new BrotliStream(packed,CompressionMode.Decompress);using var all=new MemoryStream(5500000);
        open.CopyTo(all);return all.ToArray();
    });
    const string Lead=@"^(?:(?:can|could|would) you )?(?:please )?(?:tell me |explain )?";

    /// <summary>The word that is asked about, or null.</summary>
    internal static string? Asked(string cmd)
    {
        string s=Regex.Replace(cmd.Trim().Replace('’','\''),@"[?!.\s]+$","",Opt);
        if(s.Length>90)return null;
        const string word=@"[""“']?(?:the word |the term )?[""“']?(?<w>[a-z]+(?:-[a-z]+)?)[""”']?";
        var m=Regex.Match(s,Lead+@"(?:define "+word+"|what(?: does|'s| is) "+word+@" (?:mean|meaning)|what "+word+@" means|(?:what's |what is |give me )?(?:the |a )?(?:exact )?(?:definition|meaning|dictionary definition) (?:of|for) "+word+"|(?:get|give|find) me the (?:definition|meaning) of "+word+"|look (?:up )?"+word+" (?:up )?in (?:the |a )?dictionary)$",Opt);
        if(!m.Success)return null;
        string w=m.Groups["w"].Value.ToLowerInvariant();
        return w is "this" or "that" or "it" or "these" or "those" or "he" or "she" or "they" or "you" or "i" or "we" or "me" or "here" or "what" or "one" or "screen" or "button" or "life"?null:w;
    }
    internal static string? Read(string cmd)=>Asked(cmd) is {} word?Meaning(word):Thing(cmd);
    /// <summary>"What is a transistor", when the list has exactly one meaning for it.</summary>
    static string? Thing(string cmd)
    {
        var m=Regex.Match(cmd.Trim().TrimEnd('?','.','!'),@"^what(?:'s| is|’s) an? (?<w>[a-z]{3,})$|^what exactly is an? (?<w>[a-z]{3,})$",Opt);
        if(!m.Success)return null;
        string w=m.Groups["w"].Value.ToLowerInvariant();
        return Row(w) is {} row && !row.Contains('\t')?$"{(w[0] is 'a' or 'e' or 'i' or 'o' or 'u'?"An":"A")} {w} is {row[1..]}.":null;
    }

    /// <summary>A word of everyday language. Names of people and places are in the list too, with a year or a country, and don't count.</summary>
    internal static bool Ordinary(string word)=>Regex.IsMatch(word,"^[a-z]+$",Opt) && word.ToLowerInvariant() is var w && new[]{w,Regex.Replace(w,"(?:s|ed|ing|d|er)$",""),Regex.Replace(w,"ing$","e")}.Any(x=>x.Length>1 && Row(x) is {} row &&
        !Regex.IsMatch(row.Split('\t')[0],@"\b1[0-9]{3}\b|\bborn\b|^n(?:(?:the|a|an) )?(?:[A-Z][a-z]+ )+(?:\w+ )*(?:who|writer|poet|painter|composer|physicist|chemist|psychiatrist|philosopher|statesman|politician|actor|actress|singer)\b|\b(?:city|town|river|country|state) (?:in|of)\b",RegexOptions.CultureInvariant));

    static string? Row(string word)
    {
        var data=list.Value.AsSpan();var key=Encoding.ASCII.GetBytes(word+"\t");
        int low=0,high=data.Length;
        while(low<high){
            int at=(low+high)/2;
            while(at>low && data[at-1]!=10)at--;
            int end=data[at..].IndexOf((byte)10);end=end<0?data.Length:at+end;
            var line=data[at..end];int tab=line.IndexOf((byte)9);
            if(tab<0)return null;
            int order=line[..tab].SequenceCompareTo(key.AsSpan(0,key.Length-1));
            if(order==0)return Encoding.UTF8.GetString(line[(tab+1)..]);
            if(order<0)low=end+1;else high=at;
        }
        return null;
    }
    internal static string? Meaning(string word)
    {
        foreach(string w in Forms(word).Distinct()){
            if(w.Length<2 || Row(w) is not {} row)continue;
            var senses=row.Split('\t').Select(x=>x[1..]).ToArray();
            string name=char.ToUpperInvariant(w[0])+w[1..];
            return senses.Length==1?$"{name} means {senses[0]}.":$"{name} can mean {senses[0]}. It can also mean {senses[1]}.";
        }
        return null;
    }
    // "Mitigated" and "berries" are in the list as "mitigate" and "berry".
    static IEnumerable<string> Forms(string w)
    {
        yield return w;
        if(w.EndsWith("ies"))yield return w[..^3]+"y";
        if(w.EndsWith("es"))yield return w[..^2];
        if(w.EndsWith('s') && !w.EndsWith("ss"))yield return w[..^1];
        if(w.EndsWith("ied"))yield return w[..^3]+"y";
        foreach(string end in new[]{"ed","ing"})if(w.EndsWith(end) && w.Length>end.Length+2){
            string stem=w[..^end.Length];
            yield return stem+"e";yield return stem;
            if(stem[^1]==stem[^2])yield return stem[..^1];
        }
    }

    // ---- Spelling ----------------------------------------------------------------------------
    internal static string? Spell(string cmd)
    {
        string s=Regex.Replace(cmd.Trim().Replace('’','\''),@"[?!.\s]+$","",Opt);
        if(s.Length>80)return null;
        const string what=@"[""“']?(?:the word |the name )?[""“']?(?<w>[\p{L}][\p{L}' -]*?)[""”']?(?: for me)?";
        var m=Regex.Match(s,Lead+"(?:how (?:do (?:you|i|we)|to|would you) spell "+what+"|how(?:'s| is| do they) "+what+" spelled|(?:what's |what is )?the (?:correct |right )?spelling (?:of|for) "+what+"|spell(?: out)? "+what+")$",Opt);
        if(!m.Success)return null;
        string w=m.Groups["w"].Value.Trim();
        if(w.Split(' ').Length>3 || Regex.IsMatch(w,@"^(?:it|this|that|check|checker|checking|out|them|these|those|my|your|his|her|everything|correctly|right|better|a word|words?)\b",Opt))return null;
        string letters=string.Join(", ",w.Split(' ').Select(part=>string.Join("-",part.Where(c=>char.IsLetter(c) || c is '\'').Select(c=>c=='\''?"apostrophe":char.ToUpperInvariant(c).ToString()))));
        return $"{string.Join(" ",w.Split(' ').Select(x=>char.ToUpperInvariant(x[0])+x[1..]))} is spelled {letters}.";
    }
}
