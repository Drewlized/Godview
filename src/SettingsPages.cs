using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DrewOrbit;

// What the settings panel shows, without any window code. A row reads and changes the
// same setting as before. This file stores nothing itself.
internal abstract record SettingRow(string Name,string Hint=""){
    // A row for a feature that isn't there stays out of sight.
    internal Func<bool>? Show {get;init;}
    internal bool Visible=>Show?.Invoke()!=false;
    // Other names people say for it, as "a|b". Its own name always works.
    internal string Words {get;init;}="";
}
// Spoken or typed words ask this first. Only: a spoken "yes" isn't enough, it needs the click.
internal sealed record AskFirst(string Question,string Button,bool Only=false);
internal sealed record SwitchRow(string Name,Func<bool> Get,Action<bool> Set,string Hint=""):SettingRow(Name,Hint){
    internal AskFirst? AskOn {get;init;}
}
// A line that opens another page, with what is chosen there now.
internal sealed record PageRow(string Name,Func<string> Now):SettingRow(Name);
// Words to try, with one plain sentence. Needs: what must be on first, or empty.
internal sealed record SayRow(string Name,string Hint,Func<string> Needs):SettingRow(Name,Hint);
internal sealed record PicksRow(LookPicks Picks):SettingRow(Picks.Name);
internal sealed record ChoiceRow(string Name,string[] Options,Func<string> Get,Action<string> Set,string Hint=""):SettingRow(Name,Hint);
// Set runs while the slider moves. Done runs once, after it rests.
internal sealed record SliderRow(string Name,double Least,double Most,double Step,Func<double,string> Say,Func<double> Get,Action<double> Set,Action? Done=null):SettingRow(Name);
internal sealed record ListItem(string Id,string Name){public override string ToString()=>Name;}
internal sealed record ListRow(string Name,Func<Task<ListItem[]>> Items,Func<string> Get,Action<string> Set,string Hint=""):SettingRow(Name,Hint);
// Leaves: the button opens another window, so the panel closes first.
internal sealed record ButtonRow(string Name,Func<string> Button,Action Run,string Hint="",bool Leaves=false):SettingRow(Name,Hint);
// Set gets the keys that were pressed. Missed runs when Windows gave them to another program.
internal sealed record KeysRow(string Name,Func<string> Get,Action<OpenShortcut> Set,Action Missed,string Hint=""):SettingRow(Name,Hint);
internal sealed record WordsRow(string Name,string Example,int Longest,Func<string> Get,Action<string> Set,Action Done,string Hint=""):SettingRow(Name,Hint);
internal sealed record GlideRow(Func<double> Seconds):SettingRow("Preview");

// Under: the page that leads here. Empty for a page on the front.
internal sealed record SettingsPage(string Name,Func<string> Now,SettingRow[] Rows,string Under=""){
    internal IEnumerable<SettingRow> Shown=>Rows.Where(r=>r.Visible);
}

// List: one list of page names, each with what is set now. Side: the names stay on the left.
internal enum SettingsLayout{List,Side}

internal sealed record Setting<T>(Func<T> Get,Action<T> Set);
// Settings of features that are still on their way. Each row appears by itself once its
// feature fills in the line here, when Godview starts.
internal static class ComingSettings{
    internal static Setting<string>? ReplyStyle {get;set;}   // "Trail" or "Ink"
    internal static Setting<double>? ReplySize {get;set;}    // 0.75, 1, 1.3, 1.7 or 2.2
    internal static Setting<double>? WritingSpeed {get;set;} // 0.25 to 2
    internal static Setting<bool>? KeepTimers {get;set;}
    internal static Action? MicrophoneTest {get;set;}
}

internal static class SettingsWords{
    internal static readonly double[] Sizes=[.75,1,1.3,1.7,2.2];
    static readonly string[] sizeNames=["Small","Normal","Big","Bigger","Biggest"];
    internal static int SizeStep(double size)=>Enumerable.Range(0,Sizes.Length).MinBy(i=>Math.Abs(Sizes[i]-size));
    internal static string SizeName(double step)=>sizeNames[Math.Clamp((int)Math.Round(step),0,sizeNames.Length-1)];
    internal static string Times(double value)=>value.ToString("0.0#",System.Globalization.CultureInfo.InvariantCulture)+"×";
    internal static double Snap(double value,SliderRow row)=>Math.Clamp(Math.Round(row.Least+Math.Round((value-row.Least)/row.Step)*row.Step,4),row.Least,row.Most);

    internal sealed record Ask(bool Open,string Page="");
    static readonly (string Page,string Words)[] pages=[
        ("Replies","repl(?:y|ies)|answers?"),("Voice","voices?|speech|sound|audio|microphone|mic"),("Mouse","mouse|pointer|cursor"),
        ("New abilities","new abilities|abilities|new things|new features|new ability|features"),("Orb","orbs?|circle|ball"),("Opening","openings?|opening animation|start animation|intro"),("Menu style","menus?|menu styles?"),
        ("Memory","memory|memory and rules"),("Look","look|looks|appearance|colors?|bar"),("More","more|other")];
    // "Open settings" alone means Windows. Godview's own need "your", "Godview" or "panel".
    internal static Ask? Read(string q,bool open){
        q=Regex.Replace(q.Trim().TrimEnd('.','!','?').ToLowerInvariant().Replace('’','\''),@"\s+"," ");
        q=Regex.Replace(q,@"^(?:(?:hey|hi|okay|ok|please|now)[ ,]+)*(?:god ?view, )?(?:(?:can|could|would|will) you )?(?:please )?| (?:please|for me|now)$","");
        const string thing="(?:settings|options|preferences)";
        if(Regex.IsMatch(q,@"^(?:close|hide|dismiss|exit) (?:(?:the|your|my) )?(?:god ?view(?:'s)? )?(?:"+thing+"(?: panel| menu| window)?|settings page)$"))
            return open || Regex.IsMatch(q,@"\b(?:your|god ?view|panel)\b")?new(false):null;
        if(open && Regex.IsMatch(q,@"^(?:close|hide|dismiss) (?:it|this|that|(?:the|your) (?:panel|menu))$"))return new(false);
        var m=Regex.Match(q,@"^(?:(?:open|show|bring up|pull up|go to|take me to|let me see|i want to see|display)(?: me)?(?: up)? )?(?<own>your |god ?view(?:'s)? |my god ?view |the god ?view |the |my )?(?:(?<page>[a-z ]+?) )?"+thing+@"(?<panel> panel)?(?<of> (?:for|of|in) god ?view)?$");
        if(!m.Success)return null;
        string own=m.Groups["own"].Value,page=m.Groups["page"].Value;
        bool ours=own.StartsWith("your") || own.Contains("view") || m.Groups["panel"].Success || m.Groups["of"].Success;
        if(page.StartsWith("godview") || page.StartsWith("god view")){ours=true;page=page[(page.StartsWith("godview")?7:8)..].Trim();}
        if(!ours)return null;
        if(page=="")return new(true);
        // "Your phone settings" is not a page here.
        return pages.FirstOrDefault(p=>Regex.IsMatch(page,"^(?:"+p.Words+")$")).Page is string found?new(true,found):null;
    }
}
