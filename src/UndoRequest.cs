using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal enum UndoAsk{No,That,Job,What}
internal enum UndoChoice{NotMine,Run,Ask,Which,Nothing}
internal sealed record UndoResult(IReadOnlyList<UndoStep> Done,IReadOnlyList<(UndoStep Step,string Why)> Left);

/// <summary>Reads "undo that" and puts a job back, newest step first.</summary>
internal static class UndoRequest
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // The whole request must match. "Undo" alone, "undo my typing" and "undo that in Word" stay with the app in front.
    internal static UndoAsk Read(string cmd){
        if(cmd.Length>100 || cmd.IndexOfAny(['"','“','”'])>=0)return UndoAsk.No;
        string q=Regex.Replace(cmd.ToLowerInvariant().Replace("’","'").Replace("'",""),@"[^\p{L}\p{N}]+"," ").Trim();
        q=Regex.Replace(q,@"^(?:(?:uh+|um+|oh|oops|no|wait|actually|sorry|okay|ok|so|now|please|just|hey|godview|orbit|(?:can|could|would|will) you|i (?:want|need) you to|go ahead and) )+","");
        q=Regex.Replace(q,@"(?: (?:please|now|for me|again|godview|orbit))+$","");
        const string job=@"(?:job|task|request)",all=@"(?:everything|all (?:of )?(?:that|it|this)|the whole thing|all (?:of )?(?:your|the|those) changes|your changes)",did=@"(?: (?:that )?you(?: have|ve)?(?: just)? (?:did|done|changed|made|moved))";
        if(Regex.IsMatch(q,@"^what can you (?:undo|put back)$|^what (?:would|will) you undo$",Options))return UndoAsk.What;
        if(Regex.IsMatch(q,$@"^(?:undo|reverse|revert|take back) (?:(?:that|the|this|your|my) )?(?:(?:whole|entire|last|previous) ){{0,2}}{job}{did}?$|^(?:undo|reverse|revert|take back) {all}{did}?$|^(?:undo|reverse|take back) what{did}$|^put {all} back(?: (?:to )?(?:how|where|the way) (?:it|they|everything) (?:was|were))?$|^put (?:it|that|things|them) back (?:to )?(?:how|where|the way) (?:it|they|things) (?:was|were)$",Options))return UndoAsk.Job;
        if(Regex.IsMatch(q,@"^(?:undo (?:that|it|this|the last (?:action|thing)|the last thing you did)|put it back|reverse that|take that back)$",Options))return UndoAsk.That;
        return UndoAsk.No;
    }

    /// <summary>"Undo the move" and "put the files back" name what the job did. Gives the word that the job's steps begin with.</summary>
    internal static string? Named(string cmd){
        string q=Regex.Replace(WindowsSettings.Words(cmd),"^(?:(?:no|wait|actually|sorry|okay|ok|now|please|just|hey|godview|(?:can|could|would|will) you) )+|(?: (?:please|now|again))+$","");
        if(Regex.IsMatch(q,@"^put (?:them|those|these|(?:the|those|these|my) (?:files?|folders?|items?)) back(?: where (?:they|it) (?:were|was|came from))?$",Options))return "moved";
        var m=Regex.Match(q,@"^(?:undo|reverse|revert|take back) (?:(?:the|that|this|your|my) )?(?:last )?(move|rename|renaming|copy|copying|new folder|sort|sorting)$",Options);
        return !m.Success?null:m.Groups[1].Value.ToLowerInvariant() switch{"move"=>"moved","rename" or "renaming"=>"renamed","copy" or "copying"=>"copied","new folder"=>"made the folder",_=>"sorted"};
    }

    internal static bool Did(UndoJob? job,string did)=>job!=null && job.Steps.Any(s=>s.Say.StartsWith(did,StringComparison.Ordinal));

    /// <summary>An answer to the undo question: "yes", "no" or the words themselves.</summary>
    internal static string Reply(string cmd)=>DirectYes.Refuses(cmd)?"no":Read(cmd) is UndoAsk.That or UndoAsk.Job || Named(cmd) is {} did && Did(UndoLog.LastChange(),did) || DirectYes.Agrees(cmd,"undo my last job","Undo")?"yes":cmd;

    /// <summary>"Undo that" is a job only straight after one. Otherwise the app or page in front may be meant.</summary>
    internal static UndoChoice Choose(UndoAsk ask,bool job,bool last,TimeSpan age,bool page,bool named=false)=>ask switch{
        UndoAsk.Job when !job=>UndoChoice.Nothing,
        // "Put everything back" may be about windows. An earlier job is named before it is undone.
        UndoAsk.Job=>named || last && age<=TimeSpan.FromMinutes(30)?UndoChoice.Run:UndoChoice.Ask,
        UndoAsk.That when !job || page=>UndoChoice.NotMine,
        UndoAsk.That when last && age<=TimeSpan.FromMinutes(2)=>UndoChoice.Run,
        UndoAsk.That when age<=TimeSpan.FromMinutes(30)=>UndoChoice.Which,
        _=>UndoChoice.NotMine};

    static string List(IEnumerable<string> items){
        var all=items.ToArray();
        return string.Join(", ",all.Take(4))+(all.Length>4?$" and {all.Length-4} more":"");
    }
    static string Count(int n,string one)=>n==1?"1 "+one:$"{n} {one}s";
    /// <summary>What can't be put back, said before starting. Empty when everything can.</summary>
    internal static string Cannot(UndoStep[] steps){
        var none=steps.Where(s=>!s.CanGoBack).Reverse().Select(s=>s.Say+(s.Why is {Length:>0} why?$" ({why})":"")).Distinct().ToArray();
        return none.Length==0?"":"I can’t put back: "+List(none)+".";
    }
    internal static string Plan(UndoStep[] steps){
        var back=steps.Where(s=>s.CanGoBack).Reverse().Select(s=>s.Say).ToArray();
        return (back.Length==1?"I’ll undo this: ":$"I’ll undo {back.Length} changes: ")+List(back)+". "+Cannot(steps);
    }
    /// <summary>The question before anything is removed or cut off, or null when none is needed.</summary>
    internal static string? Question(UndoStep[] all,bool always=false){
        var steps=all.Where(s=>s.CanGoBack).ToArray();
        int copies=steps.Count(s=>s.Kind=="copy"),folders=steps.Count(s=>s.Kind=="folder"),other=steps.Count(s=>s.Asks && s.Kind is not ("copy" or "folder"));
        if(copies+folders+other==0)return always?Plan(all).TrimEnd()+" Do you want that?":null;
        var parts=new List<string>();
        if(copies>0)parts.Add($"moves {Count(copies,"new item")} to the Recycle Bin");
        if(folders>0)parts.Add($"removes {Count(folders,"new folder")} if empty");
        parts.AddRange(steps.Where(s=>s.Asks && s.Why!=null).Select(s=>s.Why!).Distinct());
        return Plan(all).TrimEnd()+" That "+string.Join(" and ",parts)+". Do you want that?";
    }

    /// <summary>Only the steps that the person was told about. One step at a time. Stopping leaves the rest in the job, so "undo the job" can carry on.</summary>
    internal static async Task<UndoResult> Run(UndoJob job,UndoStep[] steps,Func<Task> checkpoint,CancellationToken token){
        var done=new List<UndoStep>();var left=new List<(UndoStep,string)>();
        foreach(var step in steps.Reverse()){
            if(!step.CanGoBack)continue;
            token.ThrowIfCancellationRequested();
            await checkpoint();
            token.ThrowIfCancellationRequested();
            string? why;
            // A step that has begun is finished, so that nothing is left half way.
            try{why=await (step.Back is {} back?back(CancellationToken.None):UndoLog.Ways[step.Kind](step,CancellationToken.None));}
            catch(Exception e)when(e is not OutOfMemoryException){why="something went wrong";}
            if(why==null){done.Add(step);job.Remove(step);}
            else left.Add((step,why));
        }
        return new(done,left);
    }
    internal static string Report(UndoResult result,string cannot){
        var parts=new List<string>();
        parts.Add(result.Done.Count==0?"I didn’t undo anything.":$"I undid {(result.Done.Count==1?"":Count(result.Done.Count,"change")+": ")}{List(result.Done.Select(s=>s.Say))}.");
        if(result.Left.Count>0)parts.Add("I left "+(result.Left.Count==1?"this":$"{result.Left.Count} things")+" alone: "+List(result.Left.Select(x=>$"{x.Step.Say} ({x.Why})"))+".");
        if(cannot!="")parts.Add(cannot);
        return string.Join(" ",parts);
    }
}

internal static class UndoText
{
    /// <summary>True when the only change is that the typed words were added in one place.</summary>
    internal static bool OnlyAdded(string before,string typed,string now){
        if(typed.Length==0 || now.Length!=before.Length+typed.Length)return false;
        int same=0;while(same<before.Length && before[same]==now[same])same++;
        // The words can begin like the text after them, so try each earlier start too.
        for(int at=same;at>=0;at--)
            if(string.CompareOrdinal(now,at,typed,0,typed.Length)==0 && string.CompareOrdinal(now,at+typed.Length,before,at,before.Length-at)==0)return true;
        return false;
    }
    /// <summary>Null when the old text may be restored.</summary>
    internal static string? Blocked(string before,string typed,string now)=>
        now==before?"it was already sent or cleared":OnlyAdded(before,typed,now)?null:"the text changed since";
}
