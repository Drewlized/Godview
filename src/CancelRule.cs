using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>A field in the box and what stands in it.</summary>
internal sealed record CancelField(string Name,string Text,bool ReadOnly);
/// <summary>When Cancel only throws a box away. Told from what the box shows, never from the name of the button alone.</summary>
internal static class CancelRule
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Beside=new(@"^(?:ok|okay|save(?: as)?|apply|open|print)$",Opt),
        // Then Cancel can end something outside the box.
        Costs=new(@"\b(?:orders?|ordered|book(?:ed|ing|ings)|reserv\w*|pay|paid|pays|payments?|purchas\w*|buy|bought|checkout|subscri\w*|memberships?|plan|trial|appointments?|meetings?|events?|flights?|trips?|rides?|tickets?|deliver\w*|shipments?|refunds?|donat\w*|bids?|transfers?|transactions?|invoices?|accounts?|contracts?|calls?|install\w*|uninstall\w*|set ?up|updat\w*|upgrad\w*|download\w*|upload\w*|copying|moving|deleting|formatting|burning|scann\w*|restor\w*|backup|back(?:ing)? up|in progress|remaining)\b|\p{Sc} ?\d|\d ?\p{Sc}",Opt),
        // A job that is still running: how far it is, how long it takes, or what it is doing.
        Runs=new(@"\b\d[\d,.]* ?(?:of|/) ?\d|\d ?%|\b(?:seconds?|minutes?|hours?|mins?|secs?) (?:left|to go)\b|\b(?:time left|elapsed|eta)\b|\b\d{1,3}:\d\d\b|\b\w{2,}ing\b.*(?:…|\.\.\.)|^(?:render|encod|export|import|send|receiv|synchroni[sz]|sync|extract|compress|convert|check|verify|process|sav|load|generat|analy[sz])ing (?:the |your |all )?(?:files?|folders?|archives?|disks?|drives?|videos?|audio|frames?|messages?|mails?|emails?|data|changes|images?|pictures?|items?)\b",Opt),
        RunsTitle=new(@"^\w{2,}ing [\w“""']",Opt),FileName=new(@"^file ?name:?$",Opt),
        Asks=new(@"^(?:please )?(?:(?:click|press|hit|push|tap)(?: on)? (?:the )?)?cancel(?: button)?(?: please)?$",Opt);
    static string Bare(string name)=>name.Replace("&","").TrimEnd('.','…',' ').Trim();
    /// <summary>More than this in a field is work that a word heard wrong must not throw away.</summary>
    internal const int MuchText=100;
    /// <param name="buttons">Only those that can be pressed now.</param>
    internal static bool OnlyClosesTheBox(string title,string[] buttons,string[] words,CancelField[]? fields=null)=>
        buttons.Any(b=>Beside.IsMatch(Bare(b))) && !words.Append(title).Any(w=>Costs.IsMatch(w) || Runs.IsMatch(w)) && !RunsTitle.IsMatch(title.Trim()) &&
        // The name for a file is quickly said again, and says nothing about the box.
        !(fields??[]).Any(f=>!FileName.IsMatch(Bare(f.Name)) && (f.ReadOnly?Costs.IsMatch(f.Text) || Runs.IsMatch(f.Text):f.Text.Trim().Length>MuchText));
    internal static bool Asked(string words)=>Asks.IsMatch(words.Trim().TrimEnd('.','!'));
}
