using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Everything file search reads or opens. Tests replace it, so no check looks at real files.</summary>
internal interface IFiles
{
    Task<(FoundFile[] Files,bool Partial)> Find(FileRequest request,CancellationToken token);
    /// <summary>Opens one file with its usual app, or says why not. Nothing here moves, changes or deletes a file.</summary>
    string? Open(FoundFile file);
    /// <summary>Why this file can't be used now, or null.</summary>
    string? Problem(FoundFile file)=>null;
}

/// <summary>
/// Names and dates from the person's own folders, words inside files from the Windows search index,
/// and the times files were opened from the Recent list. It all stays on this PC.
/// </summary>
internal sealed class PcFiles:IFiles
{
    const int Most=20000;
    public async Task<(FoundFile[] Files,bool Partial)> Find(FileRequest request,CancellationToken token)
    {
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(token);
        stop.CancelAfter(TimeSpan.FromSeconds(4));
        var folders=Task.Run(()=>Scan(Roots(),request.Extensions,stop.Token),token);
        // A stuck index must not hold the answer. Names and dates still work without it.
        var index=Task.Run(()=>Indexed(request),token);
        var recent=Task.Run(()=>Recent(request.Extensions,stop.Token),token);
        var (files,partial)=await Join(token,(folders,TimeSpan.FromSeconds(6)),(index,TimeSpan.FromSeconds(5)),(recent,TimeSpan.FromSeconds(5)));
        if(request.Act!="downloaded")return (files,partial);
        string downloads=Downloads();
        var (marked,all)=await MarkDownloads(files,f=>Under(f.Path,downloads),f=>Marked(f.Path),TimeSpan.FromSeconds(4),token);
        return (marked,partial || !all);
    }
    /// <summary>Puts the sources together. One that fails or takes too long leaves the search incomplete, never silently empty.</summary>
    internal static async Task<(FoundFile[] Files,bool Partial)> Join(CancellationToken token,params (Task<(FoundFile[] Files,bool Partial)> Work,TimeSpan Limit)[] sources)
    {
        var files=new List<FoundFile>();bool partial=false;
        foreach(var (work,limit) in sources)
            try{var (some,cut)=await work.WaitAsync(limit,token);files.AddRange(some);partial|=cut;}
            catch(Exception) when(!token.IsCancellationRequested){partial=true;}
        token.ThrowIfCancellationRequested();
        return (files.ToArray(),partial);
    }
    /// <summary>Notes which files were downloaded. When the disk is slow, the files stay in the result with the marks read so far.</summary>
    internal static async Task<(FoundFile[] Files,bool All)> MarkDownloads(FoundFile[] files,Func<FoundFile,bool> inFolder,Func<FoundFile,bool> marked,TimeSpan limit,CancellationToken token)
    {
        var known=files.Select(inFolder).ToArray();
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(token);
        var ended=stop.Token;bool all=true;
        var work=Task.Run(()=>{for(int i=0;i<files.Length;i++){if(ended.IsCancellationRequested)return;if(!known[i])known[i]=marked(files[i]);}},token);
        try{await work.WaitAsync(limit,token);}
        catch(TimeoutException){all=false;stop.Cancel();}
        token.ThrowIfCancellationRequested();
        return (files.Select((f,i)=>f with{Downloaded=known[i]}).ToArray(),all);
    }

    internal static string Downloads()=>Registered("{374DE290-123F-4565-9164-39C4925E467B}")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
    static string? Registered(string name)
    {
        try{return OperatingSystem.IsWindows()?Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",name,null) as string:null;}
        catch(Exception e)when(e is IOException or System.Security.SecurityException){return null;}
    }
    static string[] Roots()
    {
        var all=new[]{Downloads()}.Concat(new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.MyPictures,Environment.SpecialFolder.MyVideos,Environment.SpecialFolder.MyMusic}.Select(Environment.GetFolderPath))
            .Append(Environment.GetEnvironmentVariable("OneDrive")??"").Where(p=>p.Length>0 && Local(p)).Select(Path.TrimEndingDirectorySeparator).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return all.Where(p=>!all.Any(o=>!o.Equals(p,StringComparison.OrdinalIgnoreCase) && Under(p,o))).ToArray();
    }
    static bool Under(string path,string folder)=>path.StartsWith(Path.TrimEndingDirectorySeparator(folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    // Only a drive letter on this PC. Touching \\server\share could send the person's sign-in to it.
    internal static bool Local(string path)
    {
        if(!OperatingSystem.IsWindows())return Path.IsPathFullyQualified(path);
        if(!Regex.IsMatch(path,@"^[A-Za-z]:\\") || path.IndexOf(':',2)>=0)return false;
        try{return new DriveInfo(path[..1]).DriveType is DriveType.Fixed or DriveType.Removable;}
        catch(Exception e)when(e is IOException or ArgumentException){return false;}
    }
    static bool Personal(string path)=>!Regex.IsMatch(path,@"^[A-Za-z]:\\(?:Windows|Program Files(?: \(x86\))?|ProgramData|\$)",RegexOptions.IgnoreCase) &&
        !Regex.IsMatch(path,@"[\\/](?:AppData|node_modules|\.[^\\/]+)[\\/]",RegexOptions.IgnoreCase);

    internal static (FoundFile[] Files,bool Partial) Scan(string[] roots,string[] extensions,CancellationToken stop)
    {
        var wanted=extensions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var files=new List<FoundFile>();bool unread=false;
        var options=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,MaxRecursionDepth=8,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System};
        foreach(string root in roots)
        {
            if(!Directory.Exists(root))continue;
            // OneDrive marks its own folders as links. Elsewhere a link could lead out of the folder or in circles.
            bool cloud=root.Contains("OneDrive",StringComparison.OrdinalIgnoreCase);
            try{
                foreach(var file in new FileSystemEnumerable<FoundFile>(root,(ref FileSystemEntry e)=>new(e.ToFullPath(),e.CreationTimeUtc.LocalDateTime,e.LastWriteTimeUtc.LocalDateTime),options){
                    ShouldIncludePredicate=(ref FileSystemEntry e)=>!e.IsDirectory && wanted.Contains(Path.GetExtension(e.FileName).ToString()),
                    ShouldRecursePredicate=(ref FileSystemEntry e)=>!stop.IsCancellationRequested && (cloud || (e.Attributes&FileAttributes.ReparsePoint)==0) && !e.FileName.StartsWith(".") && !e.FileName.SequenceEqual("node_modules")})
                {
                    files.Add(file);
                    if(stop.IsCancellationRequested || files.Count>=Most)return (files.ToArray(),true);
                }
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){unread=true;}
            if(stop.IsCancellationRequested)return (files.ToArray(),true);
        }
        return (files.ToArray(),unread);
    }

    /// <summary>The index query. Only letters and digits of the spoken words reach it, so they can't change its meaning.</summary>
    internal static string? Query(FileRequest q)
    {
        string[] words=q.Terms.Select(FileRequest.Fold).SelectMany(t=>t.Split(' ',StringSplitOptions.RemoveEmptyEntries)).Select(FileRequest.Stem).ToArray();
        if(words.Length==0 || q.NameOnly)return null;
        return "SELECT TOP 400 System.ItemPathDisplay FROM SystemIndex WHERE SCOPE='file:' AND ("+string.Join(" OR ",q.Extensions.Select(e=>$"System.FileExtension='{e}'"))+
            ") AND CONTAINS(*,'"+string.Join(" AND ",words.Select(w=>$"\"{w}*\""))+"') ORDER BY System.DateModified DESC";
    }
    static (FoundFile[] Files,bool Partial) Indexed(FileRequest request)
    {
        if(!OperatingSystem.IsWindows() || Query(request) is not {} sql)return ([],false);
        var paths=new List<string>();
        dynamic? connection=null,rows=null;
        try{
            connection=Activator.CreateInstance(Type.GetTypeFromProgID("ADODB.Connection",true)!)!;
            connection.ConnectionTimeout=3;connection.CommandTimeout=3;
            connection.Open("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';");
            rows=connection.Execute(sql);
            for(int i=0;i<400 && !(bool)rows.EOF;i++){
                if(rows.Fields.Item(0).Value is string path)paths.Add(path);
                rows.MoveNext();
            }
            rows.Close();
        }finally{
            try{if(connection!=null && (int)connection!.State!=0)connection!.Close();}catch(COMException){}
            if(rows!=null)Marshal.FinalReleaseComObject(rows);
            if(connection!=null)Marshal.FinalReleaseComObject(connection);
        }
        return (paths.Where(p=>Local(p) && Personal(p)).Select(p=>Describe(p,inside:true)).OfType<FoundFile>().ToArray(),paths.Count>=400);
    }
    // Windows keeps a shortcut for each file opened from Explorer and most apps. Its own date is the last opening.
    static (FoundFile[] Files,bool Partial) Recent(string[] extensions,CancellationToken stop)
    {
        string folder=Environment.GetFolderPath(Environment.SpecialFolder.Recent);
        if(!OperatingSystem.IsWindows() || !Directory.Exists(folder))return ([],false);
        var files=new List<FoundFile>();
        dynamic shell=null!;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true)!)!;
            foreach(var link in new DirectoryInfo(folder).EnumerateFiles("*.lnk").Where(l=>extensions.Contains(Path.GetExtension(Path.GetFileNameWithoutExtension(l.Name)),StringComparer.OrdinalIgnoreCase)).OrderByDescending(l=>l.LastWriteTimeUtc).Take(150)){
                if(stop.IsCancellationRequested)break;
                dynamic shortcut=null!;
                try{
                    shortcut=shell.CreateShortcut(link.FullName);
                    if(shortcut.TargetPath is string path && Local(path) && Personal(path) && Describe(path) is {} file)files.Add(file with{Opened=link.LastWriteTime});
                }catch(COMException){}
                finally{if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);}
            }
        }finally{if(shell!=null)Marshal.FinalReleaseComObject(shell);}
        return (files.ToArray(),stop.IsCancellationRequested);
    }
    static FoundFile? Describe(string path,bool inside=false)
    {
        try{var info=new FileInfo(path);return info.Exists?new(info.FullName,info.CreationTime,info.LastWriteTime,Inside:inside):null;}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return null;}
    }
    // Browsers and mail apps leave this mark on files that came from the internet.
    internal static bool Marked(string path){try{return OperatingSystem.IsWindows() && File.Exists(path+":Zone.Identifier");}catch(Exception e)when(e is IOException or ArgumentException or NotSupportedException){return false;}}

    internal static string? Refusal(FoundFile file)
    {
        if(!Local(file.Path) || !FileRequest.CanOpen(file.Path))return "I only open documents, pictures, sound and video that are on this PC.";
        return Describe(file.Path) is {} now && now.Created==file.Created?null:"That file has moved or changed since I listed it. Ask me again and I’ll look for it.";
    }
    public string? Problem(FoundFile file)=>Refusal(file);
    public string? Open(FoundFile file)
    {
        if(Refusal(file) is {} problem)return problem;
        using var process=Process.Start(new ProcessStartInfo(file.Path){UseShellExecute=true});
        return null;
    }
}
