using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Formats.Tar;
using SharpCompress.Compressors.BZip2;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SharpCompress.Archives;

namespace DrewOrbit;

internal static class ModelInstaller
{
    internal sealed record Progress(string Item,long Completed,long Total,string Stage="Downloading");
    sealed record Asset(string Id,string File,long Bytes,string Sha256,string Url);
    sealed record Extract(string Source,string Target,bool Subtree=false);
    static readonly ConcurrentDictionary<string,SemaphoreSlim> Gates=new(StringComparer.OrdinalIgnoreCase);
    static readonly HttpClient Http=new(new HttpClientHandler{AllowAutoRedirect=true}){Timeout=TimeSpan.FromMinutes(45)};
    static readonly Dictionary<string,Asset> Files=ReadManifest();
    static readonly HashSet<string> WhisperIds=new(StringComparer.Ordinal){"tiny.en","small.en","large-v3-turbo"};

    static Dictionary<string,Asset> ReadManifest()
    {
        using var stream=typeof(ModelInstaller).Assembly.GetManifestResourceStream("speech-models.txt")
            ??throw new InvalidDataException("The pinned speech model manifest is missing.");
        using var reader=new StreamReader(stream,Encoding.UTF8);
        var result=new Dictionary<string,Asset>(StringComparer.Ordinal);
        string? line;
        while((line=reader.ReadLine())!=null)
        {
            line=line.Trim();
            if(line.Length==0||line.StartsWith('#'))continue;
            string[] parts=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length!=5 || parts[0].Length!=64 || !long.TryParse(parts[1],out long bytes) || bytes<=0 ||
                !Uri.TryCreate(parts[4],UriKind.Absolute,out var uri) || uri.Scheme!=Uri.UriSchemeHttps ||
                parts[0].Any(c=>!Uri.IsHexDigit(c)))
                throw new InvalidDataException("The pinned speech model manifest contains an invalid record.");
            var asset=new Asset(parts[2],parts[3],bytes,parts[0].ToLowerInvariant(),parts[4]);
            if(!result.TryAdd(asset.Id,asset))throw new InvalidDataException("Duplicate speech model ID in manifest.");
        }
        return result;
    }

    internal static bool CheckManifest()=>Files.ContainsKey("vad") && Files.ContainsKey("tiny.en") &&
        Files.ContainsKey("small.en") && Files.ContainsKey("large-v3-turbo") &&
        Files.ContainsKey("parakeet")&&Files.ContainsKey("zipformer-en")&&Files.ContainsKey("kokoro-int8")&&
        Files["vad"].File=="ggml-silero-v6.2.0.bin" &&
        Files["tiny.en"].File=="ggml-tiny.en.bin" &&
        Files["small.en"].File=="ggml-small.en.bin" &&
        Files["large-v3-turbo"].File=="ggml-large-v3-turbo.bin" &&
        Files.ContainsKey("llama-runtime-vulkan") && Files["llama-runtime-vulkan"].File=="llama-b13805-bin-win-vulkan-x64.zip";

    static readonly string[] Core = ["vad","tiny.en","parakeet","zipformer-en"];
    internal static long ComponentBytes(string id)=>Files[id].Bytes;
    internal static bool ComponentPresent(string id)=>id switch
    {
        "vad"=>FileSized(ModelStore.VoiceAsset(Files[id].File),Files[id].Bytes),
        "parakeet"=>new[]{"encoder.int8.onnx","encoder.int8.weights","decoder.int8.onnx","joiner.int8.onnx","tokens.txt"}
            .All(name=>FileNonEmpty(ModelStore.VoiceAsset(Path.Combine("parakeet",name)))),
        "zipformer-en"=>new[]{"encoder.int8.onnx","decoder.int8.onnx","joiner.onnx","tokens.txt"}
            .All(name=>FileNonEmpty(ModelStore.VoiceAsset(Path.Combine("stream",name)))),
        "kokoro-int8"=>KokoroPresent(),
        _=>WhisperPresent(id)
    };
    internal static bool SpeechCorePresent()=>Core.All(ComponentPresent);

    static string DownloadPath(Asset asset)=>Path.Combine(
        asset.Id=="vad" || WhisperKnown(asset.Id) ? ModelStore.ManagedVoiceRoot : Path.Combine(ModelStore.Root,"Downloads"),
        asset.File);

    internal static long PartialBytes(string id)
    {
        var asset=Files[id];
        string path=DownloadPath(asset);
        if(asset.File.EndsWith(".tar.bz2",StringComparison.Ordinal)&&FileSized(path,asset.Bytes))return asset.Bytes;
        try{return Math.Min(new FileInfo(path+".partial").Length,asset.Bytes);}
        catch(IOException){return 0;}catch(UnauthorizedAccessException){return 0;}
    }

    internal static bool KokoroPresent()=>new[]{"model.onnx","voices.bin","tokens.txt","espeak-ng-data/en_dict"}
        .All(name=>FileNonEmpty(ModelStore.VoiceAsset(Path.Combine("kokoro-multi-lang-v1_0",name))));
    internal static bool EngineRuntimePresent()=>ManagedRuntimePresent()||ModelStore.LegacyRuntimePresent;
    // SHA256 of sorted "SHA256 filename" records from the pinned b13805 Vulkan zip.
    const string RuntimeDigest="6C7B5B12A95352B7F1B58A3BC073A11B221CB269228636E250296BF2D9E00E54";
    internal static bool ManagedRuntimePresent()=>RuntimeMatches(ModelStore.ManagedRuntimeRoot,default);
    static bool RuntimeMatches(string root,CancellationToken ct)
    {
        try
        {
            if(File.ReadAllText(Path.Combine(root,".godview-model")).Trim()!=Files["llama-runtime-vulkan"].Sha256)return false;
            var records=new List<string>();
            foreach(string path in Directory.EnumerateFiles(root))
            {
                ct.ThrowIfCancellationRequested();
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
                string name=Path.GetFileName(path);
                if(name==".godview-model")continue;
                using var input=File.OpenRead(path);
                records.Add(Convert.ToHexString(SHA256.HashData(input))+" "+name);
            }
            return ContentsDigest(records)==RuntimeDigest;
        }
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static bool VerifyVad()=>VerifyFile(ModelStore.VoiceAsset(Files["vad"].File),Files["vad"].Bytes,Files["vad"].Sha256);
    static bool FileNonEmpty(string path){try{return new FileInfo(path).Length>0;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}}
    static bool FileSized(string path,long size){try{return new FileInfo(path).Length==size;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}}

    internal static string WhisperPath(string id)=>WhisperIds.Contains(id)&&Files.TryGetValue(id,out var asset)
        ? ModelStore.VoiceAsset(asset.File)
        : throw new ArgumentException("Whisper model is not in the verified model catalog.",nameof(id));
    internal static bool WhisperKnown(string id)=>WhisperIds.Contains(id)&&Files.ContainsKey(id);
    internal static string WhisperSize(string id)=>WhisperKnown(id)?$"{Files[id].Bytes/1048576d:0} MiB":"";
    internal static bool WhisperPresent(string id)
    {
        if(!WhisperKnown(id)||!Files.TryGetValue(id,out var asset))return false;
        try{return new FileInfo(WhisperPath(id)).Length==asset.Bytes;}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    internal static bool VerifyWhisper(string id)
    {
        if(!WhisperKnown(id)||!Files.TryGetValue(id,out var asset))return false;
        return VerifyFile(WhisperPath(id),asset.Bytes,asset.Sha256);
    }

    internal static async Task InstallSpeechCoreAsync(Action<Progress>? report,CancellationToken ct)
    {
        foreach(string id in Core)await InstallComponentAsync(id,report,ct).ConfigureAwait(false);
    }

    internal static async Task InstallComponentAsync(string id,Action<Progress>? report,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        switch(id)
        {
            case "vad":
            case "tiny.en":
            case "small.en":
            case "large-v3-turbo":
                await InstallFile(id,report,ct).ConfigureAwait(false);
                break;
            case "parakeet":
                await InstallArchive(id,Path.Combine(ModelStore.ManagedVoiceRoot,"parakeet"),[
                    new("encoder.int8.onnx","encoder.int8.onnx"),
                    new("encoder.int8.weights","encoder.int8.weights"),
                    new("decoder.int8.onnx","decoder.int8.onnx"),
                    new("joiner.int8.onnx","joiner.int8.onnx"),
                    new("tokens.txt","tokens.txt")],report,ct).ConfigureAwait(false);
                break;
            case "zipformer-en":
                await InstallArchive(id,Path.Combine(ModelStore.ManagedVoiceRoot,"stream"),[
                    new("encoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx","encoder.int8.onnx"),
                    new("decoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx","decoder.int8.onnx"),
                    new("joiner-epoch-99-avg-1-chunk-16-left-128.onnx","joiner.onnx"),
                    new("tokens.txt","tokens.txt")],report,ct).ConfigureAwait(false);
                break;
            case "kokoro-int8":
                await InstallArchive(id,Path.Combine(ModelStore.ManagedVoiceRoot,"kokoro-multi-lang-v1_0"),[
                    new("model.int8.onnx","model.onnx"),new("voices.bin","voices.bin"),
                    new("tokens.txt","tokens.txt"),new("espeak-ng-data/","espeak-ng-data/",true)],report,ct).ConfigureAwait(false);
                break;
            default: throw new ArgumentException("Unknown speech model.",nameof(id));
        }
        long size=Files[id].Bytes;
        report?.Invoke(new(id,size,size,"Installed"));
    }

    internal static Task InstallWhisperAsync(string id,Action<Progress>? report,CancellationToken ct)
    {
        if(id=="default")return Task.CompletedTask;
        if(!WhisperKnown(id))throw new ArgumentException("Select a Whisper model in the verified catalog.",nameof(id));
        return InstallFile(id,report,ct);
    }

    internal static Task InstallRemoteFileAsync(string id,string file,long bytes,string sha256,string url,
        string destination,Action<Progress>? report,CancellationToken ct)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!=Uri.UriSchemeHttps||sha256.Length!=64||bytes<0)
            throw new InvalidDataException("The pinned model record is invalid.");
        return Download(new Asset(id,file,bytes,sha256.ToLowerInvariant(),url),destination,report,ct);
    }

    internal static Task InstallKokoroAsync(Action<Progress>? report,CancellationToken ct)=>
        InstallComponentAsync("kokoro-int8",report,ct);

    internal static async Task InstallEngineRuntimeAsync(Action<Progress>? report,CancellationToken ct)
    {
        string target=ModelStore.ManagedRuntimeRoot;
        var gate=Gates.GetOrAdd(target,_=>new SemaphoreSlim(1,1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var lease=await Lease(target+".install.lock",Files["llama-runtime-vulkan"],report,ct).ConfigureAwait(false);
            await RepairRuntime(target,report,ct).ConfigureAwait(false);
        }
        finally{gate.Release();}
    }

    static async Task RepairRuntime(string target,Action<Progress>? report,CancellationToken ct)
    {
        if(await Task.Run(()=>RuntimeMatches(target,ct),ct).ConfigureAwait(false))return;
        var asset=Files["llama-runtime-vulkan"];
        string cache=Path.Combine(ModelStore.Root,"Downloads",asset.File);
        await Download(asset,cache,report,ct).ConfigureAwait(false);
        string parent=Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(parent);
        string stage=target+".install-"+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try
        {
            var written=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var source=new FileStream(cache,FileMode.Open,FileAccess.Read,FileShare.Read,1048576,true);
            if(source.Length!=asset.Bytes || !Convert.ToHexString(await SHA256.HashDataAsync(source,ct).ConfigureAwait(false))
                .Equals(asset.Sha256,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Runtime archive verification failed.");
            source.Position=0;
            report?.Invoke(new(asset.Id,0,asset.Bytes,"Extracting"));
            using(var archive=ArchiveFactory.OpenArchive(source))
            {
                foreach(var entry in archive.Entries)
                {
                    ct.ThrowIfCancellationRequested();
                    if(entry.IsDirectory)continue;
                    string relative=(entry.Key??throw new InvalidDataException("The verified llama.cpp archive contains an unnamed file.")).Replace('\\','/');
                    if(relative.StartsWith("/",StringComparison.Ordinal)||Path.IsPathRooted(relative)||
                        relative.Split('/').Any(part=>part is "" or "." or ".."))
                        throw new InvalidDataException("The verified llama.cpp archive contains an unsafe relative path.");
                    string destination=Path.GetFullPath(Path.Combine(stage,relative.Replace('/',Path.DirectorySeparatorChar)));
                    if(!destination.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("The verified llama.cpp archive contains an unsafe relative path.");
                    if(!written.Add(relative))throw new InvalidDataException("The verified llama.cpp archive contains duplicate files.");
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    using var input=entry.OpenEntryStream();
                    using var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None,1024*1024,FileOptions.SequentialScan);
                    await input.CopyToAsync(output,1024*1024,ct).ConfigureAwait(false);
                    if(output.Length==0)throw new InvalidDataException("The llama.cpp archive contains an empty runtime file.");
                }
            }
            if(!File.Exists(Path.Combine(stage,"llama-server.exe")))
                throw new InvalidDataException("The pinned llama.cpp archive does not contain llama-server.exe.");
            File.WriteAllText(Path.Combine(stage,".godview-model"),asset.Sha256+Environment.NewLine,new UTF8Encoding(false));
            if(!RuntimeMatches(stage,ct))throw new InvalidDataException("Staged runtime verification failed.");
            ct.ThrowIfCancellationRequested();
            string? backup=null;
            if(Directory.Exists(target)){backup=target+".previous-"+Guid.NewGuid().ToString("N");Directory.Move(target,backup);}
            try{Directory.Move(stage,target);}
            catch{if(backup!=null&&!Directory.Exists(target))Directory.Move(backup,target);throw;}
            // A previous folder may include user files or legacy voices. Never
            // recursively delete it as part of repairing the managed component.
            source.Dispose();
            try{File.Delete(cache);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        finally
        {
            if(Directory.Exists(stage))try{Directory.Delete(stage,true);}catch{}
            // A verified archive survives cancellation or extraction failure.
        }
    }

    static async Task InstallFile(string id,Action<Progress>? report,CancellationToken ct)
    {
        if(!Files.TryGetValue(id,out var asset))throw new ArgumentException("Unknown pinned model.",nameof(id));
        string destination=Path.Combine(ModelStore.ManagedVoiceRoot,asset.File);
        await Download(asset,destination,report,ct).ConfigureAwait(false);
    }

    static async Task InstallArchive(string id,string target,IReadOnlyList<Extract> extracts,Action<Progress>? report,CancellationToken ct)
    {
        var asset=Files[id];
        string cache=DownloadPath(asset);
        string stage=target+".install-"+Guid.NewGuid().ToString("N");
        var gate=Gates.GetOrAdd(target,_=>new SemaphoreSlim(1,1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var lease=await Lease(target+".install.lock",asset,report,ct).ConfigureAwait(false);
            // Never infer verified contents from nonempty files or a marker alone.
            // A legacy installation stays available until a verified replacement is staged.
            if(await InstalledMatches(target,asset,extracts,report,ct).ConfigureAwait(false))return;
            Directory.CreateDirectory(stage);
            if(!await ReuseFolder(target,stage,asset,extracts,report,ct).ConfigureAwait(false))
            {
            Directory.CreateDirectory(stage);
            await Download(asset,cache,report,ct).ConfigureAwait(false);
            // Hold the exact verified bytes through extraction. A concurrent cache
            // replacement between download and open cannot change what we install.
            using(var source=new FileStream(cache,FileMode.Open,FileAccess.Read,FileShare.Read,128*1024,FileOptions.SequentialScan))
            {
                if(source.Length!=asset.Bytes ||
                   !Convert.ToHexString(await SHA256.HashDataAsync(source,ct).ConfigureAwait(false))
                       .Equals(asset.Sha256,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(asset.File+" changed before extraction. Retry installation.");
                source.Position=0;
                await ExtractSpeech(asset,source,stage,extracts,report,ct).ConfigureAwait(false);
            }
            }
            ct.ThrowIfCancellationRequested();
            report?.Invoke(new(id,0,1,"Installing"));
            File.WriteAllText(Path.Combine(stage,".godview-model"),asset.Sha256+Environment.NewLine,new UTF8Encoding(false));
            ct.ThrowIfCancellationRequested();
            string? backup=null;
            if(Directory.Exists(target))
            {
                backup=target+".previous-"+Guid.NewGuid().ToString("N");
                Directory.Move(target,backup);
            }
            try{Directory.Move(stage,target);}
            catch{if(backup!=null&&!Directory.Exists(target))Directory.Move(backup,target);throw;}
            // A previous folder may include user files or legacy voices. Never
            // recursively delete it as part of repairing the managed component.
            try{File.Delete(cache);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        finally
        {
            if(Directory.Exists(stage))try{Directory.Delete(stage,true);}catch{}
            // A verified archive survives cancellation or extraction failure.
            gate.Release();
        }
    }

    static async Task ExtractSpeech(Asset asset,FileStream source,string stage,IReadOnlyList<Extract> extracts,
        Action<Progress>? report,CancellationToken ct)
    {
        var written=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var records=new List<string>();
        string prefix=asset.File[..^".tar.bz2".Length]+"/";
        byte[] buffer=new byte[256*1024];
        long reported=0;
        report?.Invoke(new(asset.Id,0,asset.Bytes,"Extracting"));
        using var plain=BZip2Stream.Create(source,SharpCompress.Compressors.CompressionMode.Decompress,false,true);
        using var archive=new TarReader(plain,leaveOpen:true);
        while(archive.GetNextEntry() is {} entry)
        {
            ct.ThrowIfCancellationRequested();
            if(entry.EntryType==TarEntryType.Directory)continue;
            string name=entry.Name;
            if(name.StartsWith("./",StringComparison.Ordinal))name=name[2..];
            if(name.StartsWith(prefix,StringComparison.Ordinal))name=name[prefix.Length..];
            Extract? item=extracts.FirstOrDefault(x=>x.Subtree?name.StartsWith(x.Source,StringComparison.Ordinal):name==x.Source);
            string? relative=item==null?null:item.Target+name[item.Source.Length..];
            if(relative!=null)
            {
                if(entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) ||
                   Path.IsPathRooted(relative) || relative.Split('/').Any(s=>s is "" or "." or ".." ||
                       s.EndsWith(' ') || s.EndsWith('.') || s.IndexOfAny(Path.GetInvalidFileNameChars())>=0))
                    throw new InvalidDataException("Unsafe speech archive entry: "+name);
                if(!written.Add(relative))throw new InvalidDataException("Duplicate speech archive entry: "+name);
                if(entry.DataStream==null||entry.Length<=0)throw new InvalidDataException("Empty speech archive entry: "+name);
                RequireSpace(stage,entry.Length);
            }
            if(entry.DataStream is not {} input)continue;
            string? path=relative==null?null:Path.Combine(stage,relative.Replace('/',Path.DirectorySeparatorChar));
            if(path!=null)Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var output=path==null?null:new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous|FileOptions.SequentialScan);
            using var digest=output==null?null:IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            // Consume skipped entries as well, so cancellation never waits for an
            // entire unselected FP32 encoder to be decompressed by GetNextEntry.
            while(true)
            {
                ct.ThrowIfCancellationRequested();
                int count=input.Read(buffer,0,buffer.Length);
                if(count==0)break;
                if(output!=null)
                {
                    digest!.AppendData(buffer,0,count);
                    await output.WriteAsync(buffer.AsMemory(0,count),ct).ConfigureAwait(false);
                }
                if(source.Position-reported>=1048576)
                {
                    reported=source.Position;
                    report?.Invoke(new(asset.Id,reported,asset.Bytes,"Extracting"));
                }
            }
            if(output!=null)
            {
                if(output.Length!=entry.Length)throw new InvalidDataException("Incomplete extraction: "+name);
                records.Add(Convert.ToHexString(digest!.GetHashAndReset())+" "+relative);
            }
        }
        foreach(var item in extracts)
        {
            string required=item.Subtree?item.Target+"en_dict":item.Target;
            if(!written.Contains(required))throw new InvalidDataException(asset.File+" is missing "+required+".");
        }
        await File.WriteAllTextAsync(Path.Combine(stage,ContentsReceipt),ContentsDigest(records),new UTF8Encoding(false),ct).ConfigureAwait(false);
        report?.Invoke(new(asset.Id,asset.Bytes,asset.Bytes,"Extracting"));
    }

    // This receipt detects local damage on explicit Verify/Repair. Only bytes
    // from a SHA-256 checked archive may be used to create or replace it.
    const string ContentsReceipt=".godview-contents";
    static string ContentsDigest(List<string> records)
    {
        records.Sort(StringComparer.Ordinal);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",records))));
    }

    static async Task<bool> InstalledMatches(string target,Asset asset,IReadOnlyList<Extract> extracts,
        Action<Progress>? report,CancellationToken ct)
    {
        try
        {
            string pin=Path.Combine(target,".godview-model"),receipt=Path.Combine(target,ContentsReceipt);
            if(!Directory.Exists(target)||(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0||
                !FileSized(receipt,64)||!File.Exists(pin)||new FileInfo(pin).Length>128||
                (await File.ReadAllTextAsync(pin,ct).ConfigureAwait(false)).Trim()!=asset.Sha256)return false;
            string expected=await File.ReadAllTextAsync(receipt,ct).ConfigureAwait(false);
            foreach(var item in extracts)
                if(!FileNonEmpty(Path.Combine(target,item.Subtree?item.Target+"en_dict":item.Target)))return false;

            var files=new List<FileInfo>();
            var directories=new Stack<DirectoryInfo>();
            directories.Push(new DirectoryInfo(target));
            long total=0;
            while(directories.TryPop(out var folder))
            {
                foreach(var entry in folder.EnumerateFileSystemInfos())
                {
                    ct.ThrowIfCancellationRequested();
                    if((entry.Attributes&FileAttributes.ReparsePoint)!=0)return false;
                    if(entry is DirectoryInfo dir){directories.Push(dir);continue;}
                    if(entry is not FileInfo file||file.FullName==pin||file.FullName==receipt)continue;
                    if(file.Length==0||files.Count>=8192)return false;
                    total=checked(total+file.Length);
                    files.Add(file);
                }
            }

            long verified=0,reported=0;
            byte[] buffer=new byte[256*1024];
            var records=new List<string>(files.Count);
            report?.Invoke(new(asset.Id,0,total,"Verifying"));
            foreach(var file in files)
            {
                string relative=Path.GetRelativePath(target,file.FullName).Replace('\\','/');
                using var input=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.Read,65536,
                    FileOptions.Asynchronous|FileOptions.SequentialScan);
                using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                while(true)
                {
                    int n=await input.ReadAsync(buffer,ct).ConfigureAwait(false);
                    if(n==0)break;
                    digest.AppendData(buffer,0,n);
                    verified+=n;
                    if(verified-reported>=8388608||verified==total)
                    {
                        reported=verified;
                        report?.Invoke(new(asset.Id,verified,total,"Verifying"));
                    }
                }
                records.Add(Convert.ToHexString(digest.GetHashAndReset())+" "+relative);
            }
            return verified==total&&ContentsDigest(records)==expected;
        }
        catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }

    static void RequireSpace(string path,long bytes)
    {
        if(bytes<=0)return;
        string? root=Path.GetPathRoot(Path.GetFullPath(path));
        if(string.IsNullOrEmpty(root))throw new IOException("Could not determine the model storage drive.");
        long free=new DriveInfo(root).AvailableFreeSpace;
        long needed=checked(bytes+32L*1024*1024);
        if(free<needed)throw new IOException($"Free at least {(needed-free)/1048576d:0.0} MiB more on {root} to continue model installation.");
    }

    // Another copy of the app may be installing the same files. Wait for it,
    // then let the caller check what it finished.
    static async Task<FileStream> Lease(string path,Asset asset,Action<Progress>? report,CancellationToken ct)
    {
        bool told=false;
        for(int denied=0;;)
        {
            ct.ThrowIfCancellationRequested();
            try{return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);}
            catch(IOException error) when((error.HResult&0xFFFF)==32) // ERROR_SHARING_VIOLATION
            {
                if(!told)report?.Invoke(new(asset.Id,0,0,"Waiting for another copy to finish"));
                told=true;
            }
            // Windows denies access for a moment while the last owner's lock is deleted.
            catch(UnauthorizedAccessException) when(++denied<10){}
            await Task.Delay(200,ct).ConfigureAwait(false);
        }
    }

    static async Task Download(Asset asset,string destination,Action<Progress>? report,CancellationToken ct)
    {
        string key=Path.GetFullPath(destination);
        var gate=Gates.GetOrAdd(key,_=>new SemaphoreSlim(1,1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(key)!);
            using var lease=await Lease(key+".download.lock",asset,report,ct).ConfigureAwait(false);
            if(await Verified(key,asset,report,ct).ConfigureAwait(false))return;
            if(await Reuse(key,asset,report,ct).ConfigureAwait(false))return;
            string part=key+".partial";
            if(File.Exists(part)&&(File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("A model download cannot write through a linked partial file.");
            long offset=File.Exists(part)?new FileInfo(part).Length:0;
            if(offset>0&&(asset.Bytes==0||offset==asset.Bytes)&&await Verified(part,asset,report,ct).ConfigureAwait(false))
            {
                ct.ThrowIfCancellationRequested();
                File.Move(part,key,true);
                return;
            }
            if(asset.Bytes>0&&offset>=asset.Bytes){File.Delete(part);offset=0;}
            RequireSpace(key,asset.Bytes-offset);
            bool fetched=false;
            if(asset.Bytes-offset>=FastTransfer.Smallest)
            {
                report?.Invoke(new(asset.Id,offset,asset.Bytes,"Connecting"));
                fetched=await new FastTransfer(Http,asset.Url,asset.File,asset.Bytes).Run(part,offset,(done,waiting)=>
                    report?.Invoke(new(asset.Id,done,asset.Bytes,waiting?"Reconnecting":"Downloading")),ct).ConfigureAwait(false);
                if(!fetched)offset=File.Exists(part)?new FileInfo(part).Length:0;
            }
            if(!fetched)await Transfer(asset,part,offset,report,ct).ConfigureAwait(false);
            if(!await Verified(part,asset,report,ct).ConfigureAwait(false))
            {
                File.Delete(part);
                throw new InvalidDataException(asset.File+" failed SHA-256 verification. Retry to download a clean copy.");
            }
            ct.ThrowIfCancellationRequested();
            report?.Invoke(new(asset.Id,0,1,"Installing"));
            ct.ThrowIfCancellationRequested();
            File.Move(part,key,true);
        }
        finally{gate.Release();}
    }

    // Another copy of Godview, LM Studio or a Hugging Face download may have this file already.
    static async Task<bool> Reuse(string key,Asset asset,Action<Progress>? report,CancellationToken ct)
    {
        foreach(string found in ModelsElsewhere.Files(key,asset.Url,asset.Bytes,asset.Sha256))
        {
            string trial=key+".reuse-"+Guid.NewGuid().ToString("N");
            try
            {
                report?.Invoke(new(asset.Id,0,asset.Bytes,"Checking a copy on this PC"));
                await Borrow(found,trial,ct).ConfigureAwait(false);
                // Our own name for the file is checked, so nothing can be swapped in between.
                if(!await Verified(trial,asset,report,ct).ConfigureAwait(false))continue;
                ct.ThrowIfCancellationRequested();
                File.Move(trial,key,true);
                try{File.Delete(key+".partial");}catch(IOException){}catch(UnauthorizedAccessException){}
                return true;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){} // Download it instead.
            finally{try{File.Delete(trial);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        return false;
    }
    static async Task Borrow(string from,string to,CancellationToken ct)
    {
        if(ModelsElsewhere.Link(from,to))return;
        using var source=new FileStream(from,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,1,FileOptions.Asynchronous|FileOptions.SequentialScan);
        RequireSpace(to,source.Length);
        using var target=new FileStream(to,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.Asynchronous|FileOptions.SequentialScan);
        await source.CopyToAsync(target,1024*1024,ct).ConfigureAwait(false);
    }
    // A finished speech folder is taken over only when it matches its own receipt, both there and here.
    static async Task<bool> ReuseFolder(string target,string stage,Asset asset,IReadOnlyList<Extract> extracts,Action<Progress>? report,CancellationToken ct)
    {
        foreach(string found in ModelsElsewhere.Copies(target))
        {
            if(!await InstalledMatches(found,asset,extracts,report,ct).ConfigureAwait(false))continue;
            try
            {
                foreach(string file in Directory.EnumerateFiles(found,"*",SearchOption.AllDirectories))
                {
                    ct.ThrowIfCancellationRequested();
                    string to=Path.Combine(stage,Path.GetRelativePath(found,file));
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    await Borrow(file,to,ct).ConfigureAwait(false);
                }
                if(await InstalledMatches(stage,asset,extracts,report,ct).ConfigureAwait(false))return true;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){} // Download it instead.
            Directory.Delete(stage,true);
        }
        return false;
    }

    static async Task Transfer(Asset asset,string part,long offset,Action<Progress>? report,CancellationToken ct)
    {
        report?.Invoke(new(asset.Id,offset,asset.Bytes,"Connecting"));
        using var request=new HttpRequestMessage(HttpMethod.Get,asset.Url);
        request.Headers.UserAgent.ParseAdd("Godview/1.0");
        if(offset>0)request.Headers.Range=new RangeHeaderValue(offset,null);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));
        try
        {
            using var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false);
            if(response.RequestMessage?.RequestUri?.Scheme!=Uri.UriSchemeHttps)
                throw new InvalidDataException("Model download redirected away from HTTPS.");
            if(offset>0&&response.StatusCode==HttpStatusCode.RequestedRangeNotSatisfiable)
            {
                response.Dispose();
                await Transfer(asset,part,0,report,ct).ConfigureAwait(false);
                return;
            }
            response.EnsureSuccessStatusCode();
            // A sign-in or error page must not overwrite a partial download.
            if(response.Content.Headers.ContentType?.MediaType=="text/html")
                throw new IOException("The server returned a web page instead of "+asset.File+". Check your network and retry.");
            if(response.StatusCode==HttpStatusCode.PartialContent)
            {
                var range=response.Content.Headers.ContentRange;
                if(range==null||range.Unit!="bytes"||range.From!=offset||range.To==null||
                   (asset.Bytes>0&&range.Length!=asset.Bytes))
                    throw new InvalidDataException("Server returned an invalid download range for "+asset.File+".");
            }
            else if(response.StatusCode==HttpStatusCode.OK)offset=0;
            else throw new IOException("Unexpected model response: "+response.StatusCode);
            long total=asset.Bytes>0?asset.Bytes:(response.Content.Headers.ContentLength is long length?checked(offset+length):0);
            if(asset.Bytes>0&&response.Content.Headers.ContentLength is long size&&size!=total-offset)
                throw new IOException($"Server returned {size} bytes for {asset.File}; expected {total-offset}. Check your network and retry.");
            // Restarting overwrites an existing partial file and reuses its space.
            RequireSpace(part,total-offset-(offset==0&&File.Exists(part)?new FileInfo(part).Length:0));
            using var source=await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            long completed=offset;
            report?.Invoke(new(asset.Id,completed,total));
            byte[] buffer=new byte[256*1024];
            using var target=new FileStream(part,offset>0?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous|FileOptions.SequentialScan);
            if(target.Length!=offset)throw new IOException("The partial model changed before the download resumed.");
            long last=Environment.TickCount64;
            while(true)
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(90));
                int n=await source.ReadAsync(buffer,timeout.Token).ConfigureAwait(false);
                if(n==0)break;
                completed+=n;
                if(total>0&&completed>total)
                {
                    target.SetLength(offset);
                    throw new InvalidDataException("Model download exceeded its expected size.");
                }
                await target.WriteAsync(buffer.AsMemory(0,n),ct).ConfigureAwait(false);
                if(Environment.TickCount64-last>=150||completed==total)
                {
                    report?.Invoke(new(asset.Id,completed,total));
                    last=Environment.TickCount64;
                }
            }
            await target.FlushAsync(ct).ConfigureAwait(false);
            // A complete response of the wrong size is other content. Never resume it.
            if(offset==0&&total>0&&completed!=total&&response.Content.Headers.ContentLength==null)target.SetLength(0);
            if(total>0&&completed!=total)throw new IOException($"Incomplete {asset.File} download ({completed}/{total} bytes). Retry to resume.");
        }
        catch(OperationCanceledException ex) when(!ct.IsCancellationRequested)
        {
            throw new TimeoutException("Download stalled for "+asset.File+". Check the connection and retry to resume.",ex);
        }
    }

    static async Task<bool> Verified(string path,Asset asset,Action<Progress>? report,CancellationToken ct)
    {
        var file=new FileInfo(path);
        if(!file.Exists||file.Length==0||(asset.Bytes>0&&file.Length!=asset.Bytes))return false;
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.Asynchronous|FileOptions.SequentialScan);
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer=new byte[1024*1024];
        long total=stream.Length,reported=0;
        report?.Invoke(new(asset.Id,0,total,"Verifying"));
        while(true)
        {
            int n=await stream.ReadAsync(buffer,ct).ConfigureAwait(false);
            if(n==0)break;
            hash.AppendData(buffer,0,n);
            if(stream.Position-reported>=16*1024*1024||stream.Position==total)
            {
                reported=stream.Position;
                report?.Invoke(new(asset.Id,reported,total,"Verifying"));
            }
        }
        return Convert.ToHexString(hash.GetHashAndReset()).Equals(asset.Sha256,StringComparison.OrdinalIgnoreCase);
    }

    static bool VerifyFile(string path,long bytes,string expected)
    {
        try
        {
            var file=new FileInfo(path);
            if(!file.Exists||(bytes>0&&file.Length!=bytes))return false;
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.SequentialScan);
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer=new byte[1024*1024];
            while(true){int n=stream.Read(buffer);if(n==0)break;hash.AppendData(buffer,0,n);}
            return Convert.ToHexString(hash.GetHashAndReset()).Equals(expected,StringComparison.OrdinalIgnoreCase);
        }
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
}
