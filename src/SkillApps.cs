using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>An app or website that skills may be about.</summary>
/// <param name="Said">What people call it, as a pattern in lower case.</param>
/// <param name="Process">Its programs. Empty for a website.</param>
/// <param name="Site">Its pages in a browser, matched against host and path. Null when there is none.</param>
/// <param name="Launch">The name the app list knows it by. Empty when it can't be started that way.</param>
/// <param name="Home">The address that opens the website.</param>
/// <param name="Waits">All of its skills are off until a first run. Until then the app counts as one that GODVIEW does not know.</param>
internal sealed record SkillApp(string Id,string Name,string Said,string[] Process,string? Site,string Launch="",string Home="",bool Waits=false);

/// <summary>
/// Where skills may act. This list is code on purpose: a skill file can name an entry here,
/// but it can't add a program, a website or an address of its own.
/// </summary>
internal static class SkillApps
{
    internal static readonly string[] Browsers=["chrome","msedge","brave","firefox","vivaldi","opera"];
    internal static readonly SkillApp[] All=[
        new("youtube","YouTube","youtube|you tube",[],@"^(?:www\.|m\.)?youtube\.com(?:/|$)|^myactivity\.google\.com/product/youtube(?:/|$)","","https://www.youtube.com/"),
        new("gmail","Gmail","gmail|google mail|g mail",[],@"^mail\.google\.com(?:/|$)","","https://mail.google.com/"),
        new("docs","Google Docs","google docs?|gdocs?|docs",[],@"^docs\.google\.com/document(?:/|$)","","https://docs.google.com/document/u/0/"),
        new("spotify","Spotify","spotify",["spotify"],@"^open\.spotify\.com(?:/|$)","Spotify"),
        new("discord","Discord","discord",["discord","discordptb","discordcanary"],@"^(?:ptb\.|canary\.)?discord\.com/(?:app|channels)(?:/|$)","Discord"),
        new("whatsapp","WhatsApp","whatsapp|whats app",["whatsapp","whatsapp.root"],@"^web\.whatsapp\.com(?:/|$)","WhatsApp"),
        new("outlook","Outlook","outlook|new outlook",["olk"],@"^outlook\.(?:live|office|office365|cloud\.microsoft)\.com/|^outlook\.cloud\.microsoft/","Outlook"),
        new("word","Word","word|microsoft word|ms word",["winword"],null,"Word"),
        new("excel","Excel","excel|microsoft excel|ms excel",["excel"],null,"Excel"),
        new("powerpoint","PowerPoint","power ?point|microsoft power ?point|ppt",["powerpnt"],null,"PowerPoint"),
        new("explorer","File Explorer","file explorer|windows explorer|explorer",["explorer"],null,"File Explorer"),
        new("settings","Windows Settings","windows settings|settings|windows|windows 11",["systemsettings"],null,"Settings"),
        new("obs","OBS","obs|obs studio|o b s",["obs64","obs32"],null,"OBS Studio"),
        new("steam","Steam","steam",["steam","steamwebhelper"],null,"Steam"),
        new("zoom","Zoom","zoom|zoom meetings?|zoom workplace",["zoom"],null,"Zoom Workplace"),
        new("teams","Teams","(?:microsoft |ms )?teams",["ms-teams","teams"],@"^teams\.(?:microsoft|live)\.com(?:/|$)|^teams\.cloud\.microsoft(?:/|$)","Microsoft Teams"),
        new("chrome","Chrome","(?:google )?chrome",["chrome"],null,"Google Chrome"),
        new("edge","Edge","(?:microsoft |ms )?edge",["msedge"],null,"Microsoft Edge"),
        new("firefox","Firefox","(?:mozilla )?firefox|fire fox",["firefox"],null,"Firefox"),
        new("vlc","VLC","vlc(?: media)?(?: player)?|v l c",["vlc"],null,"VLC media player"),
        new("audacity","Audacity","audacity",["audacity"],null,"Audacity"),
        new("calculator","Calculator","calculator|calc",["calculatorapp"],null,"Calculator"),
        new("mediaplayer","Media Player","media player|windows media player",["microsoft.media.player"],null,"Media Player"),
        new("notepad","Notepad","notepad|note pad",["notepad"],null,"Notepad"),
        new("npp","Notepad++","notepad ?(?:\\+\\+|plus plus)|note pad plus plus",["notepad++"],null,"Notepad++"),
        new("paint","Paint","paint|ms paint|microsoft paint",["mspaint"],null,"Paint"),
        new("photos","Photos","photos|photos app|microsoft photos",["photos","microsoft.photos"],null,"Photos"),
        new("snipping","Snipping Tool","snipping tool|snip tool|snip and sketch",["snippingtool"],null,"Snipping Tool"),
        new("photoshop","Photoshop","(?:adobe )?photoshop|photo shop",["photoshop"],null,"Adobe Photoshop"),
        new("illustrator","Illustrator","(?:adobe )?illustrator",["illustrator"],null,"Adobe Illustrator"),
        new("premiere","Premiere Pro","(?:adobe )?premiere pro|adobe premiere",["adobe premiere pro","adobe premiere"],null,"Adobe Premiere Pro"),
        new("resolve","DaVinci Resolve","da ?vinci resolve",["resolve"],null,"DaVinci Resolve"),
        new("blender","Blender","blender|blender 3d",["blender"],null,"Blender"),
        new("handbrake","HandBrake","hand ?brake",["handbrake"],null,"HandBrake"),
        new("aftereffects","After Effects","(?:adobe )?after ?effects",["afterfx"],null,"Adobe After Effects",Waits:true),
        new("krita","Krita","krita",["krita"],null,"Krita",Waits:true),
        new("clipchamp","Clipchamp","(?:microsoft )?clip ?champ",["clipchamp"],@"^app\.clipchamp\.com(?:/|$)","Microsoft Clipchamp",Waits:true),
        // Only an open design. The rest of the site is the account, the shop and other people's templates.
        new("canva","Canva","canva",["canva"],@"^www\.canva\.com/design/","Canva",Waits:true),
        new("photopea","Photopea","photo ?pea",[],@"^www\.photopea\.com/?$","","https://www.photopea.com/",Waits:true),
        new("gimp","GIMP","gimp",["gimp","gimp-3","gimp-3.0","gimp-3.2","gimp-2.10"],null,"GIMP"),
    ];
    internal static SkillApp? Find(string id)=>All.FirstOrDefault(a=>a.Id==id);

    /// <summary>What is in front, closest first: the website, then the browser that shows it.</summary>
    /// <param name="all">Also apps that wait for their first run.</param>
    internal static string[] InFront(string process,string title,string address,bool all=false)
    {
        process=process.ToLowerInvariant();
        var found=new List<string>();
        if(Browsers.Contains(process) && Place(address) is {} place)
            found.AddRange(All.Where(a=>a.Site!=null && Regex.IsMatch(place,a.Site,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).Select(a=>a.Id));
        // Windows Settings is drawn by a program that hosts many store apps.
        if(process=="applicationframehost" && title.Trim()=="Settings")found.Add("settings");
        if(process=="applicationframehost" && title.Trim()=="Calculator")found.Add("calculator");
        if(process=="applicationframehost" && Regex.IsMatch(title.Trim(),@"^(?:.* - )?Media Player$"))found.Add("mediaplayer");
        found.AddRange(All.Where(a=>a.Process.Contains(process)).Select(a=>a.Id));
        return found.Where(id=>all || Everything || !Find(id)!.Waits).ToArray();
    }
    static readonly bool Everything=Environment.GetEnvironmentVariable("ORBIT_SKILLS")=="1";
    static string? Place(string address)=>Uri.TryCreate(address,UriKind.Absolute,out var u) && u.Scheme=="https" && u.UserInfo=="" && u.IsDefaultPort?u.Host+u.AbsolutePath:null;

    // Pages that only show something. The one that makes a document is what the person asked for, and is not kept if left empty.
    static readonly Regex Pages=new(@"^https://(?:"+
        @"www\.youtube\.com/(?:|feed/(?:history|subscriptions|you|playlists|library)|playlist\?list=(?:WL|LL)|results\?search_query=(?<q>[^&#\s]+)|account_(?:notifications|playback|privacy)|account)|"+
        @"myactivity\.google\.com/product/youtube|"+
        @"mail\.google\.com/(?:|mail/u/0/#(?:inbox|starred|snoozed|sent|drafts|imp|scheduled|all|spam|trash|settings/(?:general|labels|filters|inbox|accounts|chat|fwdandpop|offline|oldthemes)|search/(?<q>[^&#\s]+)))|"+
        @"docs\.google\.com/document/(?:u/0/|create)"+
        @")\z",RegexOptions.CultureInvariant);
    // Steam's own links. Only these: others install, remove or start a game. The two pages under url only show the account and the profile.
    static readonly Regex Steam=new(@"^steam://(?:open/(?:downloads|friends|games|settings|bigpicture|news)|settings/(?:account|friends|interface|ingame|downloads|voice)|url/(?:StoreAccount|SteamIDEditPage))\z",RegexOptions.CultureInvariant);
    /// <summary>A start page is one of these addresses or a page from the app's own list of Windows settings.</summary>
    internal static bool Allowed(string go,Func<string,bool> settingsPage)=>
        go.StartsWith("ms-settings:",StringComparison.Ordinal)?settingsPage(go):go.Length<=1200 && (Pages.IsMatch(go) || Steam.IsMatch(go));
    // The person's words become one encoded value. They can't change where the address leads.
    internal static string Address(string go,IReadOnlyDictionary<string,string> values)=>
        Regex.Replace(go,@"\{([a-z0-9_]+)\}",m=>values.TryGetValue(m.Groups[1].Value,out var v)?Uri.EscapeDataString(v):m.Value);
}
