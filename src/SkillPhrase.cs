using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// One way to ask for a skill. "[the]" may be left out, "(top|first)" is one of these, "{what}" is
/// filled in from the request. "+on(captions)" stands for every ordinary way to say "turn on captions".
/// The whole request has to fit. A leading "!" allows a single word.
/// </summary>
internal sealed class SkillPhrase
{
    abstract record Node;
    sealed record Word(string Text):Node{internal string Key{get;}=Places.Bare(Text);}
    sealed record Slot(string Name):Node;
    sealed record All(Node[] Parts):Node;
    sealed record Any(Node[] Choices,bool Optional):Node;

    static readonly Dictionary<string,string[]> Ways=new(){
        ["on"]=["(turn|switch|put) on [the|my] ~","(turn|switch|put) [the|my] ~ [back] on","(enable|activate) [the|my] ~"],
        ["off"]=["(turn|switch) off [the|my] ~","(turn|switch|shut|put) [the|my] ~ off","shut off [the|my] ~","(disable|deactivate) [the|my] ~"],
        ["show"]=["(show|display|unhide|reveal) [me] [the|my] ~","(bring|pull) up [the|my] ~","(turn|switch) on [the|my] ~","(turn|switch) [the|my] ~ on","make [the|my] ~ visible"],
        ["hide"]=["(hide|close|remove) [the|my] ~","(turn|switch) off [the|my] ~","(turn|switch) [the|my] ~ off","get rid of [the|my] ~"],
        ["open"]=["(open|show|see|view|check|launch) [up] [me] [the|my] ~","where (is|are) [the|my] ~","(find|look at|give me|have a look at) [the|my] ~","(go|get|jump|switch|take me|bring me|head) to [the|my] ~","(bring|pull) up [the|my] ~"],
        ["make"]=["(make|create|add|start|insert|new) [me] [a|an|the] [new] ~","(set up|put in) [a|an|the] [new] ~"],
        ["start"]=["(start|begin|launch|kick off) [the|my|a|an] ~"],
        ["stop"]=["(stop|end|finish|quit) [the|my|this] ~"],
        ["change"]=["(change|set|adjust|edit|update|modify|pick|choose|customize) [the|my] ~"],
    };
    static string Expand(string say)
    {
        for(int round=0;round<4;round++){
            int at=say.IndexOf('+');
            if(at<0)return say;
            var m=Regex.Match(say[at..],@"^\+([a-z]+)\(");
            if(!m.Success || !Ways.TryGetValue(m.Groups[1].Value,out var ways))throw new FormatException("unknown shorthand after +.");
            int start=at+m.Length,depth=1,end=start;
            for(;end<say.Length && depth>0;end++)depth+=say[end]=='('?1:say[end]==')'?-1:0;
            if(depth!=0)throw new FormatException("a bracket is not closed.");
            string inside="("+say[start..(end-1)]+")";
            say=say[..at]+"("+string.Join('|',ways.Select(w=>w.Replace("~",inside)))+")"+say[end..];
        }
        throw new FormatException("too many shorthands.");
    }

    readonly Node root;
    readonly Lazy<Regex> whole;
    internal string[] Slots{get;}
    /// <summary>The fewest words that fit, slots left out.</summary>
    internal int Least{get;}
    internal string Text{get;}

    SkillPhrase(string text,Node root)
    {
        Text=text;this.root=root;
        Slots=Names(root).ToArray();
        if(Slots.Distinct().Count()!=Slots.Length)throw new FormatException("a slot is used twice.");
        Least=Shortest(root);
        var pattern=new StringBuilder("^");Write(root,pattern);pattern.Append(" *$");
        // This engine never goes back over the text, so no request can make it slow.
        whole=new(()=>new Regex(pattern.ToString(),RegexOptions.NonBacktracking|RegexOptions.CultureInvariant));
    }
    internal static SkillPhrase Read(string say)
    {
        string text=Expand(say.TrimStart('!').Trim());
        int at=0;
        var root=Sequence(text,ref at,"");
        if(at!=text.Length)throw new FormatException("a bracket is closed that was never opened.");
        return new(say,root);
    }
    static Node Sequence(string s,ref int at,string ends)
    {
        var parts=new List<Node>();
        while(at<s.Length && !ends.Contains(s[at])){
            char c=s[at];
            if(c==' '){at++;continue;}
            if(c is '(' or '['){
                char close=c=='('?')':']';
                at++;
                var choices=new List<Node>();
                while(true){
                    choices.Add(Sequence(s,ref at,"|"+close));
                    if(at>=s.Length)throw new FormatException("a bracket is not closed.");
                    if(s[at++]==close)break;
                }
                if(choices.Any(n=>n is All{Parts.Length:0}))throw new FormatException("an empty choice.");
                parts.Add(new Any(choices.ToArray(),c=='['));
            }else if(c=='{'){
                int end=s.IndexOf('}',at);
                string name=end<0?"":s[(at+1)..end];
                if(!Regex.IsMatch(name,"^[a-z][a-z0-9_]{0,23}$"))throw new FormatException("a slot looks like {what}.");
                parts.Add(new Slot(name));at=end+1;
            }else{
                int start=at;
                while(at<s.Length && !" ()[]{}|".Contains(s[at]))at++;
                if(at==start)throw new FormatException("a sign that means nothing here: "+s[at]);
                string word=s[start..at].ToLowerInvariant();
                if(!Regex.IsMatch(word,@"^[\p{L}\p{N}][\p{L}\p{N}'.%]*$"))throw new FormatException($"“{word}” is not a plain word. Write a hyphen as a space.");
                parts.Add(new Word(word));
            }
        }
        return new All(parts.ToArray());
    }
    static IEnumerable<string> Names(Node n)=>n switch{
        Slot s=>[s.Name],All a=>a.Parts.SelectMany(Names),
        // A slot that is only in one of the choices would sometimes be missing.
        Any x=>x.Choices.SelectMany(Names).Any()?throw new FormatException("a slot can't be inside a choice."):[],_=>[]};
    static int Shortest(Node n)=>n switch{Word=>1,All a=>a.Parts.Sum(Shortest),Any{Optional:true}=>0,Any x=>x.Choices.Min(Shortest),_=>0};
    static void Write(Node n,StringBuilder to)
    {
        switch(n){
            case Word w:to.Append(" +").Append(Regex.Escape(w.Text).Replace("'","'?"));break;
            case Slot s:to.Append(" +(?<").Append(s.Name).Append(@">[^ ](?:.*?[^ ])??)");break;
            case All a:foreach(var p in a.Parts)Write(p,to);break;
            case Any x:
                to.Append("(?:");
                for(int i=0;i<x.Choices.Length;i++){if(i>0)to.Append('|');Write(x.Choices[i],to);}
                to.Append(x.Optional?")?":")");break;
        }
    }

    /// <summary>Where each word of a request stands. Bit n is the place before word n.</summary>
    internal sealed class Places
    {
        readonly Dictionary<string,UInt128> at=new();
        readonly UInt128 all;
        internal readonly UInt128 End;
        // Longer requests go straight to the full comparison.
        internal readonly bool Fits;
        internal Places(SkillWords said)
        {
            var list=said.List();
            Fits=list.Length<120;
            if(!Fits)return;
            for(int i=0;i<list.Length;i++){string w=Bare(list[i]);at[w]=at.GetValueOrDefault(w)|UInt128.One<<i;}
            End=UInt128.One<<list.Length;all=(End<<1)-1;
        }
        internal static string Bare(string word)=>word.Replace("'","");
        internal UInt128 After(string word,UInt128 from)=>(from & at.GetValueOrDefault(word))<<1;
        // A slot takes one word or more.
        internal UInt128 Beyond(UInt128 from)=>from==0?0:all & ~((((from & (~from+1))<<1)-1));
    }
    static UInt128 Walk(Node n,UInt128 from,Places p)
    {
        if(from==0)return 0;
        switch(n){
            case Word w:return p.After(w.Key,from);
            case Slot:return p.Beyond(from);
            case All a:foreach(var part in a.Parts)if((from=Walk(part,from,p))==0)return 0;return from;
            case Any x:
                UInt128 to=x.Optional?from:0;
                foreach(var c in x.Choices)to|=Walk(c,from,p);
                return to;
            default:return 0;
        }
    }

    /// <summary>The slots when the whole request fits, or null. Values keep the person's own spelling.</summary>
    internal Dictionary<string,string>? Match(SkillWords said)=>Match(said,new(said));
    internal Dictionary<string,string>? Match(SkillWords said,Places places)
    {
        // Building the pattern takes a millisecond or two, and there are thousands. Only one whose words fit is built.
        if(places.Fits && (Walk(root,1,places) & places.End)==0)return null;
        var m=whole.Value.Match(" "+said.Plain);
        if(!m.Success)return null;
        var values=new Dictionary<string,string>();
        foreach(string name in Slots){
            var g=m.Groups[name];
            string value=said.Original.Substring(g.Index-1,g.Length).Trim(' ',',','.','!','?',';',':','"','“','”','\'','‘','’');
            if(value.Length is 0 or >160 || value.Any(char.IsControl) || value.IndexOfAny(['{','}'])>=0)return null;
            values[name]=value;
        }
        return values;
    }

    /// <summary>Requests that fit, for tests and for the list of what can be asked. Every word is in at least one of them.</summary>
    internal List<string> Texts(int most)
    {
        var texts=new List<string>();
        var random=new Random(1);
        // First every choice in its turn, then a fixed spread over the combinations.
        int widest=Widest(root);
        for(int i=0;i<Math.Min(most,widest);i++)texts.Add(Say(root,_=>i));
        for(int i=widest;i<most*3 && texts.Count<most;i++){
            string t=Say(root,random.Next);
            if(!texts.Contains(t))texts.Add(t);
        }
        return texts;
    }
    static int Widest(Node n)=>n switch{All a=>a.Parts.Select(Widest).DefaultIfEmpty(1).Max(),Any x=>Math.Max(x.Choices.Length+(x.Optional?1:0),x.Choices.Max(Widest)),_=>1};
    static string Say(Node n,Func<int,int> pick)
    {
        switch(n){
            case Word w:return w.Text;
            case Slot s:return "{"+s.Name+"}";
            case All a:return string.Join(' ',a.Parts.Select(p=>Say(p,pick)).Where(t=>t!=""));
            case Any x:
                int all=x.Choices.Length+(x.Optional?1:0),at=pick(all)%all;
                return at==x.Choices.Length?"":Say(x.Choices[at],pick);
            default:return "";
        }
    }

    // For another word order: every group of words that must be there.
    IEnumerable<string[][]> Needed(Node n)=>n switch{
        Word w=>SkillWords.Small(w.Text) && !SkillFinder.Turned(w.Text)?[]:[[[SkillWords.Stem(w.Text)]]],
        All a=>a.Parts.SelectMany(Needed),
        Any{Optional:false} x=>[x.Choices.Select(c=>Needed(c).Select(g=>g[0]).SelectMany(g=>g).ToArray()).ToArray()],_=>[]};
    static IEnumerable<string> Known(Node n)=>n switch{Word w=>[SkillWords.Stem(w.Text)],All a=>a.Parts.SelectMany(Known),Any x=>x.Choices.SelectMany(Known),_=>[]};
    string[][][]? needed;string[]? known;
    internal string[] Vocabulary=>known??=Known(root).Distinct().ToArray();
    /// <summary>How many groups of words had to be there and are, or 0 when one is missing.</summary>
    internal int Covers(HashSet<string> words)
    {
        if(Slots.Length>0)return 0;
        needed??=Needed(root).ToArray();
        return needed.Length>=2 && needed.All(choices=>choices.Any(c=>c.All(words.Contains)))?needed.Length:0;
    }
}

/// <summary>A request with its politeness removed. Plain and Original have the same length, letter for letter.</summary>
internal sealed record SkillWords(string Original,string Plain)
{
    static readonly Regex Before=new(@"^ *(?:hey|hi|hello|ok|okay|alright|so|well|um+|uh+|oh|now|then|and|also|please|just|actually|orbit|god ?view|computer(?= +(?:can|could|would|will|please) )|(?:can|could|would|will) (?:you|we)|(?:do|would) you mind|mind|make sure(?: that)?(?: it| to| you)?|i think you should|i'd rather|are you able to|i(?:'d| would) like (?:you )?to|i(?:'d| would) love to|i (?:want|need|wanna|have)(?: you)?(?: to)?|i'm trying to|i am trying to|help me(?: to)?|let me|let's|lets|go ahead and|try to|quickly|kindly|for me) +",RegexOptions.CultureInvariant);
    static readonly Regex After=new(@" +(?:please|now|right now|for me|thanks|thank you|real quick|(?<!\b(?:too|so|very|really|more) )quickly|if you can|if possible|if you don't mind|then|though|too|as well|god ?view|orbit|will you|would you|can you) *$",RegexOptions.CultureInvariant);
    static readonly Regex Ing=new(@"^( *)([a-z]{2,}?)ing(?= )",RegexOptions.CultureInvariant);

    internal static SkillWords Read(string text)
    {
        var plain=new StringBuilder(text.Length);
        for(int i=0;i<text.Length;i++){
            char c=char.ToLowerInvariant(text[i]);
            plain.Append(c is '’' or '‘' or '`'?'\'':c is '-' or '–' or '—' or '_' or ',' or ';' or '!' or '?' or '"' or '“' or '”' or '(' or ')' or '[' or ']' or '/' || char.IsWhiteSpace(c) ||
                // "16:9" is said as "16 9". A dot or colon ends a sentence, but stays inside "2.5" and "10:30".
                c==':' && i>0 && char.IsDigit(text[i-1]) && i+1<text.Length && char.IsDigit(text[i+1]) && (i+2>=text.Length || !char.IsDigit(text[i+2]))?' ':
                c is '.' or ':' && (i+1>=text.Length || char.IsWhiteSpace(text[i+1]))?' ':c);
        }
        return new SkillWords(text,plain.ToString()).Trimmed();
    }
    SkillWords Part(int from,int to)=>new(Original[from..to],Plain[from..to]);
    internal SkillWords Trimmed()
    {
        var s=this;
        for(int i=0;i<10;i++){
            int from=0,to=s.Plain.TrimEnd(' ').Length;
            if(Before.Match(s.Plain) is {Success:true} b && b.Length<to)from=b.Length;
            if(After.Match(s.Plain,from) is {Success:true} a && a.Index>from)to=a.Index;
            if(from==0 && to==s.Plain.Length)break;
            s=s.Part(from,to);
        }
        return s;
    }
    internal SkillWords Without(Match m)=>m.Index<=Plain.TakeWhile(c=>c==' ').Count()?Part(m.Index+m.Length,Plain.Length).Trimmed():Part(0,m.Index).Trimmed();
    /// <summary>Without a part in the middle.</summary>
    internal SkillWords Leave(Match m)=>new SkillWords(Original[..m.Index]+Original[(m.Index+m.Length)..],Plain[..m.Index]+Plain[(m.Index+m.Length)..]).Trimmed();
    internal bool Empty=>Plain.Trim(' ').Length==0;

    /// <summary>"Freezing the top row" asks for the same as "freeze the top row". Null when there is no such ending.</summary>
    internal IEnumerable<SkillWords> Bare()
    {
        var m=Ing.Match(Plain);
        if(!m.Success)yield break;
        string stem=m.Groups[2].Value;
        foreach(string verb in new[]{stem,stem+"e",stem.Length>2 && stem[^1]==stem[^2]?stem[..^1]:""}.Where(v=>v!=""))
            yield return new(verb+Original[m.Length..],verb+Plain[m.Length..]);
    }

    static readonly HashSet<string> small=[.."a an the my this that these those it its me to of in on at for from with and is are be do does can i you your our some any up out so as by here there".Split(' ')];
    // "On", "up" and "out" are small words, but turning them around changes the request. See Opposites.
    internal static bool Small(string word)=>small.Contains(word);
    internal static string Stem(string word)
    {
        word=word.Replace("'","");
        if(word.Length>4 && word.EndsWith("ies"))return word[..^3]+"y";
        if(word.Length>4 && (word.EndsWith("ches")||word.EndsWith("shes")||word.EndsWith("xes")))return word[..^2];
        return word.Length>3 && word[^1]=='s' && word[^2] is not ('s' or 'u' or 'i')?word[..^1]:word;
    }
    internal string[] List()=>Plain.Split(' ',StringSplitOptions.RemoveEmptyEntries);
}
