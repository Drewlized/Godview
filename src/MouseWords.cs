using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Double-click report", "right-click this", "drag photo to Trip". Pure code.
/// It only reads the person's own words. What the names mean is decided against the window.
/// </summary>
internal sealed record MouseWords(string Act,string Name,string Rest)
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    /// <summary>"This", so the item under the person's own pointer.</summary>
    internal bool Pointed=>Name=="";
    /// <summary>The gesture is the whole request. Otherwise more steps follow it.</summary>
    internal bool Whole=>Rest=="";
    /// <summary>Every way to read "drag A to B". Names can contain "to" or "in" themselves.</summary>
    internal (string From,string To)[] Drops {get;private init;}=[];

    /// <param name="cmd">The words after Actions.CommandText. Never model output or screen text.</param>
    internal static MouseWords? Read(string cmd)
    {
        if(cmd.Length>240 || cmd.IndexOfAny(['\n','\r'])>=0)return null;
        string q=Regex.Replace(cmd.Trim().TrimEnd('.','?','!'),@"\s+"," ");
        if(Regex.IsMatch(q,@"\b(?:don['’]?t|do not|never|without|instead of|except|how (?:do|to|can|would)|what (?:is|does|happens))\b",Options))return null;
        var m=Regex.Match(q,@"^(?:(?<double>double[- ]?(?:click|tap))|(?<right>(?:right|write)[- ]?click)|(?<drag>drag(?: and drop)?|(?<drop>drop)))(?: on)?(?: (?<name>.+))?$",Options);
        if(!m.Success)return null;
        string act=m.Groups["double"].Success?"double":m.Groups["right"].Success?"right":"drag";
        string body=m.Groups["name"].Success?m.Groups["name"].Value:act=="drag"?"":"this",rest="";
        var more=Regex.Match(body,@",? (?:and then|then|and) (?=(?:click|choose|select|pick|press|open|rename|delete|copy|cut|paste|type|double|right|drag|drop|scroll|close|go|tell|show|say)\b)",Options);
        if(more.Success && more.Index>0){rest=body[(more.Index+more.Length)..];body=body[..more.Index];}
        if(act!="drag")return Clean(body) is {} name?new(act,name,rest):null;
        var drops=new List<(string,string)>();
        foreach(Match split in Regex.Matches(body,m.Groups["drop"].Success?@"(?<= )(?:on top of|onto|into)(?= )":@"(?<= )(?:over to|on top of|onto|into|inside|to|in|on)(?= )",Options)){
            string from=body[..split.Index].Trim(),to=body[(split.Index+split.Length)..].Trim();
            if(from.Length>0 && Clean(from) is {} a && Clean(to) is {} b)drops.Add((a,b));
        }
        // Sliders, sound levels and whole windows have their own, better way.
        if(drops.Count==0 || Regex.IsMatch(body,@"\bslider\b|\b(?:monitor|screen|display|laptop)(?: (?:one|two|three|four|\d))?$|^(?:this|that|the) window\b|\b(?:to|on) (?:the |my )?(?:far )?(?:left|right|top|bottom|middle|center|centre|side|corner|(?:top|bottom|left|right) (?:side|corner|half|edge))$|\bto \d+ ?(?:%|percent)?$",Options))return null;
        return new(act,drops[0].Item1,rest){Drops=drops.ToArray()};
    }
    // Null means there is no usable name. Empty means the item at the pointer.
    static string? Clean(string text)
    {
        string name=Regex.Replace(text.Trim(' ',',','"','“','”'),@"^(?:the|my) ","",Options);
        if(Regex.IsMatch(name,@"^(?:it|here|there|(?:this|that)(?: (?:one|file|folder|icon|photo|picture|image|item|song|row))?|where (?:i['’]?m|i am) pointing)$",Options))return "";
        return name.Length is >=1 and <=140?name:null;
    }
    /// <summary>"Trip folder" can be called "Trip" on the screen. The full words come first.</summary>
    internal static string[] Spellings(string name)=>
        new[]{name,Regex.Replace(name,@"^(?:file|folder|photo|picture|image|song|item) (?:called|named) ","",Options),
            Regex.Replace(name,@" (?:folder|file|icon|photo|picture|image|item|row|document|song|playlist|column|list)$","",Options)}.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Whether a longer request names this as the place to put something. Both are already plain words.</summary>
    internal static bool NamesPlace(string goal,string place){
        if(place.Length==0)return false;
        string at=@"(?:the |my )?(?:(?:folder|album|list|playlist|group|column) (?:called |named )?)?"+Regex.Escape(place)+@"(?: |$)";
        // "Put the cat photos in Pictures into Trip" names Trip, not Pictures.
        return Regex.IsMatch(goal,@"\b(?:into|onto) ")?Regex.IsMatch(goal,@"\b(?:into|onto) "+at):
            Regex.IsMatch(goal,@"\bto "+at) || !Regex.IsMatch(goal,@"\bto ") && Regex.IsMatch(goal,@"\b(?:put|place|drop|drag|store|add)\b.*\b(?:in|on|inside) "+at);
    }

    // Files that only show something. Anything that can start a program asks first.
    static readonly HashSet<string> Shows=new(("txt md log csv tsv json xml pdf rtf doc docx xls xlsx ppt pptx odt ods odp epub png jpg jpeg jpe gif bmp webp heic heif avif tif tiff svg ico psd "+
        "mp3 wav flac m4a aac ogg opus wma mp4 m4v mov mkv avi webm wmv srt vtt zip 7z rar ics").Split(' '),StringComparer.OrdinalIgnoreCase);
    internal static string Extension(string label)=>Regex.Match(label.Trim(),@"\.([A-Za-z][A-Za-z0-9]{0,7}|7z)$").Groups[1].Value;
    /// <summary>Whether double-clicking this can only show something. Null when the name doesn't tell.</summary>
    internal static bool? OnlyShows(string label)=>Extension(label) is {Length:>0} ext?Shows.Contains(ext):null;
    /// <summary>
    /// The file behind a name in File Explorer, which hides most endings. "invoice.pdf" can be invoice.pdf.exe.
    /// Null when nothing or more than one thing fits, so the name proves nothing.
    /// </summary>
    internal static string? RealName(string shown,IEnumerable<string> entries){
        string name=shown.Trim();
        var fit=name.Length==0?[]:entries.Where(e=>e.Equals(name,StringComparison.OrdinalIgnoreCase) ||
            e.LastIndexOf('.') is >0 and var dot && e[..dot].Equals(name,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        return fit.Length==1?fit[0]:null;
    }
    /// <summary>"All the photos except beach", "but leave beach". Which one is meant is easily read wrong.</summary>
    internal static bool LeavesOut(string goal)=>Regex.IsMatch(goal,@"\b(?:except\w*|exclud\w*|besides|without|apart from|aside from|other than|rather than|instead of|minus|not|never|leav(?:e|es|ing)|keep|skip|ignore|omit|spare|but|stays?|remains?)\b|\b(?:everything|all|every\w*)\b.*\bsave\b|n['’]t\b|\b(?:dont|wont)\b",Options);
    /// <summary>A name that stands for people, another computer, paper or the internet. Already plain words.</summary>
    internal static bool SendsAway(string place)=>Regex.IsMatch(place,@"\b(?:one ?drive|drop ?box|google drive|my drive|proton drive|\w*cloud|sync(?:thing)?|shared|printer|fax|everyone|drafts?|group|family|team|chat|channel|contacts?|usb|startup|send to)\b",Options);
    /// <summary>More than one item was asked for, so one yes may cover the rest of them.</summary>
    internal static bool Several(string goal)=>Regex.IsMatch(goal,@"\b(?:all|every|each|both|files|photos|pictures|images|songs|items|folders|documents|videos|pdfs|"+
        @"(?:two|three|four|five|six|seven|eight|nine|ten|twelve|\d+) (?:\w+ ){0,2}(?:files|photos|pictures|images|songs|items|folders|documents|videos|pdfs|of them)|(?:the )?(?:first|last|next) (?:two|three|four|five|six|seven|eight|nine|ten|\d+))\b",Options);
}
