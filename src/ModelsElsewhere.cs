using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Finds a model that is already on this PC: from another Godview copy, LM Studio or
// a Hugging Face download. Only known places are looked at, and other programs' files
// are never changed. A name or a size proves nothing, so the caller checks the SHA-256.
internal static class ModelsElsewhere
{
    // Set by checks. Otherwise the folders come from this PC.
    internal static Func<Places>? Look=null;
    internal sealed record Places(string[] Godviews,string User,string? HubCache);

    static Places ThisPc()=>new(
        Godviews(ModelStore.Root,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),AppContext.BaseDirectory).ToArray(),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetEnvironmentVariable("HF_HUB_CACHE") ?? (Environment.GetEnvironmentVariable("HF_HOME") is {Length:>0} home?Path.Combine(home,"hub"):null));

    // Each result is a folder that can hold "engine" and "voice". A test copy keeps its
    // models in its own folder, so the copies beside this one are looked at too.
    internal static IEnumerable<string> Godviews(string own,string appData,string app){
        var found=new List<string>{Path.Combine(appData,"Drew Orbit","Models")};
        var here=new DirectoryInfo(app.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar));
        void Copy(string folder){found.Add(Path.Combine(folder,"LocalProfile","Drew Orbit","Models"));found.Add(folder);}
        Copy(here.FullName);
        foreach(string near in Folders(here.Parent?.FullName).Concat(Folders(here.Parent?.Parent?.FullName))){
            Copy(near);
            foreach(string inner in Folders(near))Copy(inner);
        }
        return found.Where(f=>!Same(f,own)).Distinct(StringComparer.OrdinalIgnoreCase).Where(f=>
            Directory.Exists(Path.Combine(f,"engine")) || Directory.Exists(Path.Combine(f,"voice")));
    }
    // A drive's root, or a folder with hundreds of others, is no place for copies of Godview.
    static string[] Folders(string? parent){
        if(parent==null || Path.GetPathRoot(parent)==parent)return [];
        try{
            var folders=Directory.EnumerateDirectories(parent).Take(101).ToArray();
            return folders.Length>100?[]:folders;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return [];}
    }
    static bool Same(string a,string b)=>string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);

    static Places? Now()=>Look!=null?Look():AppPaths.Isolated?null:ThisPc();

    // Files of the right size, nearest first.
    internal static IEnumerable<string> Files(string destination,string url,long bytes,string sha256){
        if(bytes<=0 || Now() is not {} places)yield break;
        string relative=Path.GetRelativePath(ModelStore.Root,destination);
        var all=new List<string>();
        if(!relative.StartsWith("..",StringComparison.Ordinal) && !Path.IsPathRooted(relative))
            all.AddRange(places.Godviews.Select(g=>Path.Combine(g,relative)));
        // https://huggingface.co/owner/name/resolve/revision/file
        var parts=new Uri(url).AbsolutePath.Trim('/').Split('/');
        if(new Uri(url).Host=="huggingface.co" && parts.Length>=5 && parts[2]=="resolve"){
            string owner=parts[0],name=parts[1],file=Path.Combine(parts[4..]);
            string hub=Path.Combine(places.HubCache??Path.Combine(places.User,".cache","huggingface","hub"),"models--"+owner+"--"+name);
            all.Add(Path.Combine(hub,"blobs",sha256));
            all.Add(Path.Combine(hub,"snapshots",parts[3],file));
            all.Add(Path.Combine(places.User,".lmstudio","models",owner,name,file));
            all.Add(Path.Combine(places.User,".cache","lm-studio","models",owner,name,file));
        }
        foreach(string path in all)if(!Same(path,destination) && Fits(path,bytes))yield return path;
    }
    // Finished folders of the same kind, such as voice/parakeet.
    internal static IEnumerable<string> Copies(string folder){
        if(Now() is not {} places)yield break;
        string relative=Path.GetRelativePath(ModelStore.Root,folder);
        foreach(string g in places.Godviews)
            if(Path.Combine(g,relative) is var path && !Same(path,folder) && Directory.Exists(path))yield return path;
    }
    static bool Fits(string path,long bytes){
        try{return new FileInfo(path) is {Exists:true} f && (f.Attributes&FileAttributes.ReparsePoint)==0 && f.Length==bytes;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }

    // A second name for the same file takes no space and no time. It needs the same drive.
    // Deleting either name later leaves the other one, and Godview never writes into a model.
    internal static bool Link(string from,string to){
        try{return OperatingSystem.IsWindows()?CreateHardLink(to,from,0):link(from,to)==0;}
        catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException){return false;}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateHardLink(string to,string from,nint security);
    [DllImport("libc",SetLastError=true)] static extern int link(string from,string to);
}
