using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Find me an old radio" is about the page, so Minimize and Reload are no answer to it. The model still picks them when
/// nothing on the page fits. So it doesn't see the buttons of the window and the browser unless the request is about them.
/// </summary>
internal static class WindowButtons
{
    // Names that only title buttons have. Close isn't one of them: a dialog has it too. Restore can also bring back a file.
    static readonly Regex Title=new(@"^(?:minimi[sz]e|maximi[sz]e|restore down)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex About=new(@"\b(?:windows?|tabs?|browsers?|chrome|edge|firefox|brave|opera|vivaldi|minimi[sz]e|maximi[sz]e|restore|shrink|smaller|bigger|larger|full ?screen|reload|refresh|back|forwards?|previous|go home|home ?page|bookmarks?|favou?rites?|downloads?|history|extensions?|add ?ons?|profile|address|url|toolbar|side ?bar|side panel|split|incognito|private|settings?|options|menu|zoom|read aloud|translate|install|passwords?|close|exit|quit|hide|fenster|ventana|fenêtre|finestra)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Frame(string name)=>Title.IsMatch(name.Trim()) || name.Trim().Equals("Restore",StringComparison.OrdinalIgnoreCase);
    static readonly Regex Window=new(@"\b(?:windows?|minimi[sz]e\w*|maximi[sz]e\w*|restore|title ?bar|full ?screen)\b|\b(?:shrink|enlarge|smaller|bigger|larger)(?: (?:icon|button|symbol|sign))?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex Closing=new(@"\b(?:clos(?:e|es|ing)|x|cross|exit|quit|dismiss|shut|done|windows?)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>Something was asked for by its name or its look, and this is a button of the window that those words don't mean.
    /// "The zoom in icon" is not Maximize, though the model says so every time when nothing else in the list fits.</summary>
    internal static bool NotMeant(string named,string button,bool own)=>
        Title.IsMatch(button.Trim()) || own && Frame(button)?!Window.IsMatch(named):button.Trim().Equals("Close",StringComparison.OrdinalIgnoreCase) && !Closing.IsMatch(named);
    /// <summary>The list for the planner without those buttons. The numbers of the others stay as they are.</summary>
    internal static string LeftOut(string tree,IReadOnlyList<SeenControl> items,string goal)
    {
        if(About.IsMatch(goal))return tree;
        var ids=items.Where(i=>i.Kind is "Button" or "SplitButton" or "MenuItem" && (i.WindowOwn || Title.IsMatch(i.Name.Trim())) && Desktop.Unrelated(goal,i.Name)).Select(i=>i.Id+" "+i.Kind+" ").ToHashSet();
        if(ids.Count==0)return tree;
        return string.Join('\n',tree.Split('\n').Where(l=>!(Regex.Match(l,@"^\d+ [A-Z]\w+ ") is {Success:true} m && ids.Contains(m.Value))));
    }
}
