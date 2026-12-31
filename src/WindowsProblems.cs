using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Recognizes a Windows problem and walks through its fixes one step at a time. Pure code.
/// A step that interrupts, closes or deletes something is only a question until the person agrees.
/// </summary>
internal static class WindowsProblems
{
    internal sealed record Step(string Do,string Risk,bool Ask,string? Warn,string? How,string? Page,string? Act){
        // Anything GODVIEW would change itself asks, whatever the list says.
        internal bool AsksFirst=>Ask || Act!=null || Risk!="reversible";
    }
    internal sealed record Problem(string Id,string Title,Regex[] Match,string[] Read,string Done,Step[] Steps);

    const string Bad=@"(?:(?:isnt|is not|arent|are not|not|wont|will not|doesnt|does not|dont|do not|cant|cannot|stopped|quit|never|barely|no longer) (?:\w+ )?(?:work|works|working|connect|connects|connecting|connected|load|loading|respond|responding|turning on|turn on)|(?:is|are|s) (?:\w+ )?(?:broken|dead|down|stuck|out|messed up|acting up)|keeps? (?:\w+ )?(?:dropping|disconnecting|cutting out|going out|failing|stopping)|died)\b";
    const string Fix=@"\b(?:fix|repair|troubleshoot|help (?:me )?(?:with|fix)|whats wrong with)(?: the| my| our| this)?";

    internal static readonly Lazy<Problem[]> All=new(()=>{
        using var stream=typeof(WindowsProblems).Assembly.GetManifestResourceStream("windows-problems.json")
            ??throw new InvalidOperationException("The Windows problem list is missing.");
        return Load(stream);
    });
    internal static Problem[] Load(Stream json)
    {
        using var doc=JsonDocument.Parse(json);
        static string? Text(JsonElement e,string name)=>e.TryGetProperty(name,out var v)?v.GetString():null;
        static string Need(JsonElement e,string name)=>Text(e,name) is {Length:>0} s?s:throw new FormatException("Missing "+name);
        return doc.RootElement.EnumerateArray().Select(p=>new Problem(Need(p,"id"),Need(p,"title"),
            p.GetProperty("match").EnumerateArray().Select(m=>new Regex(m.GetString()!.Replace("{bad}",Bad).Replace("{fix}",Fix),RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100))).ToArray(),
            p.GetProperty("read").EnumerateArray().Select(r=>r.GetString()!).ToArray(),Need(p,"done"),
            p.GetProperty("steps").EnumerateArray().Select(s=>{
                string risk=Need(s,"risk");
                if(risk is not("reversible" or "interrupts" or "destructive" or "system" or "access"))throw new FormatException("Unknown risk "+risk);
                bool ask=s.GetProperty("ask").GetBoolean();
                if((ask || risk!="reversible") && Text(s,"warn")==null)throw new FormatException("A step that asks needs a warning.");
                return new Step(Need(s,"do"),risk,ask,Text(s,"warn"),Text(s,"how"),Text(s,"page"),Text(s,"act"));
            }).ToArray())).ToArray();
    }

    /// <param name="cmd">The person's own words after Actions.CommandText. Never model output or screen text.</param>
    internal static Problem? Match(string cmd)
    {
        if(cmd.Length>120 || cmd.IndexOfAny(new[]{'"','“','”','\n','\r'})>=0)return null;
        string q=WindowsSettings.RequestWords(cmd);
        // "Why isn't my wifi working" reports the same problem as "my wifi isn't working".
        q=Regex.Replace(q,@"^why (isnt|arent|wont|doesnt|dont|cant) (?:my |the )?(.{2,30}?) (work|working|connect|connecting|open|opening|print|printing|update|start|showing|showing up|responding|turning on)$","$2 $1 $3");
        q=Regex.Replace(q,@"^why (is|are) (?:my |the )?(\w+(?: monitor)?) (.+)$","$2 $1 $3");
        if(Regex.IsMatch(q,@"^(?:search|google|play|watch|type|write|send|email|message|text|tell|say|copy|open|draw|translate|remember)\b") ||
           Regex.IsMatch(q,@"\b(?:explain|how does|what does|what is a|who|article|video|song|story|movie|lyrics|if|unless|example|used to|yesterday|last (?:week|year|month)|was|were|wasnt|fixed|would|should|his|her|their|friend|friends|dont (?:fix|help)|never mind)\b"))return null;
        if(Regex.IsMatch(q,@"\b(?:food|pizza|chicken|meat|fish|lake|river|pipes?|water|ground|shoulder|account|funds|assets|wages|prices?)\b.*\bfrozen\b"))return null;
        try{return All.Value.FirstOrDefault(p=>p.Match.Any(m=>m.IsMatch(q)));}
        catch(RegexMatchTimeoutException){return null;}
    }

    internal enum Answer{None,Yes,No,Next,Fixed,Done,Repeat,Close}
    internal static Answer Read(string cmd,bool asking)
    {
        string q=WindowsSettings.Words(cmd);
        if(Regex.IsMatch(q,@"^(?:close|end|stop|quit|cancel) (?:the |this )?(?:checklist|fix|fixing|steps|troubleshooting)$|^forget it$"))return Answer.Close;
        if(Regex.IsMatch(q,@"^(?:repeat(?: that| the step| it)?|say (?:that|it) again|what was that|which step)$"))return Answer.Repeat;
        if(asking && WindowsControl.YesNo(cmd) is bool yes)return yes?Answer.Yes:Answer.No;
        if(Regex.IsMatch(q,@"^(?:its |it is |all )?(?:fixed|solved|working|good)(?: now)?$|^(?:yes )?(?:it|that|this) (?:works|worked|helped|did|fixed it|did it)(?: now)?$|^(?:yes|yeah|yep) (?:its|it is) (?:fixed|working)(?: now)?$"))return Answer.Fixed;
        if(Regex.IsMatch(q,@"^(?:(?:go to |whats )?(?:the )?next(?: step| one| fix)?|skip(?: it| this| that)?|(?:no )?(?:it |that )?(?:still )?(?:didnt|doesnt|did not|does not) (?:help|work|fix it)|(?:no )?(?:its )?(?:still )?not (?:working|fixed)|still (?:broken|nothing|the same|no sound|down|slow|frozen|stuck)|what else|keep going|continue(?: the fix)?|no luck)$"))return Answer.Next;
        if(asking)return Answer.None;
        if(WindowsControl.Heard(cmd))return Answer.Done;
        return WindowsControl.YesNo(cmd) switch{
            // "Okay" only says the step was heard. A plain yes follows "does it work now?".
            true=>Regex.IsMatch(q,@"^(?:yes|yeah|yep|yup)$")?Answer.Fixed:Answer.Done,
            false=>Answer.Next,
            _=>Regex.IsMatch(q,@"^(?:done|did it|did that|i did(?: it| that)?|finished|its done|okay done|ok done)$")?Answer.Done:Answer.None};
    }
}

/// <summary>What to say, and the one step that may now run. Nothing runs when Run is null.</summary>
internal sealed record FixTurn(string Text,WindowsProblems.Step? Run=null,bool Ended=false);

/// <summary>The place in one problem's list. It holds no window, device or model.</summary>
internal sealed class WindowsFix(WindowsProblems.Problem problem)
{
    int index=-1;
    bool asking;
    internal bool Asking=>asking;
    internal WindowsProblems.Problem Problem=>problem;

    internal FixTurn Start()=>Next();
    /// <summary>Picks the list up after other work. A step that asks first is asked again, never assumed.</summary>
    internal FixTurn Resume()=>asking?Show():Next();
    FixTurn Next()
    {
        asking=false;
        if(++index>=problem.Steps.Length){
            index=problem.Steps.Length;
            return new("That was the last step I have for this. The next place to look is the Get Help app in Windows.",null,true);
        }
        return Show();
    }
    FixTurn Show()
    {
        var step=problem.Steps[index];
        string place=$"Step {index+1} of {problem.Steps.Length}. ";
        // Reporting a problem isn’t a request to open a window, so the first page asks too.
        asking=step.AsksFirst || index==0 && step.Page!=null;
        if(asking)return new(place+step.Do+(step.Warn==null?"":" "+step.Warn)+" Do you want to try this one?");
        return new(place+step.Do+(index==0 || problem.Steps[index-1].AsksFirst && !step.AsksFirst?" Say “next” if that doesn’t help.":""),step);
    }
    /// <summary>Null means the words were not about this list.</summary>
    internal FixTurn? Reply(string cmd)
    {
        if(index>=problem.Steps.Length)return null;
        // "Okay" or "sure" may only mean that the question was heard. Ask it again.
        if(asking && WindowsControl.Unclear(cmd))return Show();
        switch(WindowsProblems.Read(cmd,asking)){
            case WindowsProblems.Answer.Yes:
                asking=false;
                return new(problem.Steps[index].How??"",problem.Steps[index]);
            case WindowsProblems.Answer.No or WindowsProblems.Answer.Next:return Next();
            case WindowsProblems.Answer.Fixed:return new("Good. I’ve closed the "+problem.Title+" checklist.",null,true);
            case WindowsProblems.Answer.Done:return new("Does it work now? "+problem.Done);
            case WindowsProblems.Answer.Repeat:
                // Repeating says the words again. It never repeats the action.
                return new(asking?Show().Text:problem.Steps[index].How??problem.Steps[index].Do);
            case WindowsProblems.Answer.Close:return new("I’ve closed the "+problem.Title+" checklist.",null,true);
            default:return null;
        }
    }
}
