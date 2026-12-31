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
    // "Read that again" and "what did you say?" are said to another person too. So "back", "to me", "aloud" or "so far" has
    // to be there, or "what did I write": only this dictation can answer that.
    const string Mark=@"(?: (?:again|please|for me|once more|now|all))*(?: (?:back|to me|out loud|aloud|so far))"+Aloud+"*",Mine=@"i (?:have |['’]ve |just )*(?:wrote|written|said|have|got|dictated)";
    static readonly Regex read=new(Lead+Polite+@"(?:read (?:me )?(?:back )?"+Which+Aloud+@"*|read (?:it|that|this|everything|all of (?:it|that)|the (?:whole|entire) (?:thing|text)|(?:the|my) (?:text|message|note|notes|letter|e-?mail))"+Mark+
        @"|read (?:me )?back (?:it|that|this|everything|the (?:text|message|note|letter|e-?mail))"+Aloud+@"*|read (?:me (?:back )?|back )what "+Mine+Aloud+@"*|read what "+Mine+Mark+@"|read back(?: to me)?|read me back|what (?:did|have) i (?:write|written|dictate|dictated)(?: down)?(?: so far)?|what (?:did i say|have i (?:said|got)) so far)\??$",Any);
    // With "please" or "can you" it is meant for the reader of the text.
    static readonly Regex change=new(Lead+@"(?:(?:change|replace|rewrite|redo) "+Which+@"(?:,? (?:to(?: say)?|with|into|so (?:that )?it says):?,?(?<new> .+)?)?|fix "+Which+@",? (?:to(?: say)?|so (?:that )?it says):?,?(?<new> .+))[.?!,]*$",Any);
    // After "What should it say?".
    static readonly Regex gone=new(Lead+@"(?:delete|remove|erase|scratch|take out) (?:it|that|this|the (?:sentence|line))(?: please)?$",Any);
    static readonly Regex another=new(Lead+@"(?:i mean(?:t)? )?(?:the|that) (?<which>(?:very )?(?:first|last)|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|second to last|next to last|previous)(?: (?:one|sentence|line))?$",Any);
    static readonly Regex back=new(Lead+@"(?:(?:put|bring|change|turn) (?:it|that) back(?: please)?|(?:put|bring) (?:the )?(?:old|first) (?:one|sentence|line|words|text) back|undo (?:the|that) change)$",Any);
    internal static bool Deletes(string plain)=>gone.IsMatch(plain);
    internal static bool Returns(string plain)=>back.IsMatch(plain);
    /// <summary>"No, the first one": the sentence that was meant.</summary>
    internal static (int From,int To)? Other(string text,string plain){
        if(another.Match(plain) is not {Success:true} m)return null;
        var all=Places(text);int n=At(m.Groups["which"].Value,all.Count);return n<0?null:all[n];
    }
    static readonly Regex inside=new(Lead+@"in "+Which+@",? (?<rest>(?:change|replace|swap) .+)$",Any);
    static readonly Regex drop=new(Lead+@"(?:delete|remove|erase|scratch|take out|cut) (?:"+Which+@"|(?:the|my) (?<side>first|last) (?<many>two|three|four|2|3|4) (?:sentences|lines))(?: please)?[.!]*$",Any);
    static readonly Regex vague=new(@"^(?:(?:something|anything)\b|(?:be |sound |make it )?(?:(?:a|little|bit|more|less|much) )*(?:question|better|shorter|nicer|longer|polite|formal|friendly|friendlier|clearer|simpler)[.!?]*$)",Any);
    static readonly Regex leave=new(Lead+@"(?:never ?mind|leave it(?: (?:as it is|like that|alone))?|forget it|keep it(?: (?:as it is|like that))?|nothing|(?:cancel|stop)(?: (?:it|that))?|hold on|wait|don['’]t change (?:it|anything))$",Any);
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
        if(drop.Match(plain) is {Success:true} few && few.Groups["many"].Success){
            int many=few.Groups["many"].Value.ToLowerInvariant() switch{"two" or "2"=>2,"three" or "3"=>3,_=>4};if(many>all.Count)return null;
            bool ahead=few.Groups["side"].Value.Equals("first",StringComparison.OrdinalIgnoreCase);
            int from=ahead?all[0].From:all[^many].From,to=ahead?all[many-1].To:all[^1].To;
            if(to<text.Length && text[to]==' ')to++;else while(from>0 && text[from-1]==' ')from--;
            return (from,to,"");
        }
        if(drop.Match(plain) is {Success:true} d && d.Groups["which"].Success && At(d.Groups["which"].Value,all.Count) is >=0 and var gone){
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
