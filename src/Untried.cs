using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// A task that GODVIEW knows, but whose steps never ran in the real program. Waiting for the AI model does not make it safer, because the
/// model knows less about it. So what only shows, opens or finds something is done at once, one checked step after the other. A single
/// press that reaches other people or can't be taken back is asked about, by its real name. Everything else goes the way it went before.
/// </summary>
internal static class Untried
{
    internal enum Way{
        /// <summary>As before: the model, with its questions.</summary>
        Before,
        /// <summary>The steps only show, open or find something.</summary>
        Show,
        /// <summary>One button, asked about first and only while it shows, or a page about the account or money, which is only opened.</summary>
        Ask}

    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // What the skill says that it does. Its title is its name, the way a button has one.
    static readonly Regex Looks=new(@"^(?:open|see|show|find|search|pick|select|go to|attach|change the size|make everything)\b",Opt),
        // "Open the filters" also answers to "add a noise gate". Opening is then only the beginning, and "Done." would be wrong.
        Opens=new(@"^(?:open|show or hide)\b",Opt),
        Wants=new(@"^(?:(?:hey|ok|okay|now|so|and|then|please|just|quickly|(?:can|could|will|would) you|i(?: want|'d like| would like| need) (?:you )?to|let'?s|go ahead and)[, ]+)*(?:open|show|hide|toggle|see|view|display|bring|pull|go|get|take|find|search|browse|look|check|jump|switch|close|what|what's|where|who|who's|which|how|did|is|are|play me)\b",Opt);
    // Seeing downloads or messages changes nothing. A page about these is still left to the person.
    static bool Personal(string title,bool page=false)=>Desktop.PointsTo(title) is var risk && (risk is "money" or "a call" or "a secret" or "signing in" or "signing" or "a press that counts" || !page && risk=="sharing");
    // Buttons with one name in two lists ("Add") need more than their name. The window behind it was never seen either.
    static bool Plain(KnownStep s)=>s is {Do:KnownDo.Press,Match:"",In:"",Name.Length:>0} && s.Name!.All(n=>!n.Contains('{') && Desktop.PointsTo(n) is "" or "a device" && !Desktop.LastingEffect(n) && !Desktop.UnclearCommand(s.Role,n));

    // Ctrl+S lists the slides during a show. Outside of one, the same key saves the file.
    internal static Way Of(Skill skill,SkillMode mode,string said)
    {
        if(mode!=SkillMode.Do || skill.Tested!="none" || skill.UsesMouse)return Way.Before;
        if(skill.Go!="")return skill.Steps.Length==0 && !skill.Go.Contains('{') && skill.Go.StartsWith("steam://",StringComparison.Ordinal) ?Personal(skill.Do,true)?Way.Ask:Way.Show:Way.Before;
        if(skill.Steps is [{Do:KnownDo.Press,Match:"",In:"",Name.Length:>0} one] && one.Name!.All(n=>!n.Contains('{')) && (Desktop.PointsTo(skill.Do)!="" || !Plain(one)))return Way.Ask;
        var acts=skill.Steps.Where(s=>s.Do is not (KnownDo.Yours or KnownDo.Wait)).ToArray();
        if(acts.Length==0 || skill.Steps.Any(s=>s.Do is KnownDo.Set or KnownDo.Double or KnownDo.Right) || Personal(skill.Do))return Way.Before;
        if(!acts.All(s=>s.Do==KnownDo.Press?Plain(s):s.Do==KnownDo.Fill?Regex.IsMatch(skill.Do,"^(?:find|search)",Opt):s.Key is not ("Enter" or "Space" or "Ctrl+S")))return Way.Before;
        // The last step is the person's, and it says what is left to do. Until then something was only opened.
        if(skill.Steps[^1].Do==KnownDo.Yours)return acts.Any(s=>s.Do==KnownDo.Press && s.Name!.Any(Changes))?Way.Before:Way.Show;
        return Looks.IsMatch(skill.Do) && !acts.Any(s=>s.Do==KnownDo.Press && s.Name!.Any(Changes)) && (!Opens.IsMatch(skill.Do) || Wants.IsMatch(said.Replace('\u2019','\'').Trim()))?Way.Show:Way.Before;
    }
    static bool Changes(string name)=>Desktop.Says(name)=="a change";
    /// <summary>One key that shows a thing and hides it again. Without a button that tells which, the answer has to say so.</summary>
    internal static bool BothWays(Skill skill)=>skill.Steps is [{Do:KnownDo.Key}] && skill.Do.StartsWith("Show or hide",StringComparison.Ordinal);
}
