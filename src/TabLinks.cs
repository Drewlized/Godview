using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>An open tab. Why is set when it gives no link, in plain words.</summary>
internal sealed record OpenTab(string Title,string Url,string Why="",bool Here=false);

/// <summary>
/// "Copy the links of my open tabs", "put the links from my tabs into this email", "save my open tabs as a list". Pure code:
/// which words mean that, and what is written. Links that would let somebody into an account are never among them.
/// </summary>
internal sealed record TabLinksRequest(TabLinksRequest.Place Into,bool Links,bool Titles)
{
    internal enum Place{Clipboard,Here,File,Mail}
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string One=@"(?:web ?site |web |page |site )?(?:links?|urls?|addresses|address|titles?|names?)";
    const string What=@"(?:(?:all|just|only|the|every|each) )*(?<what>"+One+@"(?:(?:,? and|,|,? plus| &) (?:the )?"+One+@")?) (?:of|from|to|in|for) ";
    const string Tabs=@"(?:(?:all|each|every one|every|everything)(?: (?:of|in))? )?(?:(?:my|the|these|those|this|our) )?(?:(?:currently|open|opened|browser|chrome|edge|firefox|brave|other|current) )*tabs?"+
        @"(?: (?:that (?:are|i have|i['’]?ve got) (?:currently )?open|i have open|i['’]?ve got open|open|(?:in|from) (?:this|my|the) (?:window|browser)|(?:in|from) (?:chrome|edge|firefox|brave)))*";
    const string Text=@"(?:e-?mail|mail|message|reply|note|notes|document|doc|text ?box|text ?field|box|field|chat|post|comment|text|page)";
    const string To=@"(?:(?:in|into|to|onto|on|inside|as) (?:(?<clip>(?:my |the )?clipboard)|(?<here>(?:this|the|my|that|the open|the current) (?:"+Text+@"|draft)(?: draft)?)|(?<new>(?:a|an|one)(?: new)? (?<kind>e-?mail|mail|message|draft|note|document|doc|text ?file|file|list|text document)(?: draft)?))|(?:in |right )?(?<here>here))";

    internal static TabLinksRequest? Read(string words)
    {
        string q=Regex.Replace(words.Trim(),@"\s+"," ").TrimEnd('.','!','?',',').Trim();
        for(int i=0;i<2;i++)q=Regex.Replace(q,@"^(?:please|just|now|go ahead and|(?:can|could|would|will) you(?: please)?|i (?:want|need|would like|['’]d like) (?:you )?to|let['’]?s) |,? (?:please|for me|now|right now|thanks|thank you)$","",Options);
        if(q.Length is 0 or >200 || Regex.IsMatch(q,@"[\r\n]|\b(?:don['’]?t|do not|never|if|unless|until|when|whenever|every time|tomorrow|later|tonight|and (?:then |also )?(?:send|close|open|post|submit|delete|search|click|press))\b",Options))return null;
        var m=Regex.Match(q,$@"^(?:copy|collect|gather|get|grab|list|put|paste|add|drop|insert|save|write|type|bring|give me|pull) (?:me )?(?:{What})?(?<tabs>{Tabs})(?: together)?(?: {To})?$",Options);
        if(!m.Success)m=Regex.Match(q,$@"^(?:make|create|write|start|prepare|draft)(?: me)? (?<new>(?:a|an|one)(?: new)? (?<kind>list|e-?mail|mail|message|draft|note|document|doc|text ?file|file)(?: draft)?)(?: (?:with|of|from|containing|listing|that has|for))+ (?:{What})?(?<tabs>{Tabs})$",Options);
        if(!m.Success)return null;
        string what=m.Groups["what"].Value;
        // "This tab" is one page, and "the tab" could be any. Both belong to others.
        if(!Regex.IsMatch(m.Groups["tabs"].Value,@"\btabs\b|^(?:each|every)\b",Options))return null;
        bool to=m.Groups["clip"].Success || m.Groups["here"].Success || m.Groups["new"].Success;
        // "Get my tabs", "open tabs", "save my tabs" and "list my tabs" can mean many things. The word for what is wanted, or where it goes, makes it clear.
        if(what=="" && !to)return null;
        // "Put tabs in this document" is about the key.
        if(what=="" && !Regex.IsMatch(m.Groups["tabs"].Value,@"\b(?:my|all|open|opened|these|every|each)\b",Options))return null;
        bool links=what=="" || Regex.IsMatch(what,"link|url|address",Options),titles=what=="" || Regex.IsMatch(what,"title|name",Options);
        // A bare address says little. "Just the links" leaves the names out.
        if(links && !titles)titles=!Regex.IsMatch(q,$@"\b(?:just|only) (?:the )?{One}\b",Options);
        string kind=m.Groups["kind"].Value.ToLowerInvariant().Replace("-","");
        return new(m.Groups["here"].Success?Place.Here:!m.Groups["new"].Success?Place.Clipboard:kind is "email" or "mail" or "message" or "draft"?Place.Mail:Place.File,links,titles);
    }

    // A link with one of these can open somebody's account, reset a password or join a private room.
    static readonly Regex secret=new(@"(?:^|[_.\-\[])(?:access|refresh|id|auth|login|reset|session|magic|invite|share|bearer|csrf|xsrf|api|private|secret|security|one ?time)?_?-?(?:token|secret|password|passwd|pwd|passcode|pin|otp|signature|sig|apikey|api_key|key|jwt|session|sessionid|sid|ticket|credential|credentials|authcode|code|hash|nonce)(?:$|[_.\-\]])",Options);
    /// <summary>Why the link of this page stays out, or null.</summary>
    internal static string? Kept(string url)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https"))return "it has no web address";
        if(WatchPages.PrivatePage(url))return "it is a page for signing in, paying or an account";
        if(uri.UserInfo!="")return "its address has a password in it";
        foreach(string part in (uri.Query.TrimStart('?')+"&"+uri.Fragment.TrimStart('#','/','!')).Split('&','?',';')){
            string name=part.Split('=')[0],value=part.Contains('=')?part[(part.IndexOf('=')+1)..]:"";
            if(value.Length>=4 && secret.IsMatch(Regex.Replace(Uri.UnescapeDataString(name),@"(?<=\p{Ll})(?=\p{Lu})","_")))return "its address has a key in it";
        }
        // "/reset/9f86d081884c7d659a2f": a long random piece after a word for signing in.
        if(Regex.IsMatch(uri.AbsolutePath,@"/(?:reset|verify|confirm|activate|magic|invite|invitation|join|unsubscribe|token|recover)[\w-]*/[^/]*[\w-]{16,}",Options))return "its address has a key in it";
        return null;
    }
    static string Line(string s,int most)
    {
        s=Regex.Replace(new string(s.Select(c=>char.IsControl(c)?' ':c).Where(c=>System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).ToArray()),@"\s+"," ").Trim();
        return s.Length>most?s[..(char.IsHighSurrogate(s[most-1])?most-1:most)].TrimEnd()+"…":s;
    }
    /// <summary>The tabs that are written: each address once, without the draft itself.</summary>
    internal OpenTab[] Use(IEnumerable<OpenTab> tabs)=>tabs.Where(t=>t.Why=="" && !(t.Here && Into==Place.Here)).DistinctBy(t=>Links?t.Url:t.Title,StringComparer.Ordinal).ToArray();
    /// <summary>One tab a line: its title, then its address. No line can start a command, because each has a title or an address first.</summary>
    internal string Write(IEnumerable<OpenTab> tabs)=>string.Join("\r\n",Use(tabs).Select(t=>Links && Titles && t.Title!=""?Line(t.Title,120)+": "+t.Url:Links?t.Url:Line(t.Title,120)));
    internal string Things(int n)=>(Links?"link":"title")+(n==1?"":"s");
    internal static string Left(IEnumerable<OpenTab> tabs)
    {
        // A new tab or the settings are nothing that anybody misses.
        var out_=tabs.Where(t=>t.Why is not ("" or "it has no web address")).ToArray();
        return out_.Length==0?"":" Left out: "+string.Join(". ",out_.GroupBy(t=>t.Why).Select(g=>string.Join(", ",g.Take(4).Select(t=>"“"+Line(t.Title,50)+"”"))+(g.Count()>4?$" and {g.Count()-4} more":"")+" ("+g.Key+")"))+".";
    }
}
