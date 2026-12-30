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
/// <param name="Land">When it starts to fly to the small bar.</param>
/// <param name="Root">The lowest note, in hertz.</param>
/// <param name="Ready">Only finished openings can be chosen.</param>
internal sealed record Opening(string Id,string Title,string Heard,int Mode,float Hit,float Name,float Back,float Land,float End,double Root,float Rays=.9f,bool Ready=true)
{
    /// <summary>The last picture is gone.</summary>
    internal float Over=>End+.32f;
    /// <summary>The small bar starts to show.</summary>
    internal float Arrives=>End-.12f;
}

/// <summary>One way the small bar and the menu open and close.</summary>
internal sealed record MenuStyle(string Id,string Title,string Heard,bool Ready=true);

/// <summary>Every opening and menu style. A new one is a row here, its drawing (Openings.hlsl or
/// MenuDrawing.cs) and its sound (OpeningScore.cs).</summary>
internal static class Openings
{
    internal const string None="none",Mix="mix";
    internal static readonly Opening[] All=[
        new("threads","The threads","(?:light )?threads?|vortex",0,2.95f,3.2f,4.2f,5.62f,6.4f,61.7),
        new("eclipse","The eclipse","eclipse",1,2.85f,3.1f,4.15f,5.57f,6.35f,49),
        new("streams","Two streams","(?:two )?streams?",2,2.95f,3.2f,4.2f,5.62f,6.4f,55),
        new("voice","Your voice","(?:your|my) voice|voice",3,2.95f,3.2f,4.2f,5.62f,6.4f,58.3),
        new("galaxies","Two galaxies","(?:two )?galax(?:y|ies)",4,3.05f,3.3f,4.3f,5.72f,6.5f,46.2),
        new("rings","The rings","rings?",5,3.25f,3.5f,4.5f,5.92f,6.7f,51.9),
        new("eye","The eye","eyes?",-1,2.55f,2.85f,99,4.45f,5.25f,55,1.2f),
    ];
    internal static readonly MenuStyle[] Menus=[
        new("line","Light line","(?:light )?lines?|blade(?: of light)?"),
        new("circle","The circle","circles?"),
        new("weave","Threads","threads?|weav(?:e|ing)"),
    ];
    internal static IEnumerable<Opening> Offered=>All.Where(o=>o.Ready);
    internal static IEnumerable<MenuStyle> OfferedMenus=>Menus.Where(m=>m.Ready);
    internal static Opening? Find(string? id)=>Offered.FirstOrDefault(o=>o.Id==id);
    internal static MenuStyle? FindMenu(string? id)=>OfferedMenus.FirstOrDefault(m=>m.Id==id);

    /// <summary>What plays now. Null plays nothing. A mix never repeats the last one when there is another.</summary>
    internal static Opening? Next(string choice,string last,int dice)=>choice==Mix?Pick([..Offered],o=>o.Id!=last,dice):Find(choice);
    internal static MenuStyle? NextMenu(string choice,string last,int dice)=>choice==Mix?Pick([..OfferedMenus],m=>m.Id!=last,dice):FindMenu(choice);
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
    internal enum Kind{Start,Menu,Play,Sound,ListStarts,ListMenus,UnknownStart,UnknownMenu}
    /// <param name="Value">An Id, "none", "mix", "on" or "off". For Play: an Id, or empty for the chosen one.</param>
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
        return Sounds(q) ?? Lists(q) ?? One(q,Menu,false) ?? One(q,Start,true);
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
        if(Is(q,$"(?:no|without(?: an?)?|skip|remove|disable|stop|turn off|switch off|get rid of|don't (?:play|show|use)|never (?:play|show)) (?:any )?{the}(?: any ?more)?|(?:turn|switch) {the} off|{the} off|{Change} {the} (?:to )?(?:none|nothing|off)"))return new(kind,Openings.None);
        if(Is(q,$"surprise me (?:with|on) (?:the |your |my |different )?{thing}|(?:{Use} |play |show )?(?:a different|a random|a new|random|different|mixed) {thing}(?: (?:each|every) time.*)?|{Change} {the} (?:(?:to|be) )?(?:{Mixed})|(?:mix|shuffle|randomi[sz]e) {the}|{the} (?:{Mixed})"))return new(kind,Openings.Mix);
        // "Change the opening to the rings", "use the rings opening", "play the rings opening".
        var m=Regex.Match(q,$"^(?:{Change} {the} (?:to|into|as) (?<n>.+)|{Use} (?:the |your )?(?<n>.+?) (?:as|for) {the}|{Use} (?:the |your )?(?<n>.+?) {thing}|{the} (?:to|should be|is) (?<n>.+)|make {the} (?<n>.+)|(?<n>.+?) {thing}|{the} (?<n>.+))$",Plainly);
        if(start){
            var p=Regex.Match(q,$"^(?:play|show(?: me)?|run|preview|try|let me see|do) (?:the |your )?(?<n>.+?) {thing}$|^(?:play|show(?: me)?|preview) {the} (?<n>.+)$",Plainly);
            if(p.Success && Named(p.Groups["n"].Value,true) is {} shown)return new(Kind.Play,shown);
        }
        if(Is(q,$"{Change} {the}"))return new(start?Kind.UnknownStart:Kind.UnknownMenu);
        if(!m.Success)return null;
        string name=m.Groups["n"].Value;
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
    internal static float Air(Opening o,float t)=>o.Mode<0?0:Ease(o.Back+1.2f,o.Land+.3f,t);
    internal static float Rays(Opening o,float t)=>o.Rays*(1+(t>o.Hit?3*MathF.Exp(-(t-o.Hit)*4):0));
    /// <summary>Shift, size and kept edge of the picture. The bar's circle is at x,y with this radius.</summary>
    internal static (float X,float Y,float Size,float Edge) Land(Opening o,float t,float x,float y,float radius,float reach){
        float q=Ease(o.Land,o.End,t),core=o.Mode<0?.60f:.70f;
        float size=MathF.Exp(MathF.Log(radius/core)*q),e=Ease(0,.62f,q);
        float edge=t<o.Land || o.Mode>=0?9:size*MathF.Exp(MathF.Log(reach)*(1-e)+MathF.Log(core)*e);
        return(x*q,y*MathF.Pow(q,1.25f),size,edge);
    }
    internal static (float In,float Out) Fade(Opening o,float t)=>(Math.Min(1,t/.28f),1-Ease(o.End-.02f,o.End+.28f,t));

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
