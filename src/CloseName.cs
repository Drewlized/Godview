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
