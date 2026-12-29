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
    internal static string[] Required(string suffix)=>suffix switch{
        Q4Suffix=>[Q4First,Q4Second,Q4Vision],
        "" or "-2B" or "-4B" or "-27B"=>["model"+suffix+".gguf","vision"+suffix+".gguf"],
        _=>[]
    };
    internal static bool Present(string dir,string name){
        try{
            var f=new FileInfo(Path.Combine(dir,name));
            return f.Exists && name switch{
                Q4First=>f.Length==23664328800L,Q4Second=>f.Length==11520258240L,
                Q4Vision=>f.Length==899283200L,_=>f.Length>0
            };
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static async Task<bool> Verify(string suffix,CancellationToken ct=default,Action<long>? progress=null)
    {
        ct.ThrowIfCancellationRequested();
        var required=Required(suffix);
        if(required.Length==0)return false;
        var dir=Path.Combine(AppContext.BaseDirectory,"engine");
        if(!required.All(name=>Present(dir,name)))return false;
        using var stream=typeof(ModelSafety).Assembly.GetManifestResourceStream("models.sha256");
        if(stream==null)return false;
        using var reader=new StreamReader(stream);
        var files=reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries)
            .Select(s=>s.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries))
            .Where(a=>a.Length>=2 && a[0].Length==64).ToDictionary(a=>a[1],a=>a[0]);
        long verified=0;
        bool Check(string name,CancellationToken checkToken)
        {
            checkToken.ThrowIfCancellationRequested();
            if(!files.TryGetValue(name,out var hash)) return false;
            return VerifyFile(Path.Combine(dir,name),hash,checkToken,bytes=>progress?.Invoke(Interlocked.Add(ref verified,bytes)));
        }
        return await VerifyAll(required.Select(name=>(Func<CancellationToken,Task<bool>>)(checkToken=>Task.Run(()=>Check(name,checkToken),checkToken))),ct);
    }

    // Keep the exact hashed files open with read-only sharing until the
    // backend is retired. This closes the verify-to-open replacement window
    // and prevents replacing memory-mapped weights while that server lives.
    internal static async Task<VerifiedModelFiles?> VerifyAndPin(string suffix,CancellationToken ct=default,Action<long>? progress=null){
        ct.ThrowIfCancellationRequested();var required=Required(suffix);if(required.Length==0)return null;
        var dir=Path.Combine(AppContext.BaseDirectory,"engine");if(!required.All(name=>Present(dir,name)))return null;
        using var resource=typeof(ModelSafety).Assembly.GetManifestResourceStream("models.sha256");if(resource==null)return null;
        using var reader=new StreamReader(resource);var files=reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(s=>s.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries)).Where(a=>a.Length>=2&&a[0].Length==64).ToDictionary(a=>a[1],a=>a[0]);
        return await VerifyFilesAndPin(required,dir,files,ct,progress).ConfigureAwait(false);
    }

    internal static async Task<VerifiedModelFiles?> VerifyFilesAndPin(string[] required,string dir,IReadOnlyDictionary<string,string> files,CancellationToken ct,Action<long>? progress=null){
        ct.ThrowIfCancellationRequested();if(required.Length==0||!required.All(name=>Present(dir,name)))return null;
        var handles=new FileStream?[required.Length];long verified=0;
        try{
            var checks=required.Select((name,index)=>(Func<CancellationToken,Task<bool>>)(checkToken=>Task.Run(()=>{
                checkToken.ThrowIfCancellationRequested();if(!files.TryGetValue(name,out var hash))return false;
                var file=VerifyFileAndPin(Path.Combine(dir,name),hash,checkToken,bytes=>progress?.Invoke(Interlocked.Add(ref verified,bytes)));
                handles[index]=file;return file!=null;
            },checkToken)));
            bool valid=await VerifyAll(checks,ct).ConfigureAwait(false);
            if(!valid||handles.Any(x=>x==null)){foreach(var handle in handles)handle?.Dispose();return null;}
            ct.ThrowIfCancellationRequested();
            return new VerifiedModelFiles(handles.Select(x=>x!).ToArray());
        }catch{foreach(var handle in handles)handle?.Dispose();throw;}
    }

    internal static FileStream? VerifyFileAndPin(string path,string expectedHash,CancellationToken ct,Action<long>? progress=null,int bufferSize=1024*1024,int streamBufferSize=1){
        ct.ThrowIfCancellationRequested();if(bufferSize<=0)throw new ArgumentOutOfRangeException(nameof(bufferSize));if(streamBufferSize<=0)throw new ArgumentOutOfRangeException(nameof(streamBufferSize));
        var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,streamBufferSize,FileOptions.SequentialScan);
        try{if(VerifyOpenedFile(file,expectedHash,ct,progress,bufferSize))return file;file.Dispose();return null;}
        catch{file.Dispose();throw;}
    }

    internal static bool VerifyFile(string path,string expectedHash,CancellationToken ct,Action<long>? progress=null,int bufferSize=1024*1024,int streamBufferSize=1)
    {
        ct.ThrowIfCancellationRequested();
        if(bufferSize<=0)throw new ArgumentOutOfRangeException(nameof(bufferSize));
        if(streamBufferSize<=0)throw new ArgumentOutOfRangeException(nameof(streamBufferSize));
        // The verifier supplies large explicit reads; a second FileStream buffer is redundant.
        using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,streamBufferSize,FileOptions.SequentialScan);
        return VerifyOpenedFile(f,expectedHash,ct,progress,bufferSize);
    }

    static bool VerifyOpenedFile(FileStream f,string expectedHash,CancellationToken ct,Action<long>? progress,int bufferSize){
        Span<byte> header=stackalloc byte[4];
        if(f.Read(header)!=4 || !header.SequenceEqual("GGUF"u8))return false;
        f.Position=0;
        using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var block=ArrayPool<byte>.Shared.Rent(bufferSize);
        try{
            while(true){
                ct.ThrowIfCancellationRequested();
                int bytes=f.Read(block,0,bufferSize);
                if(bytes==0)break;
                digest.AppendData(block,0,bytes);
                progress?.Invoke(bytes);
            }
        }finally{
            ArrayPool<byte>.Shared.Return(block);
        }
        return Convert.ToHexString(digest.GetHashAndReset()).Equals(expectedHash,StringComparison.OrdinalIgnoreCase);
    }

    // Preserve complete verification on success, but stop sibling reads as soon
    // as one asset is invalid. This avoids hashing the remaining large files
    // after a bad header or digest has already made the model unusable.
    internal static async Task<bool> VerifyAll(IEnumerable<Func<CancellationToken,Task<bool>>> checks,CancellationToken ct)
    {
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);
        var work=checks.Select(async check=>{
            try{
                bool valid=await check(linked.Token).ConfigureAwait(false);
                if(!valid)linked.Cancel();
                return valid;
            }catch{
                linked.Cancel();
                throw;
            }
        });
        try{var results=await Task.WhenAll(work).ConfigureAwait(false);ct.ThrowIfCancellationRequested();return results.All(x=>x);}
        catch(OperationCanceledException) when(!ct.IsCancellationRequested){return false;}
    }
}

internal sealed class VerifiedModelFiles(FileStream[] handles):IDisposable
{
    FileStream[]? owned=handles;
    internal VerifiedModelFiles Transfer(){var transfer=Interlocked.Exchange(ref owned,null)??throw new ObjectDisposedException(nameof(VerifiedModelFiles));return new VerifiedModelFiles(transfer);}
    public void Dispose(){var release=Interlocked.Exchange(ref owned,null);if(release is null)return;foreach(var handle in release)handle.Dispose();}
}

internal static class ModelRetirement
{
    internal static async Task<string> Discover(System.Diagnostics.Process scan,CancellationToken token,TimeSpan budget)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(budget);
        try{
            var ct=deadline.Token;
            var output=scan.StandardOutput.ReadToEndAsync(ct);
            var errors=scan.StandardError.ReadToEndAsync(ct);
            var exited=scan.WaitForExitAsync(ct);
            await Task.WhenAll(output,errors,exited).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if(scan.ExitCode!=0)throw new IOException("Device discovery failed.");
            return await output.ConfigureAwait(false)+"\n"+await errors.ConfigureAwait(false);
        }finally{
            await Stop(scan,null).ConfigureAwait(false);
        }
    }

    internal static async Task Stop(System.Diagnostics.Process worker,VerifiedModelFiles? pins)
    {
        // Kill requests termination. Only a confirmed exit ends file ownership.
        try{if(!worker.HasExited)worker.Kill(true);}
        catch(InvalidOperationException) when(worker.HasExited){}
        catch(System.ComponentModel.Win32Exception){ /* Observe natural exit if termination was denied. */ }
        await worker.WaitForExitAsync().ConfigureAwait(false);
        worker.Dispose();
        pins?.Dispose();
    }
}
