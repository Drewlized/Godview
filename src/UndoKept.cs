using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace DrewOrbit;

/// <summary>
/// The way back for jobs that gave many files a new name or place by what is in them. It has to be there after a restart
/// too, because nobody remembers sixty old names. Only names and places are kept, never what was in a file. They are
/// encrypted for this Windows user, stay on this PC for a week, and go away as soon as the job is undone.
/// </summary>
internal static class UndoKept
{
    internal const int Most=5;
    internal static readonly TimeSpan For=TimeSpan.FromDays(7);
    /// <summary>Where it is and how it is encrypted. Without it nothing is kept, so a test never touches the person's own.</summary>
    internal static (Func<string> File,Func<byte[],byte[]> Seal,Func<byte[],byte[]> Open)? Store;
    sealed record Step(string Kind,string Say,string? From,string? To,string? After);
    sealed record Job(string Title,DateTimeOffset At,Step[] Steps);

    /// <summary>False when it couldn't be written. The way back then ends with Godview, as for every other job.</summary>
    internal static bool Save(IReadOnlyList<UndoJob> jobs)
    {
        if(Store is not {} store)return false;
        try{
            string file=store.File();
            // Only what Godview can put back from its places alone.
            var keep=jobs.Select(j=>new Job("",j.At,j.Steps.Where(s=>s.Back==null && s.Kind is "move" or "folder").Select(s=>new Step(s.Kind,s.Say,s.From,s.To,s.After)).ToArray())).Where(j=>j.Steps.Length>0).TakeLast(Most).ToArray();
            if(keep.Length==0){File.Delete(file);return true;}
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file+".tmp",store.Seal(JsonSerializer.SerializeToUtf8Bytes(keep)));
            File.Move(file+".tmp",file,true);
            return true;
        }catch(Exception e) when(Trouble(e)){return false;}
    }
    internal static UndoJob[] Load(DateTimeOffset now)
    {
        if(Store is not {} store)return [];
        try{
            string file=store.File();
            if(!File.Exists(file))return [];
            var jobs=JsonSerializer.Deserialize<Job[]>(store.Open(File.ReadAllBytes(file)))??[];
            var good=jobs.Where(j=>j is {Steps.Length:>0} && now-j.At>=TimeSpan.Zero && now-j.At<=For && j.Steps.All(s=>s is {Kind:"move" or "folder",Say:not null,To:not null})).ToArray();
            if(good.Length==0)File.Delete(file);
            return good.Select(j=>{
                var job=new UndoJob(j.Title??"",j.At){Lasts=true};
                foreach(var s in j.Steps)job.Add(new(s.Kind,s.Say,s.From,s.To,After:s.After),j.At);
                return job;
            }).ToArray();
        }catch(Exception e) when(Trouble(e) || e is JsonException){return [];}
    }
    /// <summary>
    /// For the start. Without it, somebody who never says "undo" would keep the names for good. Every write is newer than
    /// all jobs in the file, so a file that old holds nothing that could still be undone.
    /// </summary>
    internal static void Clean(DateTimeOffset now)
    {
        if(Store is not {} store)return;
        try{string file=store.File();if(File.Exists(file) && now.UtcDateTime-File.GetLastWriteTimeUtc(file)>For)File.Delete(file);}
        catch(Exception e) when(Trouble(e)){}
    }
    static bool Trouble(Exception e)=>e is IOException or UnauthorizedAccessException or CryptographicException or NotSupportedException or PlatformNotSupportedException;
}
