using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DrewOrbit;

/// <summary>Gives many files a new name at once, from a list that comes from elsewhere.</summary>
internal sealed partial class ExplorerJobs
{
    internal const int Several=500;
    /// <summary>The files that are meant, in the order that File Explorer shows them. Without a selection, "these files" are all in the folder.</summary>
    internal DirectStep Listed(FileSet set,Func<string[],DirectStep> then)=>WithView(new(FileVerb.Rename){Items=set},view=>{
        if(set.Which=="selected" && view!.Selected.Length==0)set=new("all");
        // A window that shows another place says nothing about the order there.
        view??=explorer.Views().FirstOrDefault(v=>explorer.Place(set.Place) is {} at && Equal(v.Folder,at));
        return Pick(new(FileVerb.Rename),view,set,paths=>{
            paths=paths.Where(File.Exists).ToArray();
            if(paths.Length==0)return DirectStep.Say("There are no files there, only folders.");
            if(paths.Length>Several)return DirectStep.Say($"That is {paths.Length:N0} files. I rename up to {Several} at a time.");
            if(view==null)return paths.Length==1?then(paths):DirectStep.Say("Open that folder in File Explorer first, so that we both see the files in the same order.");
            var order=explorer.Order(view).Select((p,i)=>(p,i)).GroupBy(x=>x.p,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.First().i,StringComparer.OrdinalIgnoreCase);
            if(paths.Any(p=>!order.ContainsKey(p)))return DirectStep.Say("File Explorer doesn’t show all of those files yet. Wait a moment, then ask again.");
            return then(paths.OrderBy(p=>order[p]).ToArray());
        });
    });
    /// <summary>All of them can get their names, or nothing starts. Ordered means that only the order says which name is whose, so it asks.</summary>
    internal DirectStep RenameAll((string File,string Name)[] pairs,bool ordered)
    {
        var plan=new List<(string From,string To)>();
        foreach(var (file,given) in pairs){
            string name=given,ending=Path.GetExtension(file),said=Path.GetExtension(name);
            if(!said.Equals(ending,Same)){
                if(said!="" && FileRequest.CanOpen("x"+said))return DirectStep.Say($"{Show(file)} is a {(ending==""?"file without an ending":ending+" file")}, and the new name is {Show(name)}. Another ending doesn’t convert it, so nothing was changed.");
                name+=ending;
            }
            if(ExplorerRequest.BadName(name) is {} bad)return DirectStep.Say($"{Show(name)} can’t be a file name. {bad} Nothing was changed.");
            if(Fixed(file) is {} why)return DirectStep.Say($"I left the files alone, because of {Show(file)}: {why}.");
            plan.Add((file,Path.Combine(Path.GetDirectoryName(file)!,name)));
        }
        if(plan.GroupBy(p=>p.To,StringComparer.OrdinalIgnoreCase).FirstOrDefault(g=>g.Count()>1) is {} twice)return DirectStep.Say($"Two files would both be called {Show(twice.Key)}. Nothing was changed.");
        int all=plan.Count;
        plan.RemoveAll(p=>p.From==p.To);
        if(plan.Count==0)return DirectStep.Answer(all==1?"The file already has that name.":"The files already have those names.");
        var mine=plan.Select(p=>p.From).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if(plan.FirstOrDefault(p=>!p.From.Equals(p.To,Same) && Exists(p.To) && !mine.Contains(p.To)) is {To:not null} taken)return DirectStep.Say($"{Show(taken.To)} is already there, and I don’t replace files. Nothing was changed.");
        // A name that another file still has comes free first. Files that swap names in a circle have no first one.
        var order=new List<(string From,string To)>();var left=plan.ToList();
        while(left.Count>0){
            int at=left.FindIndex(p=>!left.Any(o=>!o.From.Equals(p.From,Same) && o.From.Equals(p.To,Same)));
            if(at<0)return DirectStep.Say($"{Show(left[0].From)} and other files would swap their names, so I can’t do that one by one. Nothing was changed.");
            order.Add(left[at]);left.RemoveAt(at);
        }
        string what=all==1?"1 file":$"{plan.Count:N0} files";
        string pairs3=string.Join(", ",plan.Take(3).Select(p=>$"{Show(p.From)} to {Show(p.To)}"))+(plan.Count>3?$", and the last one {Show(plan[^1].From)} to {Show(plan[^1].To)}":"");
        string ask=$"Rename {what}{(ordered && all>1?" in the order File Explorer shows them":"")}: {pairs3}?";
        return new(){Question=ordered && all>1?ask:null,Summary=ask,Button="Rename",Run=gate=>{
            var run=new JobRun("rename "+what,gate);
            foreach(var (from,to) in order){
                if(!run.Next(Show(from)))continue;
                if(!Exists(from)){run.Failed(Show(from),"it is gone");continue;}
                if(Exists(to) && !from.Equals(to,Same)){run.Skipped(Show(from),"that name is already in use");continue;}
                try{MoveOne(from,to);run.Done(Show(from),new("rename",from,to));}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException){run.Failed(Show(from),Why(e));}
            }
            return (run.Report(r=>r.Complete?r.Done==1?$"Renamed {Show(order[0].From)} to {Show(order[0].To)}.":$"Renamed {r.Done:N0} files.":Tell(r,"Renamed",null,"").Replace(" folders"," files")),run.Reason);
        }};
    }
}
