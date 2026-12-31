using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace DrewOrbit;

// Saved jobs, in one file on this PC that only this Windows account can read. A file that
// can't be read is never written over, so a problem can't quietly remove the jobs.
internal sealed class JobStore(string path,Func<byte[],byte[]> protect,Func<byte[],byte[]> unprotect){
    sealed record JobFile(int Version,List<ShownJob> Jobs);
    internal const int MaxBytes=2*1024*1024;
    readonly string path=Path.GetFullPath(path);

    FileStream Lease(){
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
    }
    List<ShownJob> Load(){
        byte[] data;
        try{
            using var stream=File.OpenRead(path);
            if(stream.Length>MaxBytes)throw new InvalidDataException("The saved jobs are too large.");
            data=new byte[stream.Length];stream.ReadExactly(data);
        }catch(Exception ex) when(ex is FileNotFoundException or DirectoryNotFoundException){return [];}
        var plain=unprotect(data);
        try{
            var file=JsonSerializer.Deserialize<JobFile>(plain);
            if(file?.Version!=1 || file.Jobs==null || file.Jobs.Count>JobRules.MaxJobs || !file.Jobs.All(JobRules.Valid) ||
                file.Jobs.Select(j=>j.Id).Distinct().Count()!=file.Jobs.Count)throw new InvalidDataException("The saved jobs are not readable.");
            return file.Jobs;
        }finally{Array.Clear(plain);}
    }
    void Save(List<ShownJob> jobs){
        var plain=JsonSerializer.SerializeToUtf8Bytes(new JobFile(1,jobs));
        byte[] data;
        try{data=protect(plain);}finally{Array.Clear(plain);}
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            // An abrupt end can leave a partly written copy.
            foreach(string copy in Directory.GetFiles(Path.GetDirectoryName(path)!,Path.GetFileName(path)+".*.tmp"))File.Delete(copy);
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(data);stream.Flush(true);}
            File.Move(temp,path,true);
        }finally{File.Delete(temp);}
    }
    static bool Same(string a,string b)=>JobRules.Plain(a)==JobRules.Plain(b);

    internal IReadOnlyList<ShownJob> List(){using var lease=Lease();return Load().OrderBy(j=>j.Name,StringComparer.CurrentCultureIgnoreCase).ToList();}
    internal ShownJob? Find(string name)=>List().FirstOrDefault(j=>Same(j.Name,name));
    internal ShownJob? Find(Guid id)=>List().FirstOrDefault(j=>j.Id==id);
    // Null when that name is taken. The person decides about replacing.
    internal ShownJob? Add(string name,List<ShownStep> steps,DateTimeOffset now){
        using var lease=Lease();
        var jobs=Load();
        if(jobs.Any(j=>Same(j.Name,name)))return null;
        if(jobs.Count>=JobRules.MaxJobs)throw new InvalidOperationException("I already know "+JobRules.MaxJobs+" jobs. Delete one first.");
        var job=new ShownJob(Guid.NewGuid(),name,now,steps);
        if(!JobRules.Valid(job))throw new InvalidOperationException("I can’t save that job.");
        jobs.Add(job);Save(jobs);
        return job;
    }
    // Changes only the job that was shown to the person. False when it is different by now.
    internal bool Change(ShownJob expected,ShownJob next){
        using var lease=Lease();
        var jobs=Load();
        int i=jobs.FindIndex(j=>Equal(j,expected));
        if(i<0)return false;
        next=next with{Id=expected.Id};
        if(!JobRules.Valid(next))throw new InvalidOperationException("That change can’t be saved.");
        if(jobs.Where((_,n)=>n!=i).Any(j=>Same(j.Name,next.Name)))throw new InvalidOperationException("Another job already has that name.");
        jobs[i]=next;Save(jobs);
        return true;
    }
    internal bool Delete(Guid id){
        using var lease=Lease();
        var jobs=Load();
        if(jobs.RemoveAll(j=>j.Id==id)==0)return false;
        Save(jobs);
        return true;
    }
    // Also the way out of a file that can't be read any more.
    internal void Clear(){
        using var lease=Lease();
        foreach(string copy in Directory.GetFiles(Path.GetDirectoryName(path)!,Path.GetFileName(path)+".*.tmp"))File.Delete(copy);
        File.Delete(path);
    }
    internal static bool Equal(ShownJob a,ShownJob b)=>a.Id==b.Id && a.Name==b.Name && a.Saved==b.Saved && a.Steps.SequenceEqual(b.Steps) && (a.Also??[]).SequenceEqual(b.Also??[]);
}
