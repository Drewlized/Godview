using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// FFmpeg as its own program, downloaded once. This build has none of the GPL parts (no x264, no x265), so a program that is
/// sold may use it: it stays a separate program under the LGPL, its license lies beside it, and docs/video-edit.md names it.
/// </summary>
internal static class VideoTool
{
    const string Build="ffmpeg-n9.1-7-gb19b76de55-win64-lgpl-9.1";
    internal const string Address="https://github.com/BtbN/FFmpeg-Builds/releases/download/autobuild-2026-11-30-12-45/"+Build+".zip";
    internal const long Bytes=178485182;
    internal const string Sha256="b6542fbb6d391bab3c52f77210e2403b3804b90241c3099f8497d8f4ca772536";
    static readonly (string From,string Name,long Bytes,string Sha256)[] parts=[
        ("bin/ffmpeg.exe","ffmpeg.exe",138398208,"4924d3c588793824472614caa2f081bdf59c76bcec7fd9f2943b5a70858f6722"),
        ("bin/ffprobe.exe","ffprobe.exe",138182656,"e37e57a0d53700409361302f3559ea75e410786eaaf5962020e90a04dda739d8"),
        ("LICENSE.txt","LICENSE.txt",0,"")];
    internal static string Folder=>Path.Combine(ModelStore.Root,"video-tool","n9.1-7");
    static bool sure;

    /// <summary>The folder with the programs, or null when they still have to come. Their contents are checked once in each start of GODVIEW.</summary>
    internal static async Task<string?> Ready(CancellationToken token)
    {
        if(!parts.All(p=>new FileInfo(Path.Combine(Folder,p.Name)) is {Exists:true} f && (p.Bytes==0 || f.Length==p.Bytes)))return null;
        if(!sure){
            foreach(var p in parts.Where(p=>p.Bytes>0))if(!await Same(Path.Combine(Folder,p.Name),p.Sha256,token).ConfigureAwait(false))return null;
            sure=true;
        }
        return Folder;
    }
    internal static async Task<string> Get(Action<int> percent,CancellationToken token)
    {
        string zip=Path.Combine(ModelStore.Root,"Downloads",Build+".zip");
        await ModelInstaller.InstallRemoteFileAsync("video-tool",Build+".zip",Bytes,Sha256,Address,zip,p=>{if(p.Total>0 && p.Stage=="Downloading")percent((int)(100*p.Completed/p.Total));},token).ConfigureAwait(false);
        await Unpack(zip,Folder,token).ConfigureAwait(false);
        try{File.Delete(zip);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        return await Ready(token).ConfigureAwait(false)??throw new InvalidDataException("The video tool didn't pass its check.");
    }
    internal static async Task Unpack(string zip,string folder,CancellationToken token)
    {
        Directory.CreateDirectory(folder);
        using var all=ZipFile.OpenRead(zip);
        foreach(var p in parts){
            var entry=all.GetEntry(Build+"/"+p.From)??throw new InvalidDataException("A part of the video tool is missing.");
            string to=Path.Combine(folder,p.Name),part=to+".part";
            await using(var from=entry.Open())await using(var into=new FileStream(part,FileMode.Create,FileAccess.Write))await from.CopyToAsync(into,token).ConfigureAwait(false);
            if(p.Bytes>0 && !await Same(part,p.Sha256,token).ConfigureAwait(false)){File.Delete(part);throw new InvalidDataException("The video tool didn't pass its check.");}
            File.Move(part,to,true);
        }
    }
    static async Task<bool> Same(string file,string sha256,CancellationToken token)
    {
        await using var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,1<<20,true);
        return Convert.ToHexString(await SHA256.HashDataAsync(s,token).ConfigureAwait(false)).Equals(sha256,StringComparison.OrdinalIgnoreCase);
    }
}
