using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace DrewOrbit;

// Windows gives each file a number that stays when it is renamed or moved.
internal interface IFileSight{
    string? Id(string path);
    // Where that file is now. Null when it is gone, or on another drive.
    string? Where(string id);
}

// While a job is shown. It follows only files that were selected in File Explorer, so what other
// programs do to their own files is never taken for the person's work.
internal sealed class JobFiles(IFileSight sight,DateTime started){
    const int Most=100;
    sealed class Followed{public string Id="",First="",Path="";public int Item;public (long,DateTime) Look;}
    readonly List<Followed> all=new();
    int items;
    internal bool Any=>all.Count>0;
    // After looking away. What happened meanwhile isn't told.
    internal void Forget(){all.Clear();}

    static (long,DateTime) Look(string path){
        try{return Directory.Exists(path)?(-1,default):new FileInfo(path) is {Exists:true} f?(f.Length,f.LastWriteTimeUtc):default;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){return default;}
    }
    internal List<FileStep> See(string[] selected){
        var did=Check();
        if(selected.Length is 0 or >Most)return did;
        int group=0;
        foreach(string path in selected){
            if(all.Any(f=>Same(f.Path,path)))continue;
            if(sight.Id(path) is not {} id || all.Any(f=>f.Id==id))continue;
            var look=Look(path);
            // Pasted: the same name, size and date as a file that is being followed, in another folder.
            var from=look.Item1<=0 || !New(path)?null:all.FirstOrDefault(f=>f.Look==look && !Same(Folder(f.Path),Folder(path)) && Twin(f.Path,path));
            if(from!=null){
                // To another drive Windows copies a file and then takes the first one away.
                bool gone=!File.Exists(from.Path);
                Tell(did,new(gone?"move":"copy",Number(from),Folder(from.Path),Folder(path)));
                // What follows is about the copy. The first file can still be selected again, as another file.
                from.Id=id;from.Path=path;
                continue;
            }
            // Files that were selected together are one part of the job.
            if(all.Count<Most)all.Add(new(){Id=id,First=path,Path=path,Look=look,Item=-(group==0?group=++groups:group)});
        }
        return did;
    }
    int groups;
    bool New(string path){try{return File.GetCreationTimeUtc(path)>=started;}catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}}
    // A number is given when something happens to a file, not when it is only selected.
    int Number(Followed f){
        if(f.Item>0)return f.Item;
        int group=f.Item;items++;
        foreach(var same in all.Where(x=>x.Item==group))same.Item=items;
        return items;
    }
    static bool Twin(string a,string b){
        string one=Path.GetFileNameWithoutExtension(a),two=Path.GetFileNameWithoutExtension(b);
        return Same(Path.GetExtension(a),Path.GetExtension(b)) && (Same(one,two) || Regex.IsMatch(two,"^"+Regex.Escape(one)+@" (?:\(\d+\)|- .+)$",RegexOptions.IgnoreCase));
    }
    internal List<FileStep> Check(){
        var did=new List<FileStep>();
        foreach(var f in all.ToArray()){
            string? now=sight.Where(f.Id);
            if(now==null || Same(now,f.Path) && now==f.Path){continue;}
            string old=f.Path,before=Folder(old),after=Folder(now);
            if(Regex.IsMatch(now,@"^[A-Za-z]:\\\$Recycle\.Bin\\",RegexOptions.IgnoreCase)){Tell(did,new("recycle",Number(f),before));all.Remove(f);continue;}
            f.Path=now;
            string name=Path.GetFileName(old),next=Path.GetFileName(now);
            bool moved=!Same(before,after),numbered=moved && Twin(old,now);
            if(name!=next && !numbered){
                bool folder=Directory.Exists(now);
                string a=folder?name:Path.GetFileNameWithoutExtension(name),b=folder?next:Path.GetFileNameWithoutExtension(next);
                var shape=NameShape.Learn(a,b);
                Tell(did,new("rename",Number(f),before,"",shape?.From??"",shape?.New??(b.AsSpan().ContainsAny('{','}')?"":b)));
            }
            if(moved)Tell(did,new("move",Number(f),before,after));
        }
        return did;
    }
    // Five files moved at once are one step. Several names given at once have no single rule.
    static void Tell(List<FileStep> did,FileStep step){
        int at=did.FindIndex(d=>d.How==step.How && d.Item==step.Item && d.To==step.To);
        if(at<0)did.Add(step);else if(step.How=="rename" && did[at]!=step)did[at]=did[at] with{From="",New=""};
    }
    internal static bool Same(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase);
    internal static string Folder(string path)=>Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path))??"";

    // Opening a followed file is a step with that file, not with the name it had.
    internal FileStep? Opened(string row){
        var fit=all.Where(f=>File.Exists(f.Path) && (Same(Path.GetFileName(f.Path),row) || Same(Path.GetFileNameWithoutExtension(f.Path),row))).ToArray();
        return fit.Length==1?new("open",Number(fit[0]),Folder(fit[0].Path)):null;
    }
}

internal sealed class WindowsFiles:IFileSight{
    // The three times are pairs of 4 bytes, so nothing is left empty before them.
    [StructLayout(LayoutKind.Sequential,Pack=4)] struct Info{public uint Attributes;public long Created,Used,Written;public uint Volume,SizeHigh,SizeLow,Links,High,Low;}
    [StructLayout(LayoutKind.Sequential)] struct Wanted{public uint Size,Kind;public long Id,More;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint how,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetFileInformationByHandle(SafeFileHandle file,out Info info);
    [DllImport("kernel32.dll",SetLastError=true)] static extern SafeFileHandle OpenFileById(SafeFileHandle volume,ref Wanted id,uint access,uint share,IntPtr security,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern uint GetFinalPathNameByHandleW(SafeFileHandle file,StringBuilder path,uint size,uint flags);
    // Opened for a moment only, and for nothing but its place. An open file could keep the person from renaming its folder.
    static SafeFileHandle Open(string path)=>CreateFileW(path,0x80,7,0,3,0x02000000,0);
    public string? Id(string path){
        if(!PcFiles.Local(path))return null;
        using var h=Open(path);
        return !h.IsInvalid && GetFileInformationByHandle(h,out var i)?Path.GetPathRoot(path)+"|"+(((ulong)i.High<<32)|i.Low):null;
    }
    public string? Where(string id){
        int at=id.IndexOf('|');
        using var root=Open(id[..at]);
        if(root.IsInvalid)return null;
        var wanted=new Wanted{Size=(uint)Marshal.SizeOf<Wanted>(),Id=(long)ulong.Parse(id[(at+1)..])};
        using var h=OpenFileById(root,ref wanted,0x80,7,0,0x02000000);
        if(h.IsInvalid)return null;
        var b=new StringBuilder(1024);
        uint n=GetFinalPathNameByHandleW(h,b,1024,0);
        if(n is 0 or >=1024)return null;
        string path=b.ToString();
        return path.StartsWith(@"\\?\",StringComparison.Ordinal)?path[4..]:path;
    }
}

// Which files are meant, and one step for one of them. The work itself, with all its limits, is that of ExplorerJobs.
internal static class JobFileWork{
    internal const int Most=20;
    // One file as if it were selected, and the folder it goes to as the other window.
    sealed class One(IExplorer real,string path,string to):IExplorer{
        public ExplorerView[] Views()=>[new(0,JobFiles.Folder(path),"",[path]),..to.Length>0?new[]{new ExplorerView(1,to,Path.GetFileName(to),[])}:[]];
        public string[] Order(ExplorerView view)=>[path];
        public string? Sort(ExplorerView view,string column,bool down)=>"no";
        public string? Show(ExplorerView view,string how)=>"no";
        public void Mark(ExplorerView view,string path,bool on,bool clear){}
        public void Clear(ExplorerView view){}
        public string Recycle(string path)=>real.Recycle(path);
        public string? Place(string name)=>real.Place(name);
    }
    // Documents, pictures, sound and video. Never a program.
    internal static Func<FoundFile,string?> Open=file=>new PcFiles().Open(file);
    internal static string Name(string path)=>ExplorerJobs.Show(path);
    // Null when it worked, and then where the file is now. Every other result is one plain reason.
    internal static async Task<(string? Why,string Path)> Do(IExplorer real,FileStep step,string path,string? name,Action gate){
        if(!File.Exists(path) && !Directory.Exists(path))return (Name(path)+" isn’t there any more.",path);
        if(step.How is "move" or "copy" && !Directory.Exists(step.To))return ("The folder "+Name(step.To)+" isn’t there any more.",path);
        if(step.How=="open"){
            var info=new FileInfo(path);
            var file=new FoundFile(info.FullName,info.CreationTime,info.LastWriteTime);
            gate();
            return (await Task.Run(()=>Open(file)),path);
        }
        // Already where it should be, because the person did it or the job was tried again.
        if(step.How=="move" && JobFiles.Same(JobFiles.Folder(path),Path.TrimEndingDirectorySeparator(step.To)))return (null,path);
        var set=new FileSet("selected"){One=step.How=="rename"};
        var jobs=new ExplorerJobs(new One(real,path,step.To),0);
        FileJob job=step.How switch{
            "rename"=>new(FileVerb.Rename){Items=set,Names=[name!],Sure=true},"recycle"=>new(FileVerb.Recycle){Items=set,Sure=true},
            _=>new(step.How=="copy"?FileVerb.Copy:FileVerb.Move){Items=set,Dest="@other",Sure=true,SureDest=true}};
        var (reply,report,stop)=await DirectTurns.Sta<(string?,JobReport?,Exception?)>(()=>{
            var plan=jobs.Prepare(job);
            if(plan.Run==null)return (plan.Reply??plan.Question??"I can’t do that with "+Name(path)+".",null,null);
            var done=plan.Run(gate);
            return (null,done.Report,done.Stop);
        });
        if(report==null)return (reply,path);
        // Also after a stop, so that "undo" knows what was done.
        DirectTurns.Finish(report);
        if(stop!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(stop).Throw();
        return Seen();
        (string?,string) Seen(){
            if(step.How=="recycle")return report.Complete?(null,""):(report.Text,path);
            string to=report.Changes.LastOrDefault()?.To??"";
            // The name it should have is the name it has.
            if(step.How=="rename" && report.Changes.Length==0 && report.Items.All(i=>i.Why=="it already has that name"))return (null,path);
            if(!report.Complete || to.Length==0)return (report.Text,path);
            // Looked at afterwards, and not only reported.
            if(!File.Exists(to) && !Directory.Exists(to) || step.How=="move" && (File.Exists(path) || Directory.Exists(path)))return ("I can’t see "+Name(path)+" in its new place.",path);
            return (null,to);
        }
    }

    // The files that were meant, or one short reason why that isn't clear.
    internal static (string[] Paths,string Why) Pick(JobWant want,ExplorerView[] views,nint front,string at){
        var here=views.FirstOrDefault(v=>v.Window==front);
        if(want.Selected){
            if(here is not {Selected.Length:>0}){
                var marked=views.Where(v=>v.Selected.Length>0).ToArray();
                if(marked.Length>1)return ([],"Files are selected in more than one folder. Click the one you mean, then ask again.");
                here=marked.FirstOrDefault();
            }
            if(here==null)return ([],"No file is selected in File Explorer. Select "+(want.Count==1?"it":"them")+" and ask again.");
            int n=here.Selected.Length;
            if(want.Count>0 && n!=want.Count)return ([],$"You said {want.Count}, but {(n==1?"1 file is":n+" files are")} selected. I did nothing.");
            if(n>Most)return ([],$"{n} files are selected. I do up to {Most} at a time.");
            return (here.Selected,"");
        }
        // The folder in view, or the one the job was shown in.
        string folder=here is {Folder.Length:>0}?here.Folder:views.Where(v=>v.Folder.Length>0).Select(v=>v.Folder).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() is [var only]?only:at;
        if(folder.Length==0 || !Directory.Exists(folder))return ([],"Open the folder with that file first, then ask again.");
        string[] all;
        try{all=Directory.EnumerateFileSystemEntries(folder,"*",new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System}).Order(StringComparer.OrdinalIgnoreCase).ToArray();}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){return ([],"Windows didn’t let me look in "+Name(folder)+".");}
        string[] names=want.Names;
        // "Smith and Sons" when there is such a file, otherwise two names.
        if(want.Unclear && Fit(all,string.Join(" and ",names)).Length==1)names=[string.Join(" and ",names)];
        var found=new List<string>();
        foreach(string name in names){
            var fit=Fit(all,name);
            if(fit.Length==0)return ([],$"I found no file with “{name}” in {Name(folder)}. I did nothing.");
            if(fit.Length>1)return ([],$"{fit.Length} files fit “{name}”: {string.Join(", ",fit.Take(3).Select(Name))}{(fit.Length>3?" and more":"")}. Select the one you mean and say “this file”.");
            if(!found.Contains(fit[0]))found.Add(fit[0]);
        }
        if(found.Count>Most)return ([],$"That is {found.Count} files. I do up to {Most} at a time.");
        return (found.ToArray(),"");
    }
    static string[] Fit(string[] all,string name){
        string key=FileRequest.Fold(name);
        if(key.Length==0)return [];
        var exact=all.Where(p=>FileRequest.Fold(Path.GetFileName(p))==key || FileRequest.Fold(Path.GetFileNameWithoutExtension(p))==key).ToArray();
        if(exact.Length>0)return exact;
        var words=key.Split(' ');
        // Files before folders, because a folder with that name is often where they go.
        var fit=all.Where(p=>words.All(w=>FileRequest.Names(Path.GetFileName(p),w))).ToArray();
        return fit.Where(File.Exists).ToArray() is {Length:>0} files?files:fit;
    }
}
