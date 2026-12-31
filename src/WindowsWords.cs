using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// Windows settings in people's own words: "stop Spotify opening by itself", "my screen goes dark too fast".
/// The table windows-words.tsv says which words together mean which page. It only ever opens a page of Settings,
/// or repeats a request that GODVIEW knows with its usual questions. Pure code: it reads words and changes nothing.
/// </summary>
internal static class WindowsWords
{
    internal sealed record Row(string Where,bool Shared,Regex[] Needs,Regex? Not);
    internal static readonly Lazy<Row[]> All=new(()=>{
        using var stream=typeof(WindowsWords).Assembly.GetManifestResourceStream("windows-words.tsv")??throw new InvalidOperationException("The list of Windows words is missing.");
        using var reader=new StreamReader(stream);
        static Regex Any(string words)=>new("\\b(?:"+words+")\\b",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
        return reader.ReadToEnd().Split('\n').Select(l=>l.TrimEnd('\r')).Where(l=>l!="" && l[0]!='#').Skip(1).Select(l=>{
            var p=l.Split('\t');
            var groups=p[2..].Where(g=>g!="").ToArray();
            string[] not=groups.Where(g=>g[0]=='!').Select(g=>g[1..]).ToArray();
            return new Row(p[0],p[1]=="shared",groups.Where(g=>g[0]!='!').Select(Any).ToArray(),not.Length==0?null:Any(string.Join("|",not)));
        }).ToArray();
    });

    // A request says what should happen, or a report says what is wrong. Anything else is talk or a question.
    const string Wish="^(?:quickly |easily |completely |permanently |automatically |fully |always |just |quickly and easily |quickly easily )*(?:change|set|setup|adjust|fine tune|control|make|turn|switch|enable|disable|activate|deactivate|toggle|stop|prevent|keep|get|remove|add|hide|show|display|see|view|check|find|detect|fix|troubleshoot|customi[sz]e|"+
        "configure|connect|disconnect|use|extend|mirror|duplicate|clone|rotate|flip|invert|mute|silence|force|swap|route|play|downmix|share|forget|save|free|clear|clean|delete|speed|increase|decrease|reduce|improve|extend|lower|raise|schedule|cancel|pause|delay|postpone|manage|"+
        "create|choose|pick|rename|uninstall|install|reset|run|scan|allow|block|let|move|align|cent(?:er|re)|arrange|rearrange|reorder|sync|take|screen ?shot|snip|capture|test|obtain|restore|bring back|put|have|give me|i want|i need|open|boost|limit|undo|roll back|reinstall|search(?! the web| online| for)|repair|redetect|identify|separate|unblock|start|help|try|combine|associate|always|have)\\b";
    const string Trouble="^(?:(?:my|the|this|all|all my|both|both my|windows|one of my|there(?:s| is)|i have|ive got|theres no|no) )?.{2,60}?\\b(?:is|are|isnt|arent|looks?|sounds?|keeps?|wont|will not|doesnt|does not|cant|cannot|goes|gets|turns?|has|suddenly|not|gone|too|so|starts?|stopped|low|slow|wrong|missing|disappeared|opens?|restarts?)\\b|^cant ";

    /// <returns>The address of a page, or a request in words that GODVIEW knows. Null when it is about something else.</returns>
    internal static string? Read(string text,bool inBrowser)
    {
        if(text.Length>120 || text.IndexOfAny(['"','“','”','\n','\r'])>=0)return null;
        bool asks=text.Contains('?');
        string q=WindowsSettings.RequestWords(text);
        q=Regex.Replace(q,"^(?:(?:(?:can|could|would|will) (?:you|we)|go ahead and|ok|okay|now|hey|so|orbit|godview|i want you to|id like you to|i(?:m| am) trying to|help me(?: to)?|try to|is there a way to|i cant|i can not|i cannot) (?:please |just )?)+",m=>Regex.IsMatch(m.Value,"\\bi can(?:t|not| not) $")?"fix ":"");
        q=Regex.Replace(q,"\\bwindows (?:10|11|7|8)\\b","windows");
        if(q.Split(' ').Length is <2 or >16)return null;
        // Someone else's computer, talk, a condition, a second request or words to pass on. The long way sorts these.
        if(Regex.IsMatch(q,"^(?:what|whats|who|when|where|why|how|which|does|do|did|is|are|was|should|if|search for|google|type|write|send|tell|say|email|message|text|remember|remind|translate|watch|read|explain|dont|never|play (?:a|the|some|my)|open (?:a|the|my) (?:file|document|folder|video|song))\\b") ||
            Regex.IsMatch(q,"\\b(?:instead(?! of)|not as|unless|and then|then|article|tutorial|youtube|movie|his|her|their|friends?|moms?|dads?|yesterday|used to|was|were|would|should|tomorrow|tonight|in (?:a|an|one|two|five|ten|\\d+) (?:minutes?|hours?)|phones?|iphone|android|tv|car|ipad|mac|macbook|printer paper|selected|highlighted|paragraph|sentence|cells?|column|slides?)\\b") ||
            asks && WindowsControl.OnlyAsks(text))return null;
        if(!Regex.IsMatch(q,Wish) && !Regex.IsMatch(q,Trouble))return null;
        bool pc=Regex.IsMatch(q,"\\b(?:windows|pc|computers?|laptops?|system)\\b");
        try{
            Row? best=null;
            foreach(var r in All.Value)
                if((!r.Shared || !inBrowser || pc) && (best==null || r.Needs.Length>best.Needs.Length) && r.Needs.All(n=>n.IsMatch(q)) && r.Not?.IsMatch(q)!=true)best=r;
            // "Bluetooth instead of Wi-Fi" names two things. A page can be the wrong one, a switch can't.
            return best==null || q.Contains("instead of",StringComparison.Ordinal) && !best.Where.StartsWith("ms-settings:",StringComparison.Ordinal)?null:best.Where;
        }
        catch(RegexMatchTimeoutException){return null;}
    }
}

public partial class Popup
{
    /// <summary>The last look before the AI model, when none of the direct ways knew the words.</summary>
    async Task<string?> WindowsWordsTurn(string q,IntPtr target,CancellationToken token)
    {
        if(Intent.IsDiscussion(q) || WindowsWords.Read(Actions.CommandText(q),Desktop.Browser(target)) is not {} where)return null;
        // The same words with their usual name. They never come here a second time, because a direct way knows them.
        if(!where.StartsWith("ms-settings:",StringComparison.Ordinal))return WindowsWords.Read(where,false)==where && where==q?null:await WindowsTurn(where,target,nothingOpen,token);
        if(WindowsSettings.Pages.Value.FirstOrDefault(p=>p.Uri==where) is not {} page)return null;
        await AllowWindowsStep(q,"Open "+page.Title+" in Settings?","Open",token);
        if(!await PageSeen(page.Title,token))return "You’re using the page that is open, so I didn’t open "+page.Title+".";
        windows.OpenPage(page.Uri);PageShown();
        return WindowsSettings.Opening(new(page,true));
    }
}
