using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Sort it by new", "switch to the details view", "set the quality to 1080p": the choice stands in a list that has to be opened first. The small
/// model opens the list, and then opens it again or says that it is done. Here the first press is the one control that opens such a list, and the
/// second is the one entry that was not there before and says what was asked for. Pure code: it only names a control. Every check of a press follows.
/// </summary>
internal static class TwoPress
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    /// <summary>About: what the list is for, "sort", "view" or a name such as "quality". Choice: what to take there.</summary>
    internal sealed record Wish(string About,string Choice);
    static readonly Regex sorts=new(@"^(?:sort|order|arrange)\b(?: (?!by\b|from\b|newest\b|oldest\b|alphabetically\b)[\w'’]+){0,4}? (?:(?:by|from) (?:the )?(?<c>\S.*)|(?<c>(?:newest|oldest)(?: first)?|alphabetically))$",Loose);
    static readonly Regex views=new(@"^(?:switch|change|set|go|turn|put)(?: (?:it|this|that|them|the (?:view|folder|window|list|files)))?(?: over| back)? (?:to|into|in) (?:the |a )?(?<c>[\w-]+(?: [\w-]+){0,2}) (?<about>view|layout)$|^(?:switch|change|set) (?:the )?(?<about>view|layout) to (?:the )?(?<c>[\w-]+(?: [\w-]+){0,2})$",Loose);
    static readonly Regex sets=new(@"^(?:set|change|switch) (?:the |my |its )?(?<about>[\w-]+(?: [\w-]+){0,3}?) to (?:the |my )?(?<c>\S+(?: \S+){0,3})$",Loose);
    // What stands on a button that only shows how a list is sorted at the moment.
    static readonly Regex orderNow=new(@"^(?:relevance|most relevant|best match|featured|recommended|custom order|date added|date modified|recently added|recents|newest(?: first)?|oldest(?: first)?|hot|best|top|trending)$",Loose);
    static readonly Regex sorter=new(@"^(?:sort(?:ed)?|order(?:ed)?)(?: by)?\b(?! (?:history|now|again|status|details|number|summary|form|food|online|here)\b)",Loose);
    static readonly string[] opening=["Button","SplitButton","ComboBox","MenuItem"],entries=["MenuItem","ListItem","RadioButton","Button","Hyperlink","TabItem"];

    static string Plain(string text)=>Regex.Replace(text.ToLowerInvariant().Replace('’','\''),@"[^\p{L}\p{N}']+"," ").Trim();
    internal static Wish? Read(string goal)
    {
        string q=Regex.Replace(Actions.CommandText(goal).Trim().TrimEnd('.','!','?',' '),@"(?: (?:please|now|for me|instead))+$","",Loose);
        if(q.Length is <8 or >90 || Regex.IsMatch(q,@"\b(?:and|then|or|not|never|except|without|don['’]?t)\b",Loose) || Intent.IsDiscussion(goal))return null;
        if(sorts.Match(q) is {Success:true} s)return new("sort",Regex.Replace(Plain(s.Groups["c"].Value),"^alphabetically$","name"));
        if((views.Match(q) is {Success:true} v?v:sets.Match(q)) is {Success:true} m)return new(Plain(m.Groups["about"].Value),Plain(m.Groups["c"].Value));
        return null;
    }
    // "New" is asked for in several words, and a page has its own. Only words that mean the same order.
    static readonly string[][] same=[["new","newest","newest first","most recent","latest","recent"],["old","oldest","oldest first"],["name","title","a to z","a z"],["popular","popularity","most popular","best selling","best sellers"],["rating","ratings","highest rated","top rated","avg customer review","average rating","customer review"],["date","newest","newest first"]];
    static int Fits(Wish wish,string name)
    {
        string n=Plain(name),c=wish.Choice;
        if(n=="" || n.Length>70)return 0;
        if(n==c || n==c+" "+wish.About || n=="sort by "+c && wish.About=="sort")return 3;
        if(wish.About=="sort")
            return Desktop.SortChoice("MenuItem",name,"sort by "+c) || same.Any(g=>g.Contains(c) && g.Contains(n))?2:0;
        // "My headphones" is "Headphones (Aria 300)", when no other entry begins like that.
        return c.Length>=3 && n.StartsWith(c+" ",StringComparison.Ordinal)?1:0;
    }
    static bool Opens(Wish wish,string kind,string name)
    {
        if(!opening.Contains(kind) || Desktop.LastingEffect(name))return false;
        string n=Plain(name);
        if(wish.About=="sort")return n.Split(' ').Length<=8 && sorter.IsMatch(n);
        // "Quality", "Quality: Auto", "Change quality", "View options".
        return n==wish.About || n=="change "+wish.About || n==wish.About+" options" || kind=="ComboBox" && n.StartsWith(wish.About+" ",StringComparison.Ordinal) || Regex.IsMatch(name,"^"+Regex.Escape(wish.About)+@"\s*:",Loose);
    }
    /// <summary>The control that opens the list for this wish, as its place in the window, or -1. A list that is open already needs none.</summary>
    internal static int Opener(string goal,IReadOnlyList<(string Kind,string Name)> controls)
    {
        if(Read(goal) is not {} wish)return -1;
        int Only(Func<(string Kind,string Name),bool> fits){var all=Enumerable.Range(0,controls.Count).Where(n=>fits(controls[n])).ToArray();return all.Length==1?all[0]:-1;}
        int at=Only(c=>Opens(wish,c.Kind,c.Name));
        // No button says "Sort". One that shows the order of now is it, when it is the only one: two of them are an open list.
        if(at<0 && wish.About=="sort" && !controls.Any(c=>Opens(wish,c.Kind,c.Name)))at=Only(c=>orderNow.IsMatch(Plain(c.Name)) && opening.Contains(c.Kind));
        return at;
    }
    /// <summary>It is that way already: the button says "Sort by: New".</summary>
    internal static bool Already(string goal,string opener)=>Read(goal) is {} wish && Regex.Match(opener,@"^[^:]+:\s*(?<now>.+)$") is {Success:true} m && Fits(wish,m.Groups["now"].Value)>=2;
    /// <summary>The one entry of the list that just opened, or -1. What stood in the window before the press is no entry of it.</summary>
    internal static int Entry(string goal,IReadOnlyList<(string Kind,string Name)> controls,IReadOnlyCollection<string> before)
    {
        if(Read(goal) is not {} wish)return -1;
        var fits=Enumerable.Range(0,controls.Count).Where(n=>entries.Contains(controls[n].Kind) && !before.Contains(Key(controls[n])) && !Desktop.LastingEffect(controls[n].Name))
            .Select(n=>(n,how:Fits(wish,controls[n].Name))).Where(f=>f.how>0).ToArray();
        if(fits.Length==0)return -1;
        int best=fits.Max(f=>f.how);
        return fits.Where(f=>f.how==best).ToArray() is [var only]?only.n:-1;
    }
    /// <summary>The next press of the two, from what the window shows and what was done. Null leaves the step to the ways that were there before.</summary>
    /// <param name="before">What stood in the window when the list was opened. Empty as long as none was.</param>
    internal static (int At,string Done)? Step(string goal,IReadOnlyList<(string Kind,string Name)> controls,IReadOnlyList<string> pressed,ref string[] before)
    {
        if(pressed.Count==0){
            before=[];
            int at=Opener(goal,controls);
            // A song in a list is one press, and then it is done.
            if(at<0 && Song(goal,controls) is >=0 and var song){before=[Mark+controls[song].Name];return (song,"");}
            if(at<0)return null;
            if(Already(goal,controls[at].Name))return (-1,$"It was that way already: “{controls[at].Name}”.");
            before=[..controls.Select(Key)];
            return (at,"");
        }
        if(pressed.Count==1 && before is [var played] && played==Mark+pressed[0])return (-1,$"I pressed “{pressed[0]}”.");
        if(before.Length==0 || Read(goal) is not {} wish)return null;
        // The choice was made. A look for more would only open the list again.
        if(pressed.Count==2)return Fits(wish,pressed[1])>0?(-1,$"I chose “{pressed[1]}”."):null;
        return pressed.Count==1 && Entry(goal,controls,before) is >=0 and var entry?(entry,""):null;
    }
    const string Mark="song ";
    static readonly string[] places=["first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth"];
    /// <summary>"Play the third song": the third button that is called "Play ... by ...", or -1. "Play" alone and the button of the whole list are none.</summary>
    internal static int Song(string goal,IReadOnlyList<(string Kind,string Name)> controls)
    {
        if(Regex.Match(goal.Trim(),@"^(?:play|start) (?:the )?(?<n>\w+) (?:song|track|one|result)$",Loose) is not {Success:true} m || Array.IndexOf(places,m.Groups["n"].Value.ToLowerInvariant()) is not (>=0 and var place))return -1;
        // The same song can stand on the page twice, in a card and in the list. Then it isn't clear which list is counted.
        var songs=Enumerable.Range(0,controls.Count).Where(n=>controls[n].Kind=="Button" && Regex.IsMatch(controls[n].Name,@"^Play \S.* by \S",Loose)).ToArray();
        return place<songs.Length && songs.Select(n=>controls[n].Name).Distinct().Count()==songs.Length?songs[place]:-1;
    }
    internal static string Key((string Kind,string Name) control)=>control.Kind+" "+control.Name;
    /// <summary>An order out of the list that this very step opened. It changes only how the page is shown, so "New" there is no "create something new".</summary>
    internal static bool OrderEntry(string goal,string kind,string name)=>Read(goal) is {About:"sort"} wish && kind is "MenuItem" or "ListItem" or "RadioButton" && Fits(wish,name)>=2 && !Desktop.LastingEffect(name);
}
