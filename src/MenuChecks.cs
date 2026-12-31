using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What an entry would act on: the item that was right-clicked, the row of the three dots, or what is selected.</summary>
/// <param name="Name">Its name for the question. Empty when the window doesn't say.</param>
/// <param name="Mark">Tells it apart from every other item, so a yes counts for this one only.</param>
internal sealed record MenuThing(string Name,string Mark,System.Drawing.Point? At=null,int Count=1)
{
    /// <summary>Tells whether the person clicked or typed elsewhere since the question.</summary>
    internal Func<bool>? Touched{get;init;}
}

/// <summary>What is decided about an entry before it is chosen. Pure code: names in, an answer out.</summary>
internal static class MenuCheck
{
    /// <summary>The question names the thing, because "Choose Delete?" can be answered with another file in mind.</summary>
    internal static string Question(string entry,MenuThing thing,string where="",bool lasts=true)=>
        $"Choose “{entry}”{where}"+(thing.Mark.StartsWith(Window,StringComparison.Ordinal)?"?":thing.Count>1?$" for {thing.Count} selected items"+(thing.Name==""?"":$", “{thing.Name}” among them")+"?":thing.Name==""?(lasts?"? I can’t see what it is for.":"?"):$" for “{thing.Name}”?");
    /// <summary>These are about the whole document or window, whatever is selected in it.</summary>
    internal const string Window="window ";
    internal static bool Whole(string label,string selected="")=>MenuRequest.Label(label) is var name && !Regex.IsMatch(name,@"\b(?:selection|selected|pictures?|items?)\b") &&
        // These are about the selected thing when there is one.
        !(selected!="" && Regex.IsMatch(name,"^(?:share|publish.*|make (?:it )?public)$")) && Regex.IsMatch(name,"^(?:save(?: (?:as|all|a copy|a copy as|copy as))?|(?:quick )?print(?: .+)?|export(?: .+)?|share|publish(?: .+)?|close(?: (?:all|window|tab|file|document))?|exit|quit|(?:sign|log) ?out|go live|make (?:it )?public)$");
    /// <summary>A yes was given for one thing. When it can't be told that this is the same one, nothing is chosen.</summary>
    internal static bool Same(MenuThing? asked,MenuThing now)=>asked!=null && asked.Touched?.Invoke()!=true && asked.Mark==now.Mark && asked.Count==now.Count;

    /// <summary>What a menu button says it belongs to: "city walk" for "Options for City walk" and for "City walk menu".</summary>
    internal static string Owner(string button)
    {
        string n=MenuRequest.Label(button);
        var of=Regex.Match(n,@"^(?:more |open |show )?(?:options|actions|action menu|menu)(?: menu)? (?:for|of) (?<n>.+)$");
        if(of.Success)return of.Groups["n"].Value;
        var its=Regex.Match(n,@"^(?<n>.+?) (?:more )?(?:options|actions|menu)$");
        return its.Success && its.Groups["n"].Value is not ("more" or "open" or "show" or "action" or "main" or "app" or "application" or "overflow" or "kebab")?its.Groups["n"].Value:"";
    }
    /// <summary>The names that are meant by the said one: those that are exactly it, and only without any those that begin with it.</summary>
    internal static int[] Named(string said,IReadOnlyList<string> names,out bool longer)
    {
        said=MenuRequest.Label(said);longer=false;
        var all=names.Select(MenuRequest.Label).ToArray();
        var exact=Enumerable.Range(0,all.Length).Where(i=>all[i]==said).ToArray();
        if(exact.Length>0 || said.Length==0)return exact;
        longer=true;
        return Enumerable.Range(0,all.Length).Where(i=>all[i].StartsWith(said+" ",StringComparison.Ordinal)).ToArray();
    }
    /// <summary>"Mute" silences a person in a chat, but only the sound in a player's own sound menu.</summary>
    internal static bool Sound(string label,string menu)=>Regex.IsMatch(MenuRequest.Label(label),"^(?:un)?mute$") && Regex.IsMatch(MenuRequest.Label(menu),"^(?:audio|sound|playback|volume|video|media)$");
    /// <summary>Entries that last or that others see, and that the shared list of button names leaves alone on purpose.</summary>
    internal static bool Lasting(string label)
    {
        string name=MenuRequest.Label(label);bool dots=Regex.IsMatch(label.Split('\t')[0],@"(?:\u2026|\.{2,})\s*$");
        // An erased disk and a drawn-up document both say "Format".
        return Regex.IsMatch(name,@"^(?:make (?:it )?public|go live|deactivate|end (?:process|task|process tree)|cash out|archive|leave)(?: .+)?$") || dots && Regex.IsMatch(name,"^(?:re)?format$") ||
            // With dots a window follows first. Without them some programs print at once.
            !dots && Regex.IsMatch(name,"^(?:quick )?print(?! (?:preview|setup|layout|area|range|titles|settings|options))(?: .+)?$");
    }
}
