using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
internal static class ModelSafety
{
    // Read only pinned plain model data. The accompanying file on disk is for
    // people auditing the package. The actual trust list lives in the assembly.
    internal const string Qwen4="Qwen4";
    internal const string Qwen4Cpu="Qwen4 CPU";
    internal static bool IsQwen4(string name)=>name is Qwen4 or Qwen4Cpu;
    internal const string Q4Suffix="-Qwen4";
    internal const string Q4Root="Qwen4-35B-A3B/";
    internal const string Q4First=Q4Root+"Qwen4-35B-A3B-UD-Q4_K_M-00001-of-00002.gguf";
    internal const string Q4Second=Q4Root+"Qwen4-35B-A3B-UD-Q4_K_M-00002-of-00002.gguf";
    internal const string Q4Vision=Q4Root+"mmproj-F16.gguf";
    internal const long Q4Bytes=23664328800L+11520258240L+899283200L;
    internal static string Suffix(string model)=>model switch{
        "2B"=>"-2B","4B"=>"-4B","8B"=>"","27B"=>"-27B",Qwen4 or Qwen4Cpu=>Q4Suffix,
        _=>throw new ArgumentException("Unknown local model.",nameof(model))
    };
    // LFS sizes for the immutable revisions in strong-models.txt. Require
    // exact lengths for space/range checks. The digest still establishes identity.
    internal static long PinnedBytes(string name)=>name switch{
        "model-2B.gguf"=>1107409952L,"vision-2B.gguf"=>445053216L,
        "model-4B.gguf"=>2497281664L,"vision-4B.gguf"=>453974304L,
        "model.gguf"=>5027784800L,"vision.gguf"=>752289728L,
        "model-27B.gguf"=>13146393504L,"vision-27B.gguf"=>927607488L,
        Q4First=>23664328800L,Q4Second=>11520258240L,Q4Vision=>899283200L,
        _=>throw new InvalidDataException("Missing model size in the pinned catalog.")
    };
    internal static string[] Required(string suffix)=>suffix switch{
        Q4Suffix=>[Q4First,Q4Second,Q4Vision],
        "" or "-2B" or "-4B" or "-27B"=>["model"+suffix+".gguf","vision"+suffix+".gguf"],
        _=>[]
    };
    static readonly string[][] profiles=new[]{"","-2B","-4B","-27B",Q4Suffix}.Select(Required).ToArray();
    internal static bool Present(string name)=>profiles.FirstOrDefault(files=>files.Contains(name)) is {} required &&
        ModelDirectory(required)!=null;

    // A projector and every shard must come from one installation. Prefer a
    // complete managed set, even when the legacy folder has some of its files.
    static string? ModelDirectory(string[] required)=>CompleteRoot(required,HasPinnedSize,
        ModelStore.ManagedEngineRoot,ModelStore.LegacyEngineRoot);
    internal static string? CompleteRoot(string[] required,Func<string,string,bool> present,params string[] roots)=>
        required.Length==0?null:roots.FirstOrDefault(root=>required.All(name=>present(root,name)));
    static bool HasPinnedSize(string directory,string name)
    {
        string path=Path.Combine(directory,name);
        try{return new FileInfo(path) is {Exists:true} file && file.Length==PinnedBytes(name);}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static bool Present(string dir,string name){
        return PresentFile(Path.Combine(dir,name),name);
    }
    static bool PresentFile(string path,string name){
        try{
            var f=new FileInfo(path);
            return f.Exists && name switch{
                Q4First=>f.Length==23664328800L,Q4Second=>f.Length==11520258240L,
                Q4Vision=>f.Length==899283200L,_=>f.Length>0
            };
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }

    static Dictionary<string,(string hash,string url)> Pinned()
    {
        using var stream=typeof(ModelSafety).Assembly.GetManifestResourceStream("models.sha256");
        if(stream==null)throw new InvalidDataException("The pinned local AI model manifest is missing.");
        using var reader=new StreamReader(stream);
        var result=new Dictionary<string,(string,string)>(StringComparer.Ordinal);
        foreach(string line in reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts=line.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length<3||parts[0].Length!=64||!Uri.TryCreate(parts[^1],UriKind.Absolute,out var uri)||uri.Scheme!=Uri.UriSchemeHttps)
                continue;
            if(parts[0].Any(c=>!Uri.IsHexDigit(c)))continue;
            result[parts[1]]=(parts[0].ToLowerInvariant(),parts[^1]);
        }
        return result;
    }

    internal static async Task Install(string suffix,CancellationToken ct=default,Action<ModelInstaller.Progress>? progress=null)
    {
        string[] required=Required(suffix);
        if(required.Length==0)throw new ArgumentException("Unknown local model profile.",nameof(suffix));
        var pinned=Pinned();
        foreach(string name in required)
        {
            ct.ThrowIfCancellationRequested();
            if(!pinned.TryGetValue(name,out var item))throw new InvalidDataException("Selected AI model file is missing from the pinned manifest: "+name);
            string path=Path.Combine(ModelStore.ManagedEngineRoot,name);
            await ModelInstaller.InstallRemoteFileAsync(name,name,PinnedBytes(name),item.hash,item.url,path,progress,ct).ConfigureAwait(false);
        }
        // An older working installation cannot establish that this install succeeded.
        using var installed=await VerifyAndPin(suffix,ct,null,managedOnly:true).ConfigureAwait(false);
        if(installed==null)throw new InvalidDataException("The installed AI model failed its GGUF and SHA-256 checks.");
    }

    internal static async Task<bool> Verify(string suffix,CancellationToken ct=default,Action<long>? progress=null)
    {
        using var files=await VerifyAndPin(suffix,ct,progress).ConfigureAwait(false);
        return files!=null;
    }

    // Keep the exact hashed files open with read-only sharing until the
    // backend is retired. This closes the verify-to-open replacement window
    // and prevents replacing memory-mapped weights while that server lives.
    internal static Task<VerifiedModelFiles?> VerifyAndPin(string suffix,CancellationToken ct=default,Action<long>? progress=null)=>
        VerifyAndPin(suffix,ct,progress,managedOnly:false);
    static async Task<VerifiedModelFiles?> VerifyAndPin(string suffix,CancellationToken ct,Action<long>? progress,bool managedOnly)
    {
        ct.ThrowIfCancellationRequested();
        var required=Required(suffix);
        var directory=managedOnly?CompleteRoot(required,HasPinnedSize,ModelStore.ManagedEngineRoot):ModelDirectory(required);
        if(directory==null)return null;
        var hashes=Pinned().ToDictionary(pair=>pair.Key,pair=>pair.Value.hash,StringComparer.Ordinal);
        return await VerifyFilesAndPin(required,directory,hashes,ct,progress).ConfigureAwait(false);
    }

    internal static async Task<VerifiedModelFiles?> VerifyFilesAndPin(string[] required,string directory,
        IReadOnlyDictionary<string,string> hashes,CancellationToken ct,Action<long>? progress=null)
    {
        ct.ThrowIfCancellationRequested();
        if(required.Length==0||!required.All(name=>Present(directory,name)))return null;
        return await VerifyFilesAndPin(required,name=>Path.Combine(directory,name),hashes,ct,progress).ConfigureAwait(false);
    }

    internal static async Task<VerifiedModelFiles?> VerifyFilesAndPin(string[] required,Func<string,string> pathFor,
        IReadOnlyDictionary<string,string> hashes,CancellationToken ct,Action<long>? progress=null)
    {
        ct.ThrowIfCancellationRequested();
        var paths=required.Select(name=>Path.GetFullPath(pathFor(name))).ToArray();
        if(paths.Length==0 || !paths.All(File.Exists) ||
            paths.Any(path=>Path.GetDirectoryName(path)!=Path.GetDirectoryName(paths[0])))return null;
        var handles=new FileStream?[required.Length];
        long verified=0;
        try
        {
            var checks=required.Select((name,index)=>(Func<CancellationToken,Task<bool>>)(checkToken=>Task.Run(()=>
            {
                checkToken.ThrowIfCancellationRequested();
                if(!hashes.TryGetValue(name,out var hash))return false;
                var file=VerifyFileAndPin(paths[index],hash,checkToken,bytes=>progress?.Invoke(Interlocked.Add(ref verified,bytes)));
                handles[index]=file;
                return file!=null;
            },checkToken)));
            bool valid=await VerifyAll(checks,ct).ConfigureAwait(false);
            if(!valid||handles.Any(handle=>handle==null))
            {
                foreach(var handle in handles)handle?.Dispose();
                return null;
            }
            ct.ThrowIfCancellationRequested();
            return new VerifiedModelFiles(handles.Select(handle=>handle!).ToArray());
        }
        catch
        {
            foreach(var handle in handles)handle?.Dispose();
            throw;
        }
    }

    internal static FileStream? VerifyFileAndPin(string path,string expectedHash,CancellationToken ct,
        Action<long>? progress=null,int bufferSize=1024*1024,int streamBufferSize=1)
    {
        ct.ThrowIfCancellationRequested();
        if(bufferSize<=0)throw new ArgumentOutOfRangeException(nameof(bufferSize));
        if(streamBufferSize<=0)throw new ArgumentOutOfRangeException(nameof(streamBufferSize));
        var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,streamBufferSize,FileOptions.SequentialScan);
        try
        {
            if(VerifyOpenedFile(file,expectedHash,ct,progress,bufferSize))return file;
            file.Dispose();
            return null;
        }
        catch{file.Dispose();throw;}
    }

    internal static bool VerifyFile(string path,string expectedHash,CancellationToken ct,Action<long>? progress=null,
        int bufferSize=1024*1024,int streamBufferSize=1)
    {
        ct.ThrowIfCancellationRequested();
        if(bufferSize<=0)throw new ArgumentOutOfRangeException(nameof(bufferSize));
        if(streamBufferSize<=0)throw new ArgumentOutOfRangeException(nameof(streamBufferSize));
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,streamBufferSize,FileOptions.SequentialScan);
        return VerifyOpenedFile(file,expectedHash,ct,progress,bufferSize);
    }

    static bool VerifyOpenedFile(FileStream file,string expectedHash,CancellationToken ct,Action<long>? progress,int bufferSize)
    {
        Span<byte> header=stackalloc byte[4];
        if(file.Read(header)!=4||!header.SequenceEqual("GGUF"u8))return false;
        file.Position=0;
        using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] block=ArrayPool<byte>.Shared.Rent(bufferSize);
        try
        {
            while(true)
            {
                ct.ThrowIfCancellationRequested();
                int bytes=file.Read(block,0,bufferSize);
                if(bytes==0)break;
                digest.AppendData(block,0,bytes);
                progress?.Invoke(bytes);
            }
        }
        finally{ArrayPool<byte>.Shared.Return(block);}
        return Convert.ToHexString(digest.GetHashAndReset()).Equals(expectedHash,StringComparison.OrdinalIgnoreCase);
    }

    // Cancel sibling reads as soon as one asset fails integrity checks.
    internal static async Task<bool> VerifyAll(IEnumerable<Func<CancellationToken,Task<bool>>> checks,CancellationToken ct)
    {
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);
        var work=checks.Select(async check=>
        {
            try
            {
                bool valid=await check(linked.Token).ConfigureAwait(false);
                if(!valid)linked.Cancel();
                return valid;
            }
            catch{linked.Cancel();throw;}
        });
        try
        {
            var results=await Task.WhenAll(work).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            return results.All(valid=>valid);
        }
        catch(OperationCanceledException) when(!ct.IsCancellationRequested){return false;}
    }
}

internal sealed class VerifiedModelFiles(FileStream[] handles):IDisposable
{
    FileStream[]? owned=handles;
    FileStream[] Files=>Volatile.Read(ref owned)??throw new ObjectDisposedException(nameof(VerifiedModelFiles));
    internal string ModelPath=>Files[0].Name;
    internal string ProjectorPath=>Files[^1].Name;
    internal long TotalBytes=>Files.Sum(file=>file.Length);
    // llama.cpp discovers split siblings next to the first shard.
    internal bool ShardsTogether{
        get{
            var files=Files;
            var directory=Path.GetDirectoryName(files[0].Name);
            return files.Skip(1).Take(files.Length-2).All(file=>
                string.Equals(directory,Path.GetDirectoryName(file.Name),StringComparison.Ordinal));
        }
    }
    internal VerifiedModelFiles Transfer()=>new(Interlocked.Exchange(ref owned,null)??throw new ObjectDisposedException(nameof(VerifiedModelFiles)));
    public void Dispose(){var release=Interlocked.Exchange(ref owned,null);if(release is null)return;foreach(var handle in release)handle.Dispose();}
}

internal static class ModelRetirement
{
    internal static async Task<string> Discover(System.Diagnostics.Process scan,CancellationToken token,TimeSpan budget)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(budget);
        try
        {
            var ct=deadline.Token;
            var output=scan.StandardOutput.ReadToEndAsync(ct);
            var errors=scan.StandardError.ReadToEndAsync(ct);
            var exited=scan.WaitForExitAsync(ct);
            await Task.WhenAll(output,errors,exited).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if(scan.ExitCode!=0)throw new IOException("Device discovery failed.");
            return await output.ConfigureAwait(false)+"\n"+await errors.ConfigureAwait(false);
        }
        finally{await Within(Stop(scan,null),2000).ConfigureAwait(false);}
    }

    // A program that is stuck inside the graphics driver ends only when Windows lets go of it.
    // Waiting longer would hold up every later load. False when it is still there.
    internal static async Task<bool> Within(Task ending,int ms)=>
        await Task.WhenAny(ending,Task.Delay(ms)).ConfigureAwait(false)==ending;

    internal static async Task Stop(System.Diagnostics.Process worker,VerifiedModelFiles? pins)
    {
        try{if(!worker.HasExited)worker.Kill(true);}
        catch(InvalidOperationException) when(worker.HasExited){}
        catch(System.ComponentModel.Win32Exception){/* Observe natural exit if termination was denied. */}
        await worker.WaitForExitAsync().ConfigureAwait(false);
        worker.Dispose();
        pins?.Dispose();
    }
}
