using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// How a text looks, or what should change about it. Null is "mixed" when it was read, and "leave it" when it is set.
/// Color is 0xRRGGBB, -1 for automatic, and anything below that is the program's own number for a theme color.
/// Align is 0 left, 1 center, 2 right, 3 justified.
/// </summary>
internal sealed record TextLook(bool? Bold=null,bool? Italic=null,bool? Underline=null,double? Size=null,long? Color=null,string? Font=null,int? Align=null)
{
    /// <summary>Only the parts that the change is about.</summary>
    internal TextLook Of(TextLook change)=>new(change.Bold==null?null:Bold,change.Italic==null?null:Italic,change.Underline==null?null:Underline,change.Size==null?null:Size,change.Color==null?null:Color,change.Font==null?null:Font,change.Align==null?null:Align);
    /// <summary>Every part that the change is about has one value, so it can be written back.</summary>
    internal bool Whole(TextLook change)=>(change.Bold==null || Bold!=null) && (change.Italic==null || Italic!=null) && (change.Underline==null || Underline!=null) && (change.Size==null || Size!=null) && (change.Color==null || Color!=null) && (change.Font==null || Font!=null) && (change.Align==null || Align!=null);
    /// <summary>What two parts have in common. Null where they differ.</summary>
    internal TextLook And(TextLook o)=>new(Bold==o.Bold?Bold:null,Italic==o.Italic?Italic:null,Underline==o.Underline?Underline:null,Size==o.Size?Size:null,Color==o.Color?Color:null,Font==o.Font?Font:null,Align==o.Align?Align:null);
    internal bool Same(TextLook o)=>Bold==o.Bold && Italic==o.Italic && Underline==o.Underline && Color==o.Color && Align==o.Align && string.Equals(Font,o.Font,StringComparison.OrdinalIgnoreCase) && (Size==o.Size || Size is {} a && o.Size is {} b && Math.Abs(a-b)<0.3);
}

/// <summary>"Make X bold and bigger". What is X as it was said. Grow is how much bigger, or smaller below 1, and 0 when nothing was said about it.</summary>
internal sealed record LookRequest(string What,TextLook Look,double Grow,string Said)
{
    /// <summary>Takes "not bold" out of a request, so that its "not" isn't read as a refusal.</summary>
    internal static string Without(string q)=>Regex.Replace(q,@"\bnot (?=bold|italic|underlined)","",Options);
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Dictionary<string,int> Colors=new(StringComparer.OrdinalIgnoreCase){
        ["black"]=0,["white"]=0xFFFFFF,["red"]=0xC00000,["bright red"]=0xFF0000,["dark red"]=0x800000,["blue"]=0x0070C0,["light blue"]=0x00B0F0,["dark blue"]=0x002060,["navy"]=0x002060,["green"]=0x00B050,["light green"]=0x92D050,["dark green"]=0x006100,
        ["yellow"]=0xFFFF00,["orange"]=0xED7D31,["purple"]=0x7030A0,["pink"]=0xFF66CC,["gray"]=0x808080,["grey"]=0x808080,["light gray"]=0xBFBFBF,["light grey"]=0xBFBFBF,["dark gray"]=0x404040,["dark grey"]=0x404040,["brown"]=0x7F4F24,["teal"]=0x008080,["gold"]=0xFFC000};
    static readonly string Color="(?:"+string.Join("|",Colors.Keys.OrderByDescending(k=>k.Length))+")";
    const string Number=@"(?:\d{1,3}(?:[.,]5)?|(?:ten|eleven|twelve|fourteen|sixteen|eighteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)(?:[ -](?:one|two|four|five|six|eight))?)";
    const string Fonts=@"(?:arial(?: black| narrow)?|calibri(?: light)?|cambria|candara|century gothic|comic sans(?: ms)?|consolas|constantia|corbel|courier(?: new)?|garamond|georgia|helvetica|impact|liberation (?:sans|serif|mono)|segoe ui|tahoma|times(?: new roman)?|trebuchet(?: ms)?|verdana|aptos)";
    static readonly double[] Sizes=[8,9,10,11,12,14,16,18,20,24,28,32,36,40,44,48,54,60,66,72,80,88,96,115,138,166,199,239,287];

    /// <summary>The next size that a person sees as bigger or smaller.</summary>
    internal static double Grown(double size,double by)=>by>=1?Sizes.FirstOrDefault(s=>s>size && s>=size*by-0.5,Math.Max(size,Sizes[^1])):Sizes.LastOrDefault(s=>s<size && s<=size*by+0.5,Math.Min(size,Sizes[0]));

    static (TextLook Look,double Grow,string Said)? One(string text)
    {
        string s=Regex.Replace(text.Trim(),"^(?:also|and|then|it|its|be|in|into|to|the|a(?! (?:little|tiny|small|bit|lot))) ","",Options).Trim();
        for(string was="";was!=s;){was=s;s=Regex.Replace(s,"^(?:also|and|then|be|in|into|to|the|a(?! (?:little|tiny|small|bit|lot))) ","",Options);}
        Match m;
        if((m=Regex.Match(s,@"^(?<not>not |no longer |un-?)?(?<w>bold(?:ed)?|italics?|italici[sz]ed|underlined?)$",Options)).Success){
            bool on=!m.Groups["not"].Success;string word=m.Groups["w"].Value.ToLowerInvariant();
            return word[0]=='b'?(new(Bold:on),0,on?"bold":"not bold"):word[0]=='i'?(new(Italic:on),0,on?"italic":"not italic"):(new(Underline:on),0,on?"underlined":"not underlined");
        }
        if(Regex.IsMatch(s,"^(?:regular|plain|normal weight)$",Options))return (new(false,false,false),0,"plain");
        if((m=Regex.Match(s,@"^(?<much>much |a lot |way |far )?(?<bit>a (?:little|tiny|small)? ?(?:bit )?|slightly )?(?<w>bigger|larger|smaller)(?: (?:letters|text|font|type|size))?$",Options)).Success){
            bool up=!m.Groups["w"].Value.Equals("smaller",StringComparison.OrdinalIgnoreCase),much=m.Groups["much"].Success,bit=m.Groups["bit"].Success && !much;
            double by=much?1.6:bit?1.05:1.25;
            return (new(),up?by:1/by,(much?"much ":bit?"a bit ":"")+(up?"bigger":"smaller"));
        }
        if((m=Regex.Match(s,"^(?:font )?(?:size )?(?<n>"+Number+@")(?<p>[ -]?(?:points?|pts?|pt))?$",Options)).Success && (m.Groups["p"].Success || Regex.IsMatch(s,@"^(?:font )?size",Options)))
            return Size(m.Groups["n"].Value) is {} size?(new(Size:size),0,"size "+Text(size)):null;
        if((m=Regex.Match(s,"^(?<c>"+Color+")(?: (?:colou?r|letters|text))?$",Options)).Success)return (new(Color:Colors[m.Groups["c"].Value]),0,m.Groups["c"].Value.ToLowerInvariant());
        if((m=Regex.Match(s,"^(?<f>"+Fonts+")(?: font)?$",Options)).Success)return (new(Font:Font(m.Groups["f"].Value)),0,"in "+Font(m.Groups["f"].Value));
        if(Regex.IsMatch(s,"^(?:centered|centred|in the (?:middle|center|centre)|middle|center|centre)$",Options))return (new(Align:1),0,"centered");
        if((m=Regex.Match(s,"^(?:aligned )?(?:to the )?(?<w>left|right)(?:[ -]aligned)?$",Options)).Success && Regex.IsMatch(s,"align",Options))return (new(Align:m.Groups["w"].Value.Equals("left",StringComparison.OrdinalIgnoreCase)?0:2),0,m.Groups["w"].Value.ToLowerInvariant()+" aligned");
        return null;
    }
    static double? Size(string n)=>(n.Length>0 && char.IsDigit(n[0])?double.Parse(n.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture):(double?)ExcelRequest.Number(n)) is double size and >=4 and <=400?size:null;
    static string Text(double n)=>n.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture);
    static string Font(string said)=>said.ToLowerInvariant() switch{"times"=>"Times New Roman","courier"=>"Courier New","comic sans"=>"Comic Sans MS","trebuchet"=>"Trebuchet MS","segoe ui"=>"Segoe UI","comic sans ms"=>"Comic Sans MS","trebuchet ms"=>"Trebuchet MS",_=>Regex.Replace(said.ToLowerInvariant(),@"\b\w",m=>m.Value.ToUpperInvariant())};

    /// <summary>"Bold red" is two looks, "dark red" is one.</summary>
    static IEnumerable<string> Pairs(string part)
    {
        if(One(part)==null)foreach(Match gap in Regex.Matches(part," "))if(One(part[..gap.Index])!=null && One(part[(gap.Index+1)..])!=null)return [part[..gap.Index],part[(gap.Index+1)..]];
        return [part];
    }
    /// <summary>"Bold, red and 24 points". Null when one of the words is about something else.</summary>
    static (TextLook Look,double Grow,string Said)? All(string text)
    {
        var look=new TextLook();double grow=0;var said=new List<string>();
        foreach(string part in Regex.Split(text.Trim(),@",? and (?:also )?(?:make (?:it|them) )?|, (?:make (?:it|them) )?",Options).SelectMany(Pairs)){
            if(One(part) is not {} one)return null;
            // "Bold and not bold", or two sizes.
            if((one.Grow!=0 || one.Look.Size!=null) && (grow!=0 || look.Size!=null) || one.Look.Bold!=null && look.Bold!=null || one.Look.Color!=null && look.Color!=null || one.Look.Font!=null && look.Font!=null || one.Look.Align!=null && look.Align!=null)return null;
            var o=one.Look;grow=one.Grow!=0?one.Grow:grow;said.Add(one.Said);
            look=new(o.Bold??look.Bold,o.Italic??look.Italic,o.Underline??look.Underline,o.Size??look.Size,o.Color??look.Color,o.Font??look.Font,o.Align??look.Align);
        }
        return (look,grow,said.Count<3?string.Join(" and ",said):string.Join(", ",said.SkipLast(1))+" and "+said[^1]);
    }

    /// <summary>Reads only the looks. Which text is meant is for the reader of the program.</summary>
    internal static LookRequest? Read(string q)
    {
        LookRequest? With(string what,string looks)=>what.Trim().Length>0 && All(looks) is {} a?new(what.Trim(),a.Look,a.Grow,a.Said):null;
        if(q.Length>200)return null;
        // The shortest beginning whose rest is only about looks: "make the word bold red" is about "the word bold".
        var m=Regex.Match(q,@"^(?<v>make|turn|set|change|color|colour|paint|put|write) (?<rest>.+)$",Options);
        if(m.Success){
            string rest=m.Groups["rest"].Value;
            foreach(Match gap in Regex.Matches(rest," "))
                if(!Quoted(rest,gap.Index) && With(rest[..gap.Index],rest[(gap.Index+1)..]) is {} found && !Regex.IsMatch(found.What,@"(?: and|,| to| in| the| a| be| not| is| (?:a )?(?:bit|little|lot)| much| slightly)$",Options) && !Regex.IsMatch(found.What,@"\b(?:font|size|colou?r)(?: size)? of\b|\b(?:font|size|colou?r)$",Options))
                    // "Change the title to red" may be about its words.
                    return Regex.IsMatch(m.Groups["v"].Value,"^(?:set|change|put|write)$",Options) && Regex.IsMatch(rest[(gap.Index+1)..],"^to ",Options) && Regex.IsMatch(found.What,@"\btitle$|\bheading\b",Options)?null:found;
        }
        m=Regex.Match(q,@"^(?<un>un-?)?(?<v>bold|italici[sz]e|underline|center|centre) (?<x>.+)$",Options);
        if(m.Success){string v=m.Groups["v"].Value.ToLowerInvariant();return With(m.Groups["x"].Value,(m.Groups["un"].Success?"not ":"")+(v[0]=='i'?"italic":v[0]=='c'?"centered":v));}
        m=Regex.Match(q,@"^(?:make|set|change|turn) (?:the )?(?:font |text )?(?:size|colou?r|font) (?:of|for|on|in) (?<x>.+) (?:to|into) (?<look>.+?)$",Options);
        if(!m.Success)m=Regex.Match(q,@"^(?:make|set|change|turn) (?<x>.+?)(?:['’]s)? (?:font |text )?(?:size|colou?r|font) (?:to|into) (?<look>.+?)$",Options);
        if(m.Success){
            string look=m.Groups["look"].Value;
            if(Regex.IsMatch(look,"^"+Number+"$",Options))look="size "+look;
            return With(m.Groups["x"].Value,look);
        }
        m=Regex.Match(q,@"^(?:remove|take off|take away|turn off) (?:the )?(?<l>bold|italics?|underline|underlining) (?:from|on|of|in) (?<x>.+)$",Options);
        return m.Success?With(m.Groups["x"].Value,"not "+(m.Groups["l"].Value.StartsWith("under",StringComparison.OrdinalIgnoreCase)?"underlined":m.Groups["l"].Value)):null;
    }
    static bool Quoted(string s,int at)=>s[..at].Count(c=>c is '"' or '“' or '”')%2==1;
}

/// <summary>What the look jobs of all programs share.</summary>
internal static class Looks
{
    /// <summary>
    /// The parts of a range that each have one look, so every part can go back to its own. Null when there are too many
    /// to look at one by one.
    /// </summary>
    internal static (int Start,int End,TextLook Look)[]? Parts(string text,(int Start,int End)[] ranges,TextLook change,Func<int,int,TextLook> letters,ref int calls,int most=1200)
    {
        var found=new List<(int,int,TextLook)>();var todo=new Stack<(int Start,int End)>(ranges.Reverse());
        while(todo.Count>0){
            var (start,end)=todo.Pop();
            if(++calls>most)return null;
            var look=letters(start,end).Of(change);
            if(look.Whole(change)){found.Add((start,end,look));continue;}
            if(end-start<=1)return null;
            // Looks mostly change between paragraphs, then between words.
            int middle=start+(end-start)/2,cut=text.LastIndexOfAny(['\r','\a'],middle-1,middle-start)+1;
            if(cut<=start)cut=text.IndexOfAny(['\r','\a'],middle,end-middle)+1;
            if(cut<=start || cut>=end)cut=text.LastIndexOf(' ',middle-1,middle-start)+1;
            if(cut<=start || cut>=end)cut=middle;
            todo.Push((cut,end));todo.Push((start,cut));
        }
        return found.ToArray();
    }
    internal static TextLook New(LookRequest ask,TextLook old)=>ask.Grow==0?ask.Look:ask.Look with{Size=LookRequest.Grown(old.Size!.Value,ask.Grow)};
    /// <summary>What the request is about, also the size when it only says "bigger".</summary>
    internal static TextLook Change(LookRequest ask)=>ask.Grow==0?ask.Look:ask.Look with{Size=1};
    internal static string Told(LookRequest ask,IEnumerable<TextLook> made)=>ask.Said+(ask.Grow!=0 && made.Select(m=>m.Size).Distinct().ToArray() is [{} size]?$" ({size.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)} points)":"");
}
