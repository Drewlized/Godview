using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>One opening: a short film on the graphics card while Godview starts. Times are seconds.</summary>
/// <param name="Heard">The words that mean this one, as a pattern.</param>
/// <param name="Mode">Which threads the shader draws. -1 is a picture without threads.</param>
/// <param name="Hit">The moment everything comes together.</param>
/// <param name="Name">When the name GODVIEW appears.</param>
/// <param name="Back">When the logo unravels back into the circle. Past the end for one that doesn't.</param>
/// <param name="Land">When it starts to fly to the small bar, or shrinks to the spark that jumps there.</param>
/// <param name="Root">The lowest note, in hertz.</param>
/// <param name="Says">One sentence for the settings.</param>
/// <param name="Ready">Only finished openings can be chosen.</param>
internal sealed record Opening(string Id,string Title,string Heard,int Mode,float Hit,float Name,float Back,float Land,float End,double Root,float Rays=.9f,string Says="",bool Ready=true)
{
    /// <summary>The short version: this moment stands still and flies to the small bar, from here on.</summary>
    internal float Stands=>Math.Min(Hit+1,Back-.05f);
    internal float ShortFrom=>Land-.8f;
    /// <summary>The last picture is gone.</summary>
    internal float Over=>End+.32f;
    /// <summary>The small bar starts to show: out of the flash of the spark, or as the flight ends.</summary>
    internal float Arrives=>Jumps?Land+Strikes+.06f:End-.12f;
    /// <summary>Drawn with thousands of threads.</summary>
    internal bool Threads=>Mode is >=0 and not Glassy;
    /// <summary>Breaks a picture of the real screen into pieces and puts it together again.</summary>
    internal bool Glass=>Mode==Glassy;
    /// <summary>Every piece is back in its place.</summary>
    internal float Whole=>End-.05f;
    /// <summary>The picture shrinks to a spark, and the spark jumps to the small bar.</summary>
    internal bool Jumps=>Mode<0;
    /// <summary>The desktop can be seen again, so clicks belong to it.</summary>
    internal float Free=>Jumps?Land+Shrinks:Glass?End:Back+1.25f;
    internal const int Glassy=6;
    /// <summary>After Land: how long the picture shrinks, and when its spark reaches the bar. Openings.hlsl has the same numbers.</summary>
    internal const float Shrinks=.50f,Strikes=.66f;
}

/// <summary>One way the small bar and the menu open and close.</summary>
internal sealed record MenuStyle(string Id,string Title,string Heard,string Says="",bool Ready=true);

/// <summary>Every opening and menu style. A new one is a row here, its drawing (Openings.hlsl or
/// MenuDrawing.cs) and its sound (OpeningScore.cs).</summary>
internal static class Openings
{
    internal const string None="none",Mix="mix";
    internal static readonly Opening[] All=[
        new("glass","The glass","(?:(?:broken|shattered|shattering|cracked|breaking) )?glass|(?:broken|shattered|shattering|cracked|breaking) screen|(?:shattering|shards)",Opening.Glassy,1.75f,2.1f,3.85f,3.95f,5.05f,49,Says:"Your screen breaks into pieces and heals"),
        new("deep","The deep","deep(?: sea| water| ocean)?|jelly ?fish|(?:sea |deep sea )?creature(?: of light)?|ocean",7,2.95f,3.25f,4.3f,5.72f,6.5f,46.2,.7f,Says:"A creature of light swims up from the dark"),
        new("threads","The threads","(?:light )?threads?|vortex",0,2.95f,3.2f,4.2f,5.62f,6.4f,61.7,Says:"Threads of light spin into the logo"),
        new("eclipse","The eclipse","eclipse",1,2.85f,3.1f,4.15f,5.57f,6.35f,49,Says:"Light falls around a black circle"),
        new("streams","Two streams","(?:two )?streams?",2,2.95f,3.2f,4.2f,5.62f,6.4f,55,Says:"Two streams of light climb around each other"),
        new("voice","Your voice","(?:your|my) voice|voice",3,2.95f,3.2f,4.2f,5.62f,6.4f,58.3,Says:"A circle of light speaks"),
        new("galaxies","Two galaxies","(?:two )?galax(?:y|ies)",4,3.05f,3.3f,4.3f,5.72f,6.5f,46.2,Says:"Two galaxies fall into each other"),
        new("rings","The rings","rings?",5,3.25f,3.5f,4.5f,5.92f,6.7f,51.9,Says:"Rings lock together one by one"),
        new("eye","The eye","eyes?",-1,2.55f,2.85f,99,4.30f,5.65f,55,1.2f,Says:"An eye opens, and a spark jumps to the bar"),
    ];
    internal static readonly MenuStyle[] Menus=[
        new("line","Light line","(?:light )?lines?|blade(?: of light)?","A blade of light draws it"),
        new("circle","The circle","circles?","The circle flies in and bursts open"),
        new("weave","Threads","threads?|weav(?:e|ing)","Fine threads weave it together"),
        new("glitch","Glitch","glitch(?:y|es|ing)?","Slices jump and snap into place"),
        new("liquid","Liquid","liquid|(?:water )?drops?|water","A drop falls, splashes and spreads"),
        new("star","Star gate","star ?gates?|stars?","The star turns and opens"),
        new("tiles","Tiles","tiles?|(?:small )?squares","Small tiles flip over in a wave"),
        new("bolt","Lightning","lightning(?: bolts?)?|bolts?(?: of lightning)?|thunder","A bolt of lightning switches it on"),
    ];
    internal static IEnumerable<Opening> Offered=>All.Where(o=>o.Ready);
    internal static IEnumerable<MenuStyle> OfferedMenus=>Menus.Where(m=>m.Ready);
    internal static Opening? Find(string? id)=>Offered.FirstOrDefault(o=>o.Id==id);
    internal static MenuStyle? FindMenu(string? id)=>OfferedMenus.FirstOrDefault(m=>m.Id==id);

    /// <summary>What plays now. Null plays nothing. A mix never repeats the last one when there is another.</summary>
    internal static Opening? Next(string choice,string last,int dice)=>choice==Mix?Pick([..Offered],o=>o.Id!=last,dice):Find(choice);
    internal static MenuStyle? NextMenu(string choice,string last,int dice)=>choice==Mix?Pick([..OfferedMenus],m=>m.Id!=last,dice):FindMenu(choice);
    /// <summary>The one after this in the list, and after the last one the first.</summary>
    internal static Opening After(OpeningChoice now){
        var all=Offered.ToArray();string id=Find(now.Start)!=null?now.Start:now.Last;
        return all[(Array.FindIndex(all,o=>o.Id==id)+1)%all.Length];
    }
    /// <summary>"The next menu style": the one after this in the list, and the first after the last.</summary>
    internal const string Following="next";
    internal static string MenuAfter(string id){var all=OfferedMenus.ToArray();return all[(Array.FindIndex(all,m=>m.Id==id)+1)%all.Length].Id;}
    static T? Pick<T>(T[] all,Func<T,bool> fresh,int dice) where T:class{
        var some=all.Where(fresh).ToArray();if(some.Length==0)some=all;
        return some.Length==0?null:some[(int)((uint)dice%(uint)some.Length)];
    }
}

/// <summary>What the person chose. Saved with the other settings as "Opening".</summary>
/// <param name="Start">An opening's Id, "none" or "mix".</param>
/// <param name="Menu">A menu style's Id, "none" or "mix".</param>
/// <param name="Last">The opening that played last, so that a mix changes.</param>
public sealed record OpeningChoice(string Start="threads",string Menu="line",bool Sound=true,string Last=""){
    // Unknown or broken values from a file fall back to the normal ones.
    internal static OpeningChoice Checked(OpeningChoice? saved)=>saved==null?new():new(
        saved.Start is Openings.None or Openings.Mix || Openings.Find(saved.Start)!=null?saved.Start:"threads",
        saved.Menu is Openings.None or Openings.Mix || Openings.FindMenu(saved.Menu)!=null?saved.Menu:"line",
        saved.Sound,
        Openings.Find(saved.Last)?.Id??"");
}

/// <summary>Reads "change the opening to the rings", "no opening", "play the opening", "change the menu style to
/// light line" and "surprise me with openings". Fixed wording, no model. Null when the words are about something else.</summary>
internal static class OpeningRequest
{
    internal enum Kind{Start,Menu,Play,Next,Sound,ListStarts,ListMenus,UnknownStart,UnknownMenu}
    /// <param name="Value">An Id, "none", "mix", "next", "on" or "off". For Play: an Id, or empty for the chosen one.</param>
    internal readonly record struct Ask(Kind Kind,string Value="");

    const RegexOptions Plainly=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Start=@"(?:(?:god ?view'?s? |start(?:ing|up)? )?(?:opening|intro)(?: (?:animation|style|film|video))?|start(?:ing|up)? (?:animation|film)|openings|intros)";
    const string Menu=@"(?:menus? (?:opening |open )?(?:style|animation|effect|look)|(?:opening |open )?(?:style|animation|effect)s? (?:of|for|on) (?:the |your )?menus?|menu styles|menu animations|menu effects)";
    const string Mixed=@"(?:a different one|another one|a new one|something different|surprise me|random(?:ly)?|a random one|mix(?:ed)?|any(?: of them)?|all of them)(?: (?:each|every) time)?|different (?:each|every) time|(?:a )?surprise";
    const string Change=@"(?:change|switch|set|make|put|turn|swap)";
    const string Use=@"(?:use|pick|choose|select|take|give me|i want|i'd like|let's use|try|go with|switch to|change to|set|put on)";
    static readonly Regex polite=new(@"^(?:(?:hey |ok(?:ay)? )?god ?view |please |can you |could you |would you |will you |i want you to |i'd like you to |just |now |and |then |so )+|(?: please| for me| now| thanks| thank you| from now on)+$",Plainly);

    internal static Ask? Read(string? words){
        if(string.IsNullOrWhiteSpace(words) || words.Length>120)return null;
        string q=Regex.Replace(words.Replace('’','\'').Trim().TrimEnd('.','?','!',' '),@"[,\s]+"," ");
        q=polite.Replace(q,"").Trim();
        if(!Regex.IsMatch(q,@"\b(?:openings?|intros?|menus?|start(?:ing|up)? (?:animation|film))\b",Plainly))return null;
        // "Skip the intro" is said to a film, and "change the opening to a question" to a letter. Those need a word that means Godview's own.
        bool own=Regex.IsMatch(words,@"\b(?:god ?view|your|animation|from now on|any ?more|start(?:ing|up))\b",Plainly);
        if(!own && Is(q,@"(?:skip|stop|play|replay|start|run|watch|show(?: me)?|mute|silence|remove|disable|turn off|don't (?:play|show)|no|without(?: an?)?) (?:the |my |an? )?intro(?: again| once more)?|(?:skip|stop|start|mute|silence|remove) (?:the |my )?opening|(?:stop|turn off|mute|no) (?:the )?(?:music|sounds?|audio) (?:in|of|on|for) the intro"))return null;
        var ask=Sounds(q) ?? Lists(q) ?? One(q,Menu,false) ?? One(q,Start,true);
        return !own && ask is {Kind:Kind.UnknownStart} && !Is(q,@"\w+ (?:the |my )?opening")?null:ask;
    }
    static bool Is(string q,string pattern)=>Regex.IsMatch(q,"^(?:"+pattern+")$",Plainly);
    static Ask? Sounds(string q){
        const string thing=@"(?:the |your )?(?:(?:opening|intro)(?: and menu)?|menus?(?: and opening)?) (?:sounds?|music|audio)|(?:the )?(?:sounds?|music|audio) (?:of|for|on|in) (?:the |your )?(?:openings?|intro|menus?)(?: and (?:the )?(?:openings?|menus?))?";
        if(Is(q,$"(?:turn|switch) off (?:{thing})|(?:turn|switch) (?:{thing}) off|(?:mute|silence|disable|stop|remove|no) (?:{thing})|(?:{thing}) off|(?:mute|silence) (?:the )?(?:openings?|intro|menus?)|(?:play )?(?:the )?opening without (?:any )?(?:sounds?|music)"))return new(Kind.Sound,"off");
        if(Is(q,$"(?:turn|switch) on (?:{thing})|(?:turn|switch) (?:{thing}) (?:back )?on|(?:unmute|enable) (?:{thing})|(?:{thing}) (?:back )?on|unmute (?:the )?(?:openings?|intro|menus?)"))return new(Kind.Sound,"on");
        return null;
    }
    static Ask? Lists(string q){
        const string ask=@"(?:what|which)(?: other| different| kinds? of)?",have=@"(?: (?:are there|do you have|can i (?:use|pick|choose|have)|do i have|have you got|is there))?";
        if(Is(q,$"{ask} (?:menu styles?|menu animations?|styles? for (?:the )?menus?){have}|(?:list|show me|tell me) (?:all )?(?:the |your )?menu (?:styles|animations)"))return new(Kind.ListMenus);
        if(Is(q,$"{ask} (?:openings?|intros?|opening animations?){have}|(?:list|show me|tell me) (?:all )?(?:the |your )?(?:openings|intros)"))return new(Kind.ListStarts);
        return null;
    }
    static Ask? One(string q,string thing,bool start){
        var kind=start?Kind.Start:Kind.Menu;
        string the=$"(?:the |your |my |an? )?{thing}";
        if(start && Is(q,$"(?:play|show(?: me)?|run|replay|start|watch|preview|let me see|do) (?:the |your |my )?(?:opening|intro)(?: animation| film| video)?(?: again| once more)?"))return new(Kind.Play);
        if(Is(q,$"(?:no|without(?: an?)?|skip|remove|disable|stop|turn off|switch off|get rid of|don't (?:play|show|use)|never (?:play|show)|start without) (?:any )?{the}(?: any ?more)?|(?:turn|switch) {the} off|{the} off|{Change} {the} (?:to )?(?:none|nothing|off)"))return new(kind,Openings.None);
        if(Is(q,$"surprise me (?:with|on) (?:the |your |my |different )?{thing}|(?:{Use} |play |show )?(?:a different|a random|a new|random|different|mixed) {thing}(?: (?:each|every) time.*)?|{Change} {the} (?:(?:to|be) )?(?:{Mixed})|(?:mix|shuffle|randomi[sz]e) {the}|{the} (?:{Mixed})"))return new(kind,Openings.Mix);
        // "Next opening": the one after the chosen one, and it plays at once.
        const string following=@"(?:next|following)(?: one)?";
        if(start && Is(q,$"(?:(?:{Use}|play|show(?: me)?|go to|try|preview|skip to|move to) )?(?:the |your |my )?(?:next|following|another) {thing}|{Change} {the} to (?:the )?{following}|{the} (?:the )?{following}"))return new(Kind.Next);
        // "Change the opening to the rings", "use the rings opening", "play the rings opening".
        var m=Regex.Match(q,$"^(?:{Change} {the} (?:to|into|as) (?<n>.+)|{Use} (?:the |your )?(?<n>.+?) (?:as|for) {the}|{Use} (?:the |your )?(?<n>.+?) {thing}|{the} (?:to|should be|is) (?<n>.+)|make {the} (?<n>.+)|(?<n>.+?) {thing}|{the} (?<n>.+))$",Plainly);
        if(start){
            var p=Regex.Match(q,$"^(?:play|show(?: me)?|run|preview|try|let me see|do) (?:the |your )?(?<n>.+?) {thing}$|^(?:play|show(?: me)?|preview) {the} (?<n>.+)$",Plainly);
            if(p.Success && Named(p.Groups["n"].Value,true) is {} shown)return new(Kind.Play,shown);
        }
        if(Is(q,$"{Change} {the}"))return new(start?Kind.UnknownStart:Kind.UnknownMenu);
        if(!start && Is(q,$"(?:{Use}|show(?: me)?|play|go to) (?:the )?(?:next|another) {thing}|another {thing}"))return new(kind,Openings.Following);
        if(!m.Success)return null;
        string name=m.Groups["n"].Value;
        if(!start && Is(name,"(?:the )?next(?: one)?"))return new(kind,Openings.Following);
        if(Named(name,start) is {} id)return new(kind,id);
        // A clear wish with a name that doesn't exist. Bare words before "opening" can mean anything, such as "the store's opening".
        return Is(q,$"{Change} {the} (?:to|into|as) .+")?new(start?Kind.UnknownStart:Kind.UnknownMenu):null;
    }
    static string? Named(string name,bool start){
        name=Regex.Replace(name.Trim(),@"^(?:the |that |this |your |an? )?(?:one (?:with|of) (?:the )?)?(.+?)(?: (?:one|style|opening|animation|intro))?$","$1",Plainly);
        return start?Openings.Offered.FirstOrDefault(o=>Is(name,o.Heard) || Is(name,"(?:the )?(?:"+o.Heard+")"))?.Id
                    :Openings.OfferedMenus.FirstOrDefault(o=>Is(name,"(?:the )?(?:"+o.Heard+")"))?.Id;
    }

    internal static string Reply(Ask ask,OpeningChoice now)=>ask.Kind switch{
        Kind.Start=>ask.Value switch{
            Openings.None=>"Godview now starts without an opening.",
            Openings.Mix=>"You’ll get a different opening each time.",
            _=>$"The opening is now {Middle(Openings.Find(ask.Value)?.Title)}. Say “play the opening” to see it."},
        Kind.Menu=>ask.Value switch{
            Openings.None=>"The menu now opens without effects.",
            Openings.Mix=>"The menu now opens in a different way each time.",
            _=>$"The menu style is now {Middle(Openings.FindMenu(ask.Value)?.Title)}."},
        Kind.Next=>$"The opening is now {Middle(Openings.Find(now.Start)?.Title)}.",
        Kind.Sound=>ask.Value=="on"?"Opening and menu sounds are on.":"Opening and menu sounds are off.",
        Kind.ListStarts=>"The openings are "+Row(Openings.Offered.Select(o=>Middle(o.Title)))+". You can also say no opening, or a different opening every time.",
        Kind.ListMenus=>"The menu styles are "+Row(Openings.OfferedMenus.Select(o=>Middle(o.Title)))+". You can also say no menu style, or a different menu style every time.",
        Kind.UnknownStart=>"Which opening? There is "+Row(Openings.Offered.Select(o=>Middle(o.Title)))+".",
        Kind.UnknownMenu=>"Which menu style? There is "+Row(Openings.OfferedMenus.Select(o=>Middle(o.Title)))+".",
        _=>""
    };
    // "The rings" in the middle of a sentence.
    static string Middle(string? title)=>string.IsNullOrEmpty(title)?"":char.ToLowerInvariant(title[0])+title[1..];
    static string Row(IEnumerable<string> names){
        var all=names.ToArray();
        return all.Length<2?string.Concat(all):string.Join(", ",all[..^1])+" and "+all[^1];
    }
}

/// <summary>Where an opening's picture is at a moment, and where it lands. Middle of the main display 0,0, up is +y,
/// height 2. Pure code, shared by the screen, the check and the tests.</summary>
internal static class OpeningPath
{
    internal static float Ease(float a,float b,float x){x=Math.Clamp((x-a)/(b-a),0,1);return x*x*x*(x*(x*6-15)+10);}
    /// <summary>How much of the desktop shows through on the way back.</summary>
    internal static float Air(Opening o,float t)=>o.Mode<0 || o.Glass?0:Ease(o.Back+1.2f,o.Land+.3f,t);
    internal static float Rays(Opening o,float t)=>o.Rays*(1+(t>o.Hit?3*MathF.Exp(-(t-o.Hit)*4):0));
    const float Point=.004f;
    /// <summary>Shift, size and kept edge of the picture. The bar's circle is at x,y with this radius.</summary>
    internal static (float X,float Y,float Size,float Edge) Land(Opening o,float t,float x,float y,float radius,float reach){
        if(o.Jumps){
            // Into a point where it stands. The round edge comes in first, so the desktop is back at once.
            if(t<o.Land)return(0,0,1,9);
            float k=Math.Clamp((t-o.Land)/Opening.Shrinks,0,1),near=Ease(0,.62f,k),small=MathF.Exp(MathF.Log(Point/.6f)*Ease(.12f,1,k));
            return(0,0,small,k<1?small*MathF.Exp(MathF.Log(reach)*(1-near)+MathF.Log(.6f)*near):0);
        }
        float q=Ease(o.Land,o.End,t);
        return(x*q,y*MathF.Pow(q,1.25f),MathF.Exp(MathF.Log(radius/.70f)*q),9);
    }
    /// <summary>The kept part of the still picture of the short version, from all of it to a round one around the logo.</summary>
    internal static float Round(Opening o,float t,float reach){float k=Ease(o.Land-.35f,o.Land+.12f,t);return MathF.Exp(MathF.Log(reach)*(1-k)+MathF.Log(.70f)*k);}
    internal static (float In,float Out) Fade(Opening o,float t)=>(Math.Min(1,t/.28f),1-Ease(o.End-.02f,o.End+.28f,t));

    /// <summary>How much the picture of the real screen covers. It is the same as the screen at both ends, so nothing jumps.</summary>
    internal static float Cover(Opening o,float t)=>1-Ease(o.End+.04f,o.End+.30f,t);
    /// <summary>No piece of the glass has left its place: before it breaks, and once all are back.</summary>
    internal static bool Whole(Opening o,float t)=>t<o.Hit || t>=o.Whole;

    internal readonly record struct Display(int X,int Y,int W,int H,double Scale);
    /// <summary>What one display shows: the place of its corner and the step to the next pixel.</summary>
    internal readonly record struct View(float X,float Y,float StepX,float StepY){
        internal (float X,float Y) At(double px,double py)=>((float)(X+px*StepX),(float)(Y+py*StepY));
    }
    /// <summary>A display beside the main one goes on where that one ends, at the same visible size.</summary>
    internal static View[] Views(Display[] all,int main){
        var m=all[main];
        double k=Math.Min(m.H,m.W*1.15),step=2/k,mx=m.X+m.W/2d,my=m.Y+m.H/2d;
        return [..all.Select((d,i)=>{
            if(i==main)return new View((float)((d.X-mx)*step),(float)((my-d.Y)*step),(float)step,(float)-step);
            double s=m.Scale/d.Scale;
            // The edge both share stays where it is, and so does the middle line. The rest grows or shrinks away from it.
            double ex=Touch(d.X,d.X+d.W,m.X,m.X+m.W),ey=Touch(d.Y,d.Y+d.H,m.Y,m.Y+m.H);
            return new View((float)((ex+(d.X-ex)*s-mx)*step),(float)((my-ey-(d.Y-ey)*s)*step),(float)(step*s),(float)(-step*s));
        })];
    }
    static double Touch(double a0,double a1,double b0,double b1)=>a0>=b1?a0:a1<=b0?a1:Math.Clamp((b0+b1)/2,Math.Max(a0,b0),Math.Min(a1,b1));
    /// <summary>How far away the middle of the displays beside the main one is.</summary>
    internal static float Side(View[] views,Display[] all,int main){
        var far=views.Select((v,i)=>i==main?0:Math.Abs(v.At(all[i].W/2d,0).X)).Where(x=>x>1).ToArray();
        return far.Length>0?far.Average():Math.Min(1.12f,(float)(all[main].W/Math.Min(all[main].H,all[main].W*1.15)*.62));
    }
}
