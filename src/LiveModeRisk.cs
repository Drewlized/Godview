using System.Text.RegularExpressions;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>
    /// What live mode never presses. It is the rule for every other click, except that "Start", "Stop" and the like are fine
    /// here: the person names them, or agrees to them on the card.
    /// </summary>
    internal static bool LiveRisk(string name)=>!LiveOrdinary.IsMatch(Regex.Replace(PlainLabel(name),@"[^\p{L}\p{N})]+$","")) && LastingEffect(name);
    static readonly Regex LiveOrdinary=new(@"^(?:start|stop|begin|continue|proceed|play|pause|yes|no|call|follow)(?: (?:now|again|here|game|round|level|quiz|test|enter|space|esc|\p{L}))?$",Meaning);
}
