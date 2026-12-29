using System;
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
    internal static bool Present(string name)
    {
        string path=ModelStore.EngineFile(name);
        return PresentFile(path,name);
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
            await ModelInstaller.InstallRemoteFileAsync(name,name,0,item.hash,item.url,path,progress,ct).ConfigureAwait(false);
        }
        if(!await Verify(suffix,ct).ConfigureAwait(false))throw new InvalidDataException("The installed AI model failed its GGUF and SHA-256 checks.");
    }

    internal static async Task<bool> Verify(string suffix,CancellationToken ct=default,Action<long>? progress=null)
    {
        ct.ThrowIfCancellationRequested();
        var required=Required(suffix);
        if(required.Length==0)return false;
        if(!required.All(Present))return false;
        var files=Pinned();
        long verified=0;
        bool Check(string name)
        {
            ct.ThrowIfCancellationRequested();
            if(!files.TryGetValue(name,out var pin)) return false;
            using var f=new FileStream(ModelStore.EngineFile(name),FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.SequentialScan);
            Span<byte> header=stackalloc byte[4];
            if(f.Read(header)!=4 || !header.SequenceEqual("GGUF"u8))return false;
            f.Position=0;
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var block=new byte[1024*1024];
            while(true){
                ct.ThrowIfCancellationRequested();
                int bytes=f.Read(block);
                if(bytes==0)break;
                digest.AppendData(block,0,bytes);
                var read=Interlocked.Add(ref verified,bytes);
                progress?.Invoke(read);
            }
            return Convert.ToHexString(digest.GetHashAndReset()).Equals(pin.hash,StringComparison.OrdinalIgnoreCase);
        }
        var checks=await Task.WhenAll(required.Select(name=>Task.Run(()=>Check(name),ct)));
        return checks.All(x=>x);
    }
}
