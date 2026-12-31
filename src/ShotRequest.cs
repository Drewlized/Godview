using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Put a picture of this chart in my reply" and "record this for three seconds and attach it to the email". The words only.
/// Source: the window or thing meant, "" when none is named. Part: chart, table and the like, "" for the whole window.
/// Into: where it goes, "" when only "attach it" was said. Seconds: 0 for a still picture.
/// Screen: the words say that it is on the screen, such as "screenshot", "window" or "this".
/// </summary>
internal sealed record ShotRequest(string Source,string Part,string Into,int Seconds,bool Send,bool Screen=true)
{
    internal const int Longest=15,Usual=5;
    const RegexOptions Plain=RegexOptions.CultureInvariant;
    const string Lead=@"^(?:(?:hey|ok|okay|so|um+|uh+|and|now|please|just|quickly|orbit|godview|can you|could you|would you|will you|can we|lets|help me|go ahead and|i want to|i want you to|i need to|i need you to|i would like to|id like to|id like you to) )*";
    const string Shot=@"(?:(?:quick|little|small|short|nice) )?(?:picture|pic|photo|image|screen ?shot|screen ?grab|screen ?capture|snapshot|snap)";
    const string Clip=@"(?:(?:quick|little|small|short) )?(?:(?<n>\w+(?: \w+)?) seconds? (?:long )?)?(?:video|clip|recording|screen recording|gif)";
    const string Target=@"(?:e ?mail|mail|message|reply|answer|response|draft|chat|conversation|dm|post|comment|form|page|document|doc|note|notes|letter|slide|presentation|ticket|window|thread)";
    // "My reply", "the email to Anna", "this message", "here". What stands behind the noun is only read, never looked up.
    const string Goal=@"(?<into>(?:here|there|it)|(?:this|that|the|my|a|an|our)(?: (?:new|open|current|same))?(?: [\p{L}\p{N}]+)? "+Target+@"(?: (?:to|for|with|from|about|in|on) (?:the |my )?[\p{L}\p{N}]+(?: [\p{L}\p{N}]+)?)?|(?:my |the )?(?:outlook|gmail|thunderbird|whatsapp|discord|slack|teams|telegram|signal|messenger|word|notepad|onenote|google docs)(?: (?:e ?mail|message|chat|window|reply|draft))?)";
    const string Put=@"(?:put|attach|add|insert|include|paste|drop|stick|place|upload|send)";
    // "...and send it" is never done here. The answer says so.
    static readonly Regex sends=new(@" and (?:then )?(?:send|submit|post) (?:it|that|them|the (?:e ?mail|message|reply))?(?: off)?$| and (?:then )?(?:send|submit)$",Plain);
    static readonly Regex tail=new(@" (?:please|for me|thanks|thank you|right now|now|real quick|quickly)$",Plain);
    static readonly Regex not=new(@"\b(?:dont|do not|never|without|instead of|unless|until|if|when|whenever|every time|each|tomorrow|tonight|later|both|all (?:my|the|of)|two|every)\b",Plain);
    static readonly (Regex Form,bool Clip)[] forms=[
        // "Put a picture of this chart in my reply"
        (new(Lead+Put+@" (?:a|an|another) "+Shot+@" of (?<what>.+?) (?:(?:in|into|to|on|onto|with|inside) (?!here|there)|(?=(?:over |right )?here|there))"+Goal+"$",Plain),false),
        // "Take a picture of this chart and put it in my reply"
        (new(Lead+@"(?:take|grab|get|make|snap|capture|do)(?: me)? (?:a|an|another) "+Shot+@"(?: of (?<what>.+?))? and (?:then )?"+Put+@" (?:it|that|the "+Shot+@")(?: (?:in|into|to|on|onto|with|inside)? ?"+Goal+")?$",Plain),false),
        // "Screenshot this chart and attach it", "capture the map and put it here"
        (new(Lead+@"(?:screen ?shot|capture|snapshot|screen ?grab) (?<what>.+?) and (?:then )?"+Put+@" (?:it|that)(?: (?:in|into|to|on|onto|with|inside)? ?"+Goal+")?$",Plain),false),
        // "Add this chart as a picture to my reply"
        (new(Lead+Put+@" (?<what>.+?) as (?:a|an) "+Shot+@" (?:(?:in|into|to|on|onto|with|inside) (?!here|there)|(?=(?:over |right )?here|there))"+Goal+"$",Plain),false),
        // "Record this for three seconds and attach it to my reply"
        (new(Lead+@"(?:record|film|capture|tape)(?: (?<what>.+?))?(?: for)?(?: (?:about |like |just )?(?<n>\w+(?: \w+)?) seconds?)(?: of (?<of>.+?))? and (?:then )?"+Put+@" (?:it|that|the (?:video|clip|recording))(?: (?:in|into|to|on|onto|with|inside)? ?"+Goal+")?$",Plain),true),
        (new(Lead+@"(?:record|film) (?<what>.+?) and (?:then )?"+Put+@" (?:it|that|the (?:video|clip|recording))(?: (?:in|into|to|on|onto|with|inside)? ?"+Goal+")?$",Plain),true),
        // "Make a three second clip of the map and put it in my reply"
        (new(Lead+@"(?:take|grab|get|make|record|capture|do)(?: me)? (?:a|an|another) "+Clip+@"(?: of (?<what>.+?))?(?: for (?<n>\w+(?: \w+)?) seconds?)? and (?:then )?"+Put+@" (?:it|that|the (?:video|clip|recording))(?: (?:in|into|to|on|onto|with|inside)? ?"+Goal+")?$",Plain),true),
        (new(Lead+Put+@" (?:a|an|another) "+Clip+@" of (?<what>.+?) (?:(?:in|into|to|on|onto|with|inside) (?!here|there)|(?=(?:over |right )?here|there))"+Goal+"$",Plain),true)];
    const string Kinds="chart|graph|diagram|plot|table|map|picture|photo|image|figure|drawing|video|sphere|animation|logo|part|thing|section|area|bit|one";

    internal static ShotRequest? Read(string text)
    {
        if(text.Length>240 || Regex.IsMatch(text,"^\\s*[\"“]"))return null;
        string q=WindowsSettings.Words(text);
        for(string was="";was!=q;){was=q;q=tail.Replace(q,"");}
        q=Regex.Replace(q,@"\bhalf a minute\b","30 seconds",Plain);
        q=Regex.Replace(q,@"\b(?<n>an?|one|two|three|four|five|ten|\d{1,2})(?: full| whole)? minutes?\b",m=>(Count(m.Groups["n"].Value)??1)*60+" seconds",Plain);
        q=AttachRequest.Unsent(q);
        bool send=sends.IsMatch(q);
        if(send)q=sends.Replace(q,"");
        if(not.IsMatch(q))return null;
        foreach(var (form,clip) in forms){
            var m=form.Match(q);
            if(!m.Success)continue;
            string what=(m.Groups["what"].Success?m.Groups["what"].Value:m.Groups["of"].Value).Trim(),into=m.Groups["into"].Value;
            // One sentence, one job. "The chart and the table" are two pictures.
            if(Regex.IsMatch(what,@"\b(?:and|or|then|them|me|myself|you|people|voice|audio|sound|music|song|call|meeting)\b"))return null;
            bool screen=Regex.IsMatch(m.Value,@"\b(?:screen|screen ?(?:shot|grab|capture)|snapshot|window|tab|web ?page|website)\b",Plain) || Regex.IsMatch(what,@"^$|\b(?:this|that|it|here|see|looking at)\b",Plain);
            // "A picture of a cat", "a photo of my dog". Those are wanted from somewhere else.
            if(!screen && Regex.IsMatch(what,"^(?:an?|some|my|our|his|her|their|your|me) ",Plain))return null;
            int seconds=0;
            if(clip){
                string n=m.Groups["n"].Value;
                if(n=="")seconds=Usual;
                else if(Count(n) is int s && s>0)seconds=s;
                else return null;
            }
            // "Attach the picture of the dog" may be a file. Only "a picture of" something on the screen comes here, and "the screen" has no other name.
            var (source,part)=Thing(what);
            return new(source,part,into is "there" or "it"?"here":into,seconds,send,screen);
        }
        return null;
    }
    /// <summary>"Attach it", "put it in my reply and send it": where something goes that is there already. Into is "" when no place is named.</summary>
    internal static (string Into,bool Send)? Goes(string words)
    {
        bool send=sends.IsMatch(words);
        if(send)words=sends.Replace(words,"");
        var m=Regex.Match(words,"^"+Put+" (?:it|that)(?: (?:over |right )?(?:(?:in|into|to|on|onto|with|inside) )?"+Goal+")?$",Plain);
        return m.Success?(m.Groups["into"].Value is "there" or "it"?"here":m.Groups["into"].Value,send):null;
    }
    internal static bool Yes(string cmd)=>AttachRequest.Yes(cmd) || WindowsControl.YesNo(cmd)==true && !WindowsControl.Unclear(cmd) ||
        Regex.IsMatch(WindowsSettings.Words(cmd),"^(?:(?:yes|yeah|yep|sure|ok|okay|please) )*(?:put|drop|paste|insert) (?:it|that) (?:in|there|here|in there|in my reply)(?: please)?$");
    // "This chart in the budget sheet": the thing, then its window. "The Chrome window": only the window.
    static (string Source,string Part) Thing(string what)
    {
        what=Regex.Replace(what,@"^(?:whats|what is|what i see|everything) (?:on|in) ","");
        what=Regex.Replace(what,@" (?:here|over there|right there|thats open|that is open|on (?:the|my) screen|i am looking at|im looking at)$","");
        if(what is "" or "this" or "that" or "it" or "screen" or "the screen" or "my screen" or "this screen" or "this window" or "the window" or "what i see")return ("","");
        var m=Regex.Match(what,@"^(?:this |that |the |my )?(?<adjective>(?!the |my )[\p{L}\p{N}]+ )?(?<part>"+Kinds+@")(?: (?:in|on|from|of|inside) (?<source>.+))?$",Plain);
        if(m.Success){
            string source=m.Groups["source"].Value,part=m.Groups["part"].Value;
            return (Regex.IsMatch(source,"^(?:this|the|my) (?:screen|window|page|site|website)$")?"":source,(m.Groups["adjective"].Value+part).Trim());
        }
        return (what,"");
    }
    static readonly string[] small=["zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen","fourteen","fifteen","sixteen","seventeen","eighteen","nineteen","twenty"];
    static int? Count(string n)
    {
        n=Regex.Replace(n,"^(?:for|about|like|just|the next|next) ","");
        if(int.TryParse(n,out int digits))return digits;
        if(n is "a few" or "few" or "a couple" or "couple of" or "some" or "several")return 3;
        return Array.IndexOf(small,n) is var at && at>0?at:n is "thirty" or "forty" or "sixty"?60:null;
    }
}

/// <summary>Which window goes into the picture, and which one gets it. It compares titles with the person's words. When more than one fits, the person chooses.</summary>
internal static class ShotWindows
{
    internal enum Say{Ready,WhichSource,WhichTarget,NoSource,NoTarget,Same}
    internal readonly record struct Plan(Say Say,WindowCard? From,WindowCard? To,WindowCard[] Choices);
    static bool Here(string into)=>into is "" or "here" || Regex.IsMatch(into,"^(?:this|that) ");
    static string Kind(string into)=>Regex.IsMatch(into,@"\b(?:e ?mail|mail|reply|draft|response|answer)\b")?"email":Regex.IsMatch(into,@"\b(?:chat|conversation|dm|message)\b")?"message":into;
    // Front: the window the person was in. Under: the one below the mouse.
    internal static Plan Read(ShotRequest q,IReadOnlyList<WindowCard> cards,nint front,nint under)
    {
        var here=cards.FirstOrDefault(c=>c.Handle==front && front!=0);
        WindowCard? from=null,to=null;
        if(q.Source!=""){
            var found=WindowChoice.Find(q.Source,cards,null,front);
            var fits=found.Cards;
            // The window that gets the picture is seldom the one in it.
            if(found.Match==WindowChoice.Match.Several && here!=null && Here(q.Into) && fits.Where(c=>c.Handle!=front).ToArray() is [var other])fits=[other];
            if(fits.Length==0)return new(Say.NoSource,null,null,[]);
            if(fits.Length>1 || found.Match==WindowChoice.Match.Several && fits.Length==1 && found.Cards.Length==1)return new(Say.WhichSource,null,null,fits);
            from=fits[0];
        }else if(here!=null && !Here(q.Into)){
            // "This chart in my reply": the one in front is the chart, unless it is the reply.
            bool writing=WindowChoice.Find("the "+Kind(q.Into),[here]).Cards.Length>0;
            if(!writing && Targets(q,cards,here) is {Length:>0} elsewhere){
                from=here;
                if(elsewhere.Length>1)return new(Say.WhichTarget,from,null,elsewhere);
                to=elsewhere[0];
            }
        }
        if(from==null){
            // The person writes in the window in front, and looks at another one.
            if(here==null)return new(Say.NoTarget,null,null,[]);
            to=here;
            var others=cards.Where(c=>c.Handle!=front && !c.Minimized && c.Readable && !c.Hidden).ToArray();
            if(others.FirstOrDefault(c=>c.Handle==under) is {} pointed)from=pointed;
            else if(others.Length==1)from=others[0];
            else return new(others.Length==0?Say.NoSource:Say.WhichSource,null,to,others);
        }
        if(to==null){
            if(here!=null && here.Handle!=from.Handle)to=here;
            else if(Targets(q,cards,from) is var fits && fits.Length==1)to=fits[0];
            else return new(fits.Length==0?Say.NoTarget:Say.WhichTarget,from,null,fits);
        }
        return from.Handle==to.Handle?new(Say.Same,from,to,[]):new(Say.Ready,from,to,[]);
    }
    /// <summary>Where a picture goes that was taken before. More than one: the person chooses. None: that window isn't open.</summary>
    internal static WindowCard[] Goal(string into,IReadOnlyList<WindowCard> cards,nint front)
    {
        var here=cards.FirstOrDefault(c=>c.Handle==front && front!=0);
        if(here!=null && (Here(into) || WindowChoice.Find("the "+Regex.Replace(Kind(into),"^(?:the|my) ",""),[here]).Cards.Length>0))return [here];
        if(Here(into))return [];
        var ask=new ShotRequest("","",into,0,false);
        var found=Targets(ask,cards,here);
        // "The form" and "the post" are on whatever page is in front. A mail or a chat has to be one.
        return found.Length==0 && here!=null && Regex.IsMatch(into,@"\b(?:post|comment|form|page|ticket|window)$",Plain)?[here]:found;
    }
    const RegexOptions Plain=RegexOptions.CultureInvariant;
    static WindowCard[] Targets(ShotRequest q,IReadOnlyList<WindowCard> cards,WindowCard? not)
    {
        if(q.Into is "" or "here")return [];
        var rest=cards.Where(c=>c.Handle!=not?.Handle && c.Readable).ToArray();
        string kind=Kind(q.Into);
        var found=WindowChoice.Find(kind is "email" or "message"?"the "+kind:Regex.Replace(kind,"^(?:this|that) ","the "),rest).Cards;
        // A message may be an email, and a reply may be a chat. "The chat" is a chat as long as one is open.
        if(kind=="message" && found.Where(c=>!WindowChoice.IsMail(c)).ToArray() is {Length:>0} chats)return chats;
        return found.Length==0 && kind=="email"?WindowChoice.Find("the message",rest).Cards:found;
    }
}

/// <summary>The part of a window that is meant by "this chart": the thing under the mouse, or the only large one of its kind.</summary>
internal static class ShotPart
{
    internal readonly record struct Seen(string Kind,string Name,Rectangle Box);
    static readonly string[] pictures=["Image","Custom","Graphic","Document","Group","Pane","DataGrid","Table","List","Figure"];
    static string Family(string part)=>part.Split(' ')[^1];
    static string Same(string family)=>family switch{
        "chart" or "graph" or "plot" or "diagram" or "figure"=>@"\b(?:chart|graph|plot|diagram|figure|line|bar|pie)\b","table"=>@"\btable\b","map"=>@"\bmap\b",
        "video" or "animation" or "sphere"=>@"\b(?:video|player|canvas|animation)\b","logo"=>@"\blogo\b",_=>@"(?!)"};
    /// <summary>Null when nothing stands out. Then the whole window is taken, and the answer says so.</summary>
    internal static Rectangle? Choose(string part,IReadOnlyList<Seen> all,Rectangle window,Point? mouse)
    {
        if(part=="")return null;
        string family=Family(part);
        long whole=(long)window.Width*window.Height;
        long Size(Rectangle r)=>(long)r.Width*r.Height;
        bool Table(Seen s)=>s.Kind is "DataGrid" or "Table";
        bool Picture(Seen s)=>s.Kind is "Image" or "Figure" or "Graphic";
        var fit=all.Where(s=>pictures.Contains(s.Kind))
            .Select(s=>s with{Box=Rectangle.Intersect(s.Box,window)})
            .Where(s=>s.Box.Width>=80 && s.Box.Height>=60 && Size(s.Box)<=whole*9/10).ToArray();
        bool Named(Seen s)=>Regex.IsMatch(s.Name,Same(family),RegexOptions.IgnoreCase);
        bool Kin(Seen s)=>Named(s) || (family=="table"?Table(s):Picture(s));
        // Pointing wins. The smallest box around the mouse that is of the right kind, or else any picture there.
        if(mouse is {} p){
            var under=fit.Where(s=>s.Box.Contains(p)).OrderBy(s=>Size(s.Box)).ToArray();
            if(under.Any(Kin))return under.First(Kin).Box;
            // "This part" and "this thing" have no kind of their own.
            if(family is "part" or "thing" or "section" or "area" or "bit" or "one" && under.Length>0)return under[0].Box;
        }
        if(family is "part" or "thing" or "section" or "area" or "bit" or "one")return null;
        // A word that says which: "the revenue chart".
        string which=part.Contains(' ')?part[..part.LastIndexOf(' ')]:"";
        if(which!="" && fit.Where(s=>s.Name.Contains(which,StringComparison.OrdinalIgnoreCase)).OrderByDescending(s=>Size(s.Box)).ToArray() is {Length:>0} worded)return Alone(worded);
        if(fit.Where(Named).ToArray() is {Length:>0} named)return Alone(named);
        return Alone(fit.Where(Kin).ToArray());
        // One that is clearly the largest. Two of about the same size are a question for the person, so none is guessed.
        Rectangle? Alone(Seen[] some)
        {
            var big=some.Where(s=>Size(s.Box)*25>=whole).OrderByDescending(s=>Size(s.Box)).ToArray();
            if(big.Length==0)return null;
            var first=big[0].Box;
            // A box inside the first one belongs to it.
            var rival=big.Skip(1).FirstOrDefault(s=>!first.Contains(s.Box));
            return rival.Kind!=null && Size(rival.Box)*2>Size(first)?null:first;
        }
    }
}
