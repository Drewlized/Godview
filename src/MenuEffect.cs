using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Whether a menu entry only opens or shows something. Everything else could change something and is one short question.</summary>
internal static class MenuEffect
{
    const RegexOptions Plain=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase|RegexOptions.Compiled;
    // By what the entry says it does. "Open", "Show" and "Go to" begin the name, "Settings" and "Properties" end it.
    static readonly Regex
        Opening=new(@"^(?:open|show|view|display|see|about|help|learn|find|search|inspect|reveal|browse|expand|collapse|zoom|preview|print preview|print setup|page setup|manage|go (?:to|back|forward|up|home|online help)|(?:undo |command )?history|(?:find and )?replace|rename|more|properties|(?:word|line) wrap|always on top|save (?:(?:a copy|image|picture|link|page|video|audio|file|document) )?as|save a copy|name window)\b",Plain),
        Fresh=new(@"^(?:open )?new (?:[\p{L}]+ )?(?:window|tab)$",Plain),
        // Nothing in the document is different after these. The selection and the clipboard are.
        Marking=new(@"^(?:select|deselect|unselect|select (?:all|none|nothing|text|everything|line|word|paragraph|row|column|cell|sheet|page|block)|deselect all|copy|copy (?:as path|path|file path|link|link address|address|url|text|image|image (?:address|link)|video (?:url|address)|(?:page )?location|email address))$",Plain),
        Place=new(@"\b(?:properties|preferences|settings|options|details|information|info|statistics|stats|history|downloads|bookmarks|favorites|extensions|plug ?ins?|plugin manager|shortcuts|tools|console|log|logs|log file|messages|manual|documentation|tutorials?|tips|guide|website|manager|browser|inspector|page source|web ?page|dialog|wizard|word count|function|scripts|character map|special character)$",Plain),
        // Inside these menus an entry is a window, a file, a page or a part of the window that is shown or not.
        Views=new(@"^(?:view|views|show|window|windows|help|history|bookmarks|favorites|zoom|recent|open recent|recent (?:files|documents|folders|images|projects|media)|recently .+|open with|go|go to|navigate|navigation|panels?|panes?|docks?|dockable dialogs|side ?bars?|toolbars?|toolbox|perspective|show symbol|\?)$",Plain),
        Order=new(@"^(?:sort|sort by|group|group by|layout)$",Plain),
        Player=new(@"^(?:playback|speed|audio|sound|video|media|play|player)$",Plain),
        Playing=new(@"^(?:play|pause|stop|next|previous|(?:un)?mute|volume (?:up|down)|(?:increase|decrease|raise|lower) volume|(?:normal )?(?:speed|playback)|normal speed|(?:play )?(?:faster|slower)(?: fine)?|(?:jump|step|skip) (?:forward|back|backward|ahead)|full ?screen|loop|repeat|random|shuffle)$",Plain),
        // Not in the shared list, because as a button they are asked for another reason or not at all.
        Lasts=new(@"\b(?:lock|unlock|hide|quit|reset|clear|remove|delete|update|updates|end|finish|publish|report|flag|pin|unpin|star|mark|protect|bookmark(?! manager)|crop|flip|rotate)\b",Plain);

    /// <summary>The shared list doubts these, because as a button they can act. In a menu a window for the name or the words comes first.</summary>
    internal static bool WindowFirst(string label,string menu)=>Regex.IsMatch(MenuRequest.Label(label),"^(?:save (?:as|a copy|a copy as|copy as|(?:image|picture|link|page|video|audio|file|document) as)|find and replace)$") ||
        MenuRequest.Label(label)=="replace" && MenuRequest.Label(menu) is "edit" or "search";

    /// <summary>A menu whose entries are windows, pages, places or an order, so its name does nothing to them.</summary>
    internal static bool OnlyShows(string menu)=>Views.IsMatch(menu) || Order.IsMatch(menu) || Player.IsMatch(menu) || Regex.IsMatch(menu,"^(?:format|main(?: menu)?)$");
    internal static bool Lasting(string menu)=>Lasts.IsMatch(menu) || Regex.IsMatch(menu,@"^(?:set|erase|empty|assign|apply|convert|send|move|copy|export|save|import|restore|replace)\b");
    /// <summary>The entry could change something, or it can't be told that it doesn't.</summary>
    /// <param name="label">The entry as the program shows it, with its dots.</param>
    /// <param name="menus">The menus it is in, outermost first, as far as they are known.</param>
    internal static bool Changes(string label,IEnumerable<string> menus,string process="")
    {
        string name=MenuRequest.Label(label);
        if(name=="")return true;
        // A window follows first, and there it is still the person's to say yes.
        if(Regex.IsMatch(label.Split('\t')[0],@"(?:\u2026|\.{2,})\s*(?:(?:(?:Ctrl|Alt|Shift|Win)\s*\+.*|F\d{1,2}))?$"))return false;
        string[] inside=[..menus.Select(MenuRequest.Label).Where(m=>m.Length>0)];
        if(Fresh.IsMatch(name) || Marking.IsMatch(name))return false;
        if(inside.Any(Player.IsMatch) && Playing.IsMatch(name))return false;
        if(inside.Any(Order.IsMatch) && process.Equals("explorer",StringComparison.OrdinalIgnoreCase))return false;
        // "Show recordings" and "Settings". But "Reset settings" and "Save settings" do something.
        bool act=Desktop.SaysChange(name) || Desktop.LastingEffect(label) || Lasts.IsMatch(name);
        if(Opening.IsMatch(name))return Desktop.LastingEffect(label) && !WindowFirst(label,inside.FirstOrDefault()??"");
        if(EntryWords.OnlyViews(label) || Place.IsMatch(name))return act;
        return act || !inside.Any(Views.IsMatch);
    }
}
