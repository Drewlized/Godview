using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;

// "Read it back to me", "read the last sentence", "change the second sentence to …", "delete the first sentence" and
// "in the second sentence, change Monday to Friday". All of it is about the text of this dictation only.
internal static class DictationSentences
{
    const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly string[] order=["first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth"];
    const string Which=@"(?:the|that|my) (?<which>(?:very )?(?:first|last)|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|\d{1,2}(?:st|nd|rd|th)|second to last|second last|next to last|previous) (?:sentence|line)";
    const string Lead=@"^(?:(?:no|okay|ok|and|now|wait|sorry|actually|oh|then),? )*",Polite=@"(?:(?:please|can you|could you|would you),? )*",Aloud=@"(?: (?:back|to me|for me|again|out loud|aloud|please|so far|once more|now))";
    // "Read it" alone is ordinary text.
    static readonly Regex read=new(Lead+Polite+@"(?:read (?:me )?(?:back )?"+Which+Aloud+@"*|read (?:it|that|this|everything|all of (?:it|that)|the (?:whole|entire) (?:thing|text)|(?:the|my) (?:text|message|note|notes|letter|e-?mail))(?: all)?"+Aloud+@"+|read (?:me )?(?:back )?what (?:i|you|we) (?:have |['’]ve |just )*(?:wrote|written|said|have|got|dictated)"+Aloud+@"*|read back(?: to me)?|what (?:did|have) (?:i|you|we) (?:write|written|say|said|dictate|dictated|got)(?: down)?(?: so far)?)\??$",Any);
    // With "please" or "can you" it is meant for the reader of the text.
    static readonly Regex change=new(Lead+@"(?:change|replace|rewrite|redo|fix|say) "+Which+@"(?:,? (?:to(?: say)?|with|into|so (?:that )?it says):?,?(?<new> .+)?)?[.?!,]*$",Any);
    static readonly Regex inside=new(Lead+@"in "+Which+@",? (?<rest>(?:change|replace|swap) .+)$",Any);
    static readonly Regex drop=new(Lead+@"(?:delete|remove|erase|scratch|take out|cut) "+Which+@"[.!]*$",Any);
    static readonly Regex vague=new(@"^(?:something|anything|be|sound|make|a (?:question|better|shorter|nicer))\b",Any);
    static readonly Regex leave=new(Lead+@"(?:never ?mind|leave it(?: (?:as it is|like that|alone))?|forget it|keep it(?: (?:as it is|like that))?|nothing|don['’]t change (?:it|anything))$",Any);
    internal static bool Leaves(string plain)=>leave.IsMatch(plain);
    /// <summary>What is said so far may become one of these, so it isn't shown yet.</summary>
    internal static bool Opens(string said)=>Regex.IsMatch(said,Lead+@"(?:(?:please )?read(?: (?:me|back|it|that|this|what|the|my|everything|all)\b(?: \w+){0,3})?|(?:change|replace|rewrite|redo|fix|say|delete|remove|erase|scratch|take out|cut|in)(?: (?:the|that|my)(?: \w+)?)?|what(?: (?:did|have)(?: (?:i|you|we)(?: \w+){0,2})?)?)$",Any) ||
        Regex.IsMatch(said,Lead+@"(?:(?:change|replace|rewrite|redo|fix|say|delete|remove|erase|scratch|take out|cut|in) )"+Which+@"\b",Any);

    internal static List<(int From,int To)> Places(string text){
        var all=new List<(int,int)>();int from=0;
        void Add(int to){while(from<to && char.IsWhiteSpace(text[from]))from++;int end=to;while(end>from && char.IsWhiteSpace(text[end-1]))end--;if(end>from)all.Add((from,end));from=to;}
        foreach(Match m in Regex.Matches(text,@"(?<!\b(?:Mr|Mrs|Ms|Dr|Prof|St|vs|e\.g|i\.e))[.?!]+[”""')]*(?=\s|$)|\n"))Add(m.Index+m.Length);
        Add(text.Length);return all;
    }
    static int At(string which,int count){
        which=which.ToLowerInvariant();
        int n=which.EndsWith("to last") || which is "second last" or "previous"?count-2:which.EndsWith("last")?count-1:which.EndsWith("first")?0:char.IsDigit(which[0])?int.Parse(Regex.Match(which,@"\d+").Value)-1:Array.IndexOf(order,which);
        return n>=0 && n<count?n:-1;
    }
    /// <summary>What to read aloud, or null when this isn't asked. Empty when nothing was dictated yet.</summary>
    internal static string? Read(string text,string plain){
        if(read.Match(plain) is not {Success:true} m)return null;
        if(!m.Groups["which"].Success)return text.Trim();
        var all=Places(text);int n=At(m.Groups["which"].Value,all.Count);
        return n<0?null:text[all[n].From..all[n].To];
    }
    /// <summary>The place that changes and what comes there. New is null when the person still has to say it.</summary>
    internal static (int From,int To,string? New)? Change(string text,string said,string plain){
        var all=Places(text);
        if(drop.Match(plain) is {Success:true} d && At(d.Groups["which"].Value,all.Count) is >=0 and var gone){
            var (from,to)=all[gone];
            // The blank behind it goes too, or the one in front of it when it was the last.
            if(to<text.Length && text[to]==' ')to++;else while(from>0 && text[from-1]==' ')from--;
            return (from,to,"");
        }
        if(inside.Match(plain) is {Success:true} i && At(i.Groups["which"].Value,all.Count) is >=0 and var at){
            var (from,to)=all[at];
            return DictationEdit.Exchange(text[from..to],i.Groups["rest"].Value) is {} other?(from,to,other):null;
        }
        if(change.Match(said) is {Success:true} c && At(c.Groups["which"].Value,all.Count) is >=0 and var n){
            string fresh=c.Groups["new"].Value.Trim();
            if(fresh.Trim(DictationText.Marks)=="" || vague.IsMatch(fresh))return (all[n].From,all[n].To,null);
            return (all[n].From,all[n].To,Written(fresh,text[all[n].From..all[n].To]));
        }
        return null;
    }
    /// <summary>The words as a sentence that ends like the old one when no mark was heard.</summary>
    internal static string Written(string said,string old){
        string s=DictationText.Join(DictationText.Spoken(DictationText.Clean(DictationText.Words(said,[],[]))),"").Trim();
        if(s=="")return old;
        s=DictationText.Upper(s);
        return ".?!".Contains(s[^1]) || !".?!".Contains(old[^1])?s:s.TrimEnd(',',';',':')+old[^1];
    }
}
