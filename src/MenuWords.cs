using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// What people say for a command that programs call something else: "make this all caps" is "UPPERCASE" and "save everything" is "Save All".
/// Names are whole names of menu entries. Buttons are only for programs that show them at once. Keys come from each program's own source or help.
/// Nothing here deletes, sends or goes live.
/// </summary>
internal sealed record MenuWords(string Key,string Says,string[] Names,string[] Buttons,string Pattern,bool Window=false)
{
    const string Selected="(?:it|this|that|(?:the|this|that|my|the selected) (?:text|words?|line|sentence|paragraph|title|selection))";
    const string Shown="(?:it|this|that|(?:the|this|that|my) (?:picture|image|photo|drawing|canvas))";
    internal static readonly MenuWords[] All=[
        new("save all","Save All",["save all"],[],"save (?:everything|all)(?: (?:of )?(?:my |the |these )?(?:open )?(?:files|tabs|documents))?"),
        new("uppercase","uppercase",["uppercase","upper case"],[],$"(?:make|put|turn|change) {Selected} (?:in ?to |to |in )?(?:all )?(?:caps|capitals|capital letters|upper ?case)|capitali[sz]e all of {Selected}"),
        new("lowercase","lowercase",["lowercase","lower case"],[],$"(?:make|put|turn|change) {Selected} (?:in ?to |to |in )?(?:all )?(?:small letters|lower ?case)"),
        new("next tab","the next tab",["next tab"],[],"(?:go|switch|change|move) to the (?:next|other) (?:tab|file)"),
        new("previous tab","the previous tab",["previous tab"],[],"(?:go|switch|change|move) (?:back )?to the (?:previous|last) (?:tab|file)"),
        new("test archive","the test",["test archive"],["test"],"test (?:this|the|that) (?:archive|zip|zip file|file)"),
        new("heading","a heading",["heading 1"],[],$"(?:make|turn|change) {Selected} (?:in ?to )?(?:a |the )?(?:big )?(?:heading|headline|header)"),
        new("bullets","a bullet list",["unordered list"],[],"(?:add|insert|start|make|create|give me|put in) (?:a |some )?(?:bullet(?:ed)?(?: point)?s?(?: list)?|list with bullets)"),
        new("size","the size",["scale image","resize image","resize"],["resize"],"(?:make|get) (?:the|this|that|my) (?:picture|image|photo|drawing|canvas) (?:smaller|bigger|larger)|"+$"(?:shrink|enlarge|resize|scale) {Shown}(?: (?:down|up))?(?: (?:to|by) (?:half(?: (?:the|its) size)?|\\d+ ?(?:percent|%)?))?",true),
        new("new layer","a new layer",["new layer"],[],"(?:make|add|create|give me|start) (?:a |another )?(?:new )?layer",true),
        new("brightness","the brightness",["brightness-contrast","brightness"],[],$"(?:make|get) {Shown} (?:brighter|lighter|darker)|(?:brighten|lighten|darken) {Shown}(?: up)?|(?:change|fix|adjust) the (?:brightness|contrast)",true),
        new("skip ahead","ahead",[],[],"(?:(?:skip|jump) (?:ahead|forwards?)|fast ?forward)(?: (?:ten|10|a few|some) seconds?)?"),
        new("skip back","back",[],[],"(?:skip|jump) back(?:wards?)?(?: (?:ten|10|a few|some) seconds?)?|rewind(?: (?:it|this|that))?(?: (?:ten|10|a few|some) seconds?)?"),
    ];
    internal static MenuWords? Of(string key)=>All.FirstOrDefault(m=>m.Key==key);
    /// <summary>The key of the only one that fits the whole request, or null.</summary>
    internal static string? Read(string words)=>All.FirstOrDefault(m=>Regex.IsMatch(words,"^(?:"+m.Pattern+")$",RegexOptions.CultureInvariant))?.Key;

    internal static string? Keys(string process,string office,string key)=>(process,key) switch{
        ("soffice.bin","heading") when office=="Writer"=>"Ctrl+1",("winword","heading")=>"Ctrl+Alt+1",
        ("soffice.bin","bullets") when office=="Writer"=>"Shift+F12",("winword","bullets")=>"Ctrl+Shift+L",
        _=>null};
    /// <summary>GIMP's letters, from its own menu files. R is shared in Colors, and the first of the two is Brightness-Contrast.</summary>
    internal static MenuWalk? Gimp(string key)=>key switch{
        "size"=>new("IS","Image","Scale Image"),"new layer"=>new("LN","Layer","New Layer"),"brightness"=>new("CR\r","Colors","Brightness-Contrast"),_=>null};
    internal static MenuWalk[] Vlc(string key)=>key switch{
        "skip ahead"=>[new("L","Playback","jump forward")],"skip back"=>[new("L","Playback","jump backward")],_=>[]};
    /// <summary>In words that claim no more than was seen.</summary>
    internal static string Said(string key,string app,bool opened)=>key switch{
        _ when Of(key) is {Window:true} m=>opened?$"The window for {m.Says} is open in {app}. Choose there.":$"I asked {app} for {m.Says}, but saw no window.",
        "uppercase" or "lowercase"=>$"I chose {key} for the selected text in {app}.",
        "save all"=>opened?$"{app} asks where to save. Choose there.":$"I chose Save All in {app}.",
        _=>$"I chose {Of(key)?.Says??key} in {app}."};
}
