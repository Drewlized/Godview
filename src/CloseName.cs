using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
namespace DrewOrbit;

// The speech readers know ordinary English better than product names, so "Spotify" can arrive as
// "spatify" and "Notepad" as "note bad". The apps on this PC settle a near miss. Only the name
// changes, only after a verb that takes one, and only when a single app comes close.
internal static class CloseName
{
    static readonly Regex Request=new(@"^(?<lead>\W*(?:(?:hey|okay|ok|so|um|uh|please|now|and|godview|orbit|come on|go ahead and|(?:can|could|would|will) you|i (?:want|need) you to)\b[\s,.]*)*(?:open(?: up)?|launch|start|close|quit|exit|minimi[sz]e|maximi[sz]e|restore|switch (?:over )?to|bring up|pull up|go to)\s+(?:(?:my|the|up)\s+)?)(?<name>[\p{L}\p{N}'’.+\- ]{4,40}?)(?<end>(?:\s+(?:please|for me|now|app|window))*\s*[.?!,]*)$",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // Ordinary words after these verbs, however close a name may come.
    static readonly HashSet<string> plain=[..("it this that these those them everything all tab tabs window windows page file files folder folders link video videos picture photo image settings setting display music song screen menu door browser desktop email mail inbox app apps program programs game games one first second third last next previous other here there again up down left right top bottom back home new").Split(' ')];

    internal static string Fix(string text,IReadOnlyCollection<string> names){
        // "God view open notepads" names the app after GODVIEW's own name, however that was written.
        string asked=AssistantAddress.Body(text);
        if(asked!=text && Fix(asked,names) is var known){
            if(known==asked)return text;
            return (text.EndsWith(asked,StringComparison.Ordinal)?text[..^asked.Length]:"Godview, ")+known;
        }
        if(text.Length>120 || Request.Match(text) is not {Success:true} m)return text;
        string said=m.Groups["name"].Value.Trim();
        string[] words=said.ToLowerInvariant().Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(words.Length>4)return text;
        // An ordinary word, or a verb that also starts other things, needs a much closer match.
        double enough=words.Any(plain.Contains) || m.Groups["lead"].Value.TrimEnd().EndsWith("start",StringComparison.OrdinalIgnoreCase)?.9:.79;
        string key=Letters(said);
        if(key.Length<4)return text;
        string? best=null;double most=0,second=0;
        foreach(var group in names.Where(n=>n.Length is >3 and <40).GroupBy(Letters)){
            if(group.Key.Length<4)continue;
            if(group.Key==key)return text; // Heard exactly.
            double near=Near(key,group.Key);
            if(near>most){second=most;most=near;best=group.First();}
            else if(near>second)second=near;
        }
        return best!=null && most>=enough && most-second>=.08?m.Groups["lead"].Value+best+m.Groups["end"].Value:text;
    }
    /// <summary>
    /// The careful reader can break a name into words that make no request, as "Opens pati for you" for "Open Spotify".
    /// When the live words name an app on this PC and both sound alike, the live words are used. Only for opening.
    /// </summary>
    internal static bool Broken(string full,string heard,string fixedLive,IReadOnlyCollection<string> names){
        if(full.Length>40 || !Regex.IsMatch(full,@"^\W*open(?:s|ed|ing)?\s",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) || Request.IsMatch(full) ||
           Regex.IsMatch(full,@"(?i)\b(?:not|never|no|don.?t|stop|cancel|wait|close|quit|delete|remove|and|then)\b"))return false;
        var m=Regex.Match(fixedLive,@"^\W*open\s+(?<name>.+?)\W*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(!m.Success)return false;
        string key=Letters(m.Groups["name"].Value);
        return key.Length>=4 && names.Any(n=>Letters(n)==key) && Alike(heard,full)>=.65;
    }
    /// <summary>
    /// A video garbles the first words most: "God here, open note" was "Godview, open Notepad" and "What opens pati for you?"
    /// was "Open Spotify". Only the whole sentence counts, only for opening, only from its first words, and only when one
    /// app that is on this PC fits clearly. Everything else stays as it was heard.
    /// </summary>
    internal static string Guess(string text,IReadOnlyCollection<string> here,Func<string,bool>? opens=null){
        if(text.Length>60 || here.Count==0 || Risky.IsMatch(text))return text;
        string body=AssistantAddress.Body(text);bool called=body!=text;
        string[] words=Regex.Split(body.ToLowerInvariant(),@"[^a-z0-9+]+").Where(w=>w.Length>0).ToArray();
        for(int at=0;at<Math.Min(words.Length-1,called?1:4);at++){
            string verb=words[at];if(verb is not ("open" or "opens" or "spoken" or "launch"))continue;
            // Looked at already. Only one word that is hardly a word, as "nepad", is worth a second look.
            if(at==0 && !called && (verb is "open" or "launch") && (words.Length!=2 || words[1].Length<5 || plain.Contains(words[1])))return text;
            bool named=called || at>0 && Called(string.Concat(words[..at]));
            if(at>0 && !named && !(at==1 && Stray.Contains(words[0])))return text;
            var rest=words[(at+1)..];
            // What is left of the video may still follow the name.
            var full=rest;while(rest.Length>1 && Tail.Contains(rest[^1]))rest=rest[..^1];
            if(rest.Length>4 || Article.Contains(rest[0]) || rest.Any(Place.Contains) || rest.Length==1 && Maker.Contains(rest[0]))return text;
            var heard=new HashSet<string>{string.Concat(rest),string.Concat(full)};
            if(verb!="open" && verb!="launch")foreach(string h in heard.ToArray())heard.Add("s"+h);
            string? best=null;double most=0,second=0;
            foreach(var app in here.Where(n=>n.Length is >3 and <40).GroupBy(Letters)){
                if(app.Key.Length<5)continue;
                double near=heard.Max(h=>h.Length<4?0:Math.Max(at==0 && !called && (verb is "open" or "launch")?Share(h,app.Key):Near(h,app.Key),named && Cut(h,app.Key)?.85:0));
                if(near>most){second=most;most=near;best=app.First();}else if(near>second)second=near;
            }
            if(most>.99 && called && verb=="open")return text;
            return best!=null && most>=(named || at==0 || verb!="open"?.7:.8) && most-second>=.1 && opens?.Invoke(best)!=false?(named?"Godview, open ":"Open ")+best:text;
        }
        return text;
    }
    /// <summary>Both readings point the same way: the same guess, or much alike. "Open note" beside "OPEN NOTEPAD" is the longer one.</summary>
    internal static string Meant(string full,string live,IReadOnlyCollection<string> here,Func<string,bool>? opens=null){
        string guess=Guess(full,here,opens);
        if(guess!=full)return Guess(live,here,opens)==guess || Alike(live,full)>=(live.Contains("open",StringComparison.OrdinalIgnoreCase)?.45:.6)?guess:full;
        string[] a=Plain(full),b=Plain(live);
        if(a.Length!=2 || b.Length<2 || a[0]!="open" || b[0]!="open")return full;
        string key=string.Concat(b[1..]);
        return key!=a[1] && Cut(a[1],key) && here.FirstOrDefault(n=>Letters(n)==key) is {} app && opens?.Invoke(app)!=false?"Open "+app:full;
    }
    static string[] Plain(string text)=>Regex.Split(text.ToLowerInvariant(),"[^a-z0-9]+").Where(w=>w.Length>0).ToArray();
    // After GODVIEW's name, "note", "notes" and "notebook" are the beginning of one app's name.
    static bool Cut(string heard,string app)=>app.Length-heard.TrimEnd('s').Length<=4 && heard.Length>=4 && heard.Length<=app.Length+1 && app.StartsWith(heard[..4],StringComparison.Ordinal) &&
        (app.StartsWith(heard.TrimEnd('s'),StringComparison.Ordinal) || Share(heard,app)>=.6);
    static bool Called(string first)=>first.Length is >5 and <13 && (first.Contains("godv") || first.StartsWith("god") && first.Length<9 || first[0] is 'g' or 'k' or 'c' && Near(first,"godview")>=.64);
    static readonly Regex Risky=new(@"\b(?:not|never|no|don.?t|stop|cancel|wait|close|quit|exit|delete|remove|send|buy|pay|install|uninstall|if|because|when)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // "WhatsApp web" is the page and not the app, and a maker's name alone is no app.
    static readonly HashSet<string> Place=["web","website","site","online","page","tab","folder","file","dot","com"],Maker=["microsoft","google","adobe","windows","nvidia","apple"];
    static readonly HashSet<string> Stray=["what","with","and","then","just","yes","yeah","well","oh","its","the","in"],
        Tail=["it","for","you","though","please","now","anyway","then"],
        Article=["the","a","an","my","your","his","her","our","their","its","this","that","these","those","it","up","to","for","with","and","all","every","some","any","new","me","us","in","on","at","of","as","about","so","are","is","was"];
    static readonly string[] commands=["next","back","skip","previous","new tab","next tab","previous tab","go back","go forward","go home","scroll up","scroll down","mute","unmute","pause","play","next video","previous video","volume up","volume down","turn it up","turn it down","refresh","reload","full screen","minimize","maximize","undo","undo that","redo","redo that","maximize it","minimize it","restore it","copy","copy that","paste","paste it","save","save it","select all","take a screenshot","press enter","zoom in","zoom out","show desktop","open settings"];
    // Two bad readings of the same short command can still point at one command together, as "New tables"
    // and "new tabit" do at "new tab". Closing and deleting are never guessed.
    internal static string Command(string full,string live){
        string a=Letters(full),b=Letters(live);
        if(a==b || a.Length<3 || b.Length<3 || full.Length>24 || Regex.IsMatch(full+" "+live,@"(?i)\b(?:not|never|no|don.?t|stop|cancel|close|quit|delete|remove)\b"))return full;
        string? best=null;double most=0,second=0;
        foreach(string c in commands){
            string k=Letters(c);if(k==a)return full;
            double x=Near(a,k),y=Near(b,k),near=x<.6 || y<.6?0:(x+y)/2;
            if(near>most){second=most;most=near;best=c;}else if(near>second)second=near;
        }
        return best!=null && most>=.7 && most-second>=.12?char.ToUpperInvariant(best[0])+best[1..]:full;
    }
    /// <summary>The one open window that these words name, although a letter or two were heard wrong. Null when none or two fit.</summary>
    internal static string? Heard(string said,IReadOnlyCollection<string> open){
        static string Plain(string s)=>Regex.Replace(Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim(),@"^(?:(?:the|my|this|that|window|windows|pc|computer|google|microsoft) )+(?=\S)|(?<=\S)(?: (?:window|windows|app|application|program|page))+$","");
        string word=Plain(said);
        if(word.Length<4)return null; // Too short to tell apart.
        var near=open.Select(n=>(Name:n,Fit:Plain(n)==word?1:Alike(word,Plain(n)))).OrderByDescending(x=>x.Fit).ToArray();
        return near.Length>0 && near[0].Fit>=.75 && (near.Length==1 || near[0].Fit-near[1].Fit>=.15)?near[0].Name:null;
    }
    internal static double Near(string a,string b)=>Math.Max(Share(a,b),Share(Sound(a),Sound(b))*.93);
    /// <summary>How much two readings sound alike, from 0 to 1.</summary>
    internal static double Alike(string first,string second)=>Near(Letters(first),Letters(second));
    static double Share(string a,string b){
        if(a.Length==0 || b.Length==0)return 0;
        var row=Enumerable.Range(0,b.Length+1).ToArray();
        for(int i=1;i<=a.Length;i++){
            int corner=row[0];row[0]=i;
            for(int j=1;j<=b.Length;j++){int up=row[j];row[j]=Math.Min(Math.Min(up,row[j-1])+1,corner+(a[i-1]==b[j-1]?0:1));corner=up;}
        }
        return 1-row[b.Length]/(double)Math.Max(a.Length,b.Length);
    }
    static string Letters(string text)=>string.Concat(text.ToLowerInvariant().Where(char.IsLetterOrDigit));
    // Letters that a listener mixes up count as one, and doubled ones as single.
    static string Sound(string text){
        text=text.Replace("ph","f").Replace("ck","k").Replace("sh","s").Replace("ch","k").Replace("th","t").Replace("x","ks").Replace("qu","kw");
        var o=new StringBuilder();
        foreach(char c in text){
            char k=c switch{'c' or 'q' or 'g'=>'k','z'=>'s','d'=>'t','b'=>'p','v'=>'f','m'=>'n','e' or 'i' or 'y' or 'o' or 'u'=>'a',_=>c};
            if(o.Length==0 || o[^1]!=k)o.Append(k);
        }
        return o.ToString();
    }
}
