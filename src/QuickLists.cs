using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>A request about the person's own lists and notes: "add milk to my shopping list", "make a note that the code is blue".</summary>
/// <param name="Name">The list, or "notes". "" is "my list" without a name.</param>
/// <param name="Mine">False when the words may mean a list on the screen, such as "the guest list". Then only a list that exists counts.</param>
internal sealed record ListAsk(ListAsk.Do Kind,string Name,string Text="",bool Mine=true)
{
    internal enum Do{Add,Read,Remove,Clear,Has,Create,Which}
    const RegexOptions Opt=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    const string List=@"(?:(?<my>my|our|a|an) |the )?(?<n>(?:[\p{L}\d'-]+ ){0,3}?)(?:list|lists)";
    // These belong to a site, an app or a program.
    const string Others=@"^(?:play|wish|watch|reading|mailing|email|contacts?|friends?|white|black|block|allow|ignore|drop ?down|check|price|guest|invite|device|file|this|that|these|those|any|other|same|bullet(?:ed)?|numbered|word|link|video|song|music|favou?rites?|process|user|menu|results?|search|mute|ban|request|download|sms|all|available|last|previous|recent|latest|every|first|second|third|next|about|me|as|your|back|out|up|off|today|following|it|current|new|whole|entire)$";

    /// <param name="cmd">The person's own words after Actions.CommandText. Never model output or screen text.</param>
    internal static ListAsk? Read(string cmd)
    {
        if(cmd.Length is 0 or >300 || cmd.IndexOfAny(['\n','\r'])>=0)return null;
        string s=Regex.Replace(cmd.Trim().Replace('’','\''),@"\s+"," ").TrimEnd('.','!','?',' ');
        s=Regex.Replace(s,@"^(?:(?:hey|ok|okay|please|now|so|and|just|godview)[, ]+|(?:can|could|would|will) you (?:please )?(?:just )?|i (?:want|need|would like) (?:you )?to |go ahead and )+","",Opt);
        s=Regex.Replace(s,"(?:,? (?:please|for me|thanks|thank you))+$","",Opt);
        return Note(s)??Lists(s);
    }
    static ListAsk? Lists(string s)
    {
        if(!Regex.IsMatch(s,@"\b(?:lists?|to-?dos?)\b",Opt) || Regex.IsMatch(s,@"\b(?:don't|do not|never)\b",Opt))return null;
        // "Add buy milk and call Tom" is one task, "add milk and open YouTube" isn't.
        if(!Regex.IsMatch(s,"^(?:add|put) (?:to|on)",Opt) && Regex.IsMatch(s,@"\blist\b.*(?:and|then|,) \w+",Opt))return null;
        s=Regex.Replace(s,@"\bto[- ]?do'?s\b","to-do list",Opt);
        s=Regex.Replace(s,@"\bto[ -]?do\b","to-do",Opt);
        Match m;
        ListAsk? Made(Do kind,string text="")=>Called(m.Groups["n"].Value) is {} name && (name!="" || m.Groups["my"].Value is "my" or "our")?new(kind,name,text.Trim(' ',','),name is "" or "shopping" or "to-do"):null;
        if((m=Regex.Match(s,"^(?:what|which) lists do i have$|^(?:show|read|list)(?: me)? all (?:of )?my lists$|^(?:what are|give me|tell me|show me) (?:all )?(?:of )?my (?:available )?lists$",Opt)).Success)return new(Do.Which,"");
        if((m=Regex.Match(s,$"^(?:what(?:'s| is| do i have| are)|(?:read|show)(?: me| back| out)?|tell me(?: what's| what is)?|open|check|see|list|go over|give me|go through|bring up|pull up|how many (?:things|items) are)(?: (?:the things|the items|all the things|everything))?(?: (?:on|in|from))? {List}(?: (?:out loud|aloud|to me|now|today|for today))?$",Opt)).Success)
            return s.EndsWith("lists",StringComparison.OrdinalIgnoreCase) && m.Groups["n"].Value.Trim()==""?new(Do.Which,""):Made(Do.Read);
        if((m=Regex.Match(s,$"^(?:do i have|have i got|is there|is|are) (?<x>.+?) (?:on|in) {List}(?: already)?$",Opt)).Success)return Item(m.Groups["x"].Value) is {} x?Made(Do.Has,x):null;
        if((m=Regex.Match(s,$"^(?:clear|empty|delete|erase|wipe|remove|throw away|get rid of|start over) (?:everything (?:on|from|in) |all (?:the )?(?:items|things) (?:on|from|in) |all of )?{List}$",Opt)).Success)return Made(Do.Clear);
        if((m=Regex.Match(s,$"^(?:create|make|start|begin|open|new|set up|i need)(?: me)?(?: a| an)?(?: new)? (?:list (?:called|named) (?<n>.+)|(?<n>(?:[\\p{{L}}\\d'-]+ ){{1,3}}?)list)(?: for me)?$",Opt)).Success)return Called(m.Groups["n"].Value) is {Length:>0} made && (made is "shopping" or "to-do" || Regex.IsMatch(s,"list (?:called|named) ",Opt))?new(Do.Create,made):null;
        if((m=Regex.Match(s,$"^(?:add|put|write|place|include|enter|jot down|throw|stick) (?<x>.+) (?:to|on|onto|in|into) {List}(?: (?:for )?(?:today|now))?$",Opt)).Success)return Item(m.Groups["x"].Value) is {} x?Made(Do.Add,x):null;
        if((m=Regex.Match(s,$"^(?:add|put) (?:to|on|onto|in) {List}[:,]? (?<x>.+)$",Opt)).Success)return Item(m.Groups["x"].Value) is {} x?Made(Do.Add,x):null;
        if((m=Regex.Match(s,$"^(?:(?:remove|delete|erase|scratch|strike|(?:take away|take|cross|check|tick)(?: off| out)?(?<!check)) (?<x>.+?)(?: off| out)? (?:from|off|off of|on|of|in)|(?:check|get|mark) (?<x>.+?) (?:off|off of|off from|as (?:done|bought) (?:on|in))) {List}$",Opt)).Success)return Item(m.Groups["x"].Value) is {} x?Made(Do.Remove,x):null;
        return null;
    }
    static string? Called(string said)
    {
        string n=Regex.Replace(said.Trim().ToLowerInvariant(),"^(?:(?:new|my|the|a|an|current|whole|entire|today's|(?:this|next) week's|daily|weekly) )+","").Trim();
        n=n switch{"grocery" or "groceries" or "shopping" or "store" or "supermarket" or "food" or "food shopping" or "grocery shopping" or "shopping and grocery"=>"shopping","to-do" or "task" or "tasks" or "todo" or "chore" or "chores" or "things to-do"=>"to-do",_=>n};
        if(n.Length>40 || n.Split(' ').Any(w=>Regex.IsMatch(w,Others,Opt)) || Regex.IsMatch(n,@"(?<!-)\b(?:on|in|from|of|to|and|with|is|are|for|it|who|what)\b(?!-)",Opt))return null;
        return n;
    }
    // "Add this to the list" points at the screen.
    static string? Item(string x)
    {
        x=Regex.Replace(x.Trim(' ',',','"','“','”'),"^(?:some |a few )(?=.)","",Opt);
        return x.Length is <1 or >200 || Regex.IsMatch(x,@"^(?:(?:this|that|these|those|the|an?|another|new|my|last|first|next|all|every|selected|some|something|anything|everything|it|them|item|items|things?|one|entry|entries|stuff|product|page|event|please|here|there|same)\b ?)+$|^(?:i|we)(?: am| are|\x27m|\x27re| have| need| want) .+ (?:and|so) .+$|\blists?\b|^(?:this|that|these|those|any|all) |\b(?:not|or|instead|nothing|none|but|except|neither|rest|others)\b|\b(?:app|playlist|cart|basket)\b|\b(?:and|to|on|in|from|with)$",Opt)?null:x;
    }
    static ListAsk? Note(string s)
    {
        // "Write a note" is text for the document in front.
        var m=Regex.Match(s,@"^(?:(?:make|take)(?: me)? (?:a |another )?(?:quick |new )?note(?: (?:that says|saying|that|to self|to myself|of the following))?[:,]?|note(?: down(?: that)?| that|:)[:,]?|note to self[:,]?|jot down(?: that)?[:,]?) (?<x>.+)$",Opt);
        if(m.Success){
            string x=m.Groups["x"].Value.Trim(' ','"','“','”');
            return x.Length>200 || Regex.IsMatch(x,@"^(?:it|this|that|these|those|something|of (?:it|this|that|these|those)\b.*|this .+|(?:in|on|for|to|about) .+|pad|book|taking|down|of the \S+|the .+ (?:here|below|above))$",Opt)?null:new(Do.Add,"notes",Regex.Replace(x,"^of (?=.)","",Opt));
        }
        if(Regex.IsMatch(s,"^(?:read(?: me)?|show(?: me)?|open|what(?:'s| is) in|what are|check|tell me|go over|list) (?:all )?(?:of )?my notes$|^what notes do i have$",Opt))return new(Do.Read,"notes");
        if(Regex.IsMatch(s,"^(?:delete|remove|erase|clear|forget) (?:my |the )?(?:last|latest|newest|most recent) note$",Opt))return new(Do.Remove,"notes");
        if(Regex.IsMatch(s,"^(?:delete|remove|erase|clear) all (?:of )?(?:my |the )?notes$|^clear my notes$",Opt))return new(Do.Clear,"notes");
        return null;
    }
}

/// <summary>The lists themselves. Pure code: <see cref="ListStore"/> keeps them.</summary>
internal sealed class ListBook
{
    public Dictionary<string,List<string>> Lists{get;set;}=new(StringComparer.OrdinalIgnoreCase);
    internal const int Most=30,Items=200;
    internal static string Title(string name)=>name=="notes"?"notes":name==""?"your list":$"your {name} list";
    static string Up(string s)=>char.ToUpperInvariant(s[0])+s[1..];

    /// <summary>One entry each. "Milk, eggs and bread" is three. "Mac and cheese" is one, and so is a task such as "call Tom and Ann".</summary>
    internal static string[] Split(string name,string text)
    {
        if(name is "notes" or "to-do")return [text];
        var parts=text.Contains(',')?Regex.Split(text,@"\s*,\s*(?:and |& )?|\s+(?:and|&)\s+(?=[^,]+$)"):
            Regex.Split(text,@"\s+(?:and|&)\s+") is {Length:2 or 3} p && p.All(x=>x.Split(' ').Length<=2) && !Regex.IsMatch(text,@"(?i)\b(?:mac(?:aroni)?|salt|peanut butter|fish|bread|ham|cookies|rice|chips|half|oil|sour cream|bacon|biscuits|pork|surf|gin|rum|bits|arts|black|nuts) (?:and|&) ")?p:[text];
        return parts.Select(x=>Regex.Replace(x.Trim(),"^(?:some|a few) (?=.)","",RegexOptions.IgnoreCase)).Where(x=>x!="").ToArray();
    }
    static string And(IReadOnlyList<string> x)=>x.Count==1?x[0]:string.Join(", ",x.Take(x.Count-1))+(x.Any(y=>y.Contains(" and ") || y.Contains(','))?", and ":" and ")+x[^1];
    static string Key(string s)=>Regex.Replace(Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N} ]",""),@"^(?:the|a|an|some|my) ","").Trim();
    // "Egg" and "eggs" are one thing.
    static string Stem(string s)=>Key(s) is var k && k.Length>3 && k.EndsWith('s') && !k.EndsWith("ss")?k[..^1]:k;
    // "My list" without a name is that list when there is only one.
    string Named(string name)=>name=="" && !Lists.ContainsKey("") && Lists.Keys.Where(k=>k!="notes").ToArray() is [var only]?only:name;

    /// <summary>What the person hears, and whether something changed. A clear request only runs after a yes.</summary>
    internal (string Reply,bool Changed) Do(ListAsk ask)
    {
        if(Secret(ask))return (SecretRule.Refused,false);
        string name=Named(ask.Name),title=Title(name);
        Lists.TryGetValue(name,out var items);
        switch(ask.Kind){
            case ListAsk.Do.Which:
                var names=Lists.Where(l=>l.Key!="notes").Select(l=>(l.Key==""?"one without a name":l.Key)+$" ({l.Value.Count})").ToArray();
                return (names.Length==0?"You have no lists yet. “Add milk to my shopping list” starts one.":"Your lists: "+And(names)+".",false);
            case ListAsk.Do.Create:
                if(items!=null)return ($"You already have {title.Replace("your ","a ")}.",false);
                if(Lists.Count>=Most)return ("I keep 30 lists at most, so I didn’t start another one.",false);
                Lists[name]=[];return ($"I started {title}.",true);
            case ListAsk.Do.Add:
                if(items==null){if(Lists.Count>=Most)return ("I keep 30 lists at most, so I didn’t add it.",false);items=Lists[name]=[];}
                var all=Split(name,ask.Text);
                var fresh=all.Where(x=>name=="notes" || !items.Any(y=>Stem(y)==Stem(x))).ToArray();
                if(fresh.Length==0)return (all.Length==1?$"{Up(all[0])} is on {title} already.":$"They are on {title} already.",false);
                if(items.Count+fresh.Length>Items)return ($"There is no more room on {title}, so I didn’t add it.",false);
                items.AddRange(fresh);
                return (name=="notes"?$"Noted: {fresh[0]}.":$"I added {And(fresh)} to {title}.",true);
            case ListAsk.Do.Read:
                if(items==null && name=="")return ("You have no lists yet. “Add milk to my shopping list” starts one.",false);
                if(items is not {Count:>0})return (name=="notes"?"You have no notes.":items==null && name!=""?$"You have no {name} list.":$"There is nothing on {title}.",false);
                if(name=="notes")return ("Your notes: "+string.Join(" ",items.TakeLast(8).Select((x,i)=>$"{i+1}. {x}{(x.EndsWith('.')?"":".")}"))+(items.Count>8?$" And {items.Count-8} older.":""),false);
                return ($"{Up(title)}: {And(items.Take(20).ToArray())}{(items.Count>20?$", and {items.Count-20} more":"")}.",false);
            case ListAsk.Do.Has:
                var hit=items?.FirstOrDefault(x=>Stem(x)==Stem(ask.Text));
                return (hit!=null?$"Yes, {hit} is on {title}.":$"No, {ask.Text} isn’t on {title}.",false);
            case ListAsk.Do.Remove:
                if(items is not {Count:>0})return (name=="notes"?"You have no notes.":$"There is nothing on {title}.",false);
                if(name=="notes"){string last=items[^1];items.RemoveAt(items.Count-1);return ($"I deleted the note “{last}”.",true);}
                var gone=new List<string>();var missing=new List<string>();
                // The whole words first: "mac and cheese" is one entry.
                // "Item five" is the fifth.
                if(Regex.Match(ask.Text,@"^(?:the )?(?:item|number|entry|task) (?:number )?(?<n>\w+)$",RegexOptions.IgnoreCase) is {Success:true} at && !items.Any(y=>Stem(y)==Stem(ask.Text))){
                    int n=int.TryParse(at.Groups["n"].Value,out int d)?d:Array.IndexOf("zero one two three four five six seven eight nine ten eleven twelve".Split(' '),at.Groups["n"].Value.ToLowerInvariant());
                    if(n<1 || n>items.Count)return ($"There are {items.Count} entries on {title}, so I changed nothing.",false);
                    string that=items[n-1];items.RemoveAt(n-1);return ($"I took {that} off {title}.",true);
                }
                foreach(string x in items.Any(y=>Stem(y)==Stem(ask.Text))?[ask.Text]:Split(name,ask.Text)){
                    var same=items.Where(y=>Stem(y)==Stem(x)).ToArray();
                    // "The mop one" fits when exactly one entry has all of these words.
                    if(same.Length==0 && items.Where(y=>Key(x).Split(' ').All(w=>Key(y).Split(' ').Any(v=>Stem(v)==Stem(w)))).ToArray() is [var near])same=[near];
                    if(same.Length==0){missing.Add(x);continue;}
                    items.Remove(same[0]);gone.Add(same[0]);
                }
                string no=missing.Count==0?"":$"{Up(And(missing))} {(missing.Count==1?"isn’t":"aren’t")} on {title}.";
                return (gone.Count==0?no:$"I took {And(gone)} off {title}."+(no==""?"":" "+no),gone.Count>0);
            case ListAsk.Do.Clear:
                if(items==null)return (name=="notes"?"You have no notes.":name==""?"You have no lists.":$"You have no {name} list.",false);
                Lists.Remove(name);return (name=="notes"?"I deleted your notes.":$"I deleted {title}.",true);
        }
        return ("",false);
    }
    /// <summary>Deleting a whole list is asked first, with what is on it.</summary>
    internal string? Question(ListAsk ask)=>Secret(ask)?null:ask.Kind==ListAsk.Do.Clear && Lists.TryGetValue(Named(ask.Name),out var x) && x.Count>0?$"Delete {Title(Named(ask.Name))} with {x.Count} {(x.Count==1?"entry":"entries")}?":
        // Another name may be a slip of the ear, or a list in another program.
        ask is {Kind:ListAsk.Do.Add,Mine:false} && !Lists.ContainsKey(ask.Name)?$"You have no {ask.Name} list yet. Start one with {string.Join(", ",Split(ask.Name,ask.Text))}?":null;
    /// <summary>
    /// A password or a code is never kept, because lists and notes are read aloud. "Gift card" may stand on a shopping
    /// list, so there the words count only with a number or a value behind them.
    /// </summary>
    static bool Secret(ListAsk ask)=>ask.Kind is ListAsk.Do.Add or ListAsk.Do.Create && SecretRule.Found(ask.Text+(ask.Kind==ListAsk.Do.Create?" "+ask.Name:"")) &&
        (ask.Name=="notes" || Regex.IsMatch(ask.Text+" "+ask.Name,@"\d|\b(?:is|zero|one|two|three|four|five|six|seven|eight|nine)\b|[:=]",RegexOptions.CultureInvariant));
    /// <summary>Whether this is the person's own list for sure. Otherwise another route gets the request.</summary>
    internal bool Ours(ListAsk ask)=>ask.Mine || ask.Name=="notes" || ask.Kind is ListAsk.Do.Add or ListAsk.Do.Create or ListAsk.Do.Which || Lists.ContainsKey(ask.Name);
}
