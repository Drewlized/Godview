using System.Linq;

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
}
