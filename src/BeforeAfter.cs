using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// One short sentence that says how things were before a big job, so a surprise is noticed at once. It is added to a reply or to a
/// question that is there anyway. It never asks anything itself. "What changed?" gives a few more examples of the last job. Pure code.
/// </summary>
internal static class BeforeAfter
{
    /// <summary>Off unless ORBIT_BEFORE_AFTER is 1.</summary>
    internal static bool On {get;set;}=Environment.GetEnvironmentVariable("ORBIT_BEFORE_AFTER")=="1";
    /// <summary>From here on a job is big: this many files or cells, or this many places or letters in a text.</summary>
    internal const int Many=5,Places=3,Letters=200;
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;

    /// <summary>For the end of the reply about files or cells, with a space in front. Empty for a small job.</summary>
    internal static string Of(JobReport report){
        if(!On)return "";
        var files=report.Changes.Where(c=>c.Kind is "move" or "copy" or "recycle" or "move-drive").ToArray();
        if(files.Length>=Many && files.Select(c=>c.Kind=="move-drive"?"move":c.Kind).Distinct().Count()==1){
            var from=files.Select(c=>Parent(c.From)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            string where=from.Length==1?Folder(from[0]):$"{from.Length} folders, such as {Folder(from[0])}";
            // Some copies and some moves can only be one kind here, because one job does one thing.
            return files[0].Kind=="copy"?$" The originals are still in {where}.":$" Before, they were in {where}.";
        }
        var cells=report.Changes.Where(c=>c.Kind is "cells" or "clear" or "sort").ToArray();
        // Only what replaced something is worth comparing. An empty cell that was filled is not a surprise.
        var changed=cells.SelectMany(Cells).ToArray();
        if(changed.Length<Many || changed.All(c=>c.Before==""))return "";
        if(changed.FirstOrDefault(c=>c.Before!="" && !Dated(c.Before) && !Dated(c.After)) is not {Cell:not null} one)return "";
        return $" For example, {one.Cell} was {Value(one.Before)} and is now {Value(one.After)}.";
    }
    /// <summary>For the end of the reply about a text. Each place is shown with a word on both sides.</summary>
    internal static string Of(string before,TextChange[] changes){
        if(!On || changes.Length==0 || changes.Length<Places && changes.Sum(c=>Math.Max(c.Length,c.New.Length))<Letters)return "";
        // Something that moved, or a part that is gone: how the text begins says most.
        var plain=changes.OrderBy(c=>c.Start).FirstOrDefault(c=>c.Length>0 && c.New!="" && c.Length<=60 && c.New.Length<=60);
        if(plain!=null){
            var (was,now)=Around(before,plain);
            return $" For example, {Quote(was)} is now {Quote(now)}.";
        }
        string after=before;
        foreach(var c in changes.OrderByDescending(c=>c.Start))after=after[..c.Start]+c.New+after[(c.Start+c.Length)..];
        string first=Begin(before),then=Begin(after);
        return first==then || then==""?$" The text had {Words(before)} words and now has {Words(after)}.":$" The text began with {Quote(first)}. Now it begins with {Quote(then)}.";
    }
    /// <summary>For a question about cells that are not empty. The first one, so the person can see whether these are the right ones.</summary>
    internal static string Now(string cell,string text)=>On && text!="" && !Dated(text)?$"{cell} is {Value(text)} now. ":"";
    /// <summary>For a question about many files.</summary>
    internal static string From(string[] paths){
        if(!On || paths.Length<Many)return "";
        var from=paths.Select(Parent).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return from.Length==1?$" They are in {Folder(from[0])} now.":$" They are in {from.Length} folders now.";
    }

    /// <summary>"What changed?" or "show me before and after". The whole request must be that.</summary>
    internal static bool Asks(string cmd){
        string q=Regex.Replace(cmd.ToLowerInvariant().Replace("’","'").Replace("'",""),@"[^\p{L}\p{N}]+"," ").Trim();
        q=Regex.Replace(q,@"^(?:(?:okay|ok|so|and|now|wait|please|hey|godview|(?:can|could|would|will) you) )+|(?: (?:please|now|again|for me|godview))+$","");
        return Regex.IsMatch(q,@"^(?:(?:show|tell) me )?(?:(?:the |a )?before and after|what (?:did you|you) (?:just )?(?:change|changed)|what (?:has )?changed|what (?:it|that|they|this) (?:was|were) before|what (?:was|were) (?:it|that|they|this) before|how (?:was|were) (?:it|that|they) before|how (?:it|that|they) (?:was|were) before)$",Options);
    }
    /// <summary>A few examples of a job that is over. Null when nothing in it has a before and an after.</summary>
    internal static string? Tell(UndoJob job,Func<string,string,JobChange?>? sheet=null){
        var said=new List<string>();var steps=job.Steps;
        foreach(var group in steps.Where(s=>s.Kind is "move" or "copy" && s.From!=null && s.To!=null && !Same(s.From,s.To)).GroupBy(s=>(s.Kind,Was:Parent(s.From!).ToLowerInvariant(),Is:Parent(s.To!).ToLowerInvariant()))){
            var all=group.ToArray();string was=Folder(Parent(all[0].From!)),now=Folder(Parent(all[0].To!));
            string names=all.Length==1?Name(all[0].To!):$"{all.Length} items, such as {Name(all[0].To!)} and {Name(all[1].To!)},";
            said.Add(all[0].Kind=="copy"?$"{names} {(all.Length==1?"is":"are")} in {was}, and now also in {now}.":$"{names} {(all.Length==1?"was":"were")} in {was} and {(all.Length==1?"is":"are")} now in {now}.");
        }
        foreach(var s in steps.Where(s=>s.Kind=="move" && s.From!=null && s.To!=null && Same(s.From,s.To)))said.Add($"{Name(s.From!)} is now called {Name(s.To!)}.");
        foreach(var s in steps.Where(s=>s.Kind=="cells" && s.From!=null && s.To!=null))
            if(sheet?.Invoke(s.From!,s.To!) is {} change && Cells(change).ToArray() is {Length:>0} cells){
                foreach(var c in cells.OrderBy(c=>c.Before=="").Take(3))said.Add(Dated(c.Before) || Dated(c.After)?$"{c.Cell} has another number or date.":$"{c.Cell} was {Value(c.Before)} and is now {Value(c.After)}.");
                if(cells.Length>3)said.Add(cells.Length==4?"One more cell changed.":$"{cells.Length-3} more cells changed.");
            }
        foreach(var s in steps.Where(s=>s.Kind=="text" && s.Before!=null && s.After!=null && s.Before!=s.After)){
            var d=TextEdit.Difference(s.Before!,s.After!);
            var (was,now)=Around(s.Before!,d);
            said.Add(was==""?$"{Quote(now)} is new.":now==""?$"{Quote(was)} is gone.":$"{Quote(was)} is now {Quote(now)}.");
        }
        // "changed the volume from 20% to 40%" says both already.
        foreach(var s in steps.Where(s=>s.Kind is "setting" or "folder"))said.Add(char.ToUpperInvariant(s.Say[0])+s.Say[1..]+".");
        if(said.Count==0)return null;
        return string.Join(" ",said.Take(4))+(said.Count>4?$" {said.Count-4} more changes.":"");
    }

    // Excel keeps a date as a number such as 46022. Showing that would say nothing.
    static bool Dated(string value)=>Regex.IsMatch(value,@"^[2-6]\d{4}(?:\.\d+)?$");
    static IEnumerable<(string Cell,string Before,string After)> Cells(JobChange c){
        if(c.Before is not {} before || c.After is not {} after || Area.Parse(c.To[(c.To.LastIndexOf('!')+1)..]) is not {} area)yield break;
        for(int r=0;r<Math.Min(before.Length,after.Length);r++)
            for(int k=0;k<Math.Min(before[r].Length,after[r].Length);k++)
                if(before[r][k]!=after[r][k])yield return (Area.Letters(area.Col1+k)+(area.Row1+r),before[r][k].TrimStart('\''),after[r][k].TrimStart('\''));
    }
    /// <summary>The changed words with one word on each side, without crossing a line.</summary>
    static (string Was,string Now) Around(string text,TextChange c){
        int left=c.Start,right=c.Start+c.Length;
        // To the ends of the word that changed, then one more word, but never over a line end.
        int Back(int at){while(at>0 && !char.IsWhiteSpace(text[at-1]) && c.Start-at<30)at--;return at;}
        int On(int at){while(at<text.Length && !char.IsWhiteSpace(text[at]) && at-c.Start-c.Length<30)at++;return at;}
        left=Back(left);right=On(right);
        if(left>0 && text[left-1]==' ')left=Back(left-1);
        if(right<text.Length && text[right]==' ')right=On(right+1);
        string lead=text[left..c.Start],tail=text[(c.Start+c.Length)..right];
        return ((lead+text.Substring(c.Start,c.Length)+tail).Trim(),(lead+c.New+tail).Trim());
    }
    static string Begin(string text)=>string.Join(' ',text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Take(4));
    static int Words(string text)=>text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Length;
    static string Value(string s)=>s==""?"empty":Quote(s,30);
    static string Quote(string s,int most=48)=>ExcelJobs.Quote(s,most);
    static string Trim(string path)=>path.TrimEnd('\\','/');
    static string Parent(string path){string p=Trim(path);int at=p.LastIndexOfAny(['\\','/']);return at<1?p:p[..at];}
    static bool Same(string a,string b)=>Parent(a).Equals(Parent(b),StringComparison.OrdinalIgnoreCase);
    static string Name(string path)=>ExplorerJobs.Show(Trim(path));
    static string Folder(string path)=>Name(path);
}
