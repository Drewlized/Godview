using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>A file that was downloaded. When is the time it was done, or for one that is still half there the time it began.</summary>
internal sealed record Fetched(string Path,DateTime When,long Size,bool Half=false,bool Runs=false)
{
    /// <summary>The name to say. "" while the browser has not given it one.</summary>
    internal string Name{get;init;}=System.IO.Path.GetFileName(Path);
}

/// <summary>
/// What was downloaded last: open it, say where it is or whether it is done, put it somewhere else, unzip it.
/// A program or script is only ever shown in its folder. Nothing here starts one.
/// </summary>
internal sealed partial class ExplorerJobs
{
    /// <summary>Tests replace these, because only Windows marks what came from the internet.</summary>
    internal static Func<string,bool> FromWeb=PcFiles.Marked;
    internal static Action<string,string> KeepMark=(from,to)=>{
        if(!OperatingSystem.IsWindows() || !PcFiles.Marked(from))return;
        File.WriteAllText(to+":Zone.Identifier",File.ReadAllText(from+":Zone.Identifier"));
    };
    /// <summary>The browser still has the file open for writing.</summary>
    internal static Func<string,bool> Writing=path=>{
        try{using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);return false;}
        catch(IOException e)when((e.HResult&0xffff) is 32 or 33){return true;}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}
    };
    internal static Func<DateTime> Clock=()=>DateTime.Now;
    /// <summary>What an earlier part of the same request was about.</summary>
    string fetched="";

    static readonly Regex runs=new(@"^\.(?:exe|msi|msix|msixbundle|appx|appxbundle|appinstaller|bat|cmd|com|scr|pif|cpl|ps1|psm1|vbs?|vbe|jse?|wsf|wsh|hta|msc|msp|reg|jar|lnk|url|gadget|inf|application|sh|py|pyw|rb|pl|ahk)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Program(string path)=>runs.IsMatch(Path.GetExtension(path.TrimEnd('.',' ')));
    // These are written once. For anything else a later change can be the person's own work in it.
    static readonly Regex written=new(@"^\.(?:zip|7z|rar|gz|tar|iso|exe|msi|mp4|mkv|mov|avi|webm|m4v|wmv|mp3|m4a|wav|flac|aac|ogg|epub)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    Fetched[]? Latest()
    {
        if(explorer.Place("downloads") is not {} home || !PcFiles.Local(home) || !Directory.Exists(home))return null;
        var now=Clock();var found=new List<Fetched>();
        var plain=new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System};
        var here=new DirectoryInfo(home).EnumerateFiles("*",plain).Take(20000).ToArray();
        foreach(var f in here){
            if(HalfFile.Is(f.Name)){
                string name=HalfFile.Whole(f.Name);
                // Firefox keeps the real name on an empty file beside it.
                if(name=="")name=here.Where(o=>o.Length==0 && Math.Abs((o.CreationTime-f.CreationTime).TotalSeconds)<3 && o.Extension.Equals(Path.GetExtension(HalfFile.Bare(f.Name)),Same)).Select(o=>o.Name).FirstOrDefault("");
                found.Add(new(f.FullName,f.CreationTime,Now(f),true,Writing(f.FullName)){Name=name});
            }
            else if(f.Length>0)found.Add(Done(f));
        }
        // Saved somewhere else on purpose. Only what the browser marked, and only from the last day.
        foreach(string other in new[]{"desktop","documents","pictures","videos","music"}.Select(explorer.Place).OfType<string>().Where(p=>PcFiles.Local(p) && Directory.Exists(p) && !Equal(p,home)))
            try{foreach(var f in new DirectoryInfo(other).EnumerateFiles("*",plain).Take(5000))if(f.Length>0 && now-f.CreationTime<TimeSpan.FromDays(1) && FromWeb(f.FullName))found.Add(Done(f));}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        return found.OrderByDescending(f=>f.When).ToArray();
    }
    static Fetched Done(FileInfo f)=>new(f.FullName,written.IsMatch(f.Extension) && f.LastWriteTime>f.CreationTime?f.LastWriteTime:f.CreationTime,f.Length);
    // The folder's own list can show an old size while the file is being written.
    static long Now(FileInfo f){try{using var file=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);return file.Length;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){return f.Length;}}

    static bool Fits(Fetched f,FileSet set)
    {
        string name=f.Name;
        if(name=="")return false;
        string ending=Path.GetExtension(name);
        if(set.Kind=="program"?!Program(name):set.Kind!="" && !FileRequest.Kinds.First(k=>k.Kind==set.Kind).Files.Split(' ').Contains(ending,StringComparer.OrdinalIgnoreCase))return false;
        return set.Terms.All(t=>FileRequest.Has(name,t));
    }
    static string Say(Fetched f)=>f.Name==""?"A download without a name yet":Show(f.Name);
    static string Age(TimeSpan t)=>t.TotalSeconds<75?"just now":t.TotalMinutes<90?$"{Math.Round(t.TotalMinutes)} minutes ago":t.TotalHours<24?Math.Round(t.TotalHours) is var h && h==1?"an hour ago":$"{h} hours ago":Math.Round(t.TotalDays) is var d && d==1?"a day ago":$"{d} days ago";
    static string Size(long n)=>n>0?", "+Bytes(n):"";
    string Home(string path)=>Label(Path.GetDirectoryName(path)!);

    DirectStep Download(FileJob job)
    {
        var set=job.Items!;var now=Clock();
        bool acts=job.By is not ("where" or "done");
        if(set.Which=="it" && (fetched!=""?fetched:DownloadTalk.Path) is {Length:>0} talked){
            // "Play the video" after an answer about a PDF is about another one.
            if(set.Kind!="" && !Directory.Exists(talked) && HalfFile.Whole(Path.GetFileName(talked)) is {Length:>0} called && !Fits(new(called,now,1),set))return DirectStep.Other;
            // An unzipped folder, or a file that has been moved since.
            if(Directory.Exists(talked))return About(job,talked,Folder(job,talked));
            var same=Latest()?.FirstOrDefault(f=>Equal(f.Path,talked));
            if(same==null && File.Exists(talked))same=Done(new(talked));
            // It was half there then, and has its real name now.
            if(same==null && HalfFile.Is(talked))same=HalfFile.Whole(Path.GetFileName(talked)) is {Length:>0} name?
                Latest()?.FirstOrDefault(f=>f.Name.Equals(name,Same)):null;
            if(same==null)return DirectStep.Say($"{(HalfFile.Is(talked)?"That download":Show(talked))} isn’t there any more, so I left everything alone.");
            // A file selected in the folder in front could be meant just as well.
            bool other=acts && job.By!="show" && explorer.Views().FirstOrDefault(v=>v.Window==front) is {Selected:{Length:>0} chosen} && !chosen.All(c=>Equal(c,same.Path));
            return For(job,same,other);
        }
        if(Latest() is not {} all)return DirectStep.Say("I couldn’t find your Downloads folder.");
        if(set.Which=="any")return State(all,now);
        if(set.Which=="it"){
            // Nobody spoke of a download. Only one of the last minutes can be meant, and only what was selected comes before it.
            if(job.By=="unzip" && explorer.Views().FirstOrDefault(v=>v.Window==front) is {Selected:[var marked]} && File.Exists(marked))return For(job,Done(new(marked)),false);
            bool begun=job.By=="done" && all.Any(f=>f.Runs);
            var fresh=all.FirstOrDefault(f=>f.Half?f.Runs:now-f.When<TimeSpan.FromMinutes(job.By is "where" or "done"?10:3) && (job.By!="unzip" && set.Kind=="" || Fits(f,new("newest"){Kind=job.By=="unzip"?"zip file":set.Kind})));
            if(begun)fresh=all.First(f=>f.Runs);
            return fresh==null?DirectStep.Other:For(job,fresh,acts && job.By is not ("unzip" or "show"));
        }
        if(job.By=="unzip" && set.Kind=="")set=set with{Kind="zip file"};
        var good=all.Where(f=>!f.Half && Fits(f,set)).ToArray();
        // One without a name yet can be the one that is meant.
        var part=all.FirstOrDefault(f=>f.Half && f.Runs && (f.Name=="" || Fits(f,set))) ?? all.FirstOrDefault(f=>f.Half && Fits(f,set));
        string what=set.Terms.Length>0?$" with “{string.Join(" ",set.Terms)}” in its name":set.Kind=="program"?" that is a program":set.Kind!=""?$" that is a {set.Kind}":"";
        if(part!=null && (good.Length==0 || part.When>good[0].When || job.By=="done" && part.Runs)){
            if(!acts)return For(job,part,false);
            string half=Half(part);
            DownloadTalk.About(part.Path);
            if(good.Length==0 || now-good[0].When>TimeSpan.FromHours(1) || job.By=="show")return job.By=="show"?For(job,part,false):DirectStep.Say(half);
            var last=good[0];
            string ask=$"{half} The last one that is done is {Say(last)}. Do you mean that one?";
            return new(){Question=ask,Summary=ask,Yes=()=>For(job,last,false)};
        }
        if(good.Length==0)return DirectStep.Say($"I see no download{what} in your Downloads folder.");
        // Several that came together: no word says which one.
        var batch=good.TakeWhile(f=>(good[0].When-f.When).TotalSeconds<=4).ToArray();
        if(acts && batch.Length is >1 and <=6)return new(){Question=$"{batch.Length} came at the same time: "+string.Join(", ",batch.Select((f,i)=>$"{i+1}. {Say(f)}"))+". Which one?",
            Choices=batch.Select(f=>(f.Name,(Func<DirectStep>)(()=>For(job,f,false)))).ToArray()};
        if(acts && set.Just && now-good[0].When>TimeSpan.FromDays(1) && job.By!="show"){
            string ask=$"The newest download{what} is {Say(good[0])}, from {Age(now-good[0].When)}. Do you mean that one?";
            return new(){Question=ask,Summary=ask,Yes=()=>For(job,good[0],false)};
        }
        return For(job,good[0],false);
    }
    string Half(Fetched f)=>f.Runs?$"{Say(f)} is still downloading{(f.Size>0?", "+Bytes(f.Size)+" so far":"")}.":$"{Say(f)} stopped before it was done{(f.Size>0?", after "+Bytes(f.Size):"")}.";
    DirectStep State(Fetched[] all,DateTime now)
    {
        var going=all.Where(f=>f.Runs).ToArray();
        if(going.Length==1)return About(going[0].Path,DirectStep.Answer(Half(going[0])));
        if(going.Length>1)return DirectStep.Answer($"{going.Length} downloads are still running: {Some(going.Select(Say).ToArray())}.");
        var last=all.FirstOrDefault();
        if(last==null || now-last.When>TimeSpan.FromDays(1))return DirectStep.Answer("Nothing is downloading in your Downloads folder.");
        return About(last.Path,DirectStep.Answer(last.Half?Half(last):$"Nothing is downloading any more. {Say(last)} was done {Age(now-last.When)}."));
    }
    DirectStep About(FileJob job,string path,DirectStep step)
    {
        if(step.NotMine)return step;
        fetched=path;DownloadTalk.About(path);
        var run=step.Run;
        return run==null?step:step with{Run=gate=>{
            var done=run(gate);
            // Where it is now. The next "it" means that one.
            if(done.Item1.Changes.LastOrDefault(c=>c.Kind!="create-folder") is {To.Length:>0} change)path=change.To;
            fetched=path;DownloadTalk.About(path);
            return done;
        }};
    }
    static DirectStep About(string path,DirectStep step){DownloadTalk.About(path);return step;}
    DirectStep For(FileJob job,Fetched f,bool ask)
    {
        string name=Say(f),where=Home(f.Path);var age=Clock()-f.When;
        DirectStep step;
        if(job.By=="done")step=DirectStep.Answer(f.Half?Half(f):$"Yes, {name} is done. It is in {where}{Size(f.Size)}.");
        else if(job.By=="where")step=DirectStep.Answer(f.Half?$"{Half(f)} It goes to {where}.":$"{name} is in {where}, downloaded {Age(age)}{Size(f.Size)}.");
        else if(job.By=="show")step=Reveal(f.Path,$"{(f.Half?Half(f)+" It":"Here is "+name+", and it")} is selected in {where}.",name);
        else if(f.Half)step=DirectStep.Say(Half(f)+(f.Runs?" I’ll leave it alone until it is done.":" The browser has to download it again."));
        else step=job.By switch{"open"=>Open(f.Path),"unzip"=>Unzip(job,f.Path),_=>Carry(new(job.By=="copy"?FileVerb.Copy:FileVerb.Move){Items=new(job.SureDest?"selected":"named"),Dest=job.Dest,Place=job.Place,SureDest=job.SureDest,Sure=job.SureDest},null,[f.Path])};
        if(ask && step is {Run:not null,Question:null}){
            string to=Known.Contains(job.Dest)?" to your "+job.Dest:job.Dest!=""?" to "+Show(job.Dest.Replace("@new:","")):"";
            string text=$"Do you mean the download {name}? I would {(job.By=="unzip"?"unzip":job.By)} it{to}.";
            step=step with{Question=text};
        }
        return About(job,f.Path,step);
    }
    DirectStep Folder(FileJob job,string path)
    {
        string name=Show(path);
        return job.By switch{
            "where"=>DirectStep.Answer($"{name} is in {Home(path)}."),"done"=>DirectStep.Answer($"Yes, {name} is there, in {Home(path)}."),
            "unzip"=>DirectStep.Say($"{name} is already a folder."),
            "open" or "show"=>new(){Summary=$"Open {name}?",Button="Open",Run=gate=>One("open "+name,gate,name,()=>explorer.OpenFolder(path),$"Here is {name}.")},
            _=>Carry(new(job.By=="copy"?FileVerb.Copy:FileVerb.Move){Items=new(job.SureDest?"selected":"named"),Dest=job.Dest,Place=job.Place,SureDest=job.SureDest,Sure=job.SureDest},null,[path])};
    }
    DirectStep Open(string path)
    {
        string name=Show(path),where=Home(path);
        if(Program(path))return Reveal(path,$"{name} is a program or script, and I don’t start those after a download. It is selected in {where}, so you can start it yourself if you trust it.",name);
        if(!FileRequest.CanOpen(path))return Reveal(path,$"I don’t open {(Path.GetExtension(path) is {Length:>1} e?e+" files":"files without an ending")} from the internet. {name} is selected in {where}.",name);
        return new(){Summary=$"Open {name} from {where}?",Button="Open",Run=gate=>One("open "+name,gate,name,()=>explorer.OpenFile(path),$"Opening {name} from {where}.")};
    }
    DirectStep Reveal(string path,string said,string name)=>new(){Summary=$"Show {name} in its folder?",Button="Show",Run=gate=>One("show "+name,gate,name,()=>{
        string folder=Path.GetDirectoryName(path)!;
        if(explorer.OpenFolder(folder) is {} why)return why;
        // The folder is what matters. Without the mark, the person still sees it.
        try{if(explorer.Views().FirstOrDefault(v=>Equal(v.Folder,folder)) is {} view)explorer.Mark(view,path,true,true);else said=said.Replace("is selected in","is in");}
        catch(Exception e)when(e is not OutOfMemoryException){said=said.Replace("is selected in","is in");}
        return null;
    },()=>said)};

    const int MostEntries=50000;const long MostBytes=100L<<30;
    /// <summary>Tests replace it.</summary>
    internal static Func<string,long> Room=folder=>new DriveInfo(Path.GetPathRoot(folder)!).AvailableFreeSpace;
    DirectStep Unzip(FileJob job,string path)
    {
        string name=Show(path),ending=Path.GetExtension(path);
        if(!ending.Equals(".zip",Same))return DirectStep.Say(Regex.IsMatch(ending,@"^\.(?:7z|rar|gz|tar|tgz|bz2|xz)$",RegexOptions.IgnoreCase)?$"{name} is a {ending} file, and I can only unzip .zip files.":$"{name} is not a zip file.");
        string folder=job.Dest==""?Path.GetDirectoryName(path)!:Known.Contains(job.Dest)?explorer.Place(job.Dest)??"":"";
        if(job.Dest!="" && folder=="")return DirectStep.Say("I can unzip it where it is, or into one of your main folders such as Documents.");
        if(!Directory.Exists(folder))return DirectStep.Say("I couldn’t find that folder.");
        if(Barred(folder) is {} barred)return DirectStep.Say($"I didn’t use {Label(folder)} because {barred}.");
        return new(){Summary=$"Unzip {name} in {Label(folder)}?",Button="Unzip",Run=gate=>{
            var run=new JobRun("unzip "+name,gate);string made="";int files=0;
            string part=Path.Combine(folder,".godview-"+Guid.NewGuid().ToString("N")[..12]);
            if(run.Next(name))
                try{
                    using(var zip=ZipFile.OpenRead(path)){
                        if(Refused(zip,folder) is {} why){run.Failed(name,why);goto end;}
                        Directory.CreateDirectory(part);
                        void Step(){try{gate();}catch(Exception e){throw new Halted(e);}}
                        var buffer=new byte[1<<20];
                        foreach(var entry in zip.Entries){
                            Step();
                            string to=Path.Combine([part,..Parts(entry.FullName)]);
                            if(entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\')){Directory.CreateDirectory(to);continue;}
                            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                            using(var from=entry.Open())using(var file=new FileStream(to,FileMode.CreateNew,FileAccess.Write)){
                                long left=entry.Length;uint sum=~0u;
                                for(int n;(n=from.Read(buffer))>0;Step()){
                                    // More than it said it holds is how a small file fills a drive.
                                    if((left-=n)<0)throw new InvalidDataException();
                                    for(int i=0;i<n;i++)sum=sums[(sum^buffer[i])&255]^(sum>>8);
                                    file.Write(buffer,0,n);
                                }
                                // .NET doesn’t compare the checksum itself.
                                if(left!=0 || ~sum!=entry.Crc32)throw new InvalidDataException();
                            }
                            // Windows goes on warning about programs that came out of a download.
                            KeepMark(path,to);files++;
                        }
                    }
                    // A zip file that holds one folder gives that folder, not a folder in a folder.
                    var top=Directory.GetFileSystemEntries(part);
                    bool single=top.Length==1 && Directory.Exists(top[0]);
                    string called=single?Path.GetFileName(top[0]):Path.GetFileNameWithoutExtension(path).TrimEnd('.',' ');
                    if(ExplorerRequest.BadName(called)!=null)called="Unzipped";
                    string dest=Path.Combine(folder,called);
                    if(Exists(dest))dest=Free(dest,true);
                    Directory.Move(single?top[0]:part,dest);
                    made=dest;Made=dest;run.Done(name,new("made",path,dest));
                }
                catch(Halted e){run.Halt(name,"I stopped, so the unfinished folder was removed",e.InnerException!);}
                catch(InvalidDataException){run.Failed(name,"it is damaged or not a real zip file");}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException){run.Failed(name,Why(e));}
                // Only this app's own unfinished folder.
                finally{try{if(Directory.Exists(part))Directory.Delete(part,true);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}
            end:
            return (run.Report(r=>r.Done==1?$"Unzipped {name}: {files} {(files==1?"file":"files")} in the folder {Show(made)}, in {Label(folder)}.":
                r.Stopped?"Stopped. The unfinished folder was removed.":$"I didn’t unzip {name}, because {r.Items[0].Why}."),run.Reason);
        }};
    }
    static readonly uint[] sums=Enumerable.Range(0,256).Select(i=>{uint c=(uint)i;for(int k=0;k<8;k++)c=(c&1)!=0?0xEDB88320^(c>>1):c>>1;return c;}).ToArray();
    static string[] Parts(string entry)=>entry.Split(['/','\\'],StringSplitOptions.RemoveEmptyEntries);
    /// <summary>Everything is looked at before the first file is written.</summary>
    static string? Refused(ZipArchive zip,string folder)
    {
        if(zip.Entries.Count==0)return "it is empty";
        if(zip.Entries.Count>MostEntries)return $"it holds more than {MostEntries:N0} files";
        long all=0;var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in zip.Entries){
            var parts=Parts(entry.FullName);
            if(entry.FullName.StartsWith('/') || entry.FullName.StartsWith('\\') || parts.Length==0 || parts.Any(p=>p.Trim('.',' ')==""))return "a file in it would land outside its own folder";
            if(parts.Any(p=>ExplorerRequest.BadName(p)!=null))return "a file in it has a name that Windows can’t use";
            if(!entry.FullName.EndsWith('/') && !names.Add(string.Join('/',parts)))return "two files in it have the same name";
            if(entry.IsEncrypted)return "it has a password. Open it in File Explorer and type the password there";
            all+=entry.Length;
            if(entry.Length<0 || all>MostBytes)return "what is in it is too large";
        }
        return all>Room(folder)-(1L<<30)?"there isn’t enough room on the drive":null;
    }
}
