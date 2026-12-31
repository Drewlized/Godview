using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DrewOrbit;

/// <summary>
/// "Make a table from these receipts" and "add up these receipts". The table is shown first, then it is asked once, and it is
/// always a new file. The sum only looks and changes nothing. A paper without a clear total is named, and never guessed.
/// </summary>
internal sealed partial class ExplorerJobs
{
    DirectStep Papers(FileJob job,string[] paths)
    {
        var files=paths.Where(p=>!Directory.Exists(p)).ToArray();
        if(files.Length==0)return DirectStep.Say("There are no files. I can read papers, not folders.");
        // A whole folder also holds other things. Selected ones were picked on purpose.
        bool which=job.By!="" && job.Items is {Which:"all"};
        if(which)files=files.Where(p=>InsideDocument.Readable(p) && !Path.GetExtension(p).Equals(".xlsx",Same) && !Path.GetExtension(p).Equals(".csv",Same)).ToArray();
        if(files.Length==0)return DirectStep.Say("I found no receipts or invoices there.");
        DirectStep Look(string[] chosen)=>new(){Inside=chosen,Papers=which?"which":"all",Then=found=>job.Verb==FileVerb.SumInside?Together(found):Table(job,found),Summary=$"Look into {Things(chosen.Length,chosen)}?"};
        if(files.Length<=MostInside)return Look(files);
        var newest=files.OrderByDescending(p=>new FileInfo(p).LastWriteTimeUtc).Take(MostInside).ToArray();
        return new(){Question=$"That is {files.Length} files. I look into {MostInside} at a time. Start with the {MostInside} newest?",Button="Start",Yes=()=>Look(newest)};
    }
    static bool Empty(PaperFacts p)=>p.Amount==null && p.Date=="" && p.From=="";
    static InsideSheet.Row[] Rows(InsideFound[] found)
    {
        var rows=new List<InsideSheet.Row>();
        foreach(var f in found.Where(f=>f.Paper!.Bill).OrderBy(f=>f.Paper!.Date is {Length:10} d && d[4]=='-'?d:"9999",StringComparer.Ordinal)){
            var p=f.Paper!;
            // The same paper saved twice would count twice. Only the person knows, because two coffees can cost the same.
            string twin=p.Amount==null || p.From==""?"":rows.FirstOrDefault(r=>r.Amount==p.Amount && r.Date==p.Date && r.From.Equals(p.From,Same) && r.Currency==p.Currency)?.File??"";
            rows.Add(new(p.Date,p.From,p.Amount,p.Currency,Path.GetFileName(f.Path),p.Amount==null?p.Why:twin!=""?"the same as "+twin+"?":p.Refund?"money back":""));
        }
        return rows.ToArray();
    }
    static string Sums(InsideSheet.Row[] rows)
    {
        var sums=InsideSheet.Sums(rows).Select(s=>InsidePaper.Show(s.Sum,s.Currency)+(s.Currency=="" && rows.Any(r=>r.Amount!=null && r.Currency!="")?" without a currency":"")).ToArray();
        return sums.Length<2?string.Concat(sums):string.Join(", ",sums.SkipLast(1))+" and "+sums[^1];
    }
    /// <summary>What isn't in the sum, and what may be in it twice.</summary>
    static string Doubts(InsideFound[] found,InsideSheet.Row[] rows)
    {
        var without=rows.Where(r=>r.Amount==null).Select(r=>("“"+r.File+"”",r.Note)).ToArray();
        var twice=rows.Where(r=>r.Amount!=null && r.Note.StartsWith("the same as ",StringComparison.Ordinal)).Select(r=>"“"+r.File+"”").ToArray();
        int other=found.Count(f=>!f.Paper!.Bill);
        return (without.Length==0?"":"\nNot in the sum: "+string.Join(". ",without.GroupBy(w=>w.Note).Select(g=>Some(g.Select(w=>w.Item1).ToArray())+" ("+g.Key+")"))+".")+
            (twice.Length==0?"":$"\n{Some(twice)} {(twice.Length==1?"looks":"look")} the same as another one, and {(twice.Length==1?"is":"are")} counted too.")+
            (other==0?"":$"\nI left out {(other==1?"1 file that is":other+" files that are")} no receipt or invoice.");
    }
    static DirectStep Together(InsideFound[] found)
    {
        var rows=Rows(found);int sure=rows.Count(r=>r.Amount!=null);
        if(sure==0)return DirectStep.Say((rows.Length==0?"I found no receipts or invoices there.":"I couldn’t read a clear total in "+(rows.Length==1?"it":"any of them")+".")+Doubts(found,rows));
        return DirectStep.Answer($"{(sure==1?"One paper comes":sure+" papers come")} to {Sums(rows)}.{Doubts(found,rows)}");
    }
    DirectStep Table(FileJob job,InsideFound[] found)
    {
        var rows=Rows(found);
        if(rows.Length==0)return DirectStep.Say("I found no receipts or invoices there, so I made no table.");
        if(found.Where(f=>f.Paper!.Bill).All(f=>Empty(f.Paper!)))return DirectStep.Say("I couldn’t read anything for a table, so I made none."+Doubts(found,rows));
        string folder=Path.GetDirectoryName(found[0].Path)!;
        // Results of a search can come from many folders. The first one is as good as any, and it is named in the question.
        if(Barred(folder) is {} why)return DirectStep.Say($"I can’t save a table in {Label(folder)} because {why}.");
        string name=job.By==""?"Papers":char.ToUpperInvariant(job.By[0])+job.By[1..]+"s";
        string Free(){string path=Path.Combine(folder,name+" table.xlsx");for(int i=2;Exists(path);i++)path=Path.Combine(folder,$"{name} table ({i}).xlsx");return path;}
        string sums=Sums(rows),dest=Free();
        string Line(InsideSheet.Row r)=>"• "+string.Join(", ",new[]{r.Date,r.From==""?"“"+r.File+"”":r.From}.Where(s=>s!=""))+": "+(r.Amount is {} v?InsidePaper.Show(v,r.Currency):"no total")+(r.Note=="money back"?" (money back)":"");
        string question=$"Here is the table:\n{string.Join("\n",rows.Select(Line))}{(sums==""?"":"\nTogether: "+sums)}{Doubts(found,rows)}{(job.Names.Length==0?"":$"\nI can only fill in the date, who it is from and the total, not: {string.Join(", ",job.Names)}.")}\nSave it as {Show(dest)} in {Label(folder)}?";
        return new(){Question=question,Summary=question,Button="Save",Run=gate=>{
            var run=new JobRun("make a table from "+Things(found.Length,found.Select(f=>f.Path).ToArray()),gate);
            string path=Free(),shown=Show(path);
            if(run.Next(shown)){
                try{
                    InsideSheet.Write(path,rows);
                    run.Done(shown,new("made","",path));
                }catch(Exception e)when(e is IOException or UnauthorizedAccessException){run.Failed(shown,Why(e));}
            }
            return (run.Report(r=>r.Done==1?$"Saved {shown} in {Label(folder)}, with {(rows.Length==1?"1 paper":rows.Length+" papers")}{(sums==""?"":" and "+sums+" together")}. Say “undo that” to take it away again.":Tell(r,"Saved",null,"in "+Label(folder))),run.Reason);
        }};
    }
}
