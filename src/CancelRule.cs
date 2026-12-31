using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>When Cancel only throws a box away. Told from what the box shows, never from the name of the button alone.</summary>
internal static class CancelRule
{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Beside=new(@"^(?:ok|okay|save(?: as)?|apply|open|print)$",Opt),
        // Then Cancel can end something outside the box.
        Costs=new(@"\b(?:orders?|ordered|book(?:ed|ing|ings)|reserv\w*|pay|paid|pays|payments?|purchas\w*|buy|bought|checkout|subscri\w*|memberships?|plan|trial|appointments?|meetings?|events?|flights?|trips?|rides?|tickets?|deliver\w*|shipments?|refunds?|donat\w*|bids?|transfers?|transactions?|invoices?|accounts?|contracts?|calls?|install\w*|uninstall\w*|set ?up|updat\w*|upgrad\w*|download\w*|upload\w*|copying|moving|deleting|formatting|burning|scann\w*|restor\w*|backup|back(?:ing)? up|in progress|remaining)\b|\p{Sc} ?\d|\d ?\p{Sc}",Opt),
        Asks=new(@"^(?:please )?(?:(?:click|press|hit|push|tap)(?: on)? (?:the )?)?cancel(?: button)?(?: please)?$",Opt);
    static string Bare(string name)=>name.Replace("&","").TrimEnd('.','…',' ').Trim();
    internal static bool OnlyClosesTheBox(string title,string[] buttons,string[] words)=>
        buttons.Any(b=>Beside.IsMatch(Bare(b))) && !words.Append(title).Any(w=>Costs.IsMatch(w));
    internal static bool Asked(string words)=>Asks.IsMatch(words.Trim().TrimEnd('.','!'));
}
