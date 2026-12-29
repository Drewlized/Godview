using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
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
    internal sealed record Progress(string Item,long Completed,long Total);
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

    internal static bool SpeechCorePresent()=>WhisperPresent("tiny.en")&&FileSized(ModelStore.VoiceAsset(Files["vad"].File),Files["vad"].Bytes)&&
        new[]{"encoder.int8.onnx","encoder.int8.weights","decoder.int8.onnx","joiner.int8.onnx","tokens.txt"}
            .All(name=>FileNonEmpty(ModelStore.VoiceAsset(Path.Combine("parakeet",name))))&&
        new[]{"encoder.int8.onnx","decoder.int8.onnx","joiner.onnx","tokens.txt"}
            .All(name=>FileNonEmpty(ModelStore.VoiceAsset(Path.Combine("stream",name))));

    internal static bool KokoroPresent()=>new[]{"model.onnx","voices.bin","tokens.txt","espeak-ng-data/en_dict"}
        .All(name=>FileNonEmpty(ModelStore.VoiceAsset(Path.Combine("kokoro-multi-lang-v1_0",name))));
    internal static bool EngineRuntimePresent()=>ManagedRuntimePresent()||ModelStore.LegacyRuntimePresent;
    internal static bool ManagedRuntimePresent()
    {
        try{return File.ReadAllText(Path.Combine(ModelStore.ManagedRuntimeRoot,".godview-model")).Trim()==Files["llama-runtime-vulkan"].Sha256 &&
            FileNonEmpty(Path.Combine(ModelStore.ManagedRuntimeRoot,"llama-server.exe"));}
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
        // The English path needs Parakeet for final decoding, Silero for speech
        // boundaries and a compact Whisper model for the guarded control check.
        // Live streaming uses the pinned Zipformer pack. Install each component
        // only after the user explicitly starts this setup action.
        await InstallFile("vad",report,ct).ConfigureAwait(false);
        await InstallArchive("parakeet",Path.Combine(ModelStore.ManagedVoiceRoot,"parakeet"),[
            new("encoder.int8.onnx","encoder.int8.onnx"),
            new("encoder.int8.weights","encoder.int8.weights"),
            new("decoder.int8.onnx","decoder.int8.onnx"),
            new("joiner.int8.onnx","joiner.int8.onnx"),
            new("tokens.txt","tokens.txt")],report,ct).ConfigureAwait(false);
        await InstallArchive("zipformer-en",Path.Combine(ModelStore.ManagedVoiceRoot,"stream"),[
            new("encoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx","encoder.int8.onnx"),
            new("decoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx","decoder.int8.onnx"),
            new("joiner-epoch-99-avg-1-chunk-16-left-128.onnx","joiner.onnx"),
            new("tokens.txt","tokens.txt")],report,ct).ConfigureAwait(false);
        await InstallFile("tiny.en",report,ct).ConfigureAwait(false);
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

    internal static async Task InstallKokoroAsync(Action<Progress>? report,CancellationToken ct)
    {
        await InstallArchive("kokoro-int8",Path.Combine(ModelStore.ManagedVoiceRoot,"kokoro-multi-lang-v1_0"),[
            new("model.int8.onnx","model.onnx"),
            new("voices.bin","voices.bin"),
            new("tokens.txt","tokens.txt"),
            new("kokoro-int8-multi-lang-v1_0/espeak-ng-data/","espeak-ng-data/",true)],report,ct).ConfigureAwait(false);
    }

    internal static async Task InstallEngineRuntimeAsync(Action<Progress>? report,CancellationToken ct)
    {
        if(ManagedRuntimePresent())return;
        var asset=Files["llama-runtime-vulkan"];
        string cache=Path.Combine(ModelStore.Root,"Downloads",asset.File);
        await Download(asset,cache,report,ct).ConfigureAwait(false);
        string target=ModelStore.ManagedRuntimeRoot;
        string parent=Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(parent);
        string stage=target+".install-"+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try
        {
            var written=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var archive=ArchiveFactory.OpenArchive(cache))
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
            string? backup=null;
            if(Directory.Exists(target)){backup=target+".previous-"+Guid.NewGuid().ToString("N");Directory.Move(target,backup);}
            try{Directory.Move(stage,target);}
            catch{if(backup!=null&&!Directory.Exists(target))Directory.Move(backup,target);throw;}
            if(backup!=null)try{Directory.Delete(backup,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        finally
        {
            if(Directory.Exists(stage))try{Directory.Delete(stage,true);}catch{}
            try{File.Delete(cache);}catch{}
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
        if(!Files.TryGetValue(id,out var asset))throw new ArgumentException("Unknown pinned model.",nameof(id));
        bool installed=ArchiveInstalled(target,asset.Sha256,extracts);
        if(id=="kokoro-int8")installed&=FileNonEmpty(Path.Combine(target,"espeak-ng-data","en_dict"));
        if(installed || id!="kokoro-int8"&&ArchiveFilesPresent(target,extracts))return;
        string cache=Path.Combine(ModelStore.Root,"Downloads",asset.File);
        await Download(asset,cache,report,ct).ConfigureAwait(false);
        string parent=Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(parent);
        string stage=target+".install-"+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try
        {
            var wanted=extracts.Where(x=>!x.Subtree).ToDictionary(x=>Path.GetFileName(x.Source),StringComparer.Ordinal);
            var written=new HashSet<string>(StringComparer.Ordinal);
            var subtreeWritten=new HashSet<string>(StringComparer.Ordinal);
            using(var archive=ArchiveFactory.OpenArchive(cache))
            {
                foreach(var entry in archive.Entries)
                {
                    ct.ThrowIfCancellationRequested();
                    if(entry.IsDirectory)continue;
                    string keyName=(entry.Key??throw new InvalidDataException("The verified speech archive contains an unnamed file.")).Replace('\\','/');
                    string file=Path.GetFileName(keyName);
                    Extract? item=wanted.TryGetValue(file,out var exact)?exact:null;
                    string? targetRelative=item?.Target;
                    bool isTree=false;
                    if(targetRelative==null)
                    {
                        var tree=extracts.FirstOrDefault(x=>x.Subtree&&keyName.StartsWith(x.Source,StringComparison.Ordinal));
                        if(tree==null)continue;
                        string suffix=keyName[tree.Source.Length..];
                        if(suffix.Length==0||Path.IsPathRooted(suffix)||suffix.Split('/').Any(part=>part is "" or "." or ".."))
                            throw new InvalidDataException("The verified model archive contains an unsafe relative path.");
                        targetRelative=tree.Target+suffix;
                        isTree=true;
                    }
                    if(!isTree&&!written.Add(targetRelative))throw new InvalidDataException("The verified model archive contains duplicate required files.");
                    if(isTree&&!subtreeWritten.Add(targetRelative))continue;
                    string destination=Path.Combine(stage,targetRelative.Replace('/',Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    using var input=entry.OpenEntryStream();
                    using var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None,1024*1024,FileOptions.SequentialScan);
                    await input.CopyToAsync(output,1024*1024,ct).ConfigureAwait(false);
                    await output.FlushAsync(ct).ConfigureAwait(false);
                    if(output.Length==0)throw new InvalidDataException("A required model component is empty.");
                }
            }
            if(written.Count!=extracts.Count(x=>!x.Subtree)||extracts.Any(x=>x.Subtree)&&subtreeWritten.Count==0)
                throw new InvalidDataException("The verified model archive is missing a required component.");
            foreach(var item in extracts.Where(x=>!x.Subtree))
            {
                string path=Path.Combine(stage,item.Target.Replace('/',Path.DirectorySeparatorChar));
                if(!File.Exists(path)||new FileInfo(path).Length==0)throw new InvalidDataException("A required model component did not install.");
            }
            File.WriteAllText(Path.Combine(stage,".godview-model"),asset.Sha256+Environment.NewLine,new UTF8Encoding(false));
            string? backup=null;
            if(Directory.Exists(target))
            {
                backup=target+".previous-"+Guid.NewGuid().ToString("N");
                Directory.Move(target,backup);
            }
            try{Directory.Move(stage,target);}
            catch{if(backup!=null&&!Directory.Exists(target))Directory.Move(backup,target);throw;}
            if(backup!=null)try{Directory.Delete(backup,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        finally
        {
            if(Directory.Exists(stage))try{Directory.Delete(stage,true);}catch{}
            try{File.Delete(cache);}catch{}
        }
    }

    static bool ArchiveInstalled(string target,string expected,IReadOnlyList<Extract> extracts)
    {
        try
        {
            if(!File.Exists(Path.Combine(target,".godview-model"))||
                File.ReadAllText(Path.Combine(target,".godview-model")).Trim()!=expected)return false;
            return extracts.Where(x=>!x.Subtree).All(item=>{
                var file=new FileInfo(Path.Combine(target,item.Target.Replace('/',Path.DirectorySeparatorChar)));
                return file.Exists&&file.Length>0;
            })&&extracts.Where(x=>x.Subtree).All(item=>Directory.Exists(Path.Combine(target,item.Target.Replace('/',Path.DirectorySeparatorChar))) &&
                Directory.EnumerateFiles(Path.Combine(target,item.Target.Replace('/',Path.DirectorySeparatorChar)),"*",SearchOption.AllDirectories).Any());
        }
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }

    static bool ArchiveFilesPresent(string target,IReadOnlyList<Extract> extracts)
    {
        try
        {
            string relativeRoot=Path.GetRelativePath(ModelStore.ManagedVoiceRoot,target);
            if(relativeRoot==".."||relativeRoot.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal))return false;
            bool present=extracts.Where(x=>!x.Subtree).All(item=>FileNonEmpty(ModelStore.VoiceAsset(Path.Combine(relativeRoot,item.Target))));
            return present&&extracts.Where(x=>x.Subtree).All(item=>Directory.Exists(Path.GetDirectoryName(ModelStore.VoiceAsset(Path.Combine(relativeRoot,item.Target,"marker")))));
        }
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }

    static async Task Download(Asset asset,string destination,Action<Progress>? report,CancellationToken ct)
    {
        string key=Path.GetFullPath(destination);
        var gate=Gates.GetOrAdd(key,_=>new SemaphoreSlim(1,1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if(VerifyFile(destination,asset.Bytes,asset.Sha256))return;
            Directory.CreateDirectory(Path.GetDirectoryName(key)!);
            string part=key+".partial";
            if(VerifyFile(part,asset.Bytes,asset.Sha256)){File.Move(part,key,true);return;}
            long offset=0;
            try{offset=new FileInfo(part).Length;}catch(IOException){}
            if(offset<0||(asset.Bytes>0&&offset>=asset.Bytes)){try{File.Delete(part);}catch{}offset=0;}
            using var request=new HttpRequestMessage(HttpMethod.Get,new Uri(asset.Url));
            if(offset>0)request.Headers.Range=new RangeHeaderValue(offset,null);
            HttpResponseMessage response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if(response.StatusCode==HttpStatusCode.RequestedRangeNotSatisfiable&&offset>0)
            {
                response.Dispose();
                try{File.Delete(part);}catch{}
                offset=0;
                using var restart=new HttpRequestMessage(HttpMethod.Get,new Uri(asset.Url));
                response=await Http.SendAsync(restart,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            }
            using(response)
            {
            response.EnsureSuccessStatusCode();
            if(response.RequestMessage?.RequestUri?.Scheme!=Uri.UriSchemeHttps)
                throw new InvalidDataException("Model download redirected away from HTTPS.");
            bool append=offset>0 && response.StatusCode==HttpStatusCode.PartialContent;
            if(!append)offset=0;
            using var source=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            long completed=offset,total=asset.Bytes>0?asset.Bytes:(response.Content.Headers.ContentLength is long length?offset+length:0);
            report?.Invoke(new(asset.Id,completed,total));
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            if(append)
            {
                using var existing=new FileStream(part,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.SequentialScan);
                existing.Position=0;
                byte[] existingBuffer=new byte[1024*1024];
                while(existing.Position<offset)
                {
                    int n=await existing.ReadAsync(existingBuffer.AsMemory(0,(int)Math.Min(existingBuffer.Length,offset-existing.Position)),ct).ConfigureAwait(false);
                    if(n==0)throw new IOException("Partial model download ended unexpectedly.");
                    hash.AppendData(existingBuffer,0,n);
                }
            }
            byte[] buffer=new byte[1024*1024];
            using(var target=new FileStream(part,append?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,1024*1024,FileOptions.Asynchronous|FileOptions.SequentialScan))
            {
                while(true)
                {
                    int n=await source.ReadAsync(buffer.AsMemory(),ct).ConfigureAwait(false);
                    if(n==0)break;
                    completed+=n;
                    if(asset.Bytes>0&&completed>asset.Bytes)throw new InvalidDataException("Model download exceeded its pinned size.");
                    await target.WriteAsync(buffer.AsMemory(0,n),ct).ConfigureAwait(false);
                    hash.AppendData(buffer,0,n);
                    report?.Invoke(new(asset.Id,completed,total));
                }
                await target.FlushAsync(ct).ConfigureAwait(false);
            }
            if((asset.Bytes>0&&completed!=asset.Bytes)||!Convert.ToHexString(hash.GetHashAndReset()).Equals(asset.Sha256,StringComparison.OrdinalIgnoreCase))
            {
                try{File.Delete(part);}catch{}
                throw new InvalidDataException("Downloaded model did not match the pinned size and SHA-256.");
            }
            File.Move(part,key,true);
            }
        }
        catch
        {
            try{if(File.Exists(key+".partial")&&new FileInfo(key+".partial").Length>asset.Bytes)File.Delete(key+".partial");}catch{}
            throw;
        }
        finally{gate.Release();}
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
