using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Discovery only. A release is not an installation authorization.
// https://docs.github.com/en/rest/releases/releases#get-the-latest-release
internal static class AppUpdates
{
    internal static readonly Uri Feed=new("https://api.github.com/repos/Drewlized/Godview/releases/latest");
    const string ReleaseRoot="https://github.com/Drewlized/Godview/releases/tag/";
    const string DownloadRoot="https://github.com/Drewlized/Godview/releases/download/";
    const int MaxMetadataBytes=256*1024;
    static readonly HttpClient Client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=Timeout.InfiniteTimeSpan};
    static readonly HttpClient DownloadClient=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=Timeout.InfiniteTimeSpan};
    static readonly Regex StableTag=new(@"^v?(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\z",RegexOptions.CultureInvariant);
    static readonly Regex Sha256=new(@"^sha256:[0-9a-fA-F]{64}\z",RegexOptions.CultureInvariant);
    const long MaxPackageBytes=2L*1024*1024*1024;
    const int MaxPackageRedirects=3;
    internal enum State { Current, Available, NoRelease, NoPackage, InvalidMetadata, Unavailable }
    internal sealed record Package(string Version,string FileName,Uri DownloadUri,long Size,string Sha256);
    internal sealed record Result(State Status,string Message,Uri? ReleasePage=null,Package? Asset=null);
    internal static string InstalledVersion=>typeof(AppUpdates).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
        .InformationalVersion.Split('+')[0]??"unknown";
    internal static bool TryVersion(string? tag,out Version version)
    {
        version=new Version(0,0,0);
        if(tag==null || !StableTag.IsMatch(tag))return false;
        if(!Version.TryParse(tag.TrimStart('v'),out var parsed)||parsed==null)return false;
        version=parsed;return true;
    }
    internal static Task<Result> CheckAsync(CancellationToken token)
        =>CheckAsync(Client,InstalledVersion,token);
    internal static async Task<Result> CheckAsync(HttpClient client,string installed,CancellationToken token)
    {
        var currentText=installed.Split('+')[0];
        var localParts=currentText.Split('-',2);
        if(!TryVersion(localParts[0],out var current))
            return new(State.InvalidMetadata,"The installed build version is not recognized.");
        bool preview=localParts.Length==2;
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var ct=deadline.Token;
        try
        {
            using var request=new HttpRequestMessage(HttpMethod.Get,Feed);
            request.Headers.UserAgent.ParseAdd("Godview/"+current);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.Add("X-GitHub-Api-Version","2022-11-28");
            using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if(response.StatusCode==HttpStatusCode.NotFound)
                return new(State.NoRelease,"No public stable Godview release is available. Your installation was not changed.");
            if(!response.IsSuccessStatusCode)
                return new(State.Unavailable,$"Could not check Godview releases (HTTP {(int)response.StatusCode}). Try again later.");
            if(response.Content.Headers.ContentLength>MaxMetadataBytes)
                return new(State.InvalidMetadata,"Release metadata exceeds the expected size.");
            using var body=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var bytes=new MemoryStream();
            var block=new byte[8192];
            for(;;)
            {
                int n=await body.ReadAsync(block,ct).ConfigureAwait(false);
                if(n==0)break;
                if(bytes.Length+n>MaxMetadataBytes)return new(State.InvalidMetadata,"Release metadata exceeds the expected size.");
                bytes.Write(block,0,n);
            }
            ct.ThrowIfCancellationRequested();
            using var document=JsonDocument.Parse(bytes.ToArray());
            return Interpret(document.RootElement,current,preview);
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested)
        { return new(State.Unavailable,"The update check timed out. Your installation was not changed."); }
        catch(JsonException)
        { return new(State.InvalidMetadata,"The release service returned invalid metadata."); }
        catch(Exception error) when(error is HttpRequestException or IOException)
        { return new(State.Unavailable,"Could not reach the Godview release service. Check your connection and try again."); }
    }
    static bool Flag(JsonElement element,string name,bool expected)
        =>element.TryGetProperty(name,out var value)&&value.ValueKind==(expected?JsonValueKind.True:JsonValueKind.False);
    static string? Text(JsonElement element,string name)
        =>element.ValueKind==JsonValueKind.Object&&element.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString():null;
    internal static Result Interpret(JsonElement release,Version current,bool preview)
    {
        if(release.ValueKind!=JsonValueKind.Object || !Flag(release,"draft",false) || !Flag(release,"prerelease",false))
            return new(State.InvalidMetadata,"The release service did not return a published stable release.");
        string? tag=Text(release,"tag_name");
        if(tag is null || !TryVersion(tag,out var remote))
            return new(State.InvalidMetadata,"The published release has an unsupported version tag.");
        if(remote<current || remote==current&&!preview)
            return new(State.Current,$"Godview is up to date with the published stable release ({remote}).");
        // Only this repository's release page can be opened. Never trust an arbitrary URL in a response.
        var page=new Uri(ReleaseRoot+tag);
        if(!release.TryGetProperty("assets",out var assets)||assets.ValueKind!=JsonValueKind.Array)
            return new(State.InvalidMetadata,"The release package list is missing.");
        Package? package=null;
        foreach(var asset in assets.EnumerateArray())
        {
            string? name=Text(asset,"name");
            if(name is not ("Godview-windows-x64.msix" or "Godview-windows-x64.zip" or "Godview-windows-x64.exe"))continue;
            string expected=DownloadRoot+tag+"/"+name;
            string? digest=Text(asset,"digest");
            if(Text(asset,"state")!="uploaded" || Text(asset,"browser_download_url")!=expected ||
                digest is null || !Sha256.IsMatch(digest) ||
                !asset.TryGetProperty("size",out var size)||size.ValueKind!=JsonValueKind.Number||!size.TryGetInt64(out long length)||length<=0||length>MaxPackageBytes)
                continue;
            if(package!=null)
                return new(State.InvalidMetadata,"The published release contains more than one eligible Windows package.",page);
            package=new(tag,name,new Uri(expected),length,digest[7..].ToLowerInvariant());
        }
        if(package==null)
            return new(State.NoPackage,$"Godview {remote} is published, but no Windows x64 package with valid download metadata is available.",page);
        return new(State.Available,$"Godview {remote} is available. Its Windows x64 package has valid release metadata.",page,package);
    }

    // Downloads into a caller-selected private staging directory. The installed application
    // tree is never an output of this method. The release digest comes from GitHub's HTTPS API;
    // package bytes are not promoted to the final staged name until size and SHA-256 match.
    internal static Task<string> DownloadVerifiedAsync(Package package,string stagingDirectory,CancellationToken token)
        =>DownloadVerifiedAsync(DownloadClient,package,stagingDirectory,token);

    internal static async Task<string> DownloadVerifiedAsync(HttpClient client,Package package,string stagingDirectory,CancellationToken token)
    {
        if(!ValidPackage(package))throw new InvalidDataException("The update package metadata is not trusted.");
        if(string.IsNullOrWhiteSpace(stagingDirectory)||!Path.IsPathFullyQualified(stagingDirectory))
            throw new InvalidDataException("The update staging directory must be an absolute path.");
        string root=Path.GetFullPath(stagingDirectory);
        RejectUnsafeStagePath(root);
        Directory.CreateDirectory(root);
        RejectUnsafeStagePath(root);
        string destination=Path.Combine(root,package.Version+"-"+package.Sha256[..12]+"-"+package.FileName);
        if(await ExistingPackageMatchesAsync(destination,package,token).ConfigureAwait(false))return destination;
        string partial=Path.Combine(root,"."+Guid.NewGuid().ToString("N")+".partial");
        bool promoted=false;
        bool ownsPartial=false;
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(30));
        var ct=deadline.Token;
        try
        {
            using(var response=await SendPackageAsync(client,package,ct).ConfigureAwait(false))
            {
                if(response.Content.Headers.ContentLength is long declared&&declared!=package.Size)
                    throw new InvalidDataException("The downloaded package size does not match release metadata.");
                var source=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,FileOptions.Asynchronous|FileOptions.WriteThrough))
                {
                    ownsPartial=true;
                    using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    byte[] buffer=new byte[81920];
                    long total=0;
                    while(true)
                    {
                        int count=await source.ReadAsync(buffer.AsMemory(0,buffer.Length),ct).ConfigureAwait(false);
                        if(count==0)break;
                        if(total>package.Size-count)throw new InvalidDataException("The downloaded package exceeds its declared size.");
                        hash.AppendData(buffer,0,count);
                        await output.WriteAsync(buffer.AsMemory(0,count),ct).ConfigureAwait(false);
                        total+=count;
                    }
                    if(total!=package.Size)throw new InvalidDataException("The downloaded package is incomplete.");
                    byte[] expected=Convert.FromHexString(package.Sha256);
                    byte[] actual=hash.GetHashAndReset();
                    if(!CryptographicOperations.FixedTimeEquals(actual,expected))
                        throw new InvalidDataException("The downloaded package SHA-256 does not match release metadata.");
                    await output.FlushAsync(ct).ConfigureAwait(false);
                    output.Flush(flushToDisk:true);
                }
            }
            ct.ThrowIfCancellationRequested();
            File.Move(partial,destination,overwrite:false);
            promoted=true;
            return destination;
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested)
        {throw new TimeoutException("The update download timed out. Its partial file was removed; try again.");}
        finally
        {
            if(ownsPartial&&!promoted)
            {
                try{File.Delete(partial);}
                catch(Exception cleanup) when(cleanup is IOException or UnauthorizedAccessException)
                {throw new IOException("An incomplete update package could not be removed from staging: "+partial,cleanup);}
            }
        }
    }

    static async Task<HttpResponseMessage> SendPackageAsync(HttpClient client,Package package,CancellationToken token)
    {
        Uri current=package.DownloadUri;
        for(int redirects=0;;redirects++)
        {
            using var request=new HttpRequestMessage(HttpMethod.Get,current);
            request.Headers.UserAgent.ParseAdd("Godview/"+package.Version);
            request.Headers.Accept.ParseAdd("application/octet-stream");
            var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            if(response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Redirect or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                using(response)
                {
                    if(redirects>=MaxPackageRedirects||response.Headers.Location is not Uri location)
                        throw new InvalidDataException("The update package redirect is missing or exceeds the limit.");
                    Uri next=location.IsAbsoluteUri?location:new Uri(current,location);
                    if(next.Scheme!=Uri.UriSchemeHttps||next.Port!=443||!string.Equals(next.IdnHost,"release-assets.githubusercontent.com",StringComparison.OrdinalIgnoreCase)||
                        !string.IsNullOrEmpty(next.UserInfo))
                        throw new InvalidDataException("The update package redirected outside the approved GitHub asset host.");
                    current=next;
                }
                continue;
            }
            if(response.StatusCode!=HttpStatusCode.OK)
            {
                int status=(int)response.StatusCode;
                response.Dispose();
                throw new HttpRequestException("The update package download failed (HTTP "+status+").");
            }
            return response;
        }
    }

    static async Task<bool> ExistingPackageMatchesAsync(string path,Package package,CancellationToken token)
    {
        try
        {
            var attributes=File.GetAttributes(path);
            if((attributes&FileAttributes.ReparsePoint)!=0||(attributes&FileAttributes.Directory)!=0)return false;
            await using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,81920,FileOptions.Asynchronous|FileOptions.SequentialScan);
            if(stream.Length!=package.Size)return false;
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer=new byte[81920];
            long total=0;
            while(true)
            {
                int count=await stream.ReadAsync(buffer.AsMemory(0,buffer.Length),token).ConfigureAwait(false);
                if(count==0)break;
                total+=count;
                hash.AppendData(buffer,0,count);
            }
            return total==package.Size&&CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(),Convert.FromHexString(package.Sha256));
        }
        catch(FileNotFoundException){return false;}
        catch(DirectoryNotFoundException){return false;}
    }

    static void RejectUnsafeStagePath(string root)
    {
        string install=Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
        string stage=Path.TrimEndingDirectorySeparator(root);
        StringComparison comparison=OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
        if(string.Equals(stage,install,comparison)||stage.StartsWith(install+Path.DirectorySeparatorChar,comparison))
            throw new InvalidDataException("The update staging directory cannot be inside the running application directory.");
        for(DirectoryInfo? current=new DirectoryInfo(stage);current!=null;current=current.Parent)
            if(current.Exists&&(current.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("The update staging path contains a reparse point.");
    }

    static bool ValidPackage(Package package)
    {
        if(package is null||!TryVersion(package.Version,out _)||
            package.FileName is not ("Godview-windows-x64.msix" or "Godview-windows-x64.zip" or "Godview-windows-x64.exe")||
            package.Size<=0||package.Size>MaxPackageBytes||string.IsNullOrEmpty(package.Sha256)||!Regex.IsMatch(package.Sha256,@"\A[0-9a-f]{64}\z",RegexOptions.CultureInvariant))return false;
        string expected=DownloadRoot+package.Version+"/"+package.FileName;
        return package.DownloadUri.IsAbsoluteUri&&package.DownloadUri.AbsoluteUri==expected;
    }
}
