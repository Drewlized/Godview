using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal static class OnePress
{
    /// <summary>
    /// A skill that never ran in its app, but is one press that can be taken back, or that only opens something. It counts only for a
    /// clear request, and only while exactly one button with exactly that name shows in that app. The shared rules say what is harmless:
    /// whatever sends, calls, joins, leaves, buys, deletes or touches an account goes the way it went before.
    /// </summary>
    internal static bool May(Skill skill,SkillMode mode)=>mode==SkillMode.Do && skill.Go=="" &&
        skill.Steps is [{Do:KnownDo.Press or KnownDo.Set,Match:"",Maybe:false,Name.Length:>0} press] && (press.Do==KnownDo.Set && press.On!=null || press.Then is {Unsure:false}) &&
        press.Name!.All(n=>!n.Contains('{') && Desktop.PointsTo(n)=="" && (!Desktop.LastingEffect(n) || press.Do==KnownDo.Set && n=="Mute") && !Desktop.UnclearCommand("Button",n)) &&
        // "Mute" alone doesn't say what it silences, so the shared rules keep it apart. In a skill for this app that is known, and the switch shows its state.
        // The microphone is a device, and its switch turns back.
        Desktop.PointsTo(skill.Do) is "" or "a device";

    const string Kindly=@"^(?:(?:hey|ok|okay|now|so|and|then|please|just|quickly|(?:can|could|will|would) you|i(?: want|'d like| would like| need) (?:you )?to|let'?s|go ahead and)[, ]+)*";
    static readonly Regex Shows=new(Kindly+@"(?:open|show|see|view|display|bring|pull|go|get|return|leave|exit|back|turn|switch|play)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        Switches=new(Kindly+@"(?:turn|switch|shut|put|start|stop|mute|unmute|deafen|undeafen|kill|cut|silence|play|hear|let me hear)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        // Asks the person or this program something, and wants no switch pressed.
        Wonders=new(@"^(?:(?:hey|ok|okay|so|and)[, ]+)*(?:can|could|do|did|will|would) you (?:still |even |really )?hear\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>
    /// The one press has to be all that was asked. "Make this video smaller" and "add a noise gate" are whole jobs that only begin with
    /// opening a page, so "Done." after it would be wrong. A switch needs its verb: "mic back on" may be a remark, and people can hear it.
    /// </summary>
    internal static bool Whole(string said,Skill skill)=>said.Replace('\u2019','\'').Trim() is var q &&
        (skill.Steps is [{Do:KnownDo.Set}]?Switches.IsMatch(q) && !Wonders.IsMatch(q):Shows.IsMatch(q));
}
