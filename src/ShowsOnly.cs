using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Buttons and menu entries of well-known programs that only show, hide or arrange something, so a question before them
/// helps nobody. A fixed list in the program: a skill can't add to it. What saves, sends, starts, changes or removes
/// something is not here, and neither is what a web page draws.
/// </summary>
internal static class ShowsOnly
{
    static readonly Dictionary<string,(string Role,string[] Names)[]> known=new(StringComparer.Ordinal){
        ["obs64"]=[
            ("MenuItem",["Docks","Log Files","Stats","Plugin Manager","Advanced Audio Properties","Remux Recordings","Show Recordings","Open Multiview","View Current Log","Show Log Files","Custom Browser Docks"]),
            ("Button",["Open Scene Filters"])],
        ["explorer"]=[
            ("MenuItem",["Show","Extra large icons","Large icons","Medium icons","Small icons","List","Details","Tiles","Content","Details pane","Preview pane",
                "Navigation pane","Compact view","Item check boxes","File name extensions","Hidden items","Properties"]),
            ("Button",["Add New Tab"])],
        ["chrome"]=[
            ("MenuItem",["More tools","Extensions","Manage extensions","Bookmarks and lists","Show all bookmarks","Show bookmarks in side panel","Performance","Reading mode","Task manager","Customize Chrome"]),
            ("Button",["Chrome"])],
        ["firefox"]=[
            ("Button",["Firefox","Open application menu","More tools","Extensions","Extensions and themes","Customize toolbar","Task manager"])]};
    // The pages of OBS's settings. In its main window a list entry can be a scene, and that may be live.
    static readonly string[] pages=["General","Appearance","Stream","Output","Audio","Video","Hotkeys","Accessibility","Advanced"];

    // A menu entry can carry its shortcut in its name, such as "Task manager Shift+Esc".
    static string Plain(string name)=>Regex.Replace(name.Trim(),@"\s+(?:(?:Ctrl|Alt|Shift)\+)+[A-Za-z0-9]{1,8}$","",RegexOptions.CultureInvariant).TrimEnd('…','.').TrimEnd();
    /// <summary>By name alone. <paramref name="title"/> is null while the window is not known yet.</summary>
    internal static bool Named(string program,string role,string name,string? title){
        name=Plain(name);
        if(program=="obs64" && role=="ListItem")return title is null or "Settings" && pages.Contains(name,StringComparer.Ordinal);
        // The rest of these names is the folder they lead to or read again.
        if(program=="explorer" && role=="Button" && (name=="Up to" || name.StartsWith("Up to \"",StringComparison.Ordinal) || name.StartsWith("Refresh \"",StringComparison.Ordinal)))return true;
        return known.TryGetValue(program,out var list) && list.Any(l=>l.Role==role && l.Names.Contains(name,StringComparer.Ordinal));
    }
}
