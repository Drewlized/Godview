using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>One open folder. Folder is empty for places without a path, such as Home. Selected holds full paths.</summary>
internal sealed record ExplorerView(nint Window,string Folder,string Title,string[] Selected);
/// <summary>Everything the file jobs need from Windows itself. Tests replace it.</summary>
internal interface IExplorer
{
    /// <summary>The folder windows that are open, the front one first. Only the visible tab of each.</summary>
    ExplorerView[] Views();
    string[] Order(ExplorerView view);
    /// <summary>Null when it worked.</summary>
    string? Sort(ExplorerView view,string column,bool down);
    string? Show(ExplorerView view,string how);
    /// <summary>Selects one item, or takes it out of the selection. Clear drops the rest first.</summary>
    void Mark(ExplorerView view,string path,bool on,bool clear);
    void Clear(ExplorerView view);
    /// <summary>Puts one item in the Recycle Bin and returns its path there ("" when unknown). Throws instead of deleting for good.</summary>
    string Recycle(string path);
    string? Place(string name);
    /// <summary>Shows what fits the words in this folder, in the same window. Null when the results are in view.</summary>
    (string? Why,bool Nothing) Search(ExplorerView view,string words)=>("I can’t search folders here.",false);
    /// <summary>The folder whose search results are in view, or "".</summary>
    string Searched(ExplorerView view)=>"";
    /// <summary>Opens the Properties window of Windows for the folder in view, or for one item in it.</summary>
    string? Properties(ExplorerView view,string? path)=>"I can’t open Properties here.";
    /// <summary>Opens a folder or a file for the person. Null when it can be seen, otherwise what is true instead.</summary>
    string? OpenFolder(string folder)=>"I can’t open folders here.";
    string? OpenFile(string path)=>"I can’t open files here.";
}

/// <summary>One file or folder that was pointed at, and the folder it should go to.</summary>
internal sealed record PointedFile(string Path,string Folder,bool Copy,bool Ask);

/// <summary>
/// Plans and carries out file jobs. It uses file system calls, so nothing is clicked and no window is needed.
/// It never overwrites, never deletes for good, and never follows a name out of the folder it was found in.
/// </summary>
internal sealed partial class ExplorerJobs(IExplorer explorer,nint front)
{
    internal const int Many=50;
    /// <summary>The folder made by an earlier step of the same request.</summary>
    internal string Made="";
    /// <summary>All of them, when it made more than one.</summary>
    readonly List<string> folders=[];
    string? MadeAs(string name)=>folders.FirstOrDefault(f=>FileRequest.Fold(Path.GetFileName(f))==FileRequest.Fold(name));
    /// <summary>Where the files of an earlier step of the same request are now, so that "name them" means those.</summary>
    readonly List<string> carried=[];
    static readonly StringComparison Same=StringComparison.OrdinalIgnoreCase;

    // Names come from other people too. They are shown in quotation marks, on one line, without hidden characters.
    internal static string Show(string path)=>"“"+new FoundFile(path,default,default).Name+"”";
    static string Label(string folder)=>Show(Path.TrimEndingDirectorySeparator(folder));
    static string Things(int n,string[] paths)=>n+(paths.All(Directory.Exists)?n==1?" folder":" folders":paths.Any(Directory.Exists)?n==1?" item":" items":n==1?" file":" files");
    static string Some(string[] names)=>string.Join(", ",names.Take(5))+(names.Length>5?$" and {names.Length-5} more":"");
    static bool Equal(string a,string b)=>Path.TrimEndingDirectorySeparator(a).Equals(Path.TrimEndingDirectorySeparator(b),Same);
    static bool Inside(string path,string folder)=>path.StartsWith(Path.TrimEndingDirectorySeparator(folder)+Path.DirectorySeparatorChar,Same);
    static bool Exists(string path)=>File.Exists(path) || Directory.Exists(path);

    /// <summary>Why this folder is off limits, or null. Network paths are refused before they are touched.</summary>
    internal static string? Barred(string path)
    {
        if(!PcFiles.Local(path))return "it is not on this PC";
        string full=Path.GetFullPath(path);
        if(Regex.IsMatch(full,@"^[A-Za-z]:\\(?:Windows|Program Files(?: \(x86\))?|ProgramData|Recovery|System Volume Information|\$[^\\]*)(?:\\|$)",RegexOptions.IgnoreCase) || Regex.IsMatch(full,@"[\\/]AppData(?:[\\/]|$)",RegexOptions.IgnoreCase))return "Windows or an app uses it";
        return null;
    }
    /// <summary>Why this item must stay where it is, or null.</summary>
    string? Fixed(string path)
    {
        if(Barred(path) is {} barred)return barred;
        try{
            var info=new FileInfo(path);
            if((info.Attributes&FileAttributes.System)!=0)return "Windows uses it";
            if(!Directory.Exists(path))return null;
            if(Path.GetPathRoot(path) is {} root && Equal(root,path))return "it is a whole drive";
            // OneDrive marks its own folders as links.
            if((info.Attributes&FileAttributes.ReparsePoint)!=0 && !path.Contains("OneDrive",Same))return "it is a link to another place";
            if(Places().Append(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)).Any(p=>p!="" && (Equal(p,path) || Inside(p,path))))return "it is one of your main folders";
            return null;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return "Windows did not allow it";}
    }
    static readonly string[] Known=["desktop","downloads","documents","pictures","videos","music","onedrive"];
    IEnumerable<string> Places()=>Known.Select(explorer.Place).OfType<string>();

    internal DirectStep Prepare(FileJob job)
    {
        if(job.Verb==FileVerb.Create)return Create(job);
        if(job.Verb==FileVerb.Download)return Download(job);
        if(job.Verb==FileVerb.Open)return Made=="" || !Directory.Exists(Made)?DirectStep.Say("Which folder do you mean? Say its name."):new(){Summary=$"Open {Label(Made)}?",Button="Open",
            Run=gate=>One("open "+Label(Made),gate,Label(Made),()=>{try{return explorer.OpenFolder(Made);}catch(Exception e)when(e is System.ComponentModel.Win32Exception or IOException){return "Windows didn’t open the folder.";}},$"Opened {Label(Made)}.")};
        if(job.Verb==FileVerb.Name && carried.Count>0)return NameAll(carried.ToArray(),job.Names);
        // "Make a folder in Downloads and move the PDFs into it": they are in Downloads too, unless another folder is in front.
        if((job.Dest=="@made" || MadeAs(job.Dest)!=null) && job is {Items:{Which:"all" or "named",Place:"",Order:not ("first" or "last")}} && Made!="" && Path.GetDirectoryName(Made) is {} beside && !explorer.Views().Any(v=>v.Window==front))
            return Pick(job,new(0,beside,Path.GetFileName(beside),[]),job.Items!,paths=>Carry(job,null,paths));
        if(job.Verb==FileVerb.Move || job.Verb==FileVerb.Copy){
            // Words that name no real folder may be about something else on the screen.
            if(!job.SureDest && !job.Sure && explorer.Views().FirstOrDefault(v=>v.Window==front)==null)return DirectStep.Other;
        }
        return WithView(job,view=>job.Verb switch{
            FileVerb.Sort=>Sort(job,view!),FileVerb.Search=>Search(job,view!),FileVerb.Properties when job.Items==null=>Properties(job,view!),FileVerb.View=>View(job,view!),FileVerb.Invert or FileVerb.Select or FileVerb.Deselect=>Mark(job,view!),
            _=>Pick(job,view,job.Items!,paths=>job.Verb switch{
                FileVerb.Count=>Count(job,view,paths),FileVerb.Rename=>Rename(paths[0],job.Names[0]),FileVerb.Properties=>Properties(view,paths[0]),FileVerb.Recycle=>Recycle(paths),FileVerb.Name=>NameAll(paths,job.Names),FileVerb.Zip=>Zip(job,paths),FileVerb.NameInside or FileVerb.SortInside=>Inside(job,paths),_=>Carry(job,view,paths)})});
    }

    /// <summary>The window in front, the only one, or a question. A job on a named place needs no window.</summary>
    DirectStep WithView(FileJob job,Func<ExplorerView?,DirectStep> then)
    {
        if(job.Items is {Place:not ""} && job.Verb is not (FileVerb.Select or FileVerb.Deselect) && job.Items.Order is not ("first" or "last"))return then(null);
        var views=explorer.Views();
        if(job.Items is {Place:not "" and var place}){
            string? wanted=explorer.Place(place);
            views=views.Where(v=>wanted!=null && Equal(v.Folder,wanted)).ToArray();
            if(views.Length==0)return DirectStep.Say($"Open {place} in File Explorer first, then ask again.");
        }
        if(views.FirstOrDefault(v=>v.Window==front) is {} here)return then(here);
        // "The selected files" can only be where something is selected.
        if(job.Items is {Which:"selected"} && views.Where(v=>v.Selected.Length>0).ToArray() is {Length:>0} marked)views=marked;
        if(views.Length==0)return DirectStep.Say("No folder is open in File Explorer. Open the folder first, then ask again.");
        if(views.Length==1)return then(views[0]);
        return new(){Question="Which folder do you mean: "+string.Join(", ",views.Take(6).Select((v,i)=>$"{i+1}. “{v.Title}”"))+"?",
            Choices=views.Take(6).Select(v=>(v.Title,(Func<DirectStep>)(()=>then(v)))).ToArray()};
    }

    DirectStep Pick(FileJob job,ExplorerView? view,FileSet set,Func<string[],DirectStep> then)
    {
        string folder="";
        if(set.Which=="selected"){
            var chosen=view!.Selected;
            if(chosen.Length==0)return job.Verb==FileVerb.Count?DirectStep.Say($"Nothing is selected in “{view.Title}”."):
                DirectStep.Say($"Nothing is selected in “{view.Title}”. Select the files, or say which ones, such as “all PDFs”.");
            if(set.Except is {} skip){var (out_,_)=Match(skip,chosen,null);chosen=chosen.Except(out_).ToArray();}
            if(chosen.Length>1 && set.One)return DirectStep.Say($"{chosen.Length} items are selected. Select only one{(job.Verb==FileVerb.Rename?" to rename it":"")}.");
            return then(chosen);
        }
        folder=set.Place=="screenshots"?Path.Combine(explorer.Place("pictures")??"","Screenshots"):set.Place!=""?explorer.Place(set.Place)??"":view!.Folder;
        if(folder=="" || !Directory.Exists(folder))return DirectStep.Say(set.Place!=""?$"I couldn’t find your {set.Place} folder.":$"“{view!.Title}” is not an ordinary folder. Open the folder that has the files.");
        if(Barred(folder) is {} why && job.Verb is not (FileVerb.Count or FileVerb.Select or FileVerb.Deselect or FileVerb.Properties))return DirectStep.Say($"I left {Label(folder)} alone because {why}.");
        string[] all;
        try{all=Listing(folder);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){return DirectStep.Say($"Windows didn’t let me read {Label(folder)}.");}
        var (paths,note)=Match(set,all,set.Order is "first" or "last"?explorer.Order(view!):null);
        if(paths.Length==0)return DirectStep.Say($"Nothing in {Label(folder)} fits that{(note==""?"":" ("+note+")")}. Nothing was changed.");
        paths=paths.Where(p=>!Equal(p,Made) && !folders.Any(f=>Equal(p,f))).ToArray();
        if(paths.Length==0)return DirectStep.Say($"Nothing in {Label(folder)} fits that. Nothing was changed.");
        if(set.Exactly>0 && paths.Length!=set.Exactly)
            return new(){Question=$"I found {paths.Length}, not {set.Exactly}: {Some(paths.Select(Show).ToArray())}. Should I go on with {(paths.Length==1?"this one":"these")}?",Yes=()=>then(paths)};
        if(set.One && paths.Length>1){
            if(job.Verb==FileVerb.Rename || paths.Length<=5)
                return new(){Question=$"{paths.Length} of them fit: "+string.Join(", ",paths.Take(6).Select((p,i)=>$"{i+1}. {Show(p)}"))+". Which one?",
                    Choices=paths.Take(6).Select(p=>(Path.GetFileName(p),(Func<DirectStep>)(()=>then([p])))).ToArray()};
            return new(){Question=$"{paths.Length} files fit that. Do you mean all of them?",Yes=()=>then(paths)};
        }
        return then(paths);
    }
    static string[] Listing(string folder)=>new DirectoryInfo(folder).EnumerateFileSystemInfos("*",new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System})
        .Select(i=>i.FullName).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    /// <summary>The files that fit every part of the description.</summary>
    internal static (string[] Paths,string Note) Match(FileSet set,string[] all,string[]? order)
    {
        if(set.Which=="named"){
            string wanted=FileRequest.Fold(set.Name);
            var exact=all.Where(p=>Path.GetFileName(p).Equals(set.Name,Same)).ToArray();
            if(exact.Length==0)exact=all.Where(p=>FileRequest.Fold(Path.GetFileName(p))==wanted || FileRequest.Fold(Path.GetFileNameWithoutExtension(p))==wanted).ToArray();
            return (exact,"");
        }
        string[] extensions=set.Kind is "" or "folder"?[]:FileRequest.Kinds.First(k=>k.Kind==set.Kind).Files.Split(' ');
        var found=new List<(string Path,DateTime Changed,long Size)>();
        foreach(string path in all){
            string name=Path.GetFileName(path);bool folder=Directory.Exists(path);
            if(set.Kind=="folder"?!folder:extensions.Length>0 && (folder || !extensions.Contains(Path.GetExtension(name),StringComparer.OrdinalIgnoreCase)))continue;
            // Dates and sizes describe files. A folder's own date says little about what is in it.
            if(folder && set.Kind!="folder" && (set.From!=null || set.To!=null || set.Over!=null || set.Under!=null || set.Order is "newest" or "oldest" or "largest" or "smallest"))continue;
            if(!set.Terms.All(t=>FileRequest.Has(name,t)))continue;
            if(set.Prefix!="" && !FileRequest.Fold(name).StartsWith(set.Prefix,StringComparison.Ordinal))continue;
            var info=new FileInfo(path);long size=folder?0:info.Length;var changed=info.LastWriteTime;
            // A date in the name is stronger than the day the file was last copied or changed.
            if((set.From!=null || set.To!=null) && !folder)changed=Conditions.Day(path)??(set.Year>0 && Conditions.Year(name) is {} year?new(year,1,1):changed);
            if(set.From is {} from && changed<from || set.To is {} to && changed>=to || set.Over is {} over && size<=over || set.Under is {} under && size>=under)continue;
            found.Add((path,changed,size));
        }
        if(set.Except is {} skip){var gone=Match(skip,all,order).Paths.ToHashSet(StringComparer.OrdinalIgnoreCase);found.RemoveAll(f=>gone.Contains(f.Path));}
        IEnumerable<(string Path,DateTime Changed,long Size)> list=found;
        if(set.Order!=""){
            list=set.Order switch{"newest"=>found.OrderByDescending(f=>f.Changed),"oldest"=>found.OrderBy(f=>f.Changed),"largest"=>found.OrderByDescending(f=>f.Size),"smallest"=>found.OrderBy(f=>f.Size),
                _=>order==null?found:order.Select(p=>found.FirstOrDefault(f=>Equal(f.Path,p))).Where(f=>f.Path!=null)};
            if(set.Order=="last")list=list.Reverse();
            list=list.Take(set.Take);
        }
        return (list.Select(f=>f.Path).ToArray(),set.From!=null || set.To!=null?list.All(f=>Conditions.Day(f.Path)!=null)?"by the date in their names or pictures":"by the date they were last changed":"");
    }

    DirectStep Sort(FileJob job,ExplorerView view)
    {
        string said=job.By switch{"date"=>"date changed","created"=>"date created",var by=>by}+(job.By=="name" || job.By=="type"?job.Down?", Z to A":"":job.By=="size"?job.Down?", largest first":", smallest first":job.Down?", newest first":", oldest first");
        return new(){Summary=$"Sort “{view.Title}” by {said}?",Button="Sort",Run=gate=>One("sort by "+said,gate,"“"+view.Title+"”",()=>explorer.Sort(view,job.By,job.Down),$"Sorted “{view.Title}” by {said}.")};
    }
    DirectStep View(FileJob job,ExplorerView view)=>new(){Summary=$"Show “{view.Title}” as {job.By}?",Button="Continue",
        Run=gate=>One("show as "+job.By,gate,"“"+view.Title+"”",()=>explorer.Show(view,job.By),$"“{view.Title}” now shows {job.By}.")};
    DirectStep Search(FileJob job,ExplorerView view)
    {
        string folder=view.Folder!=""?view.Folder:explorer.Searched(view);
        if(folder=="")return DirectStep.Say($"I can’t search “{view.Title}” itself. Open an ordinary folder first, or say “on Google” to search the web.");
        string words=Show(job.Names[0]);bool nothing=false;
        return new(){Summary=$"Search {Label(folder)} for {words}?",Button="Search",
            Run=gate=>One("search for "+words,gate,Label(folder),()=>{var (why,none)=explorer.Search(view with{Folder=folder},job.Names[0]);nothing=none;return why;},
                ()=>$"Searched {Label(folder)} for {words}"+(nothing?" and found nothing so far. Say “on Google” to search the web.":"."))};
    }
    DirectStep Properties(FileJob job,ExplorerView view)
    {
        if(view.Selected.Length>1 && job.By=="")return DirectStep.Say($"{view.Selected.Length} items are selected. Select only one.");
        // One selected folder is "this folder", the same as when it is moved or deleted.
        if(view.Selected is [var only] && (job.By=="" || Directory.Exists(only)))return Properties(view,only);
        // While results show, "this folder" is the one that was searched.
        if(view.Folder=="")view=view with{Folder=explorer.Searched(view)};
        if(view.Folder=="")return DirectStep.Say($"“{view.Title}” is not an ordinary folder.");
        return new(){Summary=$"Open the properties of {Label(view.Folder)}?",Button="Open",
            Run=gate=>One("properties",gate,Label(view.Folder),()=>explorer.Properties(view,null),$"Here are the properties of {Label(view.Folder)}.")};
    }
    DirectStep Properties(ExplorerView? view,string path)=>view==null?DirectStep.Say("Open that folder in File Explorer first, then ask again."):new(){Summary=$"Open the properties of {Show(path)}?",Button="Open",
        Run=gate=>One("properties",gate,Show(path),()=>explorer.Properties(view,path),$"Here are the properties of {Show(path)}.")};
    static (JobReport,Exception?) One(string asked,Action gate,string name,Func<string?> act,string done)=>One(asked,gate,name,act,()=>done);
    static (JobReport,Exception?) One(string asked,Action gate,string name,Func<string?> act,Func<string> done)
    {
        var run=new JobRun(asked,gate);
        if(run.Next(name)){if(act() is {} why)run.Failed(name,why);else run.Done(name);}
        return (run.Report(r=>r.Stopped?"Stopped. Nothing was changed.":r.Failed>0?r.Items[0].Why:done()),run.Reason);
    }
    DirectStep Mark(FileJob job,ExplorerView view)
    {
        if(job.Verb==FileVerb.Deselect && job.Items==null)
            return new(){Summary="Clear the selection?",Run=gate=>One("select nothing",gate,"“"+view.Title+"”",()=>{explorer.Clear(view);return null;},"Nothing is selected now.")};
        DirectStep Do(string[] paths,bool on,bool fresh)=>new(){Summary=$"{(on?"Select":"Deselect")} {Things(paths.Length,paths)}?",Button=on?"Select":"Deselect",Run=gate=>{
            var run=new JobRun((on?"select ":"deselect ")+Things(paths.Length,paths),gate);bool first=fresh;
            foreach(string path in paths){
                string name=Show(path);
                if(!run.Next(name))continue;
                try{explorer.Mark(view,path,on,first);first=false;run.Done(name);}
                catch(Exception e)when(e is not OutOfMemoryException){run.Failed(name,Why(e));}
            }
            return (run.Report(r=>Tell(r,on?"Selected":"Deselected",paths,"in “"+view.Title+"”")),run.Reason);
        }};
        if(job.Verb==FileVerb.Invert){
            if(view.Folder=="")return DirectStep.Say($"“{view.Title}” is not an ordinary folder.");
            var rest=Listing(view.Folder).Except(view.Selected,StringComparer.OrdinalIgnoreCase).ToArray();
            return rest.Length==0?DirectStep.Say("Everything was selected, so there is nothing else to select."):Do(rest,true,true);
        }
        return Pick(job,view,job.Items!,paths=>Do(paths,job.Verb==FileVerb.Select,job.Verb==FileVerb.Select));
    }
    DirectStep Count(FileJob job,ExplorerView? view,string[] paths)
    {
        string where=job.Items!.Which=="selected"?(paths.Length==1?"is":"are")+" selected":(paths.Length==1?"fits":"fit")+" in "+(job.Items.Place!=""?job.Items.Place:"“"+view!.Title+"”");
        string size="";
        if(job.By=="size" || job.Items.Which=="selected"){
            var (bytes,all)=Size(paths,DateTime.UtcNow.AddSeconds(3));
            size=$", {(all?"":"more than ")}{Bytes(bytes)} in total";
        }
        return DirectStep.Answer($"{Things(paths.Length,paths)} {where}{size}: {Some(paths.Select(Show).ToArray())}.");
    }
    internal static string Bytes(long n)=>n<1024?n+" bytes":n<1L<<20?$"{n/1024d:F0} KB":n<1L<<30?$"{n/(double)(1L<<20):F1} MB":$"{n/(double)(1L<<30):F1} GB";
    static (long Bytes,bool All) Size(string[] paths,DateTime until)
    {
        long total=0;
        foreach(string path in paths)
            try{
                if(File.Exists(path)){total+=new FileInfo(path).Length;continue;}
                foreach(var file in new DirectoryInfo(path).EnumerateFiles("*",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint})){
                    total+=file.Length;
                    if(DateTime.UtcNow>until)return (total,false);
                }
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return (total,false);}
        return (total,true);
    }

    DirectStep Create(FileJob job)
    {
        if(job.Names.Length==0)return new(){Question="What should I call the new folder?",Named=name=>Prepare(job with{Names=[name]})};
        foreach(string name in job.Names)if(ExplorerRequest.BadName(name) is {} bad)return DirectStep.Say(bad);
        if(job.Names.Length>20)return DirectStep.Say("That is more than 20 folders. Ask for up to 20 at a time.");
        DirectStep At(string folder)
        {
            if(folder=="" || !Directory.Exists(folder))return DirectStep.Say("That is not an ordinary folder. Say where, such as “on my desktop”.");
            if(Barred(folder) is {} why)return DirectStep.Say($"I didn’t make a folder in {Label(folder)} because {why}.");
            string names=Some(job.Names.Select(n=>Show(n)).ToArray());
            return new(){Summary=$"Make {names} in {Label(folder)}?",Button="Create",Run=gate=>{
                var run=new JobRun("make "+names,gate);
                foreach(string name in job.Names){
                    string path=Path.Combine(folder,name);
                    if(!run.Next(Show(name)))continue;
                    if(Exists(path)){run.Skipped(Show(name),"it is already there");if(Directory.Exists(path)){folders.Add(path);if(job.Names.Length==1)Made=path;}continue;}
                    try{Directory.CreateDirectory(path);Made=path;folders.Add(path);run.Done(Show(name),new("create-folder","",path));}
                    catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){run.Failed(Show(name),Why(e));}
                }
                return (run.Report(r=>Tell(r,"Made",null,"in "+Label(folder))),run.Reason);
            }};
        }
        if(job.Place!="")return At(explorer.Place(job.Place)??"");
        var views=explorer.Views();
        if(views.FirstOrDefault(v=>v.Window==front) is {} here)return At(here.Folder);
        var open=views.Where(v=>v.Folder!="").Take(4).Select(v=>(Label:v.Title,v.Folder)).ToList();
        foreach(string known in new[]{"desktop","documents"})if(explorer.Place(known) is {} path && !open.Any(o=>Equal(o.Folder,path)))open.Add((known=="desktop"?"Desktop":"Documents",path));
        return new(){Question="Where should I make it: "+string.Join(", ",open.Select((o,i)=>$"{i+1}. “{o.Label}”"))+"?",Choices=open.Select(o=>(o.Label,(Func<DirectStep>)(()=>At(o.Folder)))).ToArray()};
    }

    DirectStep Rename(string path,string name)
    {
        string old=Path.GetFileName(path),ending=Directory.Exists(path)?"":Path.GetExtension(old),said=Path.GetExtension(name);
        if(ending!="" && !said.Equals(ending,Same)){
            // "Report.txt" for a Word file would only break the file.
            if(FileRequest.CanOpen("x"+said))return DirectStep.Say($"{Show(path)} is a {ending} file. Another ending doesn’t convert it, so I left the name alone.");
            name+=ending;
        }
        if(ExplorerRequest.BadName(name) is {} bad)return DirectStep.Say(bad);
        if(Fixed(path) is {} why)return DirectStep.Say($"I left {Show(path)} alone because {why}.");
        string dest=Path.Combine(Path.GetDirectoryName(path)!,name);
        return new(){Summary=$"Rename {Show(path)} to {Show(name)}?",Button="Rename",Run=gate=>{
            var run=new JobRun($"rename {Show(path)} to {Show(name)}",gate);
            if(run.Next(Show(path))){
                if(!Exists(path))run.Failed(Show(path),"it is gone");
                else if(old==name)run.Skipped(Show(path),"it already has that name");
                else if(Exists(dest) && !old.Equals(name,Same))run.Skipped(Show(path),"that name is already in use");
                else try{MoveOne(path,dest);run.Done(Show(path),new("rename",path,dest));}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException){run.Failed(Show(path),Why(e));}
            }
            return (run.Report(r=>r.Done==1?$"Renamed {Show(path)} to {Show(name)}.":Tell(r,"Renamed",null,"")),run.Reason);
        }};
    }

    DirectStep NameAll(string[] paths,string[] names)
    {
        if(paths.Length!=names.Length)return DirectStep.Say($"There are {Things(paths.Length,paths)} and {names.Length} names, so I didn’t rename anything.");
        var pairs=new List<(string From,string To)>();
        for(int i=0;i<paths.Length;i++){
            string name=names[i],ending=Directory.Exists(paths[i])?"":Path.GetExtension(paths[i]);
            if(ending!="" && !name.EndsWith(ending,Same)){
                if(FileRequest.CanOpen("x"+Path.GetExtension(name)))return DirectStep.Say($"{Show(paths[i])} is a {ending} file. Another ending doesn’t convert it, so I left the names alone.");
                name+=ending;
            }
            if(ExplorerRequest.BadName(name) is {} bad)return DirectStep.Say(bad);
            if(Fixed(paths[i]) is {} why)return DirectStep.Say($"I left {Show(paths[i])} alone because {why}.");
            pairs.Add((paths[i],Path.Combine(Path.GetDirectoryName(paths[i])!,name)));
        }
        if(pairs.Select(p=>p.To).Distinct(StringComparer.OrdinalIgnoreCase).Count()<pairs.Count)return DirectStep.Say("Two of them would get the same name, so I didn’t rename anything.");
        if(pairs.FirstOrDefault(p=>Exists(p.To) && !Equal(p.From,p.To)) is {To:not null} busy)return DirectStep.Say($"{Show(busy.To)} is already there, so I didn’t rename anything.");
        string all=string.Join(", ",pairs.Take(5).Select(p=>$"{Show(p.From)} to {Show(p.To)}"))+(pairs.Count>5?$" and {pairs.Count-5} more":"");
        return new(){Summary=$"Rename {all}?",Button="Rename",Run=gate=>{
            var run=new JobRun("rename "+Things(paths.Length,paths),gate);
            foreach(var (from,to) in pairs){
                string name=Show(from);
                if(!run.Next(name))continue;
                if(!Exists(from))run.Failed(name,"it is gone");
                else if(from==to)run.Done(name);
                else if(Exists(to) && !Equal(from,to))run.Skipped(name,"that name is already in use");
                else try{MoveOne(from,to);run.Done(name,new("rename",from,to));}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException){run.Failed(name,Why(e));}
            }
            return (run.Report(r=>r.Complete?$"Renamed {all}.":Tell(r,"Renamed",paths,"")),run.Reason);
        }};
    }
    DirectStep Zip(FileJob job,string[] paths)
    {
        string folder=Path.GetDirectoryName(paths[0])!,name=job.Names.FirstOrDefault() is {Length:>0} said?said:paths.Length==1?Path.GetFileNameWithoutExtension(paths[0]):Path.GetFileName(folder);
        if(ExplorerRequest.BadName(name+".zip") is {} bad)return DirectStep.Say(bad);
        if(Barred(folder) is {} barred)return DirectStep.Say($"I didn’t use {Label(folder)} because {barred}.");
        string dest=Path.Combine(folder,name+".zip");
        if(Exists(dest))return DirectStep.Say($"{Show(dest)} is already there, and I don’t replace it. Say another name.");
        string what=Things(paths.Length,paths);
        return new(){Summary=$"Put {what} in {Show(dest)}?",Button="Zip",Run=gate=>{
            var run=new JobRun($"zip {what}",gate);
            // Under a temporary name, so a stopped one never looks finished. The files themselves stay where they are.
            string part=Path.Combine(folder,".godview-"+Guid.NewGuid().ToString("N")[..12]);
            if(run.Next(Show(dest)))
                try{
                    using(var zip=System.IO.Compression.ZipFile.Open(part,System.IO.Compression.ZipArchiveMode.Create)){
                        void Add(string path,string at)
                        {
                            try{gate();}catch(Exception e){throw new Halted(e);}
                            if(!Directory.Exists(path)){System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(zip,path,at);return;}
                            var inside=new DirectoryInfo(path);
                            if((inside.Attributes&FileAttributes.ReparsePoint)!=0 && !path.Contains("OneDrive",Same))throw new IOException("it has a link to another place inside");
                            var items=inside.GetFileSystemInfos();
                            if(items.Length==0)zip.CreateEntry(at+"/");
                            foreach(var item in items)Add(item.FullName,at+"/"+item.Name);
                        }
                        foreach(string path in paths)Add(path,Path.GetFileName(path));
                    }
                    File.Move(part,dest,false);run.Done(Show(dest),new("copy",paths[0],dest));
                }
                catch(Halted e){run.Halt(Show(dest),"I stopped, so the unfinished zip file was removed",e.InnerException!);}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidDataException){run.Failed(Show(dest),Why(e));}
                finally{try{if(File.Exists(part))File.Delete(part);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}
            return (run.Report(r=>r.Complete?$"Put {what} in {Show(dest)}.":Tell(r,"Made",null,"")),run.Reason);
        }};
    }

    DirectStep Recycle(string[] paths)
    {
        var known=paths.Select(p=>(Path:p,Stamp:Stamp(p))).ToArray();
        string question=$"Move {Things(paths.Length,paths)} to the Recycle Bin: {Some(paths.Select(Show).ToArray())}?";
        return new(){Question=question,Summary=question,Button="Move to Recycle Bin",Run=gate=>{
            var run=new JobRun($"move {Things(paths.Length,paths)} to the Recycle Bin",gate);
            foreach(var (path,stamp) in known){
                string name=Show(path);
                if(!run.Next(name))continue;
                if(!Exists(path)){run.Failed(name,"it is gone");continue;}
                // The yes was for this file, not for a newer one with its name.
                if(Stamp(path)!=stamp){run.Skipped(name,"it changed after I asked");continue;}
                if(Fixed(path) is {} why){run.Skipped(name,why);continue;}
                try{
                    string bin=explorer.Recycle(path);
                    if(Exists(path))run.Failed(name,"Windows left it where it was");
                    else run.Done(name,new("recycle",path,bin));
                }catch(Exception e)when(e is not OutOfMemoryException){run.Failed(name,Why(e));}
            }
            return (run.Report(r=>Tell(r,"Moved",paths,"to the Recycle Bin")),run.Reason);
        }};
    }
    const int Deep=50000;
    internal static (DateTime,DateTime,long) Stamp(string path)
    {
        try{
            var i=new FileInfo(path);
            if(!Directory.Exists(path))return (i.CreationTimeUtc,i.LastWriteTimeUtc,i.Exists?i.Length:0);
            // A folder's own dates say nothing about work saved deeper inside it.
            var inside=new HashCode();int n=0;
            foreach(var item in new DirectoryInfo(path).EnumerateFileSystemInfos("*",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint})){
                inside.Add(item.FullName,StringComparer.OrdinalIgnoreCase);
                if(item is FileInfo file){inside.Add(file.LastWriteTimeUtc);inside.Add(file.Length);}
                if(++n==Deep)break;
            }
            return (i.CreationTimeUtc,default,((long)n<<32)|(uint)inside.ToHashCode());
        }
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){return default;}
    }

    /// <summary>The one file with this name on the screen. Null when two could be meant, because Windows can hide the endings.</summary>
    internal static string? Shown(string shown,IEnumerable<string> paths)
    {
        var all=paths.ToArray();
        var exact=all.Where(p=>Path.GetFileName(p).Equals(shown,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(exact.Length==1)return exact[0];
        var bare=all.Where(p=>Path.GetFileNameWithoutExtension(p).Equals(shown,StringComparison.OrdinalIgnoreCase)).ToArray();
        return exact.Length==0 && bare.Length==1?bare[0]:null;
    }
    /// <summary>One file and one folder that were pointed at. The same checks as every other move.</summary>
    internal DirectStep Pointed(PointedFile f)
    {
        if(!Exists(f.Path) || !Directory.Exists(f.Folder))return DirectStep.Say("That file or folder is gone. Nothing was changed.");
        var step=Carry(new(f.Copy?FileVerb.Copy:FileVerb.Move){Into=f.Folder},null,[f.Path]);
        return f.Ask && step.Run!=null && step.Question==null?step with{Question=$"{(f.Copy?"Copy":"Move")} {Show(f.Path)} to {Label(f.Folder)}{(Path.GetFileName(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(f.Folder))) is {Length:>0} above?" in “"+above+"”":"")}?"}:step;
    }
    DirectStep Carry(FileJob job,ExplorerView? view,string[] paths)
    {
        bool copies=job.Verb==FileVerb.Copy;
        string source=Path.GetDirectoryName(paths[0])??"";
        DirectStep Into(string folder,bool make)
        {
            if(Barred(folder) is {} barred)return DirectStep.Say($"I didn’t use {Label(folder)} because {barred}.");
            string what=Things(paths.Length,paths),verb=copies?"Copy":"Move";
            string summary=$"{verb} {what} to {(make?"a new folder, ":"")}{Label(folder)}: {Some(paths.Select(Show).ToArray())}?";
            return new(){Question=paths.Length>Many?summary:null,Summary=summary,Button=verb,
                Run=gate=>Carry(copies,paths,folder,make,false,gate),
                After=report=>{
                    // Only names that were taken get a second chance, and never by replacing the other file.
                    var taken=paths.Where(p=>report.Items.Any(i=>i.State==JobState.Skipped && i.Why==Taken && i.Name==Show(p))).ToArray();
                    if(report.Stopped || taken.Length==0)return null;
                    string ask=taken.Length==1?"Should I keep both, with a number added to the new one?":"Should I keep both of each, with a number added to the new ones?";
                    return new(){Question=ask,Summary=ask,Button="Keep both",Run=gate=>Carry(copies,taken,folder,false,true,gate)};
                }};
        }
        if(job.Into is {} folder)return Into(folder,false);
        if(job.Dest=="@made")return Made==""?DirectStep.Say("Which folder do you mean? Say its name."):Into(Made,false);
        if(job.Place=="" && MadeAs(job.Dest) is {} ours)return Into(ours,false);
        if(job.Dest=="@other"){
            var others=explorer.Views().Where(v=>v.Folder!="" && !Equal(v.Folder,source)).ToArray();
            if(others.Length==1)return Into(others[0].Folder,false);
            return DirectStep.Say(others.Length==0?"No other folder is open in File Explorer.":"Several other folders are open. Say the name of the one you mean.");
        }
        if(Known.Contains(job.Dest) && job.Place==""){
            // A folder here with the same name is not the main one, so the main one is what the words mean.
            return explorer.Place(job.Dest) is {} known && Directory.Exists(known)?Into(known,false):DirectStep.Say($"I couldn’t find your {job.Dest} folder.");
        }
        string parent=job.Place!=""?explorer.Place(job.Place)??"":source;
        DirectStep New(string name)
        {
            if(ExplorerRequest.BadName(name) is {} bad)return DirectStep.Say(bad);
            if(parent=="" || !Directory.Exists(parent))return DirectStep.Say("I couldn’t find where that folder should go.");
            string path=Path.Combine(parent,name);
            return File.Exists(path)?DirectStep.Say($"A file is already called {Show(name)}, so I can’t make that folder."):Into(path,!Directory.Exists(path));
        }
        if(job.Dest.StartsWith("@new:"))return New(job.Dest[5..]);
        // An existing folder: beside the files, in the place that was named, one of the main places, or one that is open.
        string want=FileRequest.Fold(job.Dest);
        var folders=new List<string>();
        foreach(string at in job.Place!=""?[parent]:new[]{parent,view?.Folder??""}.Concat(Places()).Where(p=>p!="").Distinct(StringComparer.OrdinalIgnoreCase)){
            try{folders.AddRange(Directory.EnumerateDirectories(at).Where(d=>FileRequest.Fold(Path.GetFileName(d))==want));}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){continue;}
            // The closest one wins. Another one far away with the same name is not a reason to ask.
            if(folders.Count>0)break;
        }
        if(folders.Count==0)folders.AddRange(explorer.Views().Where(v=>v.Folder!="" && FileRequest.Fold(Path.GetFileName(v.Folder))==want).Select(v=>v.Folder).Distinct(StringComparer.OrdinalIgnoreCase));
        folders.RemoveAll(f=>paths.Any(p=>Equal(p,f)));
        if(folders.Count==1)return Into(folders[0],false);
        if(folders.Count>1)return new(){Question="Which folder: "+string.Join(", ",folders.Take(6).Select((f,i)=>$"{i+1}. {Label(f)} in {Label(Path.GetDirectoryName(f)!)}"))+"?",
            Choices=folders.Take(6).Select(f=>(Path.GetFileName(Path.GetDirectoryName(f)!),(Func<DirectStep>)(()=>Into(f,false)))).ToArray()};
        if(!job.SureDest && !job.Sure && job.Items!.Which!="selected" )return DirectStep.Other;
        return new(){Question=$"I found no folder called {Show(job.Dest)}. Should I make it in {Label(parent)}?",Yes=()=>New(job.Dest)};
    }
    internal const string Taken="that name is already there";
    (JobReport,Exception?) Carry(bool copies,string[] paths,string folder,bool make,bool both,Action gate)
    {
        var run=new JobRun($"{(copies?"copy":"move")} {Things(paths.Length,paths)} to {Label(folder)}",gate);
        if(!both)carried.Clear();
        string what=Things(paths.Length,paths);
        if(make){
            if(!run.Next(Label(folder)))goto end;
            try{Directory.CreateDirectory(folder);Made=folder;run.Done(Label(folder),new("create-folder","",folder));}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){run.Failed(Label(folder),Why(e));foreach(string p in paths)run.Skipped(Show(p),"the new folder could not be made");goto end;}
        }
        foreach(string path in paths){
            string name=Show(path);
            if(!run.Next(name))continue;
            bool dir=Directory.Exists(path);
            if(!dir && !File.Exists(path)){run.Failed(name,"I couldn’t find it as an ordinary file");continue;}
            if(Equal(path,folder) || dir && Inside(folder,path)){run.Skipped(name,"a folder can’t go inside itself");continue;}
            if((copies?Barred(path):Fixed(path)) is {} why){run.Skipped(name,why);continue;}
            string dest=Path.Combine(folder,Path.GetFileName(path));
            if(Equal(dest,path) && !copies){run.Skipped(name,"it is already in that folder");continue;}
            if(Exists(dest)){if(!both){run.Skipped(name,Taken);continue;}dest=Free(dest,dir);}
            try{
                if(!copies && (!dir || Equal(Drive(path),Drive(dest))))MoveOne(path,dest);
                else if(!dir)File.Copy(path,dest,false);
                else CopyFolder(path,dest,gate);
                if(!Exists(dest)){run.Failed(name,"I couldn’t find it in the new place");continue;}
                carried.Add(dest);
                if(copies || !dir || !Exists(path)){run.Done(name,new(copies?"copy":"move",path,dest));continue;}
                // Between drives a folder is copied whole first. The original then goes to the Recycle Bin, not away for good.
                string? kept=null;
                try{explorer.Recycle(path);if(Exists(path))kept="Windows left it where it was";}catch(Exception e)when(e is not OutOfMemoryException){kept=Why(e);}
                // One change, not a copy and a deletion: an undo that took only the copy away would leave neither.
                run.Done(name,new(Exists(path)?"copy":"move-drive",path,dest));
                if(kept!=null)run.Failed("the original of "+name,"it is still there: "+kept);
            }
            catch(Halted e){run.Halt(name,"I stopped, so the unfinished copy was removed",e.InnerException!);}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){run.Failed(name,Why(e));}
        }
        end:
        return (run.Report(r=>Tell(r,copies?"Copied":"Moved",paths,"to "+Label(folder),make && r.Changes.Any(c=>c.Kind=="create-folder"))),run.Reason);
    }
    // Neither call replaces a file that is there, even one that appears at the last moment.
    static void MoveOne(string path,string dest){if(Directory.Exists(path))Directory.Move(path,dest);else File.Move(path,dest,false);}
    static string Free(string path,bool dir)
    {
        string folder=Path.GetDirectoryName(path)!,name=dir?Path.GetFileName(path):Path.GetFileNameWithoutExtension(path),ending=dir?"":Path.GetExtension(path);
        for(int i=2;;i++){string next=Path.Combine(folder,$"{name} ({i}){ending}");if(!Exists(next))return next;}
    }
    /// <summary>Tests replace it, because only Windows has drive letters.</summary>
    internal static Func<string,string> Drive=path=>Path.GetPathRoot(path)??"";
    sealed class Halted(Exception inner):Exception("Stopped",inner);
    /// <summary>Copies under a temporary name, so a stopped or failed copy never looks like a finished one.</summary>
    static void CopyFolder(string from,string to,Action gate)
    {
        string part=Path.Combine(Path.GetDirectoryName(to)!,".godview-"+Guid.NewGuid().ToString("N")[..12]);
        try{
            void Copy(string a,string b)
            {
                Directory.CreateDirectory(b);
                foreach(var item in new DirectoryInfo(a).EnumerateFileSystemInfos()){
                    try{gate();}catch(Exception e){throw new Halted(e);}
                    string target=Path.Combine(b,item.Name);
                    if(item is DirectoryInfo d){
                        if((d.Attributes&FileAttributes.ReparsePoint)!=0 && !d.FullName.Contains("OneDrive",Same))throw new IOException("it has a link to another place inside");
                        Copy(d.FullName,target);
                    }
                    else File.Copy(item.FullName,target,false);
                }
            }
            Copy(from,part);
            Directory.Move(part,to);
        }catch{
            // Only this app's own unfinished copy.
            try{if(Directory.Exists(part))Directory.Delete(part,true);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
            throw;
        }
    }

    internal static string Why(Exception e)=>e switch{
        UnauthorizedAccessException=>"Windows did not allow it",
        FileNotFoundException or DirectoryNotFoundException=>"it is gone",
        PathTooLongException=>"the path would be too long",
        IOException io when (io.HResult&0xffff) is 32 or 33=>"another app has it open",
        IOException io when (io.HResult&0xffff) is 39 or 112=>"the drive is full",
        IOException io when (io.HResult&0xffff) is 80 or 183=>Taken,
        IOException io when io.Message.StartsWith("it has a link")=>io.Message,
        InvalidOperationException=>e.Message.TrimEnd('.'),
        _=>"Windows reported a problem"};
    /// <summary>The result in plain words: what is done, then what is not and why.</summary>
    internal static string Tell(JobReport r,string verb,string[]? paths,string where,bool made=false)
    {
        var items=r.Items.Where(i=>!(made && i==r.Items[0])).ToArray();
        int done=items.Count(i=>i.State==JobState.Done);
        string text=r.Stopped?"Stopped. ":"";
        string[] names=items.Where(i=>i.State==JobState.Done).Select(i=>i.Name).ToArray();
        text+=done==0?made?$"The new folder is there, but nothing was {verb.ToLowerInvariant()}.":$"Nothing was {(verb=="Made"?"made":verb.ToLowerInvariant())}.":
            $"{verb} {(done<=3?Some(names):paths==null?done+" folders":done+(paths.Length==1?" item":" items"))}{(where==""?"":" ")}{where}{(made?", which is new":"")}.";
        foreach(var group in items.Where(i=>i.State!=JobState.Done).GroupBy(i=>(i.State,i.Why)))
            text+=$" {(group.Key.State==JobState.Failed?"Failed":"Skipped")} {Some(group.Select(i=>i.Name).ToArray())}: {group.Key.Why}.";
        return text;
    }
}
