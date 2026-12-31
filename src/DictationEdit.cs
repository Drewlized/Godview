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
    // "Change Monday to Tuesday", "not Paul, Peter", "it's spelled S H A U N". Both need a word that was just dictated.
    const string Lead=@"^(?:(?:no|okay|ok|please|and|now|wait|sorry|actually|oh|can you|could you) )*";
    static readonly Regex[] exchange=[
        new(Lead+@"(?<change>change|replace|swap) (?:the (?:word|name|number|day|time) )?(?<old>.+?) (?:to|with|for|by|into) (?<new>.+?)(?: please)?$",Any),
        new(Lead+@"not (?<old>\S+(?: \S+)?) (?:but )?(?<new>\S+)$",Any),
        new(@"^(?:(?:no|wait|sorry|oh) )*(?<new>\S+) not (?<old>\S+)$",Any),
        new(Lead+@"(?:i mean|make (?:that|it)) (?<one>\S+(?: \S+)?)$",Any)];
    static readonly Regex spelled=new(Lead+@"(?:(?:(?:that|it)(?:['’]s| is)|(?:the|his|her|their|my) (?:last )?name is|(?<old>\S+) is) )?(?:spelled|spelt|spell (?:that|it|(?<old>\S+))|written)(?: as| like this| with)? (?<new>\p{L}(?:[ -]+\p{L})+)$",Any);
    internal static bool MayExchange(string said)=>spelled.IsMatch(said) || exchange.Any(x=>x.IsMatch(said));
    /// <summary>The text with one word exchanged. Null when that word was not dictated just before, so the sentence is text.</summary>
    internal static string? Exchange(string text,string said){
        string body=text.TrimEnd(' ');if(body.Length==0)return null;
        int from=Last(body);if(from>0)from=Last(body[..from].TrimEnd()); // The last two sentences.
        if(spelled.Match(said) is {Success:true} s){
            string letters=string.Concat(s.Groups["new"].Value.Where(char.IsLetter)).ToLowerInvariant();
            var words=Regex.Matches(body[from..],@"[\p{L}'’]+").Where(x=>!s.Groups["old"].Success || x.Value.Equals(s.Groups["old"].Value,StringComparison.OrdinalIgnoreCase)).ToArray();
            var best=words.Select((x,i)=>(Word:x,Near:CloseName.Near(x.Value.ToLowerInvariant(),letters)+(char.IsUpper(x.Value[0]) && x.Index>0?.15:0)+i*.001)).OrderByDescending(x=>x.Near).FirstOrDefault();
            if(best.Word==null || best.Near<.45)return null;
            string now=char.IsUpper(best.Word.Value[0])?DictationText.Upper(letters):letters;int at=from+best.Word.Index;
            return text[..at]+now+text[(at+best.Word.Length)..];
        }
        foreach(var form in exchange){
            if(form.Match(said) is not {Success:true} m)continue;
            if(m.Groups["one"].Success){if(Correction.Apply(body,m.Groups["one"].Value,false) is {} one)return one+text[body.Length..];continue;}
            string Written(string x)=>DictationText.Join(DictationText.Clean(x.Split(' ').Select(y=>new SpokenWord(y,0))),"x,").Trim();
            // Numbers are written the way they stand in the text.
            string old=Written(m.Groups["old"].Value),fresh=Written(m.Groups["new"].Value);if(old=="" || fresh=="")continue;
            // "Change the meeting to Tuesday" and "certainly not bad" are ordinary sentences.
            if(!Alike(old,fresh,body[from..]) && (!m.Groups["change"].Success || Many(old)!=Many(fresh) && !Regex.IsMatch(fresh,@"(?<!\w)"+Regex.Escape(old)+@"(?!\w)",Any) || Regex.IsMatch(said,@"\b(?:please|can you|could you)\b",Any) || new[]{old,fresh}.Any(x=>Regex.IsMatch(x,Owned,Any))))continue;
            var there=Regex.Matches(body[from..],@"(?<![\w@])"+Regex.Escape(old)+@"(?![\w@])",Any).LastOrDefault();
            // "Five" may stand there as 5, and the other way round.
            if(there==null && Array.FindIndex(small,x=>x.Equals(old,Same)) is var word && Array.FindIndex(small,x=>x.Equals(fresh,Same)) is var next &&
                (word>=0?word:int.TryParse(old,out int d)?d:-1) is >=0 and <13 and var was && (next>=0?next:int.TryParse(fresh,out int e)?e:-1) is >=0 and <13 and var now){
                bool digits=word>=0;there=Regex.Matches(body[from..],@"(?<![\w@.,:$€£])"+(digits?was+"":small[was])+@"(?![\w@%]|[.,:]\d)",Any).LastOrDefault();
                fresh=digits?now+"":small[now];
            }
            if(there==null || there.Length<2 && !char.IsDigit(there.Value[0]))continue;
            int start=from+there.Index;bool first=start==0 || Regex.IsMatch(body[..start],@"[.?!]\s+$|\n$");
            return text[..start]+(first?DictationText.Upper(fresh):fresh)+text[(start+there.Length)..];
        }
        return null;
    }
    const string Owned=@"^(?:the|an?|my|your|his|her|its|our|their|this|that|these|those|some|something|someone|everything)\b";
    const string Days="monday|tuesday|wednesday|thursday|friday|saturday|sunday|today|tomorrow|tonight|yesterday",Months="january|february|march|april|may|june|july|august|september|october|november|december",
        Parts="morning|noon|afternoon|evening|night|midnight";
    // Words that begin or end an ordinary sentence with "not" in it.
    static readonly Regex common=new(@"^(?!(?:kelly|emily|sally|molly|billy|holly|polly|lily|willy|italy|july|beverly|kimberly|carly|ally|milly|sully|reilly|connolly|donnelly|daly)$)(?:\w+ly|dear|ideally|good|bad|great|enough|really|why|sorry|wait|but|may ?be|though|certainly|definitely|probably|possibly|absolutely|surely|clearly|obviously|honestly|actually|hopefully|usually|really|exactly|just|only|also|even|yet|now|then|so|if|or|and|well|please|yes|no|okay|ok|oh|hey|what|when|where|who|how|because|since|of course|perhaps|again|ever|never|always|much|many|very|too|here|there|him|her|them|us|me|you|it|this|that)$",Any);
    static readonly string[] small="zero one two three four five six seven eight nine ten eleven twelve".Split(' ');
    const StringComparison Same=StringComparison.OrdinalIgnoreCase;
    static int Many(string s)=>s.Split(' ').Length;
    // The same kind of thing: two days, two months, two numbers, two names, or words that sound alike.
    static bool Alike(string old,string fresh,string text){
        if(common.IsMatch(old) || common.IsMatch(fresh))return false;
        foreach(string kind in new[]{Days,Months,Parts})if(Regex.IsMatch(old,$"^(?:{kind})$",Any) && Regex.IsMatch(fresh,$"^(?:{kind})$",Any))return true;
        bool Number(string x)=>x.Split(' ').All(y=>DictationText.IsNumber(y.Trim(DictationText.Marks)) || Regex.IsMatch(y,@"^(?:\W?\d[\d.,:]*(?:st|nd|rd|th|%)?|[ap]\.?m\.?|dollars?|euros?|percent)$",Any)) && x.Split(' ').Any(y=>y.Any(char.IsDigit) || DictationText.IsNumber(y.Trim(DictationText.Marks)));
        if(Number(old) || Number(fresh))return Number(old) && Number(fresh);
        // A name is large in the middle of a sentence too.
        bool large=char.IsUpper(old[0]) && char.IsUpper(fresh[0]) || Regex.IsMatch(text,@"[\w,] "+Regex.Escape(DictationText.Upper(old))+@"(?!\w)") && char.IsUpper(fresh[0]);
        return large || CloseName.Near(old.ToLowerInvariant(),fresh.ToLowerInvariant())>=.6;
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
