using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Whole small jobs on one picture file. The list is fixed: words choose from it and never add to it.</summary>
internal enum CreativeKind
{
    RemoveBackground,CropSquare,CropWide,ResizeWidth,RotateLeft,RotateRight,RotateHalf,FlipSideways,FlipUpsideDown,
    Brighter,Darker,MoreContrast,LessContrast,BlackAndWhite,Blur,Sharpen,TitleTop,TitleBottom,SaveAs,
    SvgToPng,SvgTextToPaths,SvgToPdf,KritaToPng
}

/// <summary>
/// Amount is a width in pixels, or a strength from 1 to 100 where 0 means the usual one. Format is png, jpg, webp or "".
/// Named is false for "make it brighter", which only means a picture when one is chosen already.
/// </summary>
internal sealed record CreativeRequest(CreativeKind Kind,double Amount=0,double From=0,double To=0,string Text="",string Format="",bool Named=false);

/// <summary>Reads one picture job from what was said. Null for two jobs, a negation, a question or anything else.</summary>
internal static class CreativeWords
{
    const string Nouns="(?:picture|photo|photograph|image|pic|screenshot|drawing|painting|logo|artwork|png|jpe?g|webp|svg)";
    const string Object=$"(?:(?<named>(?:the|this|that|my) (?:(?:selected|chosen|open|current|svg|png|jpe?g|webp|krita|inkscape|vector) )?{Nouns}(?: file)?|(?:the|this|that|my) krita (?:file|document))|it|this|that)";
    const string Lead="^(?:(?:hey|ok|okay|so|um+|uh+|please|just|now|can you|could you|would you|will you|can we|could we|help me|i want to|i want you to|i need to|i need you to|i would like to|id like to|lets|orbit|godview) )*";
    const string Tail="(?: (?:please|for me|thanks|thank you|now|right now))*$";
    const string Little="(?:a (?:little|tiny|small)(?: bit)?|a bit|slightly|a touch|somewhat)",Much="(?:a lot|much|way|far|lots|really|very)";
    const string Percent="(?:by )?(?<n>\\d{1,3}) ?(?:percent|%)";
    const string Wide="(?<w>\\d{2,5}) ?(?:px|pixels?)?(?: (?:wide|in width|across))";

    static readonly (CreativeKind Kind,string[] Says)[] Jobs=[
        (CreativeKind.RemoveBackground,["(?:remove|delete|erase|cut out|take out|take away|get rid of|clear|drop) the (?:(?:plain|white|black|green|blue|solid|even) )?background(?: (?:from|of|in|on|behind) ~)?","make the (?:(?:plain|white|black|green|blue|solid|even) )?background (?:of ~ )?(?:transparent|see through|invisible)(?: (?:in|on) ~)?","make ~ background transparent"]),
        (CreativeKind.CropSquare,["(?:crop|cut|trim) ~ (?:to|into|in|as) (?:a |the )?square(?: (?:shape|format|picture|photo|image))?","make ~ (?:a )?square","square (?:crop|off|up) ~","(?:crop|cut|trim) ~ square"]),
        (CreativeKind.CropWide,["(?:crop|cut|trim) ~ (?:to|into|in|as) (?:a |the )?(?:16 (?:by |x )?9|16x9|sixteen (?:by|to) nine|wide ?screen)(?: (?:shape|format|ratio|size))?","make ~ (?:16 (?:by |x )?9|16x9|sixteen (?:by|to) nine|wide ?screen)"]),
        (CreativeKind.ResizeWidth,["(?:resize|scale|shrink|enlarge|size|reduce) ~ (?:down |up )?(?:to )?(?:be )?(?:<wide>|(?:a )?width (?:of |to )?(?<w>\\d{2,5}) ?(?:px|pixels?)?)","make ~ <wide>","(?:set|change) the width of ~ to (?<w>\\d{2,5}) ?(?:px|pixels?)?"]),
        (CreativeKind.RotateHalf,["(?:rotate|turn|spin) ~ (?:by )?180(?: degrees?)?","turn ~ upside down","(?:rotate|turn|spin) ~ half ?way(?: (?:round|around))?"]),
        (CreativeKind.RotateLeft,["(?:rotate|turn|spin) ~ (?:(?:90 degrees |a quarter turn )?(?:(?:to the )?left|counter ?clockwise|anti ?clockwise))(?: (?:by )?90(?: degrees)?)?"]),
        (CreativeKind.RotateRight,["(?:rotate|turn|spin) ~ (?:(?:90 degrees |a quarter turn )?(?:(?:to the )?right|clockwise))(?: (?:by )?90(?: degrees)?)?"]),
        (CreativeKind.FlipUpsideDown,["(?:flip|mirror) ~ (?:vertically|top to bottom)"]),
        (CreativeKind.FlipSideways,["(?:flip|mirror) ~(?: (?:horizontally|sideways|left to right|side to side|the other way|the other way (?:round|around)))?"]),
        (CreativeKind.Brighter,["make ~ (?:<how> )?(?:brighter|lighter)(?: <how>)?","(?:brighten|lighten) ~(?: up)?(?: <how>)?","(?:increase|raise|turn up) the brightness (?:of|in|on) ~(?: <how>)?"]),
        (CreativeKind.Darker,["make ~ (?:<how> )?darker(?: <how>)?","darken ~(?: <how>)?","(?:decrease|lower|reduce|turn down) the brightness (?:of|in|on) ~(?: <how>)?"]),
        (CreativeKind.MoreContrast,["(?:give|add) ~ (?:<how> )?more contrast(?: <how>)?","(?:increase|raise|boost|turn up) the contrast(?: (?:of|in|on) ~)?(?: <how>)?","add (?:<how> )?(?:more |some )?contrast to ~","make ~ (?:<how> )?(?:more contrasty|punchier)"]),
        (CreativeKind.LessContrast,["give ~ (?:<how> )?less contrast(?: <how>)?","(?:decrease|lower|reduce|turn down) the contrast(?: (?:of|in|on) ~)?(?: <how>)?"]),
        (CreativeKind.BlackAndWhite,["(?:make|turn|convert|change) ~ (?:to |into |in )?(?:black and white|gr[ae]y ?scale|b and w|monochrome)","(?:remove|take out) the colou?rs? from ~"]),
        (CreativeKind.Blur,["(?:blur|soften) ~(?: out)?(?: <how>)?","make ~ (?:<how> )?(?:blurry|blurrier|blurred|softer)(?: <how>)?"]),
        (CreativeKind.Sharpen,["sharpen ~(?: up)?(?: <how>)?","make ~ (?:<how> )?(?:sharper|crisper)(?: <how>)?"]),
        (CreativeKind.SvgTextToPaths,["(?:turn|convert|change|make) (?:the |all |all the )?(?:text|letters|words|fonts?) (?:in ~ )?(?:in ?to|to) (?:paths|outlines|shapes|curves)(?: in ~)?"]),
        (CreativeKind.SvgToPdf,["(?:save|export|convert|turn|change|make) (?<named>(?:the|this|that|my) (?:svg|drawing|vector|inkscape|logo)(?: (?:file|drawing|image|picture|logo))?) (?:as|to|into|in) (?:a |an )?pdf(?: file)?"]),
        (CreativeKind.SaveAs,["(?:save|export|convert|turn|change|make) ~ (?:as|to|into|in) (?:a |an )?(?<f>png|jpe?g|webp|web p)(?: (?:file|picture|image|format))?(?: (?:at |that is |with a width of )?<wide>)?"]),
    ];
    static readonly (CreativeKind Kind,Regex Say)[] Reads=Jobs.SelectMany(j=>j.Says.Select(s=>(j.Kind,new Regex(
        Lead+s.Replace("~",Object).Replace("<wide>",Wide).Replace("<how>",$"(?:(?<little>{Little})|(?<much>{Much})|{Percent})")+Tail,RegexOptions.CultureInvariant)))).ToArray();

    // The words of a title are kept as they were said, so this looks at the request itself.
    const string Where="(?:at|on|to|in|across|along) the (?:very )?(?<at>top|bottom)";
    const string Picture=@"(?:the|this|that|my) (?:(?:selected|chosen|open|current) )?(?:picture|photo|photograph|image|pic|screenshot|painting|artwork)(?: file)?";
    const string What="(?:add|put|write|place) (?:a |the |some )?(?:title|text|caption|headline|heading|words?)",Saying="(?:that says|that reads|saying|reading|with the words|called|:)?,? ?";
    static readonly Regex[] Titles=new[]{
        $@"{What} {Saying}(?<t>.+?) {Where} of {Picture}",
        $@"{What} {Saying}(?<t>.+?) {Where} (?:in|on) {Picture}",
        $@"{What} {Saying}(?<t>.+?) (?:to|on|in|onto) {Picture}(?: {Where})?",
        $@"{What} {Where} of {Picture},? {Saying}(?<t>.+?)",
        $@"{What} (?:to|on|in|onto) {Picture}(?: {Where})?,? {Saying}(?<t>.+?)",
    }.Select(p=>new Regex(@"^\s*(?:(?:hey|ok|okay|so|um+|uh+|please|just|now|can you|could you|would you|will you|i want to|i want you to|i need you to|i'd like to|orbit|godview),? )*"+p+@"(?:,? (?:please|for me|thanks|thank you))*\s*[.!?]?\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).ToArray();

    internal static CreativeRequest? Read(string request)
    {
        if(string.IsNullOrWhiteSpace(request) || request.Length>300)return null;
        if(Title(request) is {} title)return title;
        string q=request.ToLowerInvariant().Replace("’","'").Replace("'","");
        q=Regex.Replace(q,@"(?<=\d)[,.](?=\d{3}\b)","");
        // Half a percent or 1.5 is not a size that any job takes.
        if(Regex.IsMatch(q,@"\d\.\d"))return null;
        q=Regex.Replace(Regex.Replace(q,@"[^\p{L}\p{N}%]+"," ").Trim()," +"," ");
        foreach(var (kind,say) in Reads){
            var m=say.Match(q);
            if(!m.Success)continue;
            double amount=kind is CreativeKind.Brighter or CreativeKind.Darker or CreativeKind.MoreContrast or CreativeKind.LessContrast or CreativeKind.Blur or CreativeKind.Sharpen
                ?m.Groups["n"].Success?int.Parse(m.Groups["n"].Value,CultureInfo.InvariantCulture):m.Groups["little"].Success?15:m.Groups["much"].Success?65:0
                :m.Groups["w"].Success?int.Parse(m.Groups["w"].Value,CultureInfo.InvariantCulture):0;
            if(m.Groups["n"].Success && amount is <1 or >100 || m.Groups["w"].Success && amount is <16 or >10000)return null;
            string format=m.Groups["f"].Success?m.Groups["f"].Value switch{"png"=>"png","jpg" or "jpeg"=>"jpg",_=>"webp"}:"";
            return new(kind,amount,Format:format,Named:m.Groups["named"].Success);
        }
        return null;
    }

    static CreativeRequest? Title(string request)
    {
        foreach(var say in Titles){
            var m=say.Match(request.Replace('’','\''));
            if(!m.Success)continue;
            string t=m.Groups["t"].Value.Trim();
            var quoted=Regex.Match(t,"^[\"“”'‘]([^\"“”]+)[\"“”'’]$");
            if(quoted.Success)t=quoted.Groups[1].Value.Trim();
            // Without quotation marks nobody can tell where the title ends and a second job begins.
            else if(Regex.IsMatch(t,@"(?i)[""“”]|\b(?:and|then),? (?:then )?(?:save|send|crop|make|resize|rotate|turn|flip|blur|sharpen|export|post|share|print|delete|open|put|add|remove|convert)\b|^(?:to|on|in|at|here|there|it|this|that)$"))return null;
            if(t.Length is 0 or >120 || t.Any(char.IsControl) || !t.Any(char.IsLetterOrDigit))return null;
            return new(m.Groups["at"].Value.Equals("bottom",StringComparison.OrdinalIgnoreCase)?CreativeKind.TitleBottom:CreativeKind.TitleTop,Text:t,Named:true);
        }
        return null;
    }
}
