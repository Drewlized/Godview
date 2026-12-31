using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Where on the page somebody wants to be: "scroll to the prices", "back to the top", "next section". Reads words only.
/// One direction and one distance ("scroll down a bit") stay with ScrollRequest, slow scrolling with GlideRequest.
/// </summary>
/// <param name="To">top, bottom, middle, back (where it was before the last jump), next, previous or named.</param>
/// <param name="Way">1 further down, -1 further up, 0 when no direction was said. It only decides between equals.</param>
/// <param name="Part">Which part of the window: "" the page, "here" under the mouse, left or right.</param>
/// <param name="Sure">The words can only be about scrolling. Otherwise another way may take them when nothing fits.</param>
internal sealed record PlaceWish(string To,string Name="",int Way=0,string Part="",bool Sure=true)
{
    const string Kinds=@"(?:section|part|bit|heading|header|headline|chapter|paragraph|passage|place|spot|area)";
    const string Page=@"(?:page|document|doc|site|website|web ?page|article|list|text|file|pdf|screen|window|panel|menu|sidebar|feed|chat|conversation|thread|it|everything)";
    const string On=@"(?: (?:of|on|in) (?:the |this |that |my )?(?:whole )?"+Page+")?";
    static readonly Regex Lead=new(@"^(?:(?:um+|uh+|er|hey|okay|ok|so|now|then|and|please|just|quickly|go ahead and|godview|can you|could you|would you|will you|can we|could we|let s|let us|i want you to|i d like you to|i want to|i d like to|i need to|i wanna|try to|skip (?:all |over )?(?:the |this |that )?(?:\w+ ){1,3}and) )+");
    static readonly Regex Tail=new(@"(?: (?:please|now|for me|thanks|thank you|again|real quick|if you can|on (?:this|the) page|in (?:this|the) (?:page|article|document|list|pdf)|on here))+$");
    // Somebody who tells or asks something, or wants it not to happen.
    static readonly Regex Talk=new(@"^(?:how|why|what|when|who|did|does|do|is|are|was|if|don t|do not|never|stop|i (?:can t|cannot|don t|always|had|have to|just|was))\b|\b(?:don t|do not|never|instead of|without)\b");
    // "And click it" is a second step. Somebody else takes the whole sentence apart.
    static readonly Regex More=new(@"\b(?:and|then) (?:then )?(?:click|press|tap|open|read|copy|select|play|tell|type|send|buy|delete|close|find|search|write|add|sign|log|scroll|go|show|summari[sz]e|explain|check|download|save|print)\b");
    // These are places in something else than a page: a video, a tab, a table, a program.
    static readonly Regex Elsewhere=new(@"\b(?:minutes?|seconds?|tabs?|windows?|desktop|taskbar|start menu|display|monitor|song|track|scene|slide|cell|column|line \d+|folder|app|program|website|video|ad|ads|intro|chorus)\b|\b\d+ \d\d$|^(?:sleep|bed|work|home|google|youtube|settings)$");
    static readonly Regex PartWords=new(@" ?(?:(?:in|on|of) )?(?:the |this |that )?(?:(?<side>left|right)(?: hand)?(?: side)? ?(?:panel|sidebar|side ?bar|pane|column|list|menu|box)|(?:panel|sidebar|side ?bar|pane|column|list|menu|box) (?:on|at|to) the (?<side>left|right)(?: side)?|(?<side>sidebar|side ?bar)|(?<here>(?:under|at|below) (?:my|the) (?:mouse|cursor|pointer)|(?:this|that) (?:little |small )?(?:panel|box|list|pane|menu)))\b");
    static readonly Regex Ends=new(@"^(?:(?:scroll(?: it| this)?|go|jump|skip|move|head|get|take me|bring me|get me|send me|slide|page|run)(?: the "+Page+@")? )?(?<way>(?:(?:all the way|right|straight|way|clear|back|down|up|over) )*)(?:to |at )?(?:the |its )?(?:very |absolute )?(?<end>top|start|beginning|bottom|end|middle|center|centre|halfway(?: point)?|half ?way (?:down|up|through)|footer)"+On+"$");
    static readonly Regex AllTheWay=new(@"^(?:(?:scroll|go|jump|move|head|get|take me|bring me)(?: (?:it|this|the "+Page+@"))? )?(?:back )?(?:(?<dir>up|down) all the way|(?:all the way|completely|right|clear) (?:back )?(?<dir>up|down)|(?:as far )(?<dir>up|down)(?: as (?:it|you|i) (?:goes|go|can(?: go)?)))$");
    static readonly Regex Return=new(@"^(?:(?:scroll|go|jump|take me|bring me|get me|move|head) )?(?:back )?(?:to )?where (?:i|we) (?:was|were|left off|stopped)(?: (?:reading|before|just now|a (?:moment|second) ago))*$");
    static readonly Regex Step=new(@"^(?:(?:scroll|go|jump|skip|move|take me|bring me|show me)(?: (?<dir>down|up|back|ahead|forward))?(?: to)? )?(?:the )?(?:(?<step>next|following|previous|last|prior) (?:"+Kinds+@")|(?<one>one) (?:"+Kinds+@")(?: (?<dir>up|down|back|further|ahead|forward))?)$|^skip (?:this|the|that) (?:"+Kinds+")$");
    const string Verb=@"(?<verb>scroll(?:ing)?|jump|skip|slide|page|move|go|going|head|get|run|fly|take me|bring me|get me|keep (?:going|scrolling)|carry on|continue)";
    static readonly Regex Named=new("^"+Verb+@"(?: (?:it|this|the (?:page|list|article|document)))?(?<way>(?: (?:all the way|right|straight|way|further|back|down|up|on|over|ahead|along|slowly|quickly|a bit|a little))*) (?:to|until|till|so) (?<until>(?:i|you|we) (?:can )?(?:see|get to|reach|find|come to|hit) |(?:it|the page) (?:shows?|gets to|reaches) |where )?(?<name>.+)$");
    static readonly Regex Shown=new(@"^(?:show me|find(?: me)?|let me see|get me|take me to|go to) (?<name>(?:the|that|this) (?:(?:\w+ ){1,4}(?:section|part|chapter|heading|paragraph|passage)|(?:section|part|bit|chapter|heading|paragraph|passage|place|spot) (?:about|on|with|for|of|called|named|where|that|which|when|how)\b.+))$");
    static readonly Regex Filler=new(@"^(?:(?:the|a|an|my|that|this|its|their) )?(?:(?:"+Kinds+@") )?(?:(?:where|that|which|when) )?(?:(?:it|he|she|they|you|the (?:page|text|article)) )?(?:(?:says?|talks?|tells?|mentions?|explains?|describes?|shows?|is|s|are|has|starts?|begins?) )?(?:(?:about|on|with|for|of|called|named|labell?ed|titled|by|from) )?(?:the |a |an |some )?");
    static readonly Regex After=new(@"(?: (?:"+Kinds+@"))?(?: (?:is|are|s|starts?|begins?|comes?(?: up)?|shows? up|appears?|come into view))?$");

    /// <summary>Null when the words aren't about a place on the page.</summary>
    internal static PlaceWish? Read(string text)
    {
        if(text.Length is <3 or >160 || text.IndexOfAny(['"','“','”','\n','@'])>=0)return null;
        string q=PlaceText.Plain(text);
        q=Tail.Replace(Lead.Replace(q,""),"");
        if(q.Length<3 || Talk.IsMatch(q) || More.IsMatch(q))return null;
        // "Move the window to the top" is about that thing. With "move", only the page itself scrolls.
        if(Regex.IsMatch(q,@"^move (?:it|this|that|these|those|them|my|the (?!page\b|(?:next|previous|following|prior)\b))\b"))return null;
        // "And like it" is a second step too, "until I say stop" an end that no page has.
        if(Regex.IsMatch(q,@"\b(?:and|then) (?:then )?\w+ (?:it|this|that|them|me|us)\b|\b(?:until|till) (?:i|we|you) (?:say|tell|stop|give|want|ask|am|m|get (?:bored|tired))\b"))return null;
        string part="";
        if(PartWords.Match(q) is {Success:true} p && Regex.IsMatch(q,@"^(?:scroll|go|jump|move|take me|bring me)\b")){
            part=p.Groups["here"].Success?"here":p.Groups["side"].Value is var side && side is "left" or "right"?side:"side";
            q=Regex.Replace(q.Remove(p.Index,p.Length)," +"," ").Trim();
        }
        else if(Regex.Match(q,@"^scroll (?<end>.+) (?:over )?here$") is {Success:true} here){part="here";q="scroll "+here.Groups["end"].Value;}
        // "Jump back to where I left off" can be about a video.
        if(Return.IsMatch(q))return new("back",Part:part,Sure:Regex.IsMatch(q,@"\bscroll\b|\bread"));
        var m=AllTheWay.Match(q);
        if(m.Success)return new(m.Groups["dir"].Value=="up"?"top":"bottom",Part:part);
        m=Ends.Match(q);
        // "The end" and "bottom" alone, and "go to the start" of a song, are too little to act on.
        if(m.Success && q.Contains(' ')){
            string end=m.Groups["end"].Value;bool verb=Regex.IsMatch(q,"^(?:scroll|go|jump|skip|move|head|get|take|bring|send|slide|page|run)");
            if(verb || m.Groups["way"].Value!="" || Regex.IsMatch(q,"^(?:to |halfway |half way )"))
                return new(end is "top" or "start" or "beginning"?"top":end is "bottom" or "end" or "footer"?"bottom":"middle",Part:part,Sure:Regex.IsMatch(q,@"^(?:scroll|page)\b") || end is "top" or "bottom" or "footer" || Regex.IsMatch(q,@" of (?:the |this )?(?:page|document|site|article|list|text)$"));
        }
        m=Step.Match(q);
        if(m.Success){
            // "The last paragraph" is the final one or the one before. Neither is a guess to make.
            if(m.Groups["step"].Value=="last")return null;
            bool back=m.Groups["step"].Value is "previous" or "prior" || m.Groups["dir"].Value is "up" or "back";
            return new(back?"previous":"next",Part:part);
        }
        m=Named.Match(q);bool shown=false;
        if(!m.Success){m=Shown.Match(q);shown=true;if(!m.Success)return null;}
        string verbed=m.Groups["verb"].Value,name=m.Groups["name"].Value,way=m.Groups["way"].Value;
        bool kind=Regex.IsMatch(name,@"\b"+Kinds+@"\b"),down=way.Contains("down") || way.Contains("further"),up=way.Contains("up") || way.Contains("back");
        bool sure=!shown && (Regex.IsMatch(verbed,"^(?:scroll|page|keep)") || down || way.Contains("up"));
        // "Go to the reviews" can be a link, a tab or a website. Only the name of a part says that it is on this page.
        if(!shown && !sure && !kind && verbed is not ("jump" or "skip"))return null;
        if(!shown && Regex.IsMatch(q,@"^(?:keep going|carry on|continue|going)\b") && !m.Groups["until"].Success && !Regex.IsMatch(q," (?:until|till) "))return null;
        if(Elsewhere.IsMatch(name) && !kind)return null;
        name=Regex.Replace(Filler.Replace(Filler.Replace(name,""),""),"^(?:"+Kinds+") (?:about|on|with|for|of|called|named) ","");
        if(After.Replace(name,"") is {Length:>1} shorter)name=shorter;
        name=name.Trim();
        if(name.Length is <2 or >80 || Regex.IsMatch(name,@"^(?:it|that|this|there|here|them|one|something|me|you|see|(?:more|less|side|the side|left|right|up|down|next|previous)(?: .*)?)$"))return null;
        return new("named",name,down?1:up?-1:0,part,sure);
    }
}

/// <summary>Something that stands on the page. In: it is in view now. Y: pixels below the top of the part that scrolls.</summary>
internal sealed record PlaceSpot(string Kind,string Text,double Y=0,bool In=false);

internal static class PlaceText
{
    static readonly string[] Ones=["zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve"];
    static readonly Dictionary<string,string> Order=new(){["first"]="1",["second"]="2",["third"]="3",["fourth"]="4",["fifth"]="5",["sixth"]="6",["seventh"]="7",["eighth"]="8",["ninth"]="9",["tenth"]="10"};
    internal static string Plain(string text)=>Regex.Replace(Regex.Replace(text.ToLowerInvariant().Normalize(NormalizationForm.FormKC),@"['’‘`]"," "),@"[^\p{L}\p{N}$€£%]+"," ").Trim();
    /// <summary>The words of a name, made alike: plurals, numbers and small words don't matter.</summary>
    internal static string[] Words(string text,bool all=false)=>Plain(text).Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(One).Where(w=>all || w.Length>0 && !Small.Contains(w)).ToArray();
    static string One(string w)
    {
        int n=Array.IndexOf(Ones,w);if(n>=0)return n.ToString();
        if(Order.TryGetValue(w,out var order))return order;
        w=SkillWords.Stem(w);
        if(Regex.Match(w,"^(.{3,}?)(?:ing|ed)$") is {Success:true} m){w=m.Groups[1].Value;if(w.Length>3 && w[^1]==w[^2] && w[^1] is not ('l' or 's'))w=w[..^1];}
        // "Calorie", "calories" and "calory" end alike.
        return w.Length>4 && w.EndsWith("ie",StringComparison.Ordinal)?w[..^2]+"y":w.Length>4 && w[^1]=='e'?w[..^1]:w;
    }
    static readonly HashSet<string> Small=[.."a an the my this that these those it its me to of in on at for from with and or is are be am was were do does can i you we he she they your our their his her s t d ll re ve some any up out so as by here there about how what where when who which will would should could has have say talk get thing stuff people much many".Split(' ')];

    // Words for the same part of a page. Only what pages in general call these parts, never one website's own name.
    static readonly string[][] Alike=((string[])[
        "price pricing cost fee rate tariff plan $ € £","review rating testimonial opinion star","comment discussion reply response","delivery shipping ship postage dispatch",
        "return refund exchange","faq question ask q&a","specification spec detail technical","size dimension measurement width height weight","contact phone telephone email address reach",
        "instruction method direction step preparation how-to","source reference citation bibliography footnote","warranty guarantee","troubleshoot troubleshooting problem wrong error fault fix",
        "definition meaning","signup sign register registration enrol enroll join apply","schedule date time timetable calendar agenda","location place venue map","teacher instructor tutor trainer coach",
        "author writer bio","summary conclusion overview abstract tldr","begin introduction intro","download file","similar related recommend recommendation","safety warn warning caution hazard",
        "nutrition calorie nutritional","eat diet food feed","habitat range distribution live","baby birth breed reproduction calf young offspring","threat danger risk","history background past origin",
        "appearance theme dark light display look","notification alert","password security login","member team staff","job career vacancy","picture photo image gallery","store storage keep","assemble assembly install installation setup",
        "clean cleaning maintenance care descale descaling limescale","dispose disposal recycle recycling rid","requirement prerequisite need","ingredient shop","legal term condition","privacy cookie data","answer solution"
    ]).Select(g=>g.Split(' ').Select(One).Distinct().ToArray()).ToArray();
    static readonly Dictionary<string,HashSet<string>> same=Build();
    static Dictionary<string,HashSet<string>> Build()
    {
        var all=new Dictionary<string,HashSet<string>>();
        foreach(var g in Alike)foreach(string w in g){if(!all.TryGetValue(w,out var set))all[w]=set=[];set.UnionWith(g);}
        return all;
    }
    // Words that only say what sort of thing it is: "phone number", "dark mode", "shipping info".
    static readonly HashSet<string> Loose=[..new[]{"number","info","information","detail","mode","list","setting","option","policy","guide","page","box","form","overview","stuff","question"}.Select(One)];
    static readonly Regex Money=new(@"[$€£]\s?\d|\d\s?(?:€|£|dollars?|euros?|pounds?|usd|eur)\b",RegexOptions.IgnoreCase),Phone=new(@"(?:\+|\b)\d[\d ()-]{6,}\d"),Mail=new(@"\S+@\S+\.\w+");
    /// <summary>1 for the same word, .8 for another word for it, .5 when the text only holds such a thing, 0 otherwise.</summary>
    static double Meets(string wish,HashSet<string> words,string text)
    {
        if(words.Contains(wish))return 1;
        if(wish.Any(char.IsDigit))return 0; // "Step 3" is never step 4.
        if(wish.Length>=5 && words.Any(w=>w.Length>=5 && (w.StartsWith(wish,StringComparison.Ordinal) || wish.StartsWith(w,StringComparison.Ordinal))))return .95;
        if(same.TryGetValue(wish,out var others) && words.Overlaps(others))return .8;
        return wish switch{"price" or "pric" or "cost"=>Money.IsMatch(text),"phon" or "telephon" or "phone"=>Phone.IsMatch(text),"email" or "mail"=>Mail.IsMatch(text),_=>false}?.7:0;
    }
    /// <summary>0 when it isn't that. The kind of thing counts first: a heading is a place, a link only leads to one.</summary>
    internal static double Fit(string name,PlaceSpot spot)
    {
        string said=Plain(name),text=Plain(spot.Text);
        if(text=="")return 0;
        var want=Words(name).Distinct().ToArray();
        if(want.Length==0)want=Words(name,true);
        if(want.Length==0)return 0;
        var has=Words(spot.Text,true).ToHashSet();
        double kind=spot.Kind switch{"heading"=>40,"region"=>32,"table" or "picture"=>30,"text"=>has.Count<=6?24:10,_=>6};
        if(said==text)return kind+70;
        double sum=0;int missing=0,named=0;
        foreach(string w in want){double meets=Meets(w,has,spot.Text);if(meets==0){if(want.Length>1 && Loose.Contains(w))continue;missing++;}named++;sum+=meets;}
        // A long description may have one word of its own. A short one has to fit as a whole.
        if(missing>(named>=4?1:0) || sum==0)return 0;
        double close=sum/named,share=Math.Min(1,(double)want.Length/Math.Max(1,Words(spot.Text).Distinct().Count()));
        // One word somewhere in a paragraph is not yet what it is about.
        if(spot.Kind=="text" && has.Count>6 && close<1 && !(close>=.7 && (Phone.IsMatch(spot.Text) || Mail.IsMatch(spot.Text))))return 0;
        return kind+30*close+15*share+((" "+text+" ").Contains(" "+said+" ")?10:0);
    }
    static readonly Regex Thing=new(@"^(?:(?<n>first|second|third|fourth|fifth|last|next|1|2|3|4|5) )?(?<kind>table|chart|graph|picture|photo|image|diagram|drawing|figure)$");
    /// <summary>The place that was named, or -1. Strong: its heading or its own short name says so.</summary>
    internal static (int At,bool Strong) Find(PlaceWish wish,IReadOnlyList<PlaceSpot> spots,double view=0)
    {
        if(Thing.Match(wish.Name) is {Success:true} thing){
            bool table=thing.Groups["kind"].Value=="table";
            var all=Enumerable.Range(0,spots.Count).Where(i=>spots[i].Kind==(table?"table":"picture")).ToArray();
            if(all.Length>0)switch(thing.Groups["n"].Value){
                case "last":return (all[^1],true);
                case "next":{int next=Array.FindIndex(all,i=>!spots[i].In && spots[i].Y>0);return next<0?(-1,false):(all[next],true);}
                case "":{
                    string kind=thing.Groups["kind"].Value;
                    int named=Array.FindIndex(all,i=>Words(spots[i].Text).Contains(One(kind)));
                    int further=Array.FindIndex(all,i=>!spots[i].In && (wish.Way<0?spots[i].Y<0:spots[i].Y>0));
                    return (all[named>=0?named:further>=0?further:0],true);}
                case var n:{int number="first second third fourth fifth".Split(' ').ToList().IndexOf(n);if(number<0)number=int.Parse(n)-1;return number<all.Length?(all[number],true):(-1,false);}
            }
        }
        var fits=spots.Select((s,i)=>(i,fit:Fit(wish.Name,s))).Where(x=>x.fit>0).ToArray();
        if(fits.Length==0)return (-1,false);
        double best=fits.Max(x=>x.fit);
        var equal=fits.Where(x=>x.fit>=best-.01).ToArray();
        // The same name twice: the one in the direction that was said, then the first one.
        var pick=equal.FirstOrDefault(x=>wish.Way!=0 && !spots[x.i].In && Math.Sign(spots[x.i].Y)==wish.Way,equal[0]);
        var spot=spots[pick.i];
        return (pick.i,spot.Kind is not ("link" or "button") && !(spot.Kind=="text" && Words(spot.Text,true).Length>6));
    }
    /// <summary>The heading after or before the one that is being read. The one being read is the last one at or above the top quarter of the view.</summary>
    internal static int Next(bool forward,IReadOnlyList<PlaceSpot> spots,double view)
    {
        var heads=Enumerable.Range(0,spots.Count).Where(i=>spots[i].Kind=="heading").OrderBy(i=>spots[i].Y).ToArray();
        double line=view*.25;
        int now=Array.FindLastIndex(heads,i=>spots[i].Y<=line);
        int to=now+(forward?1:-1);
        return to<0 || to>=heads.Length?-1:heads[to];
    }
}
