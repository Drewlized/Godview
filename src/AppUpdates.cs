using System;
using System.IO;
using System.Net;
using System.Net.Http;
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
    const int MaxMetadataBytes=256*1024;
    static readonly HttpClient Client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=Timeout.InfiniteTimeSpan};
    static readonly Regex StableTag=new(@"^v?(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\z",RegexOptions.CultureInvariant);
    static readonly Regex Sha256=new(@"^sha256:[0-9a-fA-F]{64}\z",RegexOptions.CultureInvariant);
    internal enum State { Current, Available, NoRelease, NoPackage, InvalidMetadata, Unavailable }
    internal sealed record Result(State Status,string Message,Uri? ReleasePage=null);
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
        if(!TryVersion(tag,out var remote))
            return new(State.InvalidMetadata,"The published release has an unsupported version tag.");
        if(remote<current || remote==current&&!preview)
            return new(State.Current,$"Godview is up to date with the published stable release ({remote}).");
        // Only this repository's release page can be opened. Never trust an arbitrary URL in a response.
        var page=new Uri(ReleaseRoot+tag);
        if(!release.TryGetProperty("assets",out var assets)||assets.ValueKind!=JsonValueKind.Array)
            return new(State.InvalidMetadata,"The release package list is missing.");
        int packages=0;
        foreach(var asset in assets.EnumerateArray())
        {
            string? name=Text(asset,"name");
            if(name is not ("Godview-windows-x64.msix" or "Godview-windows-x64.zip" or "Godview-windows-x64.exe"))continue;
            string expected="https://github.com/Drewlized/Godview/releases/download/"+tag+"/"+name;
            if(Text(asset,"state")!="uploaded" || Text(asset,"browser_download_url")!=expected ||
                Text(asset,"digest") is not string digest || !Sha256.IsMatch(digest) ||
                !asset.TryGetProperty("size",out var size)||size.ValueKind!=JsonValueKind.Number||!size.TryGetInt64(out long length)||length<=0)
                continue;
            packages++;
        }
        if(packages==0)
            return new(State.NoPackage,$"Godview {remote} is published, but no Windows x64 package with valid download metadata is available.",page);
        return new(State.Available,$"Godview {remote} is available. Open the official release page to review the Windows package. Nothing has been downloaded or installed.",page);
    }
}
