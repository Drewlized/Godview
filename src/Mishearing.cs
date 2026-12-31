using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;

// A whole short request that was heard slightly wrong: "minimites chrome", "swish to Gmail", "open know pad", "close window
// settings". It is compared by sound with what can be asked of the windows that are open and the apps that are here. It counts
// only when one meaning fits and the next best is clearly worse. What closes something is only ever a question afterwards.
internal static class Mishearing
{
    /// <param name="Request">The request in plain words.</param>
    /// <param name="Risky">It closes something, or both readings agreed on other words. The person is asked first.</param>
    /// <param name="Exact">Every word was heard right, only their order was unusual.</param>
    internal sealed record Found(string Request,bool Risky,bool Exact);

    sealed record Form(string Before,string After,string Says,bool Open=false,bool Sites=false,bool Odd=false);
    static readonly Form[] forms=[
        new("open","","Open {0}",true,true),new("open the","window","Open {0}",true,true),new("launch","","Open {0}",true),new("start","","Open {0}",true),
        new("switch to","","Switch to {0}",false,true),new("switch back to","","Switch to {0}",false,true),new("go to","","Switch to {0}",false,true),new("go back to","","Go back to {0}",false,true),
        new("bring","to the front","Bring {0} to the front"),new("minimize","","Minimize {0}"),new("minimize the","window","Minimize {0}"),new("minimize window","","Minimize {0}",Odd:true),
        new("maximize","","Maximize {0}"),new("maximize the","window","Maximize {0}"),new("maximize window","","Maximize {0}",Odd:true),new("move","to the other screen","Move {0} to the other screen"),
        new("move","to the other monitor","Move {0} to the other screen"),
        new("close","","Close {0}"),new("close","window","Close {0}"),new("close the","window","Close {0}"),new("close window","","Close {0}",Odd:true)];
    // The same meaning in other words stands on one line.
    static readonly string[][] commands=[["New tab","open a new tab"],["Next tab"],["Previous tab"],["Close this tab","close the tab"],["Close this window","close the window"],["Open a new window","new window"],
        ["Scroll down"],["Scroll up"],["Go back"],["Go forward"],["Turn the volume up","volume up"],["Turn the volume down","volume down"],["Mute the sound","mute"],["Unmute the sound","unmute"],
        ["Pause the video","pause"],["Play the video"],["Next song"],["Previous song"],["Skip this song"],["Next video"],["Previous video"],["Minimize this window","minimize the window"],["Maximize this window","maximize the window"],
        ["Take a screenshot"],["Zoom in"],["Zoom out"],["Refresh the page","refresh this page"],["Copy that"],["Paste it here"],["Undo that"],["Redo that"],["Full screen"],["Show the desktop"],
        ["Open my downloads","open the downloads folder"],["Open my documents","open the documents folder"],["Open the start menu"],["Turn on night light"],["Turn off night light"],["Turn on Bluetooth"],["Turn off Bluetooth"],
        ["Turn on Wi-Fi"],["Turn off Wi-Fi"],["Open sound settings"],["Open display settings"],["Turn the brightness up"],["Turn the brightness down"],["Select all"],["Bring back the last tab","reopen the last tab"]];
    static readonly Regex Polite=new(@"^(?:(?:hey|okay|ok|so|um+|uh+|please|now|and|just|(?:can|could|would|will) you) )+|(?: (?:please|now|for me|thanks|thank you))+$",RegexOptions.CultureInvariant);
    // A no, a condition, a second request or somebody's story is never put right by its sound.
    static readonly Regex Never=new(@"\b(?:(?<!^(?:open|launch|start|close|minimize|maximize|bring|move|switch to|go to|go back to) (?=no \p{L}))no|not|never|don ?t|dont|stop|cancel|wait|nothing|without|unless|if|when|because|then|and|but|or|delete|remove|send|buy|pay|i|i m|he|she|they|we|was|were|is|are|did|does|said|how|why)\b",RegexOptions.CultureInvariant);
    // Verbs of other requests. "Restart Chrome" was heard right, however close "start Chrome" comes.
    static readonly HashSet<string> verbs=[.."open launch start switch go bring minimize maximize move close restart repeat read unmute mute play pause resume skip next previous new take show hide zoom scroll refresh reload copy paste undo redo turn select search find click press type write set make tell remind add rename save print drag drop pin snap resize lock sign log call text email translate summarize record share upload download install update connect disconnect enable disable raise lower increase decrease put pull push reopen forward back full check clear sort filter bookmark explain fix run test reply answer draft book order".Split(' ')];
    // What people ask for besides windows. Heard as such words, "next slide" is no "next video" and "go to sleep" is no app.
    static readonly HashSet<string> things=[.."this that these those it one ones them here there my the a an all everything something last first current other another track slide email mail inbox message chat call sleep bass treble bed work home top bottom end start beginning middle side left right picture photo image link button menu list line word sentence paragraph comment cell row column sheet document documents download downloads file files folder incognito private window windows tab tabs page browser game music movie show episode chapter channel stream playlist album artist volume brightness light screen monitor display computer pc laptop desktop desktops calculator clock timer alarm door light lights up down in out on off over back forward louder quieter faster slower bigger smaller new next old whole main same own app apps application program programs website websites site sites radio note notes notebook notepad news weather map maps calendar contact contacts account accounts profile post posts story photos pictures images song songs tracks videos clip clips podcast station lyrics subtitles captions chats calls channels messages emails mails letter book books list lists project projects task tasks reminder event meeting camera microphone mic keyboard mouse speaker speakers headphones printer phone tv television box dialog popup panel bar sidebar toolbar settings options history bookmark bookmarks favorites cart basket order orders bill door doors window curtains fridge car garage box door gate shop store bank school class room table chair bag water tea coffee dinner lunch game games level match round team server party".Split(' ')];
    // "Know pad" sounds like "note pad".
    static string Silent(string s)=>Regex.Replace(Regex.Replace(s,"^(?:kn|gn)","n"),"ow(?![aeiou])","o");
    static string First(string s)=>s.Split(' ')[0];
    static string Words(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant().Replace("'","").Replace("\u2019",""),@"[^\p{L}\p{N}+]+"," ").Trim(),"^god ?view ","");
    static string Tidy(string text)=>Polite.Replace(Polite.Replace(Words(text),""),"").Trim();
    static string Joined(string s)=>s.Replace(" ","");

    sealed class Heard(string text)
    {
        internal readonly string All=Joined(text);
        readonly string[] words=text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        readonly Dictionary<string,double> known=[];
        internal int Count=>words.Length;
        double Near(string a,string b)
        {
            if(b.Length==0)return a.Length==0?1:0;
            if(a.Length==0)return 0;
            string key=a+"|"+b;
            if(!known.TryGetValue(key,out double near))known[key]=near=a==b?1:Math.Max(CloseName.Near(a,b),CloseName.Near(Silent(a),Silent(b))*.97);
            return near;
        }
        internal double Whole(string command)=>Near(All,Joined(Words(command)));
        // Each part has to sound right by itself, or "open the door" would be close to every short name.
        internal double Fits(Form form,string name,double least,double named)
        {
            string before=Joined(form.Before),after=Joined(form.After),app=Joined(Words(name));double best=0;
            int whole=before.Length+app.Length+after.Length;
            for(int i=1;i<words.Length;i++)for(int j=form.After==""?words.Length:i+1;j<=words.Length;j++){
                if((form.After=="")!=(j==words.Length))continue;
                double verb=Near(string.Concat(words[..i]),before);if(verb<least && (form.After.Length<9 || i>1))continue;
                if(words[i]=="no" && !app.StartsWith("no",StringComparison.Ordinal))continue; // "Close no tepad" is Notepad and nothing else.
                double called=Near(string.Concat(words[i..j]),app);if(called<named)continue;
                double end=Near(string.Concat(words[j..]),after);if(form.After!="" && end<least)continue;
                // "Blue Telegram to the other screen": the name and the end were heard, so the one short word before them was the verb.
                if(verb<least){if(called>.9 && end>.95)best=Math.Max(best,.86);continue;}
                best=Math.Max(best,(verb*before.Length+called*app.Length+(after==""?0:end*after.Length))/whole);
            }
            return best;
        }
    }

    /// <summary>Whether these words could be such a request at all. Cheap, and asked before the open windows are read.</summary>
    internal static bool Possible(string full,string live)
    {
        string a=Tidy(full);
        return a.Length is >=4 and <=60 && a.Count(c=>c==' ')<=7 && !Never.IsMatch(a) && !Never.IsMatch(Tidy(live));
    }
    /// <param name="full">What the careful reader wrote.</param>
    /// <param name="live">What the quick reader wrote, or "" when there was one reading.</param>
    /// <param name="open">Names of the apps with a window now.</param>
    /// <param name="apps">Apps that may be opened without a question.</param>
    /// <param name="sites">Websites known by name.</param>
    /// <param name="known">Every name that GODVIEW knows. One that was heard right is never changed into another.</param>
    internal static Found? Read(string full,string live,IReadOnlyCollection<string> open,IReadOnlyCollection<string> apps,IReadOnlyCollection<string> sites,IReadOnlyCollection<string> known)
    {
        string a=Tidy(full),b=Tidy(live);
        if(!Possible(full,live))return null;
        var right=known.Concat(open).SelectMany(n=>new[]{Words(n),First(Words(n))}).Where(n=>n.Length>2).ToHashSet(); // "OBS" is OBS Studio.
        if(forms.Any(f=>!f.Odd && (a+" ").StartsWith(f.Before+" ",StringComparison.Ordinal) && (f.After=="" || a.EndsWith(" "+f.After,StringComparison.Ordinal)) &&
            a.Length>f.Before.Length+f.After.Length+2 && right.Contains(a[f.Before.Length..^f.After.Length].Trim())))return null;
        // "Unmute Discord", "skip this one": a verb and what it is about, both real words. Nothing was misheard.
        string rest=a.Contains(' ')?a[(a.IndexOf(' ')+1)..]:"";
        bool sensible=verbs.Contains(First(a)) && (right.Contains(rest) || rest!="" && rest.Split(' ').All(things.Contains)) || a.Split(' ').All(things.Contains) || First(a)=="go" && a.Split(' ')[1..].All(w=>w=="to" || things.Contains(w));
        // "Close window settings": every word is right and only their order is unusual.
        foreach(var form in forms.Where(f=>f.Odd))foreach(string name in open)if(a==form.Before+" "+Words(name))return new(string.Format(form.Says,name),form.Says.StartsWith("Close",StringComparison.Ordinal),true);
        if(sensible)return null;
        Heard first=new(a),second=new(b);bool two=b.Length>3;
        string? best=null;double most=0,next=0;bool exact=false,plain=false;
        void Offer(string says,double x,double y,bool odd=false,bool fixedOne=false)
        {
            // Two readings that both come near are worth more than one.
            double score=two?Math.Max(x*.6+y*.4,Math.Min(x,.97)*.88):x;
            if(says==best){most=Math.Max(most,score);exact|=odd && x>.999;return;}
            if(score>most){next=most;most=score;best=says;plain=fixedOne;exact=odd && x>.999;}else if(score>next)next=score;
        }
        foreach(var same in commands){
            if(verbs.Contains(First(a)) && !same.Any(c=>First(Words(c))==First(a)))continue;
            double x=same.Max(first.Whole),y=two?same.Max(second.Whole):0;
            if(x>.999)return null; // Heard right.
            if(x>=.55)Offer(same[0],x,y,fixedOne:true);
        }

        foreach(var form in forms)foreach(string name in (form.Open?apps:open).Concat(form.Sites?sites:[]).Distinct(StringComparer.OrdinalIgnoreCase)){
            if(name.Length is <3 or >40 || verbs.Contains(First(a)) && First(form.Before)!=First(a))continue;
            double x=first.Fits(form,name,.5,Named);if(x<.55)continue;
            Offer(string.Format(form.Says,name),x,two?second.Fits(form,name,.4,.5):0,form.Odd);
        }
        if(best==null || most<Enough || most-next<Clear)return null;
        // Two readings that agree on other words were perhaps heard right. Then a fixed command is only a question.
        return new(best,best.StartsWith("Close",StringComparison.Ordinal) || plain && a==b,exact);
    }
    const double Enough=.74,Clear=.08,Named=.68;
}
