using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// What people call a button without knowing its name: "the gear", "the three dots", "turn subtitles on", "simpler reading".
/// It chooses among the controls that are really in the window, and only when exactly one of them fits. Otherwise the local
/// model chooses. It presses nothing and permits nothing: every pick goes through the shared rules for risky names.
/// </summary>
internal static class SaidControl
{
    sealed record Row(HashSet<string> Names,bool Asks);
    static readonly Lazy<Dictionary<string,List<Row>>> table=new(Load);
    // How somebody asks for a press, and the words around a drawing. "Hide", "close" and "off" stay: they turn the meaning round.
    static readonly Regex Start=new(@"^(?:(?:ok|okay|hey|please|just|now|can you|could you|would you|will you|i want to|i want you to|i would like to|i d like to|let s|go ahead and)\s+)+",RegexOptions.CultureInvariant);
    static readonly Regex Verb=new(@"^(?:(?:click|press|tap|hit|push|select|choose|pick|open|use)(?: on)?)\s+",RegexOptions.CultureInvariant);
    static readonly Regex End=new(@"(?:\s+(?:please|now|for me|button|icon|symbol|sign|logo|picture|thing))+$",RegexOptions.CultureInvariant);
    static readonly Regex Small=new(@"\b(?:the|a|an|my|this|that|little|small|tiny|it)\b",RegexOptions.CultureInvariant);
    /// <summary>The telling words of a request, or of an entry of the table. Both are read the same way.</summary>
    internal static string Key(string text)
    {
        string q=Desktop.Words(text);
        for(string before="";before!=q;){before=q;q=End.Replace(Verb.Replace(Start.Replace(q,""),""),"");}
        string bare=Regex.Replace(Small.Replace(q," "),@"\s+"," ").Trim();
        return bare.Length>1?bare:"";
    }
    static Dictionary<string,List<Row>> Load()
    {
        var all=new Dictionary<string,List<Row>>(StringComparer.Ordinal);
        using var stream=typeof(SaidControl).Assembly.GetManifestResourceStream("control-words.tsv");
        if(stream==null)return all;
        using var reader=new StreamReader(stream);
        while(reader.ReadLine() is {} line){
            var parts=line.TrimEnd().Split('\t');
            if(parts.Length<2 || line.StartsWith('#'))continue;
            var row=new Row([..parts[0].Split('|').Select(Name)],parts.Length>2 && parts[2]=="ask");
            foreach(string key in parts[1].Split('|').Select(Key).Where(k=>k!="").Distinct()){
                if(!all.TryGetValue(key,out var rows))all[key]=rows=[];
                rows.Add(row);
            }
        }
        return all;
    }
    // "Settings (Alt+S)", "Notifications (3)", "Subtitles/closed captions (c)": the name without its key and its count.
    static readonly Regex Shortcut=new(@" (?:keyboard shortcut (?:\w+ ?)+|(?:(?:ctrl|control|alt|shift|windows) )+(?:[a-z0-9]|f\d\d?|plus|minus|left|right|up|down|enter|space|esc))$",RegexOptions.CultureInvariant);
    static string Name(string label)=>Shortcut.Replace(Desktop.Words(Regex.Replace(label,@"\s*\([^()]{1,24}\)\s*$","")),"");
    static IEnumerable<string> Names(string label)
    {
        yield return Name(label);
        if(label.Contains('/'))foreach(string part in label.Split('/'))yield return Name(part);
    }
    static bool Fits(Row row,string label)=>Names(label).Any(row.Names.Contains);
    // "Show me the sent messages" is "sent messages", unless showing is the point: "show captions".
    static List<Row>? Rows(string goal)=>Key(goal) is var key && table.Value.TryGetValue(key,out var rows) ||
        Regex.Match(key,@"^(?:show(?: me)?|see|go to|take me to|bring up) (.+)$") is {Success:true} m && table.Value.TryGetValue(m.Groups[1].Value,out rows)?rows:null;
    /// <summary>The one control with a name that these words stand for, or null. Sure is false where a press always asks first.</summary>
    internal static PickControl.Thing? Find(string goal,IReadOnlyList<PickControl.Thing> things,out bool sure)
    {
        sure=false;
        if(HereFirst.Part(goal) is {} part){
            var named=things.Where(t=>HereFirst.Exactly(part,t.Kind,t.Name)).ToArray();
            if(named.Length==0 || named.Select(t=>Name(t.Name)).Distinct().Count()>1)return null;
            sure=Plain(named[0].Name);
            return named[0];
        }
        if(Rows(goal) is not {} rows)return null;
        var fits=things.Where(t=>t.Kind is "Button" or "SplitButton" or "MenuItem" or "TabItem" or "Hyperlink" or "CheckBox" or "RadioButton" or "ComboBox" && rows.Any(r=>Fits(r,t.Name))).ToArray();
        // "The three lines" beside both "Menu" and "List": not for a table to decide.
        if(fits.Length==0 || fits.Select(t=>Name(t.Name)).Distinct().Count()>1)return null;
        sure=!rows.Any(r=>r.Asks && Fits(r,fits[0].Name));
        return fits[0];
    }
    // A step through pages and a zoom can be put back. Every other button named as a tool goes the ordinary way, with its question.
    static bool Plain(string label)=>Regex.IsMatch(Name(label),"^(?:(?:go to )?(?:next|previous|prev)(?: page)?|zoom (?:in|out))$",RegexOptions.CultureInvariant);
    /// <summary>These words ask for just what this control does, and it can be put back: "make it bold" for "Bold".</summary>
    internal static bool Says(string goal,string label)=>HereFirst.Part(goal) is {} part?HereFirst.Exactly(part,"Button",label) && Plain(label):Rows(goal) is {} rows &&
        rows.Where(r=>Fits(r,label)).ToArray() is {Length:>0} fits && !fits.Any(r=>r.Asks);
}
