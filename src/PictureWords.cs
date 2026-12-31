using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What happens to a picture of the screen after it was taken. Folder: "" is Pictures, "/school" is a folder with that name.</summary>
internal sealed record ShotKeep(bool Copy=false,string Folder="",string Name="");

/// <summary>A request about the picture that was just taken. Named: the words say "picture" or "screenshot" and not only "it".</summary>
internal sealed record ShotNext(ShotNext.Do Kind,ShotNext.Said By,string Folder="",string Name="",string Into="",bool Send=false)
{
    internal enum Do{Copy,Save,Name,Attach,Where,Again}
    internal enum Said{It,Picture,Screenshot}
}

/// <summary>
/// "Take a picture of this window and save it on the desktop as April bill", and what is said right after it: "copy it",
/// "put it into the mail". Pure code: it reads words and changes nothing. The whole request has to be one of these.
/// </summary>
internal static class PictureWords
{
    const RegexOptions Plain=RegexOptions.CultureInvariant;
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Regex> made=new();
    static Match Is(string q,string pattern)=>made.GetOrAdd(pattern,p=>new(p,Plain)).Match(q);

    // "Screenshot" can only mean the screen. A picture can also be one of a cat, or one that is drawn.
    const string Sure="(?:screen ?shot|screen ?grab|screen ?capture|screen ?cap|snapshot|screen ?snip|snip|print ?screen)";
    const string Loose="(?:picture|pic|photo|image|shot|capture|still)";
    const string It="(?:it|(?:the|that) (?:picture|pic|photo|image|shot|"+Sure+")|that one|that)";
    const string Known="(?<k>desktop|documents|downloads|pictures|photos|screenshots)";
    const string Place="(?:(?:the|my) )?(?:"+Known+"(?: folder)?|(?<f>[\\p{L}\\p{N}][\\p{L}\\p{N} ]{0,40}?) folder|folder (?:called |named )?(?<f>[\\p{L}\\p{N}][\\p{L}\\p{N} ]{0,40}))";
    const string And="(?:(?: and)?(?: then)?(?: also)?)";
    // What may be said after the request itself, from the end to the beginning.
    static readonly (string Pattern,string Does)[] tails=[
        (And+" copy "+It+"(?: (?:to|onto|into|on|in) (?:the |my )?clipboard)?$","copy"),
        (And+" (?:put|place|stick|save|keep) "+It+" (?:on|in|into|to|onto) (?:the |my )?clipboard$","copy"),
        (And+" (?:straight |right )?(?:to|on|onto|into|in) (?:the |my )?clipboard$","copy"),
        (And+" (?:save|put|store|keep|drop|leave|place|stick|throw|move|send) "+It+" (?:right |straight |over )?(?:on|in|into|to|onto|under|inside) "+Place+"$","place"),
        (" (?:straight |right )?(?:to|onto|into) "+Place+"$","place"),
        (" (?:on|in) "+Place+"$","place"),
        (And+" (?:save|store|keep) "+It+" (?:as|under the name|with the name) (?<n>.+)$","name"),
        (And+" (?:call|name|title) "+It+" (?<n>.+)$","name"),
        (" (?:called|named|as|under the name|with the name) (?<n>.+)$","name"),
        (And+" (?:save|keep|store) "+It+"(?: (?:for later|for me|too|as well))?$","")];

    /// <summary>q: the request without its politeness, as SystemJob reads it. text: as it was said, for the capital letters of a name.</summary>
    internal static SystemJob? Read(string q,string text)
    {
        q=Regex.Replace(q," (?:as|in) (?:a |an )?(?:png|picture|image)(?: file)?(?=$| and )",m=>Regex.IsMatch(q,"\\b"+Sure+"\\b|\\b"+Loose+" of\\b")?"":m.Value,Plain);
        bool copy=false;string folder="",name="";
        for(int part=0;part<5;part++){
            if(Head(q) is {} job)return job with{Keep=new(copy || job.Keep?.Copy==true,folder,name)};
            bool found=false;
            foreach(var (pattern,does) in tails){
                var m=Is(q,pattern);
                if(!m.Success || m.Index==0)continue;
                if(does=="copy")copy=true;
                else if(does=="place"){if(folder!="")return null;folder=Folder(m);}
                else if(does=="name"){if(name!="" || Name(m.Groups["n"].Value,text) is not {} called)continue;name=called;}
                q=q[..m.Index];found=true;break;
            }
            if(!found)return null;
        }
        return null;
    }
    static string Folder(Match m)=>m.Groups["k"].Success?m.Groups["k"].Value switch{"photos" or "screenshots"=>"pictures",var k=>k}:"/"+Regex.Replace(m.Groups["f"].Value.Trim(),"^(?:the|my) ","");

    /// <summary>A name for the file, written as it was said. Null when the words are no name but another request.</summary>
    internal static string? Name(string said,string text)
    {
        said=said.Trim();
        if(said.Length is 0 or >60 || Regex.IsMatch(said,"^(?:(?:an?|the|my) )?(?:picture|image|photo|png|jpg|jpeg|pdf|attachment|file|wallpaper|background|new|usual|before|it|that|this|always|soon as.*|well|a day|a night|quits|even|off|back|(?:phone )?numbers?|up|out|in|later|now|again|tonight|tomorrow|for me|on speaker)$",Plain))return null;
        if(Regex.IsMatch(said,"\\b(?:and|then) (?:then |also )?(?:open|send|close|attach|e ?mail|mail|post|share|delete|print|show|go|play|type|write|search|upload|put|paste|tell|call|text|message|copy|save|move|turn|start|make|take)\\b",Plain))return null;
        var spoken=Regex.Matches(text,string.Join("[^\\p{L}\\p{N}]+",said.Split(' ').Select(Regex.Escape)),RegexOptions.IgnoreCase|Plain);
        return spoken.Count>0?spoken[^1].Value:said;
    }

    // Without what comes after it.
    static SystemJob? Head(string q)
    {
        const string lead="^(?:(?:i (?:want|need)|let me have|can i (?:have|get)|give me|get me|id like|let me (?:take|grab|get|make|capture)) |(?:take|grab|get|make|snap|shoot|do|capture|save|create)(?: me)? )";
        const string a="(?:a|an|another|one|the) (?:(?:quick|new|little|nice|small|full) )*";
        var m=Is(q,lead+a+"(?:(?<s>"+Sure+")|"+Loose+")(?: (?:of|from) (?<o>.+))?$");
        if(m.Success)return m.Groups["o"].Success?Of(m.Groups["o"].Value,m.Groups["s"].Success) is {} seen && !(seen.Amount==1 && Is(q,"^(?:make|create|do) ").Success)?seen:null:m.Groups["s"].Success?new(SystemJob.Do.Shot,"screen"):null;
        m=Is(q,"^copy "+a+"(?:"+Sure+"|"+Loose+") of (?<o>.+)$");
        // "Copy the picture of the dog" is about a picture on a page.
        if(m.Success)return !Regex.IsMatch(q,"^copy the ",Plain) && Of(m.Groups["o"].Value,false) is {} copied?copied with{Keep=new(true)}:null;
        m=Is(q,"^(?:"+Sure+"|capture|photograph)(?: of)? (?<o>.+)$");
        if(m.Success)return Of(m.Groups["o"].Value,!q.StartsWith("capture",StringComparison.Ordinal) && !q.StartsWith("photograph",StringComparison.Ordinal));
        if(Is(q,"^"+Sure+"$").Success)return new(SystemJob.Do.Shot,"screen");
        // "Grab just a little piece of the screen": the words before it drop "a little".
        if(Is(q,"^(?:let me )?(?:take|grab|get|capture|snap) (?:just |only )?(?:(?:a|this|that|one) )?(?:small |little )?(?:part|piece|area|section|region|corner|bit) of (?:the|my) screen$").Success)return new(SystemJob.Do.Shot,"area");
        m=Is(q,"^(?<v>save|copy|turn|make) (?<o>.+?) (?:as|into) (?:a |an )?(?:picture|image|photo|"+Sure+")$");
        return m.Success && Of(m.Groups["o"].Value,false) is {} kept?m.Groups["v"].Value=="copy"?kept with{Keep=new(true)}:kept:null;
    }
    const string Front="(?:(?:current|active|open|front|whole|entire|full) )*";
    /// <summary>What is in the picture. Null when that isn't on this screen, as far as the words tell.</summary>
    static SystemJob? Of(string o,bool sure)
    {
        SystemJob Shot(string action,string what="",int certain=1)=>new(SystemJob.Do.Shot,action,what,certain==1?0:1);
        o=Regex.Replace(o,"^(?:(?:just|only|exactly) )+|(?: (?:only|right here|here|thats open|that is open|(?:that )?i have open|in front of me|in front|im looking at|i am looking at|on (?:the|my) screen))+$",m=>m.Index==0?"":Regex.IsMatch(o,"^(?:whats|what is|what|everything|all) ")?m.Value:"",Plain).Trim();
        o=Regex.Replace(o,"^all of (?=the |my |this )","",Plain);
        if(Is(o,"^(?:(?:the|my|this|a) )?(?:whole |entire )?(?:part|piece|area|section|region|corner|bit|spot|selection)(?: (?:of|on|in) (?:the |my |this )?(?:screen|window|page|desktop|monitor|display))?$").Success ||
           Is(o,"^(?:(?:just )?(?:this|that|one|a) )(?:small |little |certain )?(?:part|piece|area|section|region|corner|bit|spot)(?: (?:of|on|in) (?:the |my |this )?(?:screen|window|page|desktop|monitor|display))?$").Success ||
           Is(o,"^(?:something|what|the (?:part|area|bit)(?: that)?|an area(?: that)?) i(?:ll| will)? (?:pick|select|choose|mark|drag|draw)(?: over)?$").Success)return Shot("area");
        if(Is(o,"^(?:both|all|all the|all my|all of my|both my|both of my|all of the|every one of my) (?:screens|monitors|displays)$|^every (?:screen|monitor|display)$").Success)return Shot("screen","all");
        var named=Is(o,"^(?:(?:the|my|this) )?(?<x>(?:left|right|main|primary|second|other|middle|laptop|top|bottom) (?:screen|monitor|display)|(?:screen|monitor|display) (?:one|two|three|four|\\d))$");
        if(named.Success)return Shot("screen","on "+named.Groups["x"].Value);
        if(Is(o,"^(?:(?:the|my|this|that) )?"+Front+"(?:screen|monitor|display|desktop)$|^(?:whats|what is|everything|all)(?: (?:thats|that is))?(?: (?:currently|now))? on (?:the|my|this) (?:screen|monitor|display)(?: (?:now|right now))?$|^what (?:i see|im seeing|i am seeing)$|^(?:everything|the whole thing)$|^(?:this|that|it|this here)$").Success)return Shot("screen");
        if(Is(o,"^(?:the|my|this|that) "+Front+"(?:window|app|program|application|browser|page|web ?page|tab|web ?site|site)$").Success ||
           Is(o,"^(?:this|that|the (?:current|open|active)) (?:[\\p{L}\\p{N}]+ )?(?:conversation|chat|e ?mail|mail|message|document|doc|spreadsheet|sheet|game|error|error message|dialog|pop ?up|receipt|invoice|order|recipe|article|post|thread|slide|presentation|level|score|scoreboard|warning|window|app|page|tab)$").Success)return Shot("window");
        var part=Is(o,"^(?<w>this|that|the) (?<p>(?:[\\p{L}\\p{N}]+ )?(?:chart|graph|diagram|plot|table|map|figure|drawing|logo|image|picture|photo|video))(?: (?:in|on|from) (?:this|the|my) (?:window|page|screen|site|document))?$");
        if(part.Success && (sure || part.Groups["w"].Value!="the"))return Shot("part",part.Groups["p"].Value);
        // "This window called Budget" gives the picture a name, "the window called Budget" says which window.
        var titled=Is(o,"^(?:the|my) (?:window|app|program|tab) (?:called|named|titled) (?<n>[\\p{L}\\p{N}][\\p{L}\\p{N} ]{1,34})$");
        if(titled.Success && !Regex.IsMatch(o," (?:and|as|on|in|to) ",Plain))return Shot("named",titled.Groups["n"].Value);
        var app=Is(o,"^(?:(?:the|my|this) )?(?<n>[\\p{L}\\p{N}][\\p{L}\\p{N} ]{1,34}?)(?<w> (?:window|app|program|tab))?$");
        if(!app.Success || Regex.IsMatch(app.Groups["n"].Value,"^an? |\\b(?:window|app|named|called|me|us|myself|i|you|him|her|them|it|this|that|these|those|and|or|with|tomorrow|later|tonight|every|each|all|both|webcam|camera|face|selfie|screen|desktop|clipboard|documents|downloads|pictures|folder|from|to|for|of|on|in|as|when|while|after|before|once|times?|seconds?|minutes?|hours?)\\b",Plain))return null;
        if(!sure && !app.Groups["w"].Success && Is(o,"^(?:my|this) ").Success)return null;
        // Without "screenshot" or "window" it only counts when a program with that name is open.
        return Shot("named",app.Groups["n"].Value,sure || app.Groups["w"].Success?1:0);
    }

    // ---- Right after a picture ----
    const string Thing="(?<r>(?<it>it|that one|that thing|that(?! (?:last |latest |new |same )?(?:picture|pic|photo|image|shot|"+Sure+")\\b))|(?:the|that|this|my)(?: (?:last|latest|new|same))? (?:(?<s>"+Sure+")|(?:picture|pic|photo|image|shot))(?: (?:that )?(?:you|i|we)(?: just)? (?:took|made|saved|grabbed))?)";
    static ShotNext.Said By(Match m)=>m.Groups["it"].Success?ShotNext.Said.It:m.Groups["s"].Success?ShotNext.Said.Screenshot:ShotNext.Said.Picture;
    /// <summary>One or two things to do with the last picture. Null: the words belong to another route.</summary>
    internal static ShotNext[]? After(string text)
    {
        if(text.Length>140 || text.IndexOfAny(['"','“','”','\n','\r'])>=0)return null;
        string q=WindowsSettings.RequestWords(AttachRequest.Unsent(WindowsSettings.Words(text)));
        q=Regex.Replace(q,"^(?:(?:ok|okay|great|perfect|nice|good|cool|thanks|thank you|now|and|also|then|hey|orbit|godview|please|just|(?:can|could|would|will) you|go ahead and|i want you to|id like you to) )+|(?: (?:too|also|as well|instead|please|for me|real quick|quickly))+$","",Plain);
        if(Regex.IsMatch(q,"\\b(?:dont|do not|never|not|without|if|unless|when|until|tomorrow|later|every|how|why|should|did i)\\b",Plain))return null;
        if(Regex.IsMatch(WindowsSettings.Words(text),"^(?:(?:ok|okay|now|please|no|can you|could you) )*(?:take|do|make|get) (?:it|that|the (?:picture|screen ?shot)) (?:again|once more|over)(?: please)?$",Plain))return [new(ShotNext.Do.Again,ShotNext.Said.It)];
        if(One(q,text) is {} one)return [one];
        // "Copy it and save it on the desktop."
        foreach(Match and in Regex.Matches(q," and (?:then |also )?| then ",Plain))
            if(One(q[..and.Index],text) is {Kind:not ShotNext.Do.Name,Name:""} first && One(q[(and.Index+and.Length)..],text) is {} second && first.Kind!=second.Kind)
                return [first,second.By==ShotNext.Said.It?second with{By=first.By}:second];
        return null;
    }
    static ShotNext? One(string q,string text)
    {
        var m=Is(q,"^copy "+Thing+"(?: (?:to|onto|into|on|in) (?:the |my )?clipboard)?$|^(?:put|place|stick|save) "+Thing+" (?:on|in|into|to|onto) (?:the |my )?clipboard$");
        if(m.Success)return new(ShotNext.Do.Copy,By(m));
        m=Is(q,"^(?:save|put|store|keep|drop|leave|place|stick|throw|copy) "+Thing+"(?: (?:as|called|named) (?<n>.+?))? (?:right |straight |over )?(?:on|in|into|to|onto|under|inside) "+Place+"(?: (?:as|called|named|and call it|and name it) (?<n>.+))?$");
        if(m.Success){
            string? name=m.Groups["n"].Success?Name(m.Groups["n"].Value,text):"";
            return name==null?null:new(ShotNext.Do.Save,By(m),Folder(m),name);
        }
        m=Is(q,"^(?:save|store|keep) "+Thing+" (?:as|under the name) (?<n>.+)$|^(?:call|name|title) "+Thing+" (?<n>.+)$|^rename "+Thing+" (?:to |as )?(?<n>.+)$");
        if(m.Success)return Name(m.Groups["n"].Value,text) is {} called?new(ShotNext.Do.Name,By(m),"",called):null;
        m=Is(q,"^where (?:is|did) "+Thing+"(?: go| end up)?$|^where did you (?:save|put|store) "+Thing+"$|^where is "+Thing+" saved$|^wheres "+Thing+"$");
        if(m.Success)return new(ShotNext.Do.Where,By(m));
        // "Again" at the end is taken for politeness elsewhere, so it is read here.
        if(Is(q,"^(?:take|do|make|get|grab) (?:another|another one|one more|a new one|another (?:picture|shot|photo|"+Sure+"))$|^(?:retake|redo) (?:it|that|the (?:picture|"+Sure+"))$|^one more (?:picture|"+Sure+")$").Success)
            return new(ShotNext.Do.Again,Regex.IsMatch(q,Sure,Plain)?ShotNext.Said.Screenshot:ShotNext.Said.It);
        m=Is(q,"^(?:put|attach|add|insert|include|paste|drop|stick|place|upload|send) "+Thing+"(?<to> .+)?$");
        if(m.Success && ShotRequest.Goes("attach it"+m.Groups["to"].Value) is var (into,send))
            // "Paste it" and "send it" alone mean what is on the clipboard, and the message itself.
            return into=="" && !Regex.IsMatch(q,"^(?:attach|upload) ",Plain)?null:new(ShotNext.Do.Attach,By(m),Into:into,Send:send);
        return null;
    }
    /// <summary>"It" is the picture only in the very next request. "The screenshot" stays clear for longer.</summary>
    internal static bool Fresh(ShotNext.Said by,int turns,TimeSpan since)=>by switch{
        ShotNext.Said.It=>turns<=1 && since<TimeSpan.FromMinutes(3),
        ShotNext.Said.Picture=>turns<=3 && since<TimeSpan.FromMinutes(5),
        _=>since<TimeSpan.FromMinutes(30)};

    // ---- What must not be in a picture ----
    internal enum Hide{None,Vault,Covered,Private,Unsure,Password,Late}
    /// <summary>The clear no. It names the program and never the title, which can be private itself.</summary>
    internal static string? No(Hide why,string app,bool screen)
    {
        string end=screen?", so I took nothing. Close or minimize it, or ask for one other window.":", so I took nothing.";
        return why switch{
            Hide.None=>null,
            Hide.Vault=>app+" can show passwords"+end,
            Hide.Covered=>app+" keeps that window out of pictures"+end,
            Hide.Private=>(screen?"A private "+app+" window is on the screen":"That is a private "+app+" window")+end,
            Hide.Unsure=>"I can’t tell whether "+(screen?"the ":"that ")+app+" window is private"+end,
            Hide.Password=>(screen?"A window of "+app+" shows a password box":"That window shows a password box")+end,
            _=>"I couldn’t check "+app+" for a password box in time, so I took nothing. Ask again."};
    }
    /// <summary>One window on the screen. Card is null for a see-through overlay without a title.</summary>
    internal readonly record struct Seen(WindowCard? Card,Rectangle Box,bool Covers);
    /// <summary>The windows that can be seen in this area. All: the front one first.</summary>
    internal static WindowCard[] In(Rectangle area,IReadOnlyList<Seen> all)=>
        all.Where((s,i)=>s.Card!=null && Shows(Rectangle.Intersect(s.Box,area),all.Take(i).Where(f=>f.Covers).Select(f=>f.Box))).Select(s=>s.Card!).ToArray();
    /// <summary>True when some of area is left after everything in front of it is taken away.</summary>
    internal static bool Shows(Rectangle area,IEnumerable<Rectangle> front)
    {
        if(area.Width<=0 || area.Height<=0)return false;
        var left=new List<Rectangle>{area};
        foreach(var cover in front){
            var next=new List<Rectangle>();
            foreach(var r in left){
                var cut=Rectangle.Intersect(r,cover);
                if(cut.Width<=0 || cut.Height<=0){next.Add(r);continue;}
                if(cut.Top>r.Top)next.Add(Rectangle.FromLTRB(r.Left,r.Top,r.Right,cut.Top));
                if(cut.Bottom<r.Bottom)next.Add(Rectangle.FromLTRB(r.Left,cut.Bottom,r.Right,r.Bottom));
                if(cut.Left>r.Left)next.Add(Rectangle.FromLTRB(r.Left,cut.Top,cut.Left,cut.Bottom));
                if(cut.Right<r.Right)next.Add(Rectangle.FromLTRB(cut.Right,cut.Top,r.Right,cut.Bottom));
            }
            left=next;
            if(left.Count==0)return false;
        }
        return true;
    }

    // ---- The file ----
    /// <summary>The name without what Windows doesn't allow. "" when nothing is left.</summary>
    internal static string FileName(string said)
    {
        string s=Regex.Replace(Regex.Replace(said,"[<>:\"/\\\\|?*\\p{C}]+"," "),"\\s+"," ").Trim(' ','.');
        s=Regex.Replace(s,"(?i)\\.(?:png|jpe?g)$","").Trim(' ','.');
        if(s.Length==0)return "";
        if(Regex.IsMatch(s,"^(?i:con|prn|aux|nul|com\\d|lpt\\d)$"))s+=" picture";
        return s[..1].ToUpperInvariant()+s[1..];
    }
    /// <summary>The first name that is free. The caller still has to make the file in a way that never replaces one.</summary>
    internal static IEnumerable<string> Free(string name){yield return name;for(int n=2;n<1000;n++)yield return $"{name} ({n})";}
}
