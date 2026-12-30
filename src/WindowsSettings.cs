using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Maps a spoken request to one Windows Settings page. Pure code: it never opens anything.
/// The whole request must be explained by one page name. "Chrome privacy settings" or
/// "open YouTube settings" therefore never becomes a Windows page.
/// </summary>
internal static class WindowsSettings
{
    internal sealed record Page(string Uri,string Title,string[] Phrases,string Needs);
    internal sealed record Request(Page Page,bool Changes);

    internal static readonly Lazy<Page[]> Pages=new(()=>{
        using var stream=typeof(WindowsSettings).Assembly.GetManifestResourceStream("settings.tsv")
            ??throw new InvalidOperationException("The Windows settings list is missing.");
        using var reader=new StreamReader(stream);
        return Load(reader.ReadToEnd());
    });

    internal static Page[] Load(string tsv)=>tsv.Split('\n').Skip(1).Select(x=>x.TrimEnd('\r')).Where(x=>x.Length>0)
        .Select(x=>x.Split('\t')).Select(c=>c.Length==4 && c[0].StartsWith("ms-settings:",StringComparison.Ordinal)
            ?new Page(c[0],c[1],c[2].Split('|'),c[3])
            :throw new FormatException("Unexpected settings row: "+string.Join(" / ",c))).ToArray();

    internal static string Words(string s)=>Regex.Replace(Regex.Replace(s.ToLowerInvariant().Replace("’","'").Replace("'",""),@"[^\p{L}\p{N}]+"," ").Trim(),
        @"\b(?:wi fi|why fi)\b","wifi").Replace("blue tooth","bluetooth");

    /// <summary>Drops hesitation and politeness around a request. It never removes a condition or a negation.</summary>
    internal static string RequestWords(string cmd){
        string q=Regex.Replace(Words(cmd),@"^(?:(?:um+|uh+|oh|er+|please|just|mind|do you mind|would you mind|can we|could we|i want to|i would like to|id like to|i need to|lets) )+","");
        q=Regex.Replace(q,@"^(open|turn|switch|show|chang|adjust|enabl|disabl|paus|resum|skipp|dimm|sett|mak|lower|rais|increas|decreas|reduc|renam|add|uninstall)ing ",m=>m.Groups[1].Value switch{
            "chang"=>"change ","enabl"=>"enable ","disabl"=>"disable ","paus"=>"pause ","resum"=>"resume ","skipp"=>"skip ","dimm"=>"dim ","sett"=>"set ","mak"=>"make ",
            "rais"=>"raise ","increas"=>"increase ","decreas"=>"decrease ","reduc"=>"reduce ","renam"=>"rename ",var same=>same+" "});
        q=Regex.Replace(q,@" (?:a little bit|a little|a bit|slightly)(?= |$)","");
        return Regex.Replace(q,@"(?: (?:again|please|now|for me|thanks|thank you))+$","");
    }

    // Without the word "settings", these names mean an app, a part of the desktop,
    // or something in the current app. Leave them to the existing routes.
    static readonly HashSet<string> OpenIsSomethingElse=new(){
        "captions","live captions","colors","scale","language","location","region","recovery","family","storage","fonts","themes","background",
        "start menu","taskbar","battery","narrator","magnifier","screen reader","on screen keyboard","game bar","phone link","remote desktop",
        "windows security","windows defender","antivirus","notifications","uninstall","activation","autoplay","auto play","voice access",
        "print queue","scanner","printer","printers","radios","resolution","captures","lock screen","screen saver","wallpaper","multitasking","hertz"};
    static readonly HashSet<string> ChangeIsSomethingElse=new(){
        "captions","live captions","caption style","colors","scale","language","location","region","recovery","family","storage","fonts","themes","background",
        "battery","printer","printers","scanner","autoplay","auto play","uninstall","activation","wifi","bluetooth","start menu","captures"};
    // On a website these usually name the site's own page.
    static readonly HashSet<string> WebsiteNames=new(){
        "privacy","privacy and security","notifications","notification","notification access","language","location","account","info","captions","caption style","colors","themes",
        "dark mode","light mode","change password","sound","audio","speaker","date","time","camera","microphone","mic","family","storage","background","region","sync"};
    static readonly Regex Filler=new(@"\b(?:settings?|options?|preferences?|page|menu|panel|windows|the|my|this|a|an|in|for|of|to|system)\b");
    static string Key(string phrase)=>Regex.Replace(Filler.Replace(phrase," "),@"\s+"," ").Trim();

    const string Open=@"^(?:open|show me|show|go to|take me to|launch|start|bring up|pull up|get me to|find|where is|wheres) (?:the |my )?";
    const string Change=@"^(?:change|adjust|configure|manage|set up|edit|turn on|turn off|switch on|switch off|enable|disable|where do i change|where can i change|where do i find|where can i find) (?:the |my )?";
    const string Verb=@"^(?:change|rotate|switch|rename|add|uninstall|remove|repair|reset|forget|share|pair|test|make|turn|stop|clean|free|set|link|connect|sync|activate|let|hide) \w";

    /// <param name="cmd">The person's own words after Actions.CommandText. Never model output or screen text.</param>
    internal static Request? Parse(string cmd,bool inBrowser,IReadOnlyList<Page>? pages=null)
    {
        if(cmd.Length>110 || cmd.IndexOfAny(new[]{'"','“','”','\n','\r'})>=0)return null;
        pages??=Pages.Value;
        string q=RequestWords(cmd);
        if(Regex.IsMatch(q,@"\b(?:dont|do not|never|not|without|instead|and then|then|if|unless|example|tutorial|article|video)\b"))return null;
        bool pc=Regex.IsMatch(q,@"\b(?:windows|pc|computer)\b");
        var exact=Unique(pages,f=>Words(f)==q);
        if(exact!=null && Regex.IsMatch(q,Verb) && !(inBrowser && !pc && WebsiteNames.Contains(Key(q))))return new(exact,true);

        var open=Regex.Match(q,Open);
        var change=open.Success?Match.Empty:Regex.Match(q,Change);
        string rest=open.Success?q[open.Length..]:change.Success?q[change.Length..]:q;
        // "Turn night light on" is the same request as "turn on night light".
        if(!open.Success && !change.Success){
            var around=Regex.Match(q,@"^(?:turn|switch) (?:the |my )?(.+) (?:on|off)$");
            if(around.Success){rest=around.Groups[1].Value;change=around;}
        }
        bool named=Regex.IsMatch(rest,@"\b(?:settings?|options|preferences)\b");
        if(!open.Success && !change.Success && !named)return null;
        string key=Key(rest);
        if(key.Length==0)return null;
        if(inBrowser && !pc && WebsiteNames.Contains(key))return null;
        if(named){
            var page=Unique(pages,f=>Key(Words(f))==key)??Unique(pages.Where(p=>Key(Words(p.Title))==key).ToArray(),_=>true);
            return page==null?null:new(page,change.Success);
        }
        if((open.Success?OpenIsSomethingElse:ChangeIsSomethingElse).Contains(rest))return null;
        var match=Unique(pages,f=>Words(f)==rest);
        return match==null?null:new(match,change.Success);
    }
    static Page? Unique(IReadOnlyList<Page> pages,Func<string,bool> fits){
        var found=pages.Where(p=>p.Phrases.Any(fits)).Take(2).ToArray();
        return found.Length==1?found[0]:null;
    }

    internal static string Opening(Request request)=>"Opening "+request.Page.Title+" in Settings."+
        (request.Changes?" I haven’t changed anything. The control is on that page.":"")+
        (request.Page.Needs.Length>0?" If Windows shows a different page, this PC may not support it.":"");
}
