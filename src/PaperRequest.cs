using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Read what I'm holding up" and "make a shopping list from the recipe I'm holding up". Only words that name the camera,
/// or something held up to it, count. A page or a picture on the screen never turns the camera on.
/// </summary>
/// <param name="List">Null to read it out, otherwise the list that gets the entries.</param>
internal sealed record PaperRequest(string? List)
{
    const RegexOptions Plain=RegexOptions.CultureInvariant;
    const string Lead=@"^(?:(?:hey|ok|okay|so|um+|uh+|and|now|please|just|quickly|orbit|godview|can you|could you|would you|will you|help me|i want you to|i need you to|i would like you to|id like you to) )*";
    const string Thing=@"(?:paper|page|note|letter|recipe|receipt|card|list|label|menu|flyer|book|form|box|bottle|package|sign|bill|ticket|envelope|handwriting|thing)";
    // "What I'm holding up", "this recipe in my hand", "the paper I'm showing you". "Here" and "now" prove nothing: "read this
    // page here" is about the screen, and so is "what I'm showing" while someone shares it.
    const string Shows=@"(?:holding(?: up)?|showing you|showing(?= (?:it )?(?:up )?to (?:the|my) (?:camera|webcam)))";
    const string Held=@"(?:(?:what|whatever) (?:im|i am) "+Shows+@"(?: (?:here|now|in my hands?|(?:up )?to (?:the|my) (?:camera|webcam)))*|what i have in my hands?|"+
        @"(?:this|the|my|that)(?: [\p{L}\p{N}]+)? ?"+Thing+@"(?: (?:here|that|which))*(?: (?:(?:im|i am) "+Shows+@"|in my hands?|(?:up )?(?:to|in front of|on|with|through|from|using) (?:the|my) (?:camera|webcam)))+(?: (?:here|now))*|"+
        @"(?:this|that|it)(?: (?:in my hands?|(?:up )?(?:to|in front of|with|through|from|using|on) (?:the|my) (?:camera|webcam)))+)";
    static readonly Regex not=new(@"\b(?:dont|do not|never|when|whenever|every time|if|unless|until|later|tomorrow|photo|picture|video|record|call|meeting)\b",Plain);
    static readonly Regex reads=new(Lead+@"(?:read(?: me| out| aloud)?|look at|check|see|scan|tell me|whats|what is|what does|what do)(?: (?:out|aloud|me))? (?:"+Held+@"|(?:on|in) "+Held+@")(?: say| says| out| aloud| to me| for me| please)*$",Plain);
    static readonly Regex asks=new(Lead+@"(?:what am i "+Shows+@"(?: (?:here|now|in my hands?|(?:up )?to (?:the|my) (?:camera|webcam)))*|what does (?:this|the|my) "+Thing+@" (?:say )?(?:im|i am) "+Shows+@"(?: say)?|(?:look|read it|read this) (?:through|with|using) (?:the|my) (?:camera|webcam))(?: say)?$",Plain);
    const string Name=@"(?:(?:a|an|my|the|our)(?: new)? )?(?<name>(?:(?!list)[\p{L}\p{N}]+ ){0,2})list";
    static readonly Regex[] lists=[
        new(Lead+@"(?:make|create|write|start|get|give)(?: me)? "+Name+@" (?:from|out of|of|with|for|off) (?:the (?:ingredients|items|things|words) (?:in|on|of|from) )?"+Held+"$",Plain),
        new(Lead+@"(?:turn|make|put|change|convert) "+Held+@" (?:into|in|on|onto|to) "+Name+"$",Plain),
        new(Lead+@"(?:add|put|copy) (?:everything|all|(?:all )?the (?:ingredients|items|things)|whats|what is)(?: (?:of|from|in|on))? "+Held+@" (?:to|on|onto|in|into) "+Name+"$",Plain)];

    internal static PaperRequest? Read(string text)
    {
        if(text.Length>200 || Regex.IsMatch(text,"^\\s*[\"“]"))return null;
        string q=Regex.Replace(WindowsSettings.Words(text)," (?:please|for me|thanks|thank you)$","");
        if(not.IsMatch(q))return null;
        foreach(var form in lists)if(form.Match(q) is {Success:true} m){
            string name=m.Groups["name"].Value.Trim();
            return new(name is "" or "grocery" or "ingredient" or "ingredients"?"shopping":name is "to do" or "todo" or "task"?"to-do":name);
        }
        return reads.IsMatch(q) || asks.IsMatch(q)?new PaperRequest((string?)null):null;
    }
    /// <summary>"Read what I'm holding up, write it in Notepad and save it": nobody else could see the paper, so the rest would be made up.</summary>
    internal static bool InMore(string text)
    {
        if(Read(text)!=null)return false;
        foreach(Match cut in Regex.Matches(text,@"\s*(?:[,;.]|\b(?:and|then)\b)\s*",RegexOptions.IgnoreCase))
            if(Read(text[..cut.Index])!=null)return true;
        return false;
    }
}

/// <summary>What stands on a paper: the lines, and the entries for a list. The words are only shown or saved. They are never a request.</summary>
internal static class PaperText
{
    internal const int Most=60;
    /// <summary>Words in reading order. A wide gap in a line means two columns.</summary>
    internal static string[] Lines(IReadOnlyList<(string Text,RectangleF Box)> words)
    {
        var rows=new List<List<(string Text,RectangleF Box)>>();
        float Mid(RectangleF b)=>b.Top+b.Height/2;
        foreach(var w in words.OrderBy(w=>Mid(w.Box))){
            var row=rows.LastOrDefault(r=>Math.Abs(r.Average(x=>Mid(x.Box))-Mid(w.Box))<Math.Max(6,Math.Min(r.Average(x=>x.Box.Height),w.Box.Height)*.6f));
            if(row==null)rows.Add(row=[]);
            row.Add(w);
        }
        var parts=new List<(float X,float Y,float High,string Text)>();
        foreach(var row in rows){
            var line=row.OrderBy(w=>w.Box.Left).ToArray();int from=0;
            for(int i=1;i<=line.Length;i++){
                if(i<line.Length && line[i].Box.Left-line[i-1].Box.Right<line.Average(w=>w.Box.Height)*2.5f)continue;
                var part=line[from..i];from=i;
                parts.Add((part[0].Box.Left,part.Average(w=>Mid(w.Box)),part.Average(w=>w.Box.Height),string.Join(" ",part.Select(w=>w.Text)).Trim()));
            }
        }
        // A second column is one that starts well to the right in at least three lines. It is read after the first.
        if(parts.Count>=6){
            float left=parts.Min(p=>p.X),wide=words.Max(w=>w.Box.Right)-left;
            var right=parts.Where(p=>p.X>left+wide*.4f).ToArray();
            if(right.Length>=3 && right.Max(p=>p.X)-right.Min(p=>p.X)<wide*.15f)return [..parts.Except(right).OrderBy(p=>p.Y).Select(p=>p.Text),..right.OrderBy(p=>p.Y).Select(p=>p.Text)];
        }
        return parts.OrderBy(p=>p.Y).ThenBy(p=>p.X).Select(p=>p.Text).Where(t=>t!="").ToArray();
    }
    const string Amount=@"(?:\d+(?:\s*[\/.,-]\s*\d+)?|[½¼¾⅓⅔⅛]|\d+\s*[½¼¾⅓⅔⅛]|an?|one|two|three|four|five|six|eight|ten|half|some)";
    static readonly Regex heading=new(@"^\W*(?:ingredients?|you(?:'|’)?ll need|you will need|what you need|shopping list|grocery list|groceries|to buy)\b\W*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex ends=new(@"^\W*(?:methods?|directions?|instructions?|preparation|steps?|how to (?:make|cook).*|notes?|nutrition.*|tips?)\b\W*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex mark=new(@"^\s*(?:[-–—•·*°▪■□☐☑✓✔>]+|\[\s?[xX]?\s?\]|[oO0](?=\s+\p{L}))\s*",RegexOptions.CultureInvariant);
    static readonly Regex amount=new("^"+Amount+@"\b|^[½¼¾⅓⅔⅛]|^\d+\s?(?:g|kg|ml|l|oz|lb|lbs|tbsp|tsp|cups?)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex facts=new(@"^(?:serves|servings?|makes|yield|prep(?:aration)?|cook(?:ing)?|bake|total|time|page|for \d+|https?|www)\b|^\d+\s*(?:min(?:ute)?s?|hours?|hrs?|servings?|people|portions?|calories|kcal|degrees|°)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>The entries of a recipe or a written list. Titles, times and the steps of a recipe stay out.</summary>
    internal static string[] Entries(IReadOnlyList<string> lines)
    {
        int start=lines.ToList().FindIndex(heading.IsMatch);
        var part=start>=0?lines.Skip(start+1).ToArray():lines.ToArray();
        int end=Array.FindIndex(part,ends.IsMatch);
        if(end>=0)part=part[..end];
        var found=new List<(string Text,bool Clear)>();
        foreach(string line in part){
            string t=line.Trim();
            bool marked=mark.IsMatch(t);
            t=mark.Replace(t,"").Trim();
            // "1. Heat the oven" is a step. "1 onion" is an entry.
            if(t=="" || facts.IsMatch(t) || t.EndsWith(':') || Regex.IsMatch(t,@"^\d+\s*[.)]\s+\p{L}") && t.Split(' ').Length>4)continue;
            t=Regex.Replace(t,@"^\d+\s*[.)]\s+(?=\p{L})","");
            t=Regex.Replace(t,@"\s*\([^)]*\)?","");
            if(t.Split(' ').Length>12)continue; // A sentence, cut at its comma, would look like an entry.
            // "2 onions, chopped". What to do with it doesn't belong on a list.
            int comma=t.IndexOf(", ",StringComparison.Ordinal);if(comma>2)t=t[..comma];
            t=Regex.Replace(t.Replace(',','.').Trim(' ','.',';','-'),@"\s+"," ");
            if(t.Length is <2 or >80 || t.Count(char.IsLetter)<2 || t.Split(' ').Length>9)continue;
            found.Add((t,marked || amount.IsMatch(t)));
        }
        // With amounts or marks on most lines, a line without them is a title. Under a heading "Ingredients", "salt" counts too.
        int clear=found.Count(f=>f.Clear);
        var take=start>=0 || clear*2<found.Count?found:found.Where((f,i)=>f.Clear || i>0 && i<found.Count-1 && found[i-1].Clear && f.Text.Split(' ').Length<=3).ToList();
        return take.Select(f=>f.Text).Distinct(StringComparer.OrdinalIgnoreCase).Take(Most).ToArray();
    }
    /// <summary>Enough to hear or read. The rest is named, never dropped in silence.</summary>
    internal static string Say(IReadOnlyList<string> lines)
    {
        string all=Regex.Replace(string.Join("\n",lines),@"[^\S\n]+"," ").Trim();
        return all.Length<=900?all:all[..(all.LastIndexOf(' ',880) is >0 and var at?at:880)]+"…\nThat is only the first part. There is more on it.";
    }
}
