using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
namespace DrewOrbit;

/// <summary>One written word with the punctuation behind it, and when it began in the sound, in seconds.</summary>
internal readonly record struct SpokenWord(string Text,double At)
{
    internal string Bare=>Text.Trim(DictationText.Marks).ToLowerInvariant();
    internal bool Ends=>Text.Length>0 && Text.TrimEnd('"','”',')')is {Length:>0} t && t[^1] is '.' or '?' or '!';
    internal bool Breaks=>Text.Contains('\n');
}

// Turns what the careful reader wrote into what belongs in the box: fillers and doubled small words out,
// numbers, prices, times and addresses as people write them, and spoken marks and lines carried out.
// Only text goes in and out. Nothing here is kept, logged or sent.
internal static class DictationText
{
    internal static readonly char[] Marks=[' ',',','.','?','!',':',';','"','“','”','(',')','\n','…'];
    const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly HashSet<string> fillers=[.."um uh uhm umm uhh er erm hmm mm mhm".Split(' ')];
    static readonly HashSet<string> doubled=[.."the a an i to we and of in it is for on at with my our he she they this but so if or be was are i'm we're it's".Split(' ')];
    static readonly HashSet<string> pointing=[.."a an the this that these those my your our his her their its whole brand entire each every another any no some first second third last next one new oxford missing extra".Split(' ')];

    /// <summary>The reader's pieces as words. Times can be missing; then every word counts as the start.</summary>
    internal static List<SpokenWord> Words(string text,string[] tokens,float[] times){
        var words=new List<SpokenWord>();
        if(tokens.Length==0 || tokens.Length!=times.Length)
            words.AddRange(text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(w=>new SpokenWord(w,0)));
        else{
            var piece=new StringBuilder();double at=0;
            void Close(){if(piece.ToString().Trim() is {Length:>0} w)words.Add(new(w,at));piece.Clear();}
            for(int i=0;i<tokens.Length;i++){
                string t=tokens[i].Replace('▁',' ');
                if(t.StartsWith(' ')){Close();at=times[i];}
                piece.Append(t);
            }
            Close();
        }
        return words;
    }

    internal static List<SpokenWord> Clean(IEnumerable<SpokenWord> said){
        var o=new List<SpokenWord>();bool capital=false;
        foreach(var w in said.SelectMany(Prices)){
            string b=w.Bare;
            bool filler=fillers.Contains(b) || b=="ah" && o.Count>0 && !o[^1].Ends && !w.Ends;
            if(filler){
                if(w.Ends && o.Count>0 && !o[^1].Ends)o[^1]=o[^1] with{Text=o[^1].Text.TrimEnd(',')+w.Text[^1]};
                capital|=char.IsUpper(w.Text[0]);
                continue;
            }
            if(o.Count>0 && b==o[^1].Bare && doubled.Contains(b) && !o[^1].Ends){
                // Keep the first one's capital and the last one's marks.
                if(!capital)o[^1]=o[^1] with{Text=o[^1].Text.TrimEnd(Marks)+w.Text[w.Text.TrimEnd(Marks).Length..]};
                continue;
            }
            o.Add(capital && (o.Count==0 || o[^1].Ends)?w with{Text=Upper(w.Text)}:w);capital=false;
        }
        return Numbers(Names(o));
    }

    // The reader forgets the space before a price: "chairs and$140".
    static IEnumerable<SpokenWord> Prices(SpokenWord w)=>Regex.Match(w.Text,@"^(\p{L}+)([$€£]\d.*)$") is {Success:true} m?[w with{Text=m.Groups[1].Value},w with{Text=m.Groups[2].Value}]:[w];

    // Marks and lines said by name. A word before that points at it ("the new line of shoes") makes it a thing.
    internal static List<SpokenWord> Spoken(List<SpokenWord> said){
        var o=new List<SpokenWord>();bool capital=false,glue=false;
        for(int i=0;i<said.Count;i++){
            string a=said[i].Bare,b=i+1<said.Count?said[i+1].Bare:"",before=o.Count>0?o[^1].Bare:"";
            string after=i+2<said.Count?said[i+2].Bare:"";
            bool free=o.Count==0 || o[^1].Breaks || !pointing.Contains(before) || o[^1].Text[^1] is ',' or '.' or '?' or '!';
            int used=0;string mark="";
            if(free && !said[i].Ends){
                if(a is "new" && b is "line" or "lines" or "lined" or "paragraph" or "paragraphs" && !(b[0]=='l' && IsThing(after,said[i+1]))){
                    // In the middle of running words "new line" needs a pause or a mark in front of it.
                    bool apart=o.Count==0 || o[^1].Breaks || o[^1].Text[^1] is ',' or '.' or '?' or '!' or ':' or ';' || said[i+1].Text[^1] is ',' or '.' || i+2>=said.Count || char.IsUpper(said[i+2].Text[0]) || b[0]=='p';
                    if(apart){used=2;mark=b[0]=='p'?"\n\n":"\n";}
                }
                else if(a=="question" && b=="mark"){used=2;mark="?";}
                else if(a=="exclamation" && b is "mark" or "point"){used=2;mark="!";}
                else if(a=="full" && b=="stop"){used=2;mark=".";}
                else if(a is "open" or "close" or "end" && b is "quote" or "quotes" or "quotation" or "bracket" or "brackets" or "parenthesis" or "parentheses"){
                    used=2;mark=b[0]=='q'?a=="open"?"“":"”":a=="open"?"(":")";
                }
            }
            if(free && used==0){
                if(a=="comma"){used=1;mark=",";}
                else if(a is "semicolon"){used=1;mark=";";}
                else if(a=="colon" && o.Count>0){used=1;mark=":";}
                else if(a=="period" && o.Count>0 && (said[i].Ends || i+1==said.Count || char.IsUpper(said[i+1].Text[0])) && !IsSpan(before)){used=1;mark=".";}
            }
            if(used==0){
                string t=said[i].Text;
                if(capital){t=Upper(t);capital=false;}
                if(glue && o.Count>0){o[^1]=o[^1] with{Text=o[^1].Text+t};glue=false;}else o.Add(said[i] with{Text=t});
                continue;
            }
            double at=said[i].At;i+=used-1;
            if(mark[0]=='\n'){
                if(o.Count>0){
                    // A comma that only marked the pause goes. A line of its own holds just the break.
                    if(o[^1].Text.EndsWith(',') && !comma)o[^1]=o[^1] with{Text=o[^1].Text.TrimEnd(',')};
                }
                o.Add(new(mark,at));capital=true;comma=false;continue;
            }
            comma=mark==",";
            if(mark is "“" or "("){o.Add(new(mark,at));glue=true;continue;}
            if(o.Count==0 || o[^1].Breaks)continue; // Nothing to put it behind.
            string last=o[^1].Text;
            o[^1]=o[^1] with{Text=mark is "”" or ")"?last+mark+(said[i].Ends && !o[^1].Ends?said[i].Text[^1..]:""):last.TrimEnd(',','.','?','!',':',';')+mark};
            capital=mark is "." or "?" or "!";
        }
        return o;
    }
    [ThreadStatic] static bool comma; // The last mark was a comma said by name, so it stays before a new line.
    static bool IsThing(string after,SpokenWord line)=>line.Text[^1] is not (',' or '.') && after is "of" or "is" or "was" or "for" or "that" or "has" or "will" or "are" or "were" or "manager" or "item" or "items" or "character" or "characters";
    static bool IsSpan(string before)=>pointing.Contains(before) || before is "trial" or "time" or "grace" or "notice" or "long" or "short" or "same" or "waiting" or "free" or "week" or "month" or "year" or "day" or "class" or "school" or "study" or "historical" or "difficult" or "busy" or "quiet" or "warranty" or "return" or "cooling" or "transition" or "payment" or "reporting" or "test" or "rest" or "best" or "worst" or "current" or "previous" or "critical";

    static readonly string[] days=["monday","tuesday","wednesday","thursday","friday","saturday","sunday"];
    static readonly string[] months=["january","february","march","april","may","june","july","august","september","october","november","december"];
    static List<SpokenWord> Names(List<SpokenWord> w){
        for(int i=0;i<w.Count;i++){
            string b=w[i].Bare,t=w[i].Text;bool named=i+1<w.Count && char.IsUpper(w[i+1].Text[0]) && !w[i].Ends;
            if(b=="i" || b.StartsWith("i'") || b.StartsWith("i’"))t=Upper(t);
            else if(days.Contains(b.EndsWith('s')?b[..^1]:b))t=Upper(t);
            else if(months.Contains(b) && (b is not ("may" or "march" or "august") || i+1<w.Count && Day(w[i+1].Bare)>0 || i>0 && w[i-1].Bare is "in" or "since" or "last" or "next" or "of"))t=Upper(t);
            else if(named && b is "mister" or "mr")t="Mr.";
            else if(named && b is "missus" or "mrs")t="Mrs.";
            else if(named && b=="ms")t="Ms.";
            else if(named && b=="doctor" && i>0)t="Dr.";
            w[i]=w[i] with{Text=t};
        }
        return w;
    }

    // ---- Numbers -------------------------------------------------------------------------------------------
    static readonly string[] small=[.."zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ')];
    static readonly string[] tens=[.."twenty thirty forty fifty sixty seventy eighty ninety".Split(' ')];
    static readonly string[] ordinals=[.."first second third fourth fifth sixth seventh eighth ninth tenth eleventh twelfth thirteenth fourteenth fifteenth sixteenth seventeenth eighteenth nineteenth twentieth".Split(' ')];
    static int Small(string b)=>Array.IndexOf(small,b);
    static int Tens(string b)=>Array.IndexOf(tens,b) is >=0 and var i?(i+2)*10:-1;
    static bool Digits(string b)=>b.Length>0 && b.All(c=>char.IsDigit(c) || c is '.' or ',') && char.IsDigit(b[0]);
    internal static bool IsNumber(string b)=>Small(b)>=0 || Tens(b)>=0 || b is "hundred" or "thousand" or "million" or "billion" || Regex.IsMatch(b,@"^[$€£]?\d[\d.,:]*(?:%|st|nd|rd|th|am|pm)?$") || b.Contains('-') && b.Split('-').All(p=>Small(p)>=0||Tens(p)>=0);
    static int Day(string b){
        int i=Array.IndexOf(ordinals,b);if(i>=0)return i+1;
        if(b=="thirtieth")return 30;
        var m=Regex.Match(b,@"^(\d{1,2})(?:st|nd|rd|th)?$");if(m.Success)return int.Parse(m.Groups[1].Value) is >0 and <32 and var d?d:0;
        m=Regex.Match(b,@"^(twenty|thirty)-(\w+)$");
        return m.Success && Array.IndexOf(ordinals,m.Groups[2].Value) is >=0 and <9 and var o?(m.Groups[1].Value=="twenty"?20:30)+o+1:0;
    }
    static string Th(int n)=>n+(n%100 is >=11 and <=13?"th":(n%10) switch{1=>"st",2=>"nd",3=>"rd",_=>"th"});

    // The whole number that starts here, how many words it takes and whether it was one plain small word.
    static (long Value,int Used,bool Plain)? Count(List<SpokenWord> w,int at){
        long total=0,part=0;int i=at,used=0;bool any=false,open=true; // open: a unit may still follow
        int lastSize=1000;
        for(;i<w.Count;i++){
            if(i>at && w[i-1].Text.TrimEnd(Marks).Length!=w[i-1].Text.Length)break; // A mark ends the number.
            string b=w[i].Bare;long v;
            if(b=="and" && any && part%100==0 && (part>0 || total>0) && i+1<w.Count && w[i].Text=="and" && (Small(w[i+1].Bare)>0 || Tens(w[i+1].Bare)>0 || w[i+1].Bare.Contains('-') && Pair(w[i+1].Bare)>0)){continue;}
            if((v=Pair(b))>0){if(lastSize<=100 && part%100!=0)break;part+=v;lastSize=1;open=false;}
            else if((v=Tens(b))>=0){if(part%100!=0 || !open && lastSize==1)break;part+=v;lastSize=10;}
            else if((v=Small(b))>=0){
                if(lastSize==1 || lastSize==10 && v is <1 or >9)break;
                part+=v;lastSize=1;
            }
            else if(b=="hundred" && part is >0 and <100){part*=100;lastSize=100;open=true;}
            else if(b is "thousand" or "million" or "billion" && part>0){total+=part*(b=="thousand"?1000:b=="million"?1_000_000:1_000_000_000);part=0;lastSize=1000;open=true;}
            else break;
            any=true;used=i-at+1;
        }
        if(!any)return null;
        return (total+part,used,used==1 && Small(w[at].Bare)>=0);
    }
    static int Pair(string b)=>b.Split('-') is [var t,var u] && Tens(t)>0 && Small(u) is >0 and <10?Tens(t)+Small(u):0;

    static readonly Regex clock=new(@"^(?:at|by|until|till|around|about|before|after|from|to|between|past)$",Any);
    static List<SpokenWord> Numbers(List<SpokenWord> w){
        var o=new List<SpokenWord>();
        string Tail(SpokenWord x)=>x.Text[x.Text.TrimEnd(Marks).Length..];
        for(int i=0;i<w.Count;i++){
            string b=w[i].Bare,prev=o.Count>0?o[^1].Bare:"";double at=w[i].At;
            string Next(int n)=>i+n<w.Count?w[i+n].Bare:"";
            void Put(string t,int used){o.Add(new(t+Tail(w[i+used-1]),at));i+=used-1;}
            // "3.30" after "at" is a time.
            if(clock.IsMatch(prev) && Regex.Match(b,@"^(\d{1,2})\.([0-5]\d)$") is {Success:true} t && int.Parse(t.Groups[1].Value) is >0 and <25 && Next(1) is not ("percent" or "dollars" or "euros" or "miles" or "kilometers" or "meters" or "million" or "billion")){
                w[i]=w[i] with{Text=t.Groups[1].Value+":"+t.Groups[2].Value+Tail(w[i])};b=w[i].Bare;
            }
            // "At 715." at the end of a sentence is a time too.
            if(prev=="at" && Regex.Match(b,@"^([1-9]|1[0-2])([0-5][1-9]|[1-5]0)$") is {Success:true} bare && (i+1==w.Count || Tail(w[i])!="")){Put(bare.Groups[1].Value+":"+bare.Groups[2].Value,1);continue;}
            if(b is "to-night" or "to-day" or "to-morrow"){Put(w[i].Bare.Length>0 && char.IsUpper(w[i].Text[0])?char.ToUpperInvariant(b[0])+b[1..].Replace("-",""):b.Replace("-",""),1);continue;}
            // March third, March twenty third.
            if(o.Count>0 && months.Contains(prev) && char.IsUpper(o[^1].Text[0]) && Tail(o[^1])==""){
                if(Tens(b) is (20 or 30) and var ten && Array.IndexOf(ordinals,Next(1)) is >=0 and <9 and var unit){Put(Th(ten+unit+1),2);continue;}
                if(Array.IndexOf(ordinals,b)>=0 || b=="thirtieth" || b.Contains('-') && Day(b)>0){Put(Th(Day(b)),1);continue;}
            }
            // Four seven two nine: digits said one by one.
            int run=0;while(i+run<w.Count && (Small(w[i+run].Bare) is >=0 and <10 || w[i+run].Bare=="oh" && run>0)){run++;if(Tail(w[i+run-1])!="")break;}
            if(run>=3 && (i+run>=w.Count || Tens(w[i+run].Bare)<0 && w[i+run].Bare is not ("hundred" or "thousand" or "million"))){
                Put(string.Concat(Enumerable.Range(i,run).Select(k=>w[k].Bare=="oh"?0:Small(w[k].Bare))),run);continue;
            }
            if(Digits(b) || Count(w,i) is not null){
                var c=Digits(b)?null:Count(w,i);int used=c?.Used??1;
                bool digits=c==null,plain=c?.Plain??false;bool closed=Tail(w[i+used-1])!="";
                string value=digits?b:c!.Value.Value>=10000?c.Value.Value.ToString("N0",System.Globalization.CultureInfo.InvariantCulture):c.Value.Value.ToString();
                string follow=closed?"":Next(used),follow2=closed || i+used>=w.Count || Tail(w[i+used])!=""?"":Next(used+1);
                // Three thirty, seven oh five, six fifteen p.m.
                if(!digits && !closed && c!.Value.Used==1 && c.Value.Value is >0 and <13 && (clock.IsMatch(prev) || Half(i+1) is {} h && i+1+h.Used<w.Count && HalfDay(i+1+h.Used)!=null)){
                    if(Half(i+1) is {} min){value+=":"+min.Text;used+=min.Used;digits=true;follow=Tail(w[i+used-1])==""?Next(used):"";plain=false;}
                }
                if(HalfDay(i+used) is {} ap && Tail(w[i+used-1])=="" && Regex.IsMatch(value,@"^\d{1,2}(?::\d\d)?$")){
                    string end=w[i+used+ap.Used-1].Text.EndsWith("m.",StringComparison.OrdinalIgnoreCase) && i+used+ap.Used<w.Count?"":Regex.Match(w[i+used+ap.Used-1].Text,@"[,?!.]+$").Value;
                    o.Add(new(value+" "+ap.Text+end,at));i+=used+ap.Used-1;continue;
                }
                if(follow is "percent"){Put(value+"%",used+1);continue;}
                if(follow is "dollars" or "dollar" or "bucks" && value!="1"){
                    if(!digits && c!.Value.Value>=1000)value=c.Value.Value.ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
                    if(follow2=="and" && Count(w,i+used+2) is {} cents && cents.Value<100 && i+used+2+cents.Used<w.Count && w[i+used+2+cents.Used].Bare=="cents"){Put("$"+value+"."+cents.Value.ToString("00"),used+3+cents.Used);continue;}
                    Put("$"+value,used+1);continue;
                }
                if(follow is "euros" or "pounds" && follow=="euros"){Put("€"+value,used+1);continue;}
                // Two point five.
                if(!digits && follow=="point" && Small(follow2) is >=0 and <10){Put(value+"."+Small(follow2),used+2);continue;}
                // One small number stays a word, as in "two of us".
                if(!plain || c!.Value.Value>12){Put(value,used);continue;}
            }
            o.Add(w[i]);
        }
        return Addresses(o);
        (string Text,int Used)? Half(int k){
            if(k>=w.Count)return null;string b=w[k].Bare;
            if(b is "oh" or "o" && k+1<w.Count && Small(w[k+1].Bare) is >0 and <10 and var z && Tail(w[k])=="")return ("0"+z,2);
            if(Small(b) is >=10 and var teen)return (teen.ToString(),1);
            if(Pair(b) is >0 and <60 and var pair)return (pair.ToString(),1);
            if(Tens(b) is >0 and <60 and var ten){
                if(Tail(w[k])=="" && k+1<w.Count && Small(w[k+1].Bare) is >0 and <10 and var u)return ((ten+u).ToString(),2);
                return (ten.ToString(),1);
            }
            return null;
        }
        (string Text,int Used)? HalfDay(int k){
            if(k>=w.Count)return null;string b=w[k].Bare.Replace(".","");
            if(b is "am" && w[k].Text is not "am" || b=="pm")return (b.ToUpperInvariant(),1);
            if(b is "a" or "p" && k+1<w.Count && w[k+1].Bare=="m")return ((b+"m").ToUpperInvariant(),2);
            return null;
        }
    }

    // garden dot chair at gmail dot com, and example dot com.
    const string Ends="com|org|net|edu|gov|io|co|dev|app|info|me|us|uk|de|es|fr";
    static List<SpokenWord> Addresses(List<SpokenWord> w){
        string Tail(SpokenWord x)=>x.Text[x.Text.TrimEnd(Marks).Length..];
        for(int i=1;i+1<w.Count;i++){
            if(w[i].Text.ToLowerInvariant() is not ("dot" or "underscore") || Tail(w[i-1])!="")continue;
            bool dot=w[i].Bare=="dot";
            bool domain=Regex.IsMatch(w[i+1].Bare,"^(?:"+Ends+")$",Any);
            bool local=false;for(int k=i+2;k<Math.Min(w.Count-1,i+6) && !local;k++)local=w[k].Bare=="at" && Regex.IsMatch(w[k+1].Bare,@"^(?:\w+\.\w+|gmail|outlook|hotmail|yahoo|icloud|proton|live|aol)$",Any) || k+3<w.Count && w[k].Bare=="at" && w[k+2].Bare=="dot";
            if(!domain && !local)continue;
            w[i-1]=w[i-1] with{Text=(w[i-1].Text+(dot?".":"_")+w[i+1].Text).ToLowerInvariant()};
            w.RemoveRange(i,2);i=Math.Max(0,i-1);
        }
        for(int i=1;i+1<w.Count;i++){
            if(w[i].Text!="at" || !Regex.IsMatch(w[i+1].Bare,@"^[\w-]+(?:\.[\w-]+)*\.(?:"+Ends+")$",Any) || Tail(w[i-1])!="")continue;
            bool mail=Regex.IsMatch(w[i+1].Bare,@"^(?:gmail|outlook|hotmail|yahoo|icloud|proton|protonmail|live|aol|me)\.",Any) || Enumerable.Range(Math.Max(0,i-8),Math.Min(8,i)).Any(k=>Regex.IsMatch(w[k].Bare,@"^e-?mails?$|^address$",Any));
            if(!mail || Regex.IsMatch(w[i-1].Bare,@"^(?:me|us|him|her|them|is|are|account|email|mail|it|you)$"))continue;
            w[i-1]=w[i-1] with{Text=(w[i-1].Text+"@"+w[i+1].Text).ToLowerInvariant()};
            w.RemoveRange(i,2);
        }
        return w;
    }

    // ---- One text -------------------------------------------------------------------------------------------
    internal static string Upper(string s){for(int i=0;i<s.Length;i++)if(char.IsLetterOrDigit(s[i]))return s[..i]+char.ToUpperInvariant(s[i])+s[(i+1)..];return s;}
    static bool Proper(string bare)=>bare is "i" || bare.StartsWith("i'") || bare.StartsWith("i’") || days.Contains(bare) || months.Contains(bare);
    /// <summary>The words as text that fits behind what is already there.</summary>
    internal static string Join(IReadOnlyList<SpokenWord> words,string before){
        var s=new StringBuilder();
        foreach(var w in words){
            char last=s.Length>0?s[^1]:before.Length>0?before[^1]:'\n';
            if(w.Breaks){while(s.Length>0 && s[^1]==' ')s.Length--;s.Append(w.Text);continue;}
            if(!char.IsWhiteSpace(last) && last is not ('(' or '“' or '"' or '/' or '@' or '\''))s.Append(' ');
            string t=w.Text;
            if(s.ToString().Trim()=="" && !s.ToString().Contains('\n'))t=Fits(before)?Upper(t):Continues(w,before)?char.ToLowerInvariant(t[0])+t[1..]:t;
            s.Append(t);
        }
        return s.ToString();
    }
    /// <summary>Whether a new sentence begins after this text.</summary>
    internal static bool Fits(string before){
        string t=before.TrimEnd(' ','"','”',')');
        return t.Length==0 || t[^1] is '.' or '?' or '!' or '\n' or '\r' or '•';
    }
    // In the middle of somebody's sentence only a word that is always written large keeps its capital.
    static bool Continues(SpokenWord w,string before)=>!Fits(before) && common.Contains(w.Bare) && !Proper(w.Bare);
    static readonly HashSet<string> common=[.."the a an and or but so because if when while that this these those it he she we they you is are was were will would can could should do does did not to of in on at by for with from as then than there here what who how why where which please also maybe just my your our his her their its some all no yes let's let have has had be been get got go going come make take after before about into over under until since".Split(' ')];
}
