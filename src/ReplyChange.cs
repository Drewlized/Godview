using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// "Make it bigger", "change the style", "make it red", "move it there". Only
// decides what was asked. Words like "it" and "the text" can also mean the
// document in front, so they count only while an answer is up or just was. "It"
// alone means the app after Godview did something there: "open Notepad", "move it".
internal static class ReplyChange{
    internal enum Kind{Bigger,Smaller,NormalSize,Style,Color,AskColor,NormalColor,Move,Faster,Slower,NormalSpeed,Clear}
    // Value: a style, a color or a place. Place: "there", a corner such as
    // "top left", or the words for a display.
    internal sealed record Change(Kind Kind,string Value="");
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // Names that can only mean the floating answer.
    const string Sure=@"(?:(?:your|the|that|this|my) )?(?:floating )(?:text|words|answers?|repl(?:y|ies))|your (?:text|words|answers?|repl(?:y|ies)|writing|font|letters)";
    const string Maybe=@"it|that|this|them|(?:the|that|this) (?:text|words?|answers?|repl(?:y|ies)|font(?: size)?|fonts|letters|writing|note|bubble)";
    static readonly string It=$"(?:(?<sure>{Sure})|(?<maybe>{Maybe}))";
    static readonly string Colors=string.Join("|",ReplyStyle.Colors.Select(c=>c.Name))+"|grey";
    const string Corner=@"(?:(?:upper|top|bottom|lower)(?:[- ](?:left|right|center|middle))?|(?:left|right)|(?:center|centre|middle))";

    // faded: the answer has gone and another app is in front. Then only "it" and "the
    // answer" mean the answer. "The text" and a bare "bigger" are about the app.
    // about: the last request already changed the answer, so "close it" is about the answer too.
    internal static Change? Read(string request,bool showing,bool acted=false,bool faded=false,bool about=false){
        string q=Regex.Replace(request.Trim().Replace('\u2019','\''),@"\s+"," ").TrimEnd('.','?','!',' ');
        q=Regex.Replace(q,@"^(?:(?:hey|ok|okay|oh|yeah|yes|and|now|please|so|just|no)[, ]+|(?:can|could|would|will) you (?:please |also |just )?|(?:god ?view|orbit)[, ]+|i want (?:you to )?)+","",Options);
        q=Regex.Replace(q,@",? (?:please|for me|now|again)$","",Options);
        if(q.Length is 0 or >90 || Regex.IsMatch(q,@"\b(?:don't|do not|never|how|why|if)\b",Options))return null;
        bool Ok(Match m)=>m.Success && (m.Groups["sure"].Success || showing && (!acted || Regex.IsMatch(m.Groups["maybe"].Value,"(?:answers?|repl(?:y|ies)|note|bubble)$",Options)) && (!faded || Regex.IsMatch(m.Groups["maybe"].Value,"^(?:it|.*(?:answers?|repl(?:y|ies)))$",Options)));
        // Right after a step in a program, "bigger" and "the text" are about the program.
        bool bare=showing && !acted && !faded;
        Match On(string pattern)=>Regex.Match(q,"^(?:"+pattern+")$",Options);
        string more="(?:(?:a (?:little|bit|lot)|a little bit|much|even|way) )?(?:more )?";
        if(Ok(On($"make {It} {more}(?:bigger|larger|big|large|huge)|(?:increase|enlarge|expand|grow) (?:the size of )?{It}")) || bare && On($"{more}(?:bigger|larger)(?: text| font| letters)?").Success)return new(Kind.Bigger);
        if(Ok(On($"make {It} {more}(?:smaller|tinier|small|tiny)|(?:decrease|shrink|reduce) (?:the size of )?{It}")) || bare && On($"{more}smaller(?: text| font| letters)?").Success)return new(Kind.Smaller);
        if(Ok(On($"(?:make|set|put|change) {It} (?:back )?(?:to )?(?:the )?(?:normal|regular|default|usual) size")) || bare && On("(?:back to )?(?:the )?normal size").Success)return new(Kind.NormalSize);
        var style=On($"(?:use|switch to|change to|go to|try|set)(?: the)?(?: floating)? (?<style>trail|ink)(?: style| look)?|(?:the )?(?<style>trail|ink) style|(?:make|change|switch|set|turn) {It} (?:to |in ?to )?(?:the )?(?<style>trail|ink)(?: style)?|(?:change|switch|set) the (?:floating |answer |reply |text )?style to (?<style>trail|ink)");
        // "Use ink" alone can be a tool in a drawing app.
        bool named=(showing && !faded) || Regex.IsMatch(q,@"\b(?:style|look|floating)\b",Options);
        if(style.Success && (style.Groups["maybe"].Success?Ok(style):named))return new(Kind.Style,char.ToUpperInvariant(style.Groups["style"].Value[0])+style.Groups["style"].Value[1..].ToLowerInvariant());
        if(Ok(On($"(?:change|switch) the style(?: of {It})?|(?:change|switch) {It} style|(?:use |try )?(?:another|a different|the other) style")) || On("(?:change|switch) the (?:floating|answer|reply)(?: text)? style").Success ||
           bare && On("(?:change|switch) the style|(?:use |try )?(?:another|a different|the other) style").Success)return new(Kind.Style);
        var color=On($"(?:make|turn|color|colour|paint) {It} (?:to |in ?to )?(?:the color )?(?<color>{Colors})|(?:change|set|make) the (?:colors?|colours?) (?:of {It} )?(?:to )?(?<color>{Colors})|(?:change|set) {It} (?:color|colour)? ?to (?<color>{Colors})|(?:write|answer|use) (?:in |the color )?(?<color>{Colors})(?: (?:text|letters|words))?");
        if(Ok(color))return new(Kind.Color,color.Groups["color"].Value.ToLowerInvariant().Replace("grey","gray"));
        if(Ok(On($"(?:make|set|put|change) {It} (?:back )?(?:to )?(?:the )?(?:normal|regular|default|usual) (?:color|colour)")) || bare && On("(?:back to )?(?:the )?normal (?:color|colour)s?").Success)return new(Kind.NormalColor);
        if(Ok(On($"(?:change|switch) the (?:colors?|colours?) of {It}|(?:change|switch) {It} (?:colors?|colours?)|(?:make|turn) {It} (?:another|a different) (?:color|colour)")) || bare && On("(?:change|switch) the (?:text |font )?(?:colors?|colours?)|(?:another|a different) (?:color|colour)").Success)return new(Kind.AskColor);
        var move=On($"(?:move|put|bring|place|drag|slide|send|show|take) {It} (?:over )?(?<there>(?:right |over )*(?:there|here|where (?:i'm|i am) pointing|(?:next to|by|at) (?:my |the )?(?:mouse|cursor|pointer)))|(?:move|put|bring|place|drag|slide|send|take) {It} (?:over |back )?(?:to|in|at|on|into)? ?(?:the )?(?<corner>{Corner})(?:[- ]hand)?(?: (?:corner|side|edge|of (?:the|my) screen))*|(?:move|put|bring|place|drag|slide|send|show|take) {It} (?:over |back )?(?:to|on|onto) (?<display>.+)");
        if(Ok(move)){
            if(move.Groups["there"].Success)return new(Kind.Move,"there");
            if(move.Groups["corner"].Success)return new(Kind.Move,move.Groups["corner"].Value.ToLowerInvariant().Replace('-',' '));
            // "Drag this over to screen two" means the window. An answer goes away by itself.
            if(Regex.IsMatch(move.Groups["maybe"].Value,"^(?:this|that)$",Options))return null;
            if(ReplyDisplay.Display(move.Groups["display"].Value) is {} display)return new(Kind.Move,"display:"+display);
            return null;
        }
        const string Writes=@"(?:write|type|answer) (?:the (?:text|words|answers?) )?";
        if(On($"{Writes}{more}(?:faster|quicker|quickly)").Success || Ok(On($"make (?:(?<sure>{Sure})|the (?:text|writing|words|letters)(?<maybe>)) (?:write |go |appear |move )?{more}(?:faster|quicker)")))return new(Kind.Faster);
        if(On($"{Writes}{more}(?:slower|slowly)").Success || Ok(On($"make (?:(?<sure>{Sure})|the (?:text|writing|words|letters)(?<maybe>)) (?:write |go |appear |move )?{more}(?:slower|more slowly)")))return new(Kind.Slower);
        if(On($"{Writes}at (?:the )?normal speed").Success)return new(Kind.NormalSpeed);
        if(Ok(On($"(?:clear|hide|remove|dismiss|wipe) {It}(?: away)?|(?:take|wipe) {It} (?:away|off)|(?:make|let) {It} (?:go away|disappear)|get rid of {It}")) || On($"close {It}") is {Success:true} close && (close.Groups["sure"].Success || about && Ok(close)))return new(Kind.Clear);
        return null;
    }
    // The next words after "Which color?".
    internal static string? Color(string words){
        var m=Regex.Match(words.Trim().TrimEnd('.','!','?'),$"^(?:(?:make it|to|in|use|maybe|just) )*(?<color>{Colors})(?: please)?$",Options);
        return m.Success?m.Groups["color"].Value.ToLowerInvariant().Replace("grey","gray"):null;
    }
    // 0,0 is the top left corner and 1,1 the bottom right.
    internal static (double X,double Y) Corners(string words)=>(
        words.Contains("left")?0:words.Contains("right")?1:.5,
        words.Contains("top") || words.Contains("upper")?0:words.Contains("bottom") || words.Contains("lower")?1:.5);
}
