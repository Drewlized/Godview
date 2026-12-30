using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Puts files back. It never replaces a file, and removes only what Godview made and nobody changed.</summary>
internal static class UndoFiles
{
    const int MostFiles=5000;
    // Sends to the Recycle Bin or throws. A test replaces it.
    internal static Action<string> Recycle=RecycleOnly.Send;
    // Drives without a Recycle Bin would delete for good.
    internal static Func<string,bool> HasBin=path=>!path.StartsWith(@"\\",StringComparison.Ordinal) &&
        Path.GetPathRoot(path) is {Length:>0} root && new DriveInfo(root).DriveType==DriveType.Fixed;

    // When it was made. It stays the same when a file is moved or edited. 0 when the drive doesn't keep it.
    internal static Func<string,long> Born=path=>File.GetCreationTimeUtc(path) is {Year:>=1980} made?made.Ticks:0;

    static bool Exists(string path)=>File.Exists(path) || Directory.Exists(path);
    /// <summary>When it was made, then what is in it: size and last change, or every name in a folder with both. Null when it can't be read.</summary>
    internal static string? Stamp(string path){
        try{
            if(File.Exists(path)){var f=new FileInfo(path);return $"file {Born(path)} {f.Length} {f.LastWriteTimeUtc.Ticks}";}
            if(!Directory.Exists(path))return null;
            var inside=new List<string>();
            foreach(var entry in new DirectoryInfo(path).EnumerateFileSystemInfos("*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=0,IgnoreInaccessible=false})){
                if(inside.Count==MostFiles)return $"folder {Born(path)} large";
                string name=Path.GetRelativePath(path,entry.FullName);
                inside.Add(entry is FileInfo f?$"{name}\n{f.Length} {f.LastWriteTimeUtc.Ticks}":name+"\nfolder");
            }
            inside.Sort(StringComparer.Ordinal);
            return $"folder {Born(path)} {Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",inside))))}";
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return null;}
    }
    // The same file or folder, whatever was written in it since.
    static bool Same(string? stamp,string path){
        if(stamp==null)return false;
        string[] then=stamp.Split(' ');
        bool folder=Directory.Exists(path);
        // Without a time it could be a different file with the same name.
        return then[0]==(folder?"folder":"file") && then[1]!="0" && then[1]==Born(path).ToString();
    }
    static string Other(string? stamp)=>stamp==null || stamp.Split(' ')[1]=="0"?"I can’t tell if it is still the same one":"something else is there now";
    static Task<string?> Try(Func<string?> work,CancellationToken token)=>Task.Run(()=>{
        try{return work();}
        catch(UnauthorizedAccessException){return "Windows didn’t allow it";}
        catch(PathTooLongException){return "its old path is too long";}
        catch(IOException e)when(e.InnerException!=null){return "the Recycle Bin didn’t take it";}
        catch(IOException){return "it is open in another app, or on another drive";}
    },token);

    internal static Task<string?> MoveBack(UndoStep step,CancellationToken token)=>Try(()=>{
        if(step.From is not {} from || step.To is not {} to)return "I don’t know where it was";
        if(!Exists(to))return Exists(from)?"it is already back":"it isn’t where I put it any more";
        if(!Same(step.After,to))return Other(step.After);
        // A change of capital letters only is the same place to Windows.
        bool letters=OperatingSystem.IsWindows() && from.Equals(to,StringComparison.OrdinalIgnoreCase);
        if(!letters && Exists(from))return "something new has its old name";
        if(!Directory.Exists(Path.GetDirectoryName(from)))return "its old folder is gone";
        // Neither call replaces anything, even if a file appears at this moment.
        if(Directory.Exists(to))Directory.Move(to,from);else File.Move(to,from,false);
        return Exists(from)?null:"I couldn’t find it afterwards";
    },token);

    internal static Task<string?> RemoveCopy(UndoStep step,CancellationToken token)=>Try(()=>{
        if(step.To is not {} to || !Exists(to))return "it is already gone";
        if(step.After==null || step.After.EndsWith("large",StringComparison.Ordinal) || step.After.Split(' ')[1]=="0" || Stamp(to)!=step.After)return "it changed after I made it, or I can’t tell";
        if(!HasBin(to))return "that drive has no Recycle Bin";
        Recycle(to);
        return Exists(to)?"it is still there":null;
    },token);

    internal static Task<string?> RemoveFolder(UndoStep step,CancellationToken token)=>Try(()=>{
        if(step.To is not {} to || !Directory.Exists(to))return "it is already gone";
        if(!Same(step.After,to))return Other(step.After);
        if(Directory.EnumerateFileSystemEntries(to).Any())return "it isn’t empty";
        Directory.Delete(to,false); // Windows refuses this for a folder with anything in it.
        return null;
    },token);
}
