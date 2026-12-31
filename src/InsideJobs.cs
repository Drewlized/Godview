using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DrewOrbit;

/// <summary>
/// The two jobs that need to look into the files: new names, and folders by what the files are. Both show everything they
/// would do and ask once, however few files it is. Nothing is replaced, and what can't be read stays as it is and is named.
/// </summary>
internal sealed partial class ExplorerJobs
{
    internal const int MostInside=60;
    DirectStep Inside(FileJob job,string[] paths)
    {
        var files=paths.Where(p=>!Directory.Exists(p)).ToArray();
        if(files.Length==0)return DirectStep.Say("There are only folders. I can look into files, not into folders.");
        bool names=job.Verb==FileVerb.NameInside;
        DirectStep Look(string[] chosen)=>new(){Inside=chosen,Folders=!names,Then=found=>names?Rename(found):Sort(found),Summary=$"Look into {Things(chosen.Length,chosen)}?"};
        if(files.Length<=MostInside)return Look(files);
        var newest=files.OrderByDescending(p=>new FileInfo(p).LastWriteTimeUtc).Take(MostInside).ToArray();
        return new(){Question=$"That is {files.Length} files. I look into {MostInside} at a time. Start with the {MostInside} newest?",Button="Start",Yes=()=>Look(newest)};
    }
    static string Left(IEnumerable<(string Name,string Why)> left)
    {
        var all=left.ToArray();
        return all.Length==0?"":"\nLeft as "+(all.Length==1?"it is":"they are")+": "+string.Join(". ",all.GroupBy(l=>l.Why).Select(g=>Some(g.Select(l=>l.Name).ToArray())+" ("+g.Key+")"))+".";
    }

    /// <summary>One question with every old and new name.</summary>
    DirectStep Rename(InsideFound[] found)
    {
        var plan=new List<(string Path,string Dest,(DateTime,DateTime,long) Stamp)>();var left=new List<(string,string)>();
        var taken=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var f in found){
            if(f.Name==""){left.Add((Show(f.Path),f.Why));continue;}
            if(Fixed(f.Path) is {} why){left.Add((Show(f.Path),why));continue;}
            string folder=Path.GetDirectoryName(f.Path)!,ending=Path.GetExtension(f.Path),dest=Path.Combine(folder,f.Name+ending);
            // "Coffee (2)" stays "Coffee (2)", or asking twice would shuffle the numbers.
            string now=Path.GetFileNameWithoutExtension(f.Path);
            if(now.Equals(f.Name,Same) || now.StartsWith(f.Name+" (",Same) && now.EndsWith(')') && int.TryParse(now[(f.Name.Length+2)..^1],out _)){left.Add((Show(f.Path),"it already has that name"));taken.Add(f.Path);continue;}
            for(int i=2;Exists(dest) || taken.Contains(dest);i++)dest=Path.Combine(folder,$"{f.Name} ({i}){ending}");
            taken.Add(dest);plan.Add((f.Path,dest,f.Stamp??Stamp(f.Path)));
        }
        if(plan.Count==0)return DirectStep.Say("I found no better names, so I changed nothing."+Left(left));
        string count=plan.Count==1?"a new name":$"{plan.Count} new names";
        string question=$"Here {(plan.Count==1?"is":"are")} {count}:\n{string.Join("\n",plan.Select(p=>$"• {Show(p.Path)} → {Show(p.Dest)}"))}{Left(left)}\nRename {(plan.Count==1?"it":"them")}?";
        return new(){Question=question,Summary=question,Button="Rename",Run=gate=>{
            var run=new JobRun($"give {count} by what is inside",gate);
            foreach(var (path,dest,stamp) in plan){
                string name=Show(path);
                if(!run.Next(name))continue;
                if(!File.Exists(path)){run.Failed(name,"it is gone");continue;}
                // The name was made from what was in it then.
                if(Stamp(path)!=stamp){run.Skipped(name,"it changed after I asked");continue;}
                if(Exists(dest)){run.Skipped(name,"that name is already in use");continue;}
                try{MoveOne(path,dest);run.Done(name,new("rename",path,dest));}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException){run.Failed(name,Why(e));}
            }
            var (report,stop)=(run.Report(r=>Tell(r,"Renamed",r.Done==1?[plan[0].Path]:r.Items.Select(i=>i.Name).ToArray(),"")+(r.Done>0?" Say “undo that” to get the old names back.":"")),run.Reason);
            return (report with{Lasts=true},stop);
        }};
    }

    /// <summary>One question with every folder and what goes into it.</summary>
    DirectStep Sort(InsideFound[] found)
    {
        var left=new List<(string,string)>();var go=new List<(string Path,string Folder,(DateTime,DateTime,long) Stamp)>();
        foreach(var f in found){
            if(f.Name==""){left.Add((Show(f.Path),f.Why));continue;}
            string into=Path.Combine(Path.GetDirectoryName(f.Path)!,f.Name);
            if((Fixed(f.Path)??(File.Exists(into)?"a file has the name of its folder":Exists(Path.Combine(into,Path.GetFileName(f.Path)))?"a file with its name is in that folder already":null)) is {} why){left.Add((Show(f.Path),why));continue;}
            go.Add((f.Path,into,f.Stamp??Stamp(f.Path)));
        }
        if(go.Count==0)return DirectStep.Say("I found nothing to sort by what is inside, so I changed nothing."+Left(left));
        var groups=go.GroupBy(g=>g.Folder,StringComparer.OrdinalIgnoreCase).OrderByDescending(g=>g.Count()).ToArray();
        string question=$"I would sort {(go.Count==1?"1 file":go.Count+" files")} like this:\n{string.Join("\n",groups.Select(g=>$"• {Label(g.Key)}{(Directory.Exists(g.Key)?"":", new")}: {string.Join(", ",g.Select(f=>Show(f.Path)))}"))}{Left(left)}\nMove them?";
        return new(){Question=question,Summary=question,Button="Move",Run=gate=>{
            var run=new JobRun($"sort {Things(go.Count,go.Select(g=>g.Path).ToArray())} by what is inside",gate);int made=0;
            foreach(var g in groups){
                if(!Directory.Exists(g.Key)){
                    if(!run.Next(Label(g.Key))){foreach(var f in g)run.Next(Show(f.Path));continue;}
                    try{Directory.CreateDirectory(g.Key);made++;run.Done(Label(g.Key),new("create-folder","",g.Key));}
                    catch(Exception e)when(e is IOException or UnauthorizedAccessException){run.Failed(Label(g.Key),Why(e));foreach(var f in g)run.Skipped(Show(f.Path),"its folder could not be made");continue;}
                }
                foreach(var (path,folder,stamp) in g){
                    string name=Show(path);
                    if(!run.Next(name))continue;
                    if(!File.Exists(path)){run.Failed(name,"it is gone");continue;}
                    if(Stamp(path)!=stamp){run.Skipped(name,"it changed after I asked");continue;}
                    string dest=Path.Combine(folder,Path.GetFileName(path));
                    if(Exists(dest)){run.Skipped(name,Taken);continue;}
                    try{MoveOne(path,dest);run.Done(name,new("move",path,dest));}
                    catch(Exception e)when(e is IOException or UnauthorizedAccessException){run.Failed(name,Why(e));}
                }
            }
            var report=run.Report(r=>{
                int moved=r.Changes.Count(c=>c.Kind=="move");
                string text=(r.Stopped?"Stopped. ":"")+(moved==0?"Nothing was moved.":$"Sorted {(moved==1?"1 file":moved+" files")} into {(groups.Length==1?"1 folder":groups.Length+" folders")}{(made==0?"":made==groups.Length?made==1?", which is new":", all new":$", {made} of them new")}. Say “undo that” to put everything back.");
                foreach(var group in r.Items.Where(i=>i.State!=JobState.Done).GroupBy(i=>i.Why))text+=$" Left {Some(group.Select(i=>i.Name).ToArray())}: {group.Key}.";
                return text;
            });
            return (report with{Lasts=true},run.Reason);
        }};
    }
}
