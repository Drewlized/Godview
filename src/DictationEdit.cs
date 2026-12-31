using System;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;

// "Make that two sentences", "delete the last two words", "make that a question": changes to what was just dictated.
// It works only on the text of this dictation, and only on its last sentence or two.
internal static class DictationEdit
{
    const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Number="one|two|three|four|five|six|seven|eight|nine|ten|[1-9]|10",That="(?:that|it|this|the last (?:one|sentence|part))";
    static readonly Regex split=new($@"^(?:make {That} (?:in)?to |make {That} |split {That} (?:up )?(?:in(?:to)? )|break {That} (?:up )?(?:in(?:to)? ))(?:two|2|separate|two separate) sentences$|^split {That}(?: up)?$",Any);
    static readonly Regex join=new($@"^(?:make {That} (?:in(?:to)? )?(?:all )?|join {That} (?:in(?:to)? )?|turn {That} into )(?:one|1|a single) sentence$|^join (?:them|those|these|the last two sentences)(?: together)?$",Any);
    static readonly Regex words=new($@"^(?:scratch|delete|undo|strike|erase|remove|take (?:back|out)) (?:the|that|my) last (?:(?<n>{Number}) )?words?$",Any);
    static readonly Regex ask=new($@"^(?:make {That} |turn {That} into )a question$|^(?:put|add|make {That}|with) (?:a )?question mark(?: (?:there|at the end|on {That}|behind {That}))?$",Any);
    static readonly Regex shout=new($@"^(?:put|add) (?:an )?exclamation (?:mark|point)(?: (?:there|at the end|on {That}|behind {That}))?$",Any);
    static readonly Regex large=new($@"^capitali[sz]e (?:that|it|this|(?:the|that) last word)$",Any);
    static readonly Regex lead=new(@"^(?:(?:no|okay|ok|please|and|now|wait|sorry|actually|can you|could you) )+|(?: please| instead)+$",Any);
    static string Plain(string said)=>lead.Replace(said,"").Trim();
    internal static bool Is(string said)=>Plain(said) is var q && (split.IsMatch(q) || join.IsMatch(q) || words.IsMatch(q) || ask.IsMatch(q) || shout.IsMatch(q) || large.IsMatch(q));
    /// <summary>The changed text, or the same one when the change doesn't fit.</summary>
    internal static string Apply(string text,string said){
        string q=Plain(said),end=text[text.TrimEnd(' ').Length..];text=text.TrimEnd(' ');
        if(text.Length==0)return text+end;
        if(words.Match(q) is {Success:true} w)return Shorter(text,Count(w.Groups["n"].Value));
        if(ask.IsMatch(q))return text.TrimEnd('.','!','?',',')+"?"+end;
        if(shout.IsMatch(q))return text.TrimEnd('.','!','?',',')+"!"+end;
        if(large.IsMatch(q)){int at=text.LastIndexOfAny([' ','\n'])+1;while(at<text.Length && !char.IsLetter(text[at]))at++;return at<text.Length?text[..at]+DictationText.Upper(text[at..])+end:text+end;}
        return (split.IsMatch(q)?Split(text):join.IsMatch(q)?Join(text):text)+end;
    }
    static int Count(string n)=>n==""?1:int.TryParse(n,out int d)?d:Array.IndexOf("one two three four five six seven eight nine ten".Split(' '),n.ToLowerInvariant())+1;
    static string Shorter(string text,int n){
        for(;n>0;n--){text=text.TrimEnd();int at=text.LastIndexOfAny([' ','\n']);text=at<0?"":text[..(text[at]=='\n'?at+1:at)];}
        return text.TrimEnd(',',';',':');
    }
    // Where the last sentence begins.
    static int Last(string text){
        var m=Regex.Matches(text[..^1],@"(?<!\b(?:Mr|Mrs|Ms|Dr|Prof|St|vs|e\.g|i\.e))[.?!][”""')]?\s+|\n");
        return m.Count==0?0:m[^1].Index+m[^1].Length;
    }
    const string Subject=@"(?:I|I['’]\w+|you|he|she|it|we|they|there|this|that|these|those|the|my|your|his|her|our|their|nobody|everybody|everyone|someone|\p{Lu}\w+)(?:['’]\w+)?";
    static string Split(string text){
        int from=Last(text);string s=text[from..];double middle=s.Length/2.0;
        // A new thought begins behind "and", "but" or "so" when somebody or something follows. Otherwise at a comma.
        var at=Regex.Matches(s,$@"(?<cut>,?\s+)(?<word>and then|and|but|so|because|then|which means)\s+(?={Subject}\s)",RegexOptions.CultureInvariant).ToArray();
        if(at.Length==0)at=Regex.Matches(s,$@"(?<cut>,\s+)(?={Subject}\s)",RegexOptions.CultureInvariant).ToArray();
        if(at.Length==0)at=Regex.Matches(s,@"(?<cut>,?\s+)(?<word>and|but|so|because)\s+(?=\w)",RegexOptions.CultureInvariant).ToArray();
        if(at.Length==0)return text;
        var m=at.OrderBy(x=>Math.Abs(x.Index-middle)).First();
        string word=m.Groups["word"].Value,rest=s[(m.Index+m.Length)..];
        rest=word is "" or "and"?rest:(word=="and then"?"then":word)+" "+rest;
        return text[..from]+s[..m.Index]+". "+DictationText.Upper(rest);
    }
    static string Join(string text){
        int second=Last(text);if(second==0 || text[second-1]=='\n')return text;
        string head=text[..second].TrimEnd().TrimEnd('.','!','?'),rest=text[second..];
        string first=rest.Split(' ')[0];
        if(Regex.IsMatch(first,@"^(?:And|But|So|Because|Then|Or)$"))return head+(first=="Because"?" ":", ")+char.ToLowerInvariant(rest[0])+rest[1..];
        // A name or "I" stays large.
        bool small=Regex.IsMatch(first,@"^(?:You|He|She|It|We|They|There|This|That|These|Those|The|My|Your|His|Her|Our|Their|A|An|If|When|Maybe|Please|In|On|At|For|Nobody|Everybody|Everyone|Can|Could|Do|Is|Are)(?:['’]\w+)?$");
        return head+" and "+(small?char.ToLowerInvariant(rest[0])+rest[1..]:rest);
    }
}
