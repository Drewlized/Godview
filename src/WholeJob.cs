using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// A sentence that asks for a whole job: "Open Notepad, write a packing list and save it". The AI model that sorts requests has one answer
/// for a sentence, so it kept only "open Notepad". Such a sentence goes to the planner as it was said. Pure code.
/// It approves nothing. Every step still passes the same checks and questions.
/// </summary>
internal static class WholeJob
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Polite=@"(?:(?:hey|so|ok|okay|well|now|just|please|also|orbit|god ?view|go ahead and|(?:can|could|would|will) you(?: please)?|i(?:'d| would) like you to|i (?:want|need) you to|i want to|let's|help me(?: to)?)[,\s]+)*";
    const string Verb=@"(?:open|launch|start|make|create|move|put|copy|paste|name|rename|call it|draw|paint|sketch|write|type|save|fill|add|find|look up|look for|search|go to|go into|head to|switch to|turn (?:on|off|it)|set|change|replace|select|choose|pick|click|press|check|uncheck|sort|zip|compress|extract|unzip|download|export|insert|attach|close|remove|delete|play|show|scroll|take|crop|resize|rotate|enter|complete|update|collect|gather|combine|merge|send|email|reply|tell me|read|note|list|summari[sz]e|translate|print)";
    static readonly Regex starts=new("^"+Polite+Verb+@"\b",Loose);
    static readonly Regex cut=new(@"(?:\s*[,;]\s*(?:and\s+)?(?:then\s+|after that,?\s+|afterwards,?\s+|finally,?\s+)?|\s*[.!]\s+(?:and\s+)?(?:then,?\s+|after that,?\s+|next,?\s+|finally,?\s+)?|\s+and\s+(?:then\s+|also\s+)?|\s+then\s+)(?=(?:please\s+)?"+Verb+@"\b)",Loose);
    // "…, but don't send it": what must stay undone. The rest is still a request.
    static readonly Regex limit=new(@"^(?<do>.+?)(?:\s*[,;.]\s*(?:(?:but|and|just|only)\s+)?|\s+(?:but|and)\s+(?:just\s+)?)(?:please\s+)?(?:don't|do not|dont|never)\s+(?:actually\s+|yet\s+)?(?<not>(?:send|submit|post|publish|share|check ?out|buy|order|pay|book|save|delete|remove|close|move|change|touch|overwrite|replace|rename|print|email|reply|press|click|open|start|install|sign|log|confirm)\b[^.!?;]*)[.!\s]*$",Loose);

    static string Plain(string text)=>Regex.Replace(text.Trim().Replace('’','\''),@"\s+"," ");

    /// <summary>The request without its last "but don't …", or the text itself.</summary>
    internal static string WithoutLimit(string text){
        string q=Plain(text);
        return q.Length<=600 && limit.Match(q) is {Success:true} m && starts.IsMatch(m.Groups["do"].Value)?m.Groups["do"].Value.Trim():text;
    }
    internal static bool Limited(string text)=>!ReferenceEquals(WithoutLimit(text),text);

    /// <summary>The things asked for, in order. Text in quotation marks stays whole.</summary>
    internal static string[] Parts(string text){
        string q=Plain(WithoutLimit(text)).TrimEnd('.','!','?',' ');
        if(q.Length is 0 or >600 || !starts.IsMatch(q))return [];
        // Commas and "and" between quotation marks belong to the person's own words.
        string masked=Regex.Replace(q,"\"[^\"]*\"|“[^”]*”",m=>new string('x',m.Length));
        var parts=new List<string>();int from=0;
        foreach(Match m in cut.Matches(masked)){
            if(m.Index<=from)continue;
            parts.Add(q[from..m.Index]);from=m.Index+m.Length;
        }
        parts.Add(q[from..]);
        return [..parts.Select(p=>p.Trim()).Where(p=>p.Length>0)];
    }

    static bool Asks(string text)=>!WindowsControl.OnlyAsks(text) && !SpokenRepair.IsConversation(text) && !Intent.IsDiscussion(text);

    /// <summary>One answer for the whole sentence is not enough.</summary>
    /// <param name="kind">What the sorting model made of it, or nothing when it wasn't asked.</param>
    internal static bool Is(string text,string kind=""){
        var parts=Parts(text);
        if(parts.Length==0 || !Asks(text))return false;
        if(parts.Length==1)return Limited(text) && kind is "app" or "site" or "view" or "link" or "system" or "navigation";
        // "Go to YouTube and play jazz" and "open Google and look up the weather" are one search.
        if(parts.Length==2 && Regex.IsMatch(parts[1],@"^(?:please )?(?:search|look up|look for|find|play|show)\b",Loose) && kind is "youtube" or "search" or "site" or "")return false;
        // Two parts can still be one thing, so ask the model first. Three can't.
        return kind==""?parts.Length>2:kind is "app" or "site" or "search" or "view" or "link" or "system" or "navigation" or "art";
    }

    /// <summary>The first part, when all it does is open something. It needs no model.</summary>
    internal static string? Opens(string text)=>Parts(text) is {Length:>1} parts && Regex.IsMatch(parts[0],"^"+Polite+@"(?:open(?: up)?|launch|start)\s",Loose)?parts[0]:null;
}
