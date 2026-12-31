using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>In this program these words mean this control, or, with an empty Kind, this other request of the person's own.
/// Missed: how often in a row the control was not there.</summary>
internal sealed record LearnedMeaning(string Program,string App,string Words,string Kind,string Name,int Missed=0);

/// <summary>What one request did, for as long as a correction can still be about it.</summary>
/// <param name="Pressed">The one control that was pressed. Null when none was, or several.</param>
/// <param name="Worked">False when the request failed.</param>
/// <param name="From">The learned meaning that was used for it.</param>
/// <param name="Wrong">The person said that it was wrong, or took it back.</param>
/// <param name="Asked">GODVIEW asked what was meant instead. Offer: the one control it named for that.</param>
internal sealed record LearnedAct(string Words,nint Window,string Program,string App,(string Kind,string Name)? Pressed,bool Worked,long Time,int Turn,
    LearnedMeaning? From=null,bool Wrong=false,bool Asked=false,string Offer="");

/// <summary>Reads corrections, and decides what may be learned from them. Pure rules: no window, no file.</summary>
internal static class Learning
{
    internal const int Lasts=45_000;
    internal enum Said{Nothing,Wrong,Other,Meant,Undo}
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    const string Thing="(?:one|button|link|thing|tab|menu|icon|option|control|place)";
    const string Not=@"(?:not (?:that|this)(?: "+Thing+@")?|(?:(?:that s|it s|this is|that is|that was|you (?:clicked|pressed|hit|chose|picked|opened)) )?(?:the )?wrong (?:"+Thing+@")|(?:(?:that s|it s|that is|that was) )?not (?:what i (?:meant|said|wanted|asked(?: for)?)|the (?:right )?"+Thing+@")|i didn t (?:mean|say|want) that(?: "+Thing+@")?|that s wrong|that is wrong)";
    const string Lead=@"(?:(?:no+|nope|nah|oops|whoops|sorry|wait|hey|um+|uh+|godview|orbit) )*";
    static readonly Regex wrong=new("^"+Lead+Not+"(?: "+Lead+Not+")*$",Opt);
    static readonly Regex other=new("^"+Lead+"(?:(?:"+Not+") )*(?:"+Lead+")(?:i (?:mean|meant|want|wanted|said) )?the other "+Thing+"(?: please)?$",Opt);
    static readonly Regex undo=new(@"^(?:"+Lead+@")?(?:please )?(?:undo|undo (?:that|it|this)|take (?:that|it) back|put (?:that|it) back|go back|revert (?:that|it))(?: please)?$",Opt);
    // "No thanks" and "no problem" are talk. A plain "no" needs "I meant", "the ... button" or a request after it.
    static readonly Regex meant=new("^"+Lead+"(?:(?:"+Not+") )*(?:"+Lead+")(?:i (?:meant|mean|said)|i wanted) (?:to )?(?<x>.+)$|^"+Lead+"(?:(?:"+Not+") )+"+Lead+"(?<x>.+)$|^(?:(?:no+|nope) )+(?<x>the .+ (?:button|tab|menu|icon|option|tool)|(?:click|press|open|choose|select|use|show) .+)$",Opt);
    internal static string Plain(string s)=>Regex.Replace(Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim(),@"^(?:(?:please|just|can you|could you|would you|will you|hey|godview|orbit|okay|ok|now) )+|(?: (?:please|now|for me|thanks|thank you))+$","",Opt).Trim();

    /// <summary>What a short sentence says about the request before it. What: the thing that was meant instead.</summary>
    internal static (Said Kind,string What) Read(string q)
    {
        if(q.Length>90 || q.Contains('?') || q.IndexOfAny(['"','“','”','\n','@'])>=0)return default;
        string s=Regex.Replace(q.ToLowerInvariant(),@"[^\p{L}\p{N}+]+"," ").Trim();
        if(wrong.IsMatch(s))return (Said.Wrong,"");
        if(other.IsMatch(s))return (Said.Other,"");
        if(undo.IsMatch(s))return (Said.Undo,"");
        if(!meant.Match(s).Success)return default;
        string x=Regex.Replace(meant.Match(s).Groups["x"].Value,@"(?: (?:please|instead))+$","");
        // "I mean it", "I said that already", "I meant to tell you", "I mean the weather is nice": talk.
        if(x.Length<2 || x.Split(' ').Length>8 || Regex.IsMatch(x,@"^(?:it|this|that|them|these|those|you|i|he|she|we|they|yes|no|so|what|why|how|who|when|where|if|because|well|like|really|tell|say|ask|not|never|don t|do not)\b|\b(?:is|are|was|were|am|will|would|don t|not|never|and|then|or)\b",Opt))return default;
        return (Said.Meant,x);
    }
    const string Verb=@"^(?:click|press|tap|hit|push|open|choose|pick|select|use|show|switch to|go to|start|launch|turn|minimi[sz]e|maximi[sz]e|scroll|zoom|mute|unmute|play|pause|move|make|set|hide|check|uncheck)\b";
    /// <summary>A request of its own, and no name that answers a question.</summary>
    internal static bool Orders(string q)=>Regex.IsMatch(Plain(q),Verb+" .",Opt);
    /// <summary>The corrected request. "The export button" after a wrong press is "click export".</summary>
    internal static string Request(string what,LearnedAct last)
    {
        if(Regex.IsMatch(what,Verb+" .",Opt))return what;
        string name=Regex.Replace(what,@"^(?:the|my|a|an) (?=.)| (?:button|icon)$","",Opt);
        // "Open the pictures", "no, I meant Paint" keeps its verb while nothing was pressed.
        return (last.Pressed==null && Regex.Match(Plain(last.Words),@"^(?:open|show|launch|start|go to|switch to)\b",Opt) is {Success:true} v?v.Value:"click")+" "+name;
    }

    static readonly HashSet<string> small=[..("the a an my this that it to of in on at for from with and or please now up down out off over me i click press tap hit push open choose pick select use show go start launch turn make set button tab menu icon option tool one thing").Split(' ')];
    static IEnumerable<string> Stems(string s)=>Plain(s).Split(' ').Where(w=>w.Length>2 && !small.Contains(w)).Select(w=>Regex.Replace(w,@"(?:ing|ed|es|s)$","",Opt));
    /// <summary>The words that say what it is about, without "click", "the" and the like.</summary>
    internal static string Bare(string s)=>string.Join(' ',Plain(s).Split(' ').Where(w=>w.Length>2 && !small.Contains(w)));
    /// <summary>Whether both sentences are about the same thing. "Click share" and "click copy" are two requests.</summary>
    internal static bool Alike(string a,string b,Func<string,string,bool>? shares=null)=>Stems(a).Intersect(Stems(b)).Any() || shares?.Invoke(a,b)==true;

    // Text of the person's own, other people, and what lasts. Words with these are never kept, whatever they turned out to mean.
    static readonly Regex holds=new(@"\b(?:type|write|says?|tell|send|sent|messages?|e ?mails?|mail|inbox|text(?! (?:tool|size|box))|reply|answer|call|phone|chat|dictate|search|google|look up|find|remind|reminder|note that|remember|forget|paste|sign (?:in|out|up)|log ?(?:in|out)|accounts?|pass ?(?:word|code|phrase|key)s?|pin|(?:zip|access|security|verification|sign in) codes?|buy|order|pay|payment|purchase|checkout|subscribe|donate|delete|remove|erase|clear|empty|discard|trash|uninstall|close|quit|exit|kill|post|publish|upload|share|submit|save|shut|restart|reboot|format (?:the |my |this )?(?:disk|drive|usb|stick|card|pc)|reset|block|install|allow|accept|agree|confirm)\b",Opt);
    static readonly Regex never=new(@"^(?:yes|yeah|yep|no|nope|ok|okay|sure|stop|cancel|undo|redo|pause|resume|play|next|back|again|continue|go|wait|help|enter|escape|hello|hi|thanks|the other one|do it|go ahead|never ?mind)$",Opt);
    static readonly Regex leans=new(@"\b(?:it|its|that|this|them|these|those|there|here|both|other|again|same|one)\b",Opt);
    static readonly HashSet<string> first=[..("aaron adam adrian alan alex alexander alice alicia amanda amy andrea andrew angela anna anne annie anthony antonio ashley barbara ben benjamin beth betty brandon brenda brian bruce carl carla carlos carol caroline catherine charles charlie charlotte chloe chris christian christina christine christopher cindy claire claudia cynthia daniel david deborah dennis diana diane diego donna dorothy doug drew dylan edward elena eli elizabeth ella emily emma eric erik ethan eva evan fatima felix fernando fiona francisco frank gary george greg gregory hannah harold harry heather helen henry ian isaac isabel isabella jack jacob jake james jamie jan jane janet jason jean jeff jeffrey jennifer jenny jeremy jesse jessica jesus jim joan joe joel john johnny jonathan jordan jorge jose joseph josh joshua juan judith judy julia julian julie justin karen karl kate katherine kathleen kathryn katie keith kelly ken kenneth kevin kim kimberly kyle larry laura lauren leo leon liam lily linda lisa logan louis lucas lucia lucy luis luke maggie manuel marco margaret maria marie marilyn mario martha martin mary matt matthew maya megan melissa mia michael michelle miguel mike mohammed molly monica muhammad nancy natalie nathan nicholas nick nicole noah nora oliver olivia oscar pamela patricia patrick paul pedro peter philip rachel ralph raymond rebecca ricardo richard robert roberto roger ronald ryan sam samantha samuel sandra sara sarah scott sean sebastian sharon simon sofia sophia sophie stephanie stephen steve steven susan teresa theresa thomas tim timothy tina todd tom tony tyler vanessa victoria vincent walter wendy william zachary zoe").Split(' ')];
    /// <summary>Does this name somebody? A first name, or two words written as a name of which one is no everyday word. A guess: a rare single name can slip through.</summary>
    internal static bool Person(string text)=>Regex.Matches(text,@"[\p{L}'’]+").Select(m=>Regex.Replace(m.Value.ToLowerInvariant(),"['’]s$","")).Any(first.Contains) ||
        Regex.Matches(text,@"(?=\b(\p{Lu}[\p{Ll}'’-]+) (\p{Lu}[\p{Ll}'’-]+)\b)").Any(m=>!WordMeanings.Ordinary(m.Groups[2].Value) || !WordMeanings.Ordinary(m.Groups[1].Value) && !Regex.IsMatch(m.Groups[1].Value,"^(?:Click|Open|Show)$"));
    /// <summary>May these words of the person be kept? Only a short request that means the same tomorrow.</summary>
    internal static bool Keepable(string words)
    {
        string s=Plain(words);
        return s.Length is >=4 and <=60 && s.Split(' ').Length<=9 && words.IndexOfAny(['"','“','”','\n','@','/','\\',':'])<0 && Regex.Count(s,@"\d")<=3 &&
            !never.IsMatch(s) && !holds.IsMatch(s) && !leans.IsMatch(s) && !Regex.IsMatch(s,@"\b(?:don t|do not|not|never|if|when|then|and)\b",Opt) &&
            Read(words).Kind==Said.Nothing && !Person(words) && !PrivateText.Private(words) && !SecretRule.Found(words);
    }
    /// <summary>May this control be kept? Only a kind that is a command, never a link, a list entry or text, and never a name that sends, buys, deletes or signs in.</summary>
    internal static bool Keepable(string kind,string name,Func<string,string,bool> lasts)=>
        kind is "Button" or "MenuItem" or "TabItem" or "CheckBox" or "RadioButton" && name.Trim().Length is >=2 and <=40 && name.Trim().Split(' ').Length<=5 && Regex.Count(name,@"\d")<=3 &&
        name.IndexOfAny(['@','\n','/','\\'])<0 && !holds.IsMatch(Plain(name)) && !Person(name) && !PrivateText.Private(name) && !SecretRule.Found(name) && !lasts(kind,name) &&
        // The tabs of an editor are the person's documents.
        !(kind=="TabItem" && Regex.IsMatch(name,@"\.[A-Za-z0-9]{1,5}\*?$|^\*"));
    // Other people see or write what is in these. Their buttons can carry names.
    internal static bool People(string program,string app,string title="")=>
        Regex.IsMatch(program+" "+app,@"(?i)outlook|\bolk\b|hxoutlook|thunderbird|\bmail\b|mailbird|postbox|betterbird|protonmail|teams|zoom|webex|slack|discord|skype|lync|whatsapp|telegram|signal|viber|messenger|messages|phone ?link|phoneexperience|wechat|\bline\b|element|mumble|teamspeak|anydesk|teamviewer") ||
        Regex.IsMatch(title,@"(?i)\b(?:gmail|outlook|inbox|e-?mail|mail|whatsapp|messenger|slack|discord|teams|telegram|messages|chat)\b");

    /// <summary>What follows from a request after a wrong one. Null: learn nothing.</summary>
    /// <param name="named">The person said "I meant ..." or answered the question about it with a name and nothing else.</param>
    internal static LearnedMeaning? From(LearnedAct before,LearnedAct now,bool named,bool browser,bool ownWords,Func<string,string,bool> lasts,Func<string,string,bool>? shares=null)
    {
        if(!now.Worked || before.Window!=now.Window || before.Program!=now.Program || now.Time-before.Time is <0 or >Lasts*2 || !Keepable(before.Words))return null;
        // A second request after one that worked is only the next step. It counts when the first was wrong or did nothing.
        if(!named && (before.Worked && !before.Wrong || !Alike(before.Words,now.Words,shares)))return null;
        if(now.Pressed is (string kind,string name)){
            // A page writes its own names, so none of them is kept.
            if(browser || before.Pressed==now.Pressed || !Keepable(kind,name,lasts))return null;
            return new(before.Program,before.App,Plain(before.Words),kind,name.Trim());
        }
        string own=Plain(now.Words);
        return ownWords && Keepable(now.Words) && own!=Plain(before.Words)?new(before.Program,before.App,Plain(before.Words),"",own):null;
    }
    /// <summary>The one other control that fits the same words. Null when none or several do.</summary>
    internal static (string Kind,string Name)? OtherThan((string Kind,string Name) pressed,string words,IEnumerable<(string Kind,string Name)> all)
    {
        var said=Stems(words).ToHashSet();
        var best=all.Where(c=>c.Name.Length>0 && Plain(c.Name)!=Plain(pressed.Name)).DistinctBy(c=>Plain(c.Name))
            .Select(c=>(c,n:Stems(c.Name).Distinct().Count(said.Contains))).Where(x=>x.n>0).OrderByDescending(x=>x.n).Take(2).ToArray();
        return best.Length==1 || best.Length==2 && best[0].n>best[1].n?best[0].c:null;
    }

    internal enum Order{None,List,ForgetLast,ForgetAll}
    internal static Order Ask(string q)
    {
        string s=Plain(q);
        if(Regex.IsMatch(s,@"^(?:what (?:have|did) you (?:learn(?:ed|t)?)(?: from (?:me|(?:my|your) (?:mistakes|corrections)))?|what you (?:ve |have )?learn(?:ed|t)|(?:show|tell|list)(?: me)? (?:everything |all )?(?:(?:that )?you (?:ve |have )?|what you (?:ve |have )?)learn(?:ed|t))$",Opt))return Order.List;
        if(Regex.IsMatch(s,@"^(?:forget|erase|delete|clear) (?:everything|all|all of it|what)(?: (?:of )?(?:that |what )?)?(?:you (?:ve |have )?)learn(?:ed|t)(?: from (?:me|my corrections))?$|^(?:forget|erase|delete|clear) (?:all )?(?:your |the )?learned (?:meanings|words|things)$",Opt))return Order.ForgetAll;
        return Regex.IsMatch(s,@"^(?:forget (?:that|it|this)(?: one)?|(?:don t|do not) (?:remember|learn) (?:that|it|this)|unlearn (?:that|it|this))$",Opt)?Order.ForgetLast:Order.None;
    }
    internal static string Tell(LearnedMeaning m)=>$"In {m.App}, “{m.Words}” means "+(m.Kind==""?$"“{m.Name}”.":$"the {m.Kind switch{"MenuItem"=>"menu entry","TabItem"=>"tab","CheckBox"=>"checkbox","RadioButton"=>"option",_=>"button"}} “{m.Name}”.");
}

/// <summary>The learned meanings of this PC, encrypted for this Windows user. Nothing here reads a screen or sends anything.</summary>
internal sealed class LearnedStore(string file,Func<byte[],byte[]> close,Func<byte[],byte[]> open)
{
    internal const int Most=300,Misses=2;
    readonly System.Threading.Lock gate=new();
    List<LearnedMeaning>? known;
    List<LearnedMeaning> Items()
    {
        if(known!=null)return known;
        if(!File.Exists(file))return known=[];
        // A damaged file holds nothing that can be used, and the next thing learned replaces it.
        try{return known=JsonSerializer.Deserialize<List<LearnedMeaning>>(open(File.ReadAllBytes(file)))?.Where(m=>m is {Program:not null,App:not null,Words.Length:>0,Kind:not null,Name.Length:>0}).ToList()??[];}
        catch(Exception e)when(e is CryptographicException or JsonException){return known=[];}
    }
    void Save(List<LearnedMeaning> next)
    {
        if(next.Count==0)Gone();
        else{
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            string part=file+".tmp";
            File.WriteAllBytes(part,close(JsonSerializer.SerializeToUtf8Bytes(next)));
            File.Move(part,file,true);
        }
        known=next;
    }
    static bool Same(LearnedMeaning a,LearnedMeaning b)=>a.Program==b.Program && a.Words==b.Words;
    internal LearnedMeaning[] All(){lock(gate)return [..Items()];}
    internal LearnedMeaning? Find(string program,string words){string s=Learning.Plain(words);lock(gate)return Items().LastOrDefault(m=>m.Program==program && m.Words==s);}
    /// <summary>A newer meaning of the same words in the same program takes the place of the old one.</summary>
    internal void Learn(LearnedMeaning m){lock(gate){var next=Items().Where(x=>!Same(x,m)).Append(m).ToList();if(next.Count>Most)next.RemoveRange(0,next.Count-Most);Save(next);}}
    internal bool Drop(LearnedMeaning m){lock(gate){var next=Items().Where(x=>!Same(x,m)).ToList();if(next.Count==Items().Count)return false;Save(next);return true;}}
    /// <summary>Its control was there, or not. Not there twice in a row: it is dropped.</summary>
    internal void Seen(LearnedMeaning m,bool there)
    {
        lock(gate){
            int at=Items().FindIndex(x=>Same(x,m));if(at<0 || there && Items()[at].Missed==0)return;
            var next=Items().ToList();
            if(!there && next[at].Missed+1>=Misses)next.RemoveAt(at);else next[at]=next[at] with{Missed=there?0:next[at].Missed+1};
            Save(next);
        }
    }
    internal void Clear(){lock(gate){Gone();known=[];}}
    void Gone(){foreach(string f in new[]{file+".tmp",file})if(File.Exists(f))File.Delete(f);}
}
