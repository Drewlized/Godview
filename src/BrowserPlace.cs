using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Make DuckDuckGo my main search engine", "show me where my passwords are saved": the browser's own page for that. It is only opened.
/// Nothing on it is changed or deleted here, and what is left to choose there is said.
/// </summary>
/// <param name="Site">The one website it is about, such as "amazon". Empty when none was named.</param>
internal sealed record BrowserPlace(string Kind,string Browser="",string Site="")
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Open=@"(?:open|show|see|view|find|check|manage|go to|navigate to|take me to|bring me to|bring up|pull up|get to|let me see|look at)",
        Set=@"(?:set|make|change|switch|use|choose|pick|put|have|update|configure|adjust)",
        On=@"(?:turn on|turn off|switch on|switch off|enable|disable|activate|deactivate|allow|block|stop|start|"+Set+"|"+Open+")",
        Clear=@"(?:clear|clean up|clean|delete|remove|erase|wipe|get rid of|help me clean up)";
    static readonly Regex
        Polite=new(@"^(?:(?:(?:hey|hi|ok|okay|so|well|computer|please|just|kindly|now|also|orbit|godview)\b[, ]*)|(?:can|could|would|will) you\b[, ]*|(?:can|could) i (?:get you to )?|i (?:want|need|would like|'d like)(?: you)? to |i'd like(?: you)? to |help me(?: to| out and)? |let's |go ahead and )+",Opt),
        Not=new(@"\b(?:don't|dont|do not(?! track)|never|instead of|unless|shouldn't|wouldn't|how|why|what|when did|did you|was|were|yesterday|already)\b",Opt),
        // "Change my password" is about an account, not about the list in the browser.
        Passwords=new(@"\b(?:saved|stored|browser|chrome|edge|my|all) passwords\b|\bpasswords (?:are|is|get) (?:saved|stored|kept)\b|\bpassword (?:manager|settings|list)\b|\bsaved (?:logins?|login info\w*)\b",Opt),
        Search=new(@"\b(?:(?:default|main|standard|preferred|primary|normal|usual|my|the|a different|another) search (?:engine|thing\w*|provider|site|tool)|search engine)\b",Opt),
        Font=new(@"\b(?:default (?:font|text)(?: size)?|(?:font|text) size (?:in|of|for|on) (?:chrome|edge|the browser|my browser|all (?:web ?)?(?:pages|sites|websites)|every (?:web ?)?(?:page|site|website)))\b|\b(?:chrome|edge|browser)(?:'s)? (?:font|text) size\b",Opt),
        Track=new(@"\bdo.not.track\b|\btracking (?:protection|prevention)\b|\bthird.party cookies\b",Opt),
        Safe=new(@"\b(?:harmful|unsafe|dangerous|malicious|suspicious|phishing|scam|bad)(?: (?:or|and|,) \w+)? (?:web ?)?(?:sites?|pages?)\b|\bsafe browsing\b|\bsmart ?screen\b",Opt),
        Data=new(@"\b(?:cookies|trackers|tracking (?:things?|stuff|data|files|cookies|info\w*)|site data|website data)\b",Opt),
        Home=new(@"\bhome ?page\b",Opt),
        Notes=new(@"\b(?:notifications?|pop.?ups?) (?:from|of|by) (?:web ?)?(?:sites?|pages?)\b|\b(?:web ?)?site notifications\b|\b(?:chrome|edge|browser) notifications\b",Opt),
        Down=new(@"\bdownload (?:folder|location|directory)\b|\bwhere (?:my |the )?(?:downloads|downloaded files|files) (?:are|get|go|end up)\b(?: saved| stored)?",Opt);
    static bool Starts(string s,string verbs)=>Regex.IsMatch(s,"^(?:"+verbs+@")\b",Opt);
    /// <summary>Only a request, and only one that names the setting. The other sentences beside it tell why.</summary>
    internal static BrowserPlace? Read(string text)
    {
        if(text.Length is <8 or >320 || text.Any(char.IsControl))return null;
        string all=Regex.Replace(text.Replace('’','\'').Trim(),@"\s+"," ");
        if(all.IndexOfAny(['\\','@'])>=0 || Regex.IsMatch(all,@"\bfirefox|safari|opera|brave|vivaldi\b",Opt))return null;
        string browser=Regex.IsMatch(all,@"\bchrome\b",Opt)?"chrome":Regex.IsMatch(all,@"\b(?:ms ?edge|edge)\b",Opt)?"msedge":"";
        BrowserPlace? found=null;
        foreach(string part in Regex.Split(all,@"(?<=[.!?]) +").Select(p=>p.Trim(' ','.','!','?',',')).Where(p=>p!="")){
            string said=Polite.Replace(part,"");
            // "I want Edge to warn me whenever I visit an unsafe site."
            bool warn=Regex.IsMatch(said,@"^(?:i (?:want|need|would like) )?(?:chrome|edge|the browser|my browser)?(?: to)? ?\b(?:warn|protect|alert|tell) me\b",Opt) || Regex.IsMatch(said,@"^(?:make sure )?(?:chrome|edge|the browser|my browser) (?:warns|protects) me\b",Opt);
            if(Not.IsMatch(said))continue;
            // A second request in the same sentence is more than one page.
            bool more=Regex.IsMatch(said,@"\band (?:then |also |please )?(?:"+On+"|"+Clear+@"|close|play|send|write|go|search|tell)\b",Opt);
            string kind=
                Passwords.IsMatch(said) && Starts(said,Open)?"passwords":
                Search.IsMatch(said) && Starts(said,Set)?"search":
                Font.IsMatch(said) && Starts(said,Set+"|increase|raise|decrease|lower|reduce|"+Open)?"font":
                Track.IsMatch(said) && Starts(said,On)?"track":
                Safe.IsMatch(said) && (warn || Starts(said,On))?"safe":
                Data.IsMatch(said) && (Starts(said,Clear) || Regex.IsMatch(said,@"^(?:show|see|view|manage|open)(?: me)?(?: all)?(?: my| the)? (?:saved |stored |browser |website |site |chrome |edge )*(?:cookies|trackers|site data|website data)\b(?! recipes?\b)",Opt))?"data":
                Home.IsMatch(said) && Starts(said,"set|make|change|use|update|configure")?"home":
                Notes.IsMatch(said) && Starts(said,On)?"notes":
                Down.IsMatch(said) && Starts(said,Set)?"downloads":"";
            if(kind=="")continue;
            if(found!=null || more)return null; // Two things at once are not one page.
            found=new(kind,browser,kind=="data"?Named(said):"");
        }
        return found;
    }
    // "…that Amazon might have saved", "cookies from amazon.com"
    static string Named(string said)
    {
        var m=Regex.Match(said,@"\b(?:that|which) (?<s>[a-z0-9][a-z0-9.-]{1,40}) (?:might|may|could|has|have|had|saved|stored|left|put)\b|\b(?:from|of|for|by) (?<s>[a-z0-9][a-z0-9.-]{1,40})$",Opt);
        string site=m.Groups["s"].Value.ToLowerInvariant();
        return m.Success && !Regex.IsMatch(site,"^(?:websites?|sites?|pages?|they|it|you|i|we|chrome|edge|me|all|every|everywhere|browser|today|yesterday)$")?site:"";
    }
    /// <summary>Fixed addresses of the browser itself. Only the name of a website is ever added, and it has letters, digits, points and dashes.</summary>
    internal string? Address(string process)=>(process,Kind) switch{
        ("chrome","passwords")=>"chrome://password-manager/passwords",("msedge","passwords")=>"edge://settings/passwords",
        ("chrome","search")=>"chrome://settings/search",("msedge","search")=>"edge://settings/search",
        ("chrome","font")=>"chrome://settings/appearance",("msedge","font")=>"edge://settings/appearance",
        ("chrome","track")=>"chrome://settings/cookies",("msedge","track")=>"edge://settings/privacy",
        ("chrome","safe")=>"chrome://settings/security",("msedge","safe")=>"edge://settings/privacy",
        ("chrome","data")=>"chrome://settings/content/all"+(Site==""?"":"?searchSubpage="+Site),("msedge","data")=>"edge://settings/siteData",
        ("chrome","home")=>"chrome://settings/appearance",("msedge","home")=>"edge://settings/startHomeNTP",
        ("chrome","notes")=>"chrome://settings/content/notifications",("msedge","notes")=>"edge://settings/content/notifications",
        ("chrome","downloads")=>"chrome://settings/downloads",("msedge","downloads")=>"edge://settings/downloads",
        _=>null};
    /// <summary>What there is to choose. It is said as something left to do, never as done.</summary>
    internal string Left=>Kind switch{
        "passwords"=>"No password shows until you choose one.",
        "search"=>"Choose the search engine there.",
        "font"=>"Choose the font size there.",
        "track"=>"Turn it on or off there.",
        "safe"=>"Look there for the protection against harmful sites and check that it’s on.",
        "data"=>Site==""?"I deleted nothing. Choose there what to delete.":$"I deleted nothing. Look for {Site} there and choose what to delete.",
        "home"=>"Set the home page there.",
        "notes"=>"Choose there which sites may do that.",
        _=>"Choose the folder there."};
    string Thing=>Kind switch{"passwords"=>"your saved passwords","search"=>"the search engine setting","font"=>"the font size setting","track"=>"the tracking settings","safe"=>"the safety settings",
        "data"=>"the list of what websites have saved","home"=>"the home page setting","notes"=>"the notification settings",_=>"the download settings"};
    internal string Reply(string app,bool exact)=>exact?$"I opened {Thing} in {app}. {Left}":$"I opened {app}’s settings, but not the exact page. Look for {Thing}. {Left}";
}

/// <summary>"I need a quick way back to this site. Put a shortcut on my desktop." A small file that opens this address.</summary>
internal static class SiteShortcut
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    internal static bool Asked(string text)
    {
        string all=Regex.Replace(text.Replace('’','\'').Trim(),@"\s+"," ");
        if(all.Length is <12 or >220 || all.IndexOfAny(['"','“','”','\\'])>=0 || Regex.IsMatch(all,@"\b(?:don't|dont|do not|never|how|why|keyboard|delete|remove|rename|already)\b",Opt))return false;
        // It has to be about the page in front. "A shortcut to Spotify" is something else.
        if(!Regex.IsMatch(all,@"\b(?:this|current) (?:web ?)?(?:site|page|website|tab|article)\b",Opt) || !Regex.IsMatch(all,@"\bdesktop\b",Opt))return false;
        return Regex.Split(all,@"(?<=[.!?]) +").Count(p=>Regex.IsMatch(p,
            @"^(?:(?:hey|hi|ok|okay|please|computer|now|so)[, ]+|(?:can|could|would|will) you (?:please )?|i (?:want|need|would like) you to |help me )*(?:whip up|make|create|add|put|place|get|give|save|drop|set up)\b[^.!?]*\bshortcut\b",Opt))==1;
    }
    /// <summary>What Windows allows in a file name, and short enough to read under an icon.</summary>
    internal static string FileName(string title,string host)
    {
        string name=new string(title.Select(c=>char.IsControl(c) || "\\/:*?\"<>|".Contains(c)?' ':c).ToArray());
        name=Regex.Replace(name,@"\p{Cf}+","");name=Regex.Replace(name,@"\s+"," ").Trim(' ','.');
        if(name.Length>60)name=name[..60].Trim(' ','.');
        if(name.Length==0 || Regex.IsMatch(name,@"^(?:con|prn|aux|nul|com\d|lpt\d)(?:\..*)?$",Opt))name=host;
        return name;
    }
    /// <summary>Null for anything that is no plain website address.</summary>
    internal static string? Content(string address)=>
        Uri.TryCreate(address,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" && uri.UserInfo=="" && !address.Any(char.IsControl) && uri.AbsoluteUri.Length<2000
            ?"[InternetShortcut]\r\nURL="+uri.AbsoluteUri+"\r\n":null;
}
