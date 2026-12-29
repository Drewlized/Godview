using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DrewOrbit;

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);passed++;Console.WriteLine("PASS "+name);}
string Release(string tag="v0.36.0",bool draft=false,bool prerelease=false,bool package=true,string? url=null,string? digest=null)
{
    object[] assets=package?[new {name="Godview-windows-x64.zip",state="uploaded",size=100L,
        browser_download_url=url??"https://github.com/Drewlized/Godview/releases/download/"+tag+"/Godview-windows-x64.zip",
        digest=digest??"sha256:"+new string('a',64)}]:[];
    return JsonSerializer.Serialize(new {tag_name=tag,draft,prerelease,assets,html_url="https://invalid.example/installer"});
}
async Task<AppUpdates.Result> Query(string body,string installed="0.35.0",HttpStatusCode status=HttpStatusCode.OK)
{
    using var client=new HttpClient(new Reply(status,body));
    return await AppUpdates.CheckAsync(client,installed,default);
}
Check((await Query(Release())).Status==AppUpdates.State.Available,"newer stable release with package");
Check((await Query(Release(),installed:"0.36.0-preview.1")).Status==AppUpdates.State.Available,"equal numeric preview can advance to stable");
Check((await Query(Release(),installed:"0.36.0")).Status==AppUpdates.State.Current,"equal stable not reinstalled");
Check((await Query(Release(),installed:"0.37.0-preview.1")).Status==AppUpdates.State.Current,"no downgrade");
Check((await Query(Release(tag:"v0.36.0-rc.1"))).Status==AppUpdates.State.InvalidMetadata,"prerelease tag rejected on stable feed");
Check((await Query(Release(tag:"../../malicious"))).Status==AppUpdates.State.InvalidMetadata,"path-shaped version rejected");
Check((await Query(Release(tag:"v00.36.0"))).Status==AppUpdates.State.InvalidMetadata,"noncanonical version rejected");
Check((await Query(Release(tag:"v0.36.0\n"))).Status==AppUpdates.State.InvalidMetadata,"trailing newline is not a version");
Check((await Query(Release().Replace("\"size\":100","\"size\":\"100\""))).Status==AppUpdates.State.NoPackage,"non-numeric asset size rejected");
Check((await Query(Release(digest:"sha256:"+new string('a',64)+"\n"))).Status==AppUpdates.State.NoPackage,"digest with trailing newline rejected");
Check((await Query(Release(draft:true))).Status==AppUpdates.State.InvalidMetadata,"draft rejected");
Check((await Query(Release(prerelease:true))).Status==AppUpdates.State.InvalidMetadata,"prerelease flag rejected");
Check((await Query(Release(package:false))).Status==AppUpdates.State.NoPackage,"new release without Windows package is not installable");
Check((await Query(Release(url:"https://invalid.example/installer"))).Status==AppUpdates.State.NoPackage,"foreign package URL rejected");
Check((await Query(Release(digest:"sha256:bad"))).Status==AppUpdates.State.NoPackage,"invalid package digest rejected");
Check((await Query(Release())).ReleasePage!.AbsoluteUri=="https://github.com/Drewlized/Godview/releases/tag/v0.36.0","page constructed from trusted repository and tag");
Check((await Query("",status:HttpStatusCode.NotFound)).Status==AppUpdates.State.NoRelease,"no published release is explicit");
Check((await Query("",status:HttpStatusCode.TooManyRequests)).Status==AppUpdates.State.Unavailable,"rate limit is not no-update");
Check((await Query("",status:HttpStatusCode.Redirect)).Status==AppUpdates.State.Unavailable,"unexpected redirect is not trusted");
Check((await Query("{")).Status==AppUpdates.State.InvalidMetadata,"invalid JSON");
Check((await Query("[]")).Status==AppUpdates.State.InvalidMetadata,"invalid JSON shape");
Check((await Query(new string('x',300000))).Status==AppUpdates.State.InvalidMetadata,"bounded metadata");
Check((await Query(Release(),installed:"unknown")).Status==AppUpdates.State.InvalidMetadata,"invalid local build version");
var discovery=await Query(Release());
var discovered=discovery.Asset??throw new Exception("Newer package metadata was not retained.");
byte[] packageBytes=Encoding.UTF8.GetBytes("Godview test update package");
var package=discovered with {Size=packageBytes.Length,Sha256=Convert.ToHexString(SHA256.HashData(packageBytes)).ToLowerInvariant()};
string stage=Path.Combine(Path.GetTempPath(),"godview-update-test-"+Guid.NewGuid().ToString("N"));
try
{
    using(var handler=new PackageReply(HttpStatusCode.OK,packageBytes,package.DownloadUri))
    using(var client=new HttpClient(handler))
    {
        string staged=await AppUpdates.DownloadVerifiedAsync(client,package,stage,default);
        Check(File.ReadAllBytes(staged).SequenceEqual(packageBytes),"verified package bytes atomically staged");
        Check(!Directory.GetFiles(stage,"*.partial").Any(),"verified staging leaves no partial file");
    }
    using(var handler=new PackageReply(HttpStatusCode.NotFound,[],package.DownloadUri))
    using(var client=new HttpClient(handler))
    {
        string staged=await AppUpdates.DownloadVerifiedAsync(client,package,stage,default);
        Check(File.ReadAllBytes(staged).SequenceEqual(packageBytes)&&handler.Calls==0,"matching staged package reused without network");
    }
    using(var client=new HttpClient(new PackageReply(HttpStatusCode.OK,packageBytes,package.DownloadUri)))
    {
        var badDigest=package with {Sha256=new string('0',64)};
        try{await AppUpdates.DownloadVerifiedAsync(client,badDigest,Path.Combine(stage,"bad-digest"),default);Check(false,"package digest mismatch refused");}
        catch(InvalidDataException){Check(true,"package digest mismatch refused");}
    }
    Check(File.ReadAllBytes(Path.Combine(stage,package.Version+"-"+package.Sha256[..12]+"-"+package.FileName)).SequenceEqual(packageBytes),"digest failure preserves prior verified package");
    using(var client=new HttpClient(new PackageReply(HttpStatusCode.OK,packageBytes[..^1],package.DownloadUri)))
    {
        try{await AppUpdates.DownloadVerifiedAsync(client,package,Path.Combine(stage,"truncated"),default);Check(false,"truncated package refused");}
        catch(InvalidDataException){Check(true,"truncated package refused");}
    }
    using(var client=new HttpClient(new PackageReply(HttpStatusCode.NotFound,[],package.DownloadUri)))
    {
        try{await AppUpdates.DownloadVerifiedAsync(client,package,Path.Combine(stage,"missing"),default);Check(false,"missing package refused");}
        catch(HttpRequestException){Check(true,"missing package refused");}
    }
    using(var client=new HttpClient(new InterruptedPackageReply(package.DownloadUri,packageBytes[..4])))
    {
        try{await AppUpdates.DownloadVerifiedAsync(client,package,Path.Combine(stage,"interrupted"),default);Check(false,"interrupted package stream refused");}
        catch(IOException){Check(true,"interrupted package stream refused");}
    }
    try
    {
        var foreign=package with {DownloadUri=new Uri("https://invalid.example/update.zip")};
        using var client=new HttpClient(new PackageReply(HttpStatusCode.OK,packageBytes,foreign.DownloadUri));
        await AppUpdates.DownloadVerifiedAsync(client,foreign,Path.Combine(stage,"foreign"),default);
        Check(false,"foreign package URL refused before request");
    }
    catch(InvalidDataException){Check(true,"foreign package URL refused before request");}
    using(var client=new HttpClient(new RedirectPackageReply(package.DownloadUri,new Uri("https://release-assets.githubusercontent.com/signed?token=private"),packageBytes)))
    {
        string redirected=await AppUpdates.DownloadVerifiedAsync(client,package,Path.Combine(stage,"redirect-ok"),default);
        Check(File.ReadAllBytes(redirected).SequenceEqual(packageBytes),"approved GitHub asset redirect staged and verified");
    }
    using(var handler=new RedirectPackageReply(package.DownloadUri,new Uri("https://invalid.example/update.zip"),packageBytes))
    using(var client=new HttpClient(handler))
    {
        try{await AppUpdates.DownloadVerifiedAsync(client,package,Path.Combine(stage,"redirect-bad"),default);Check(false,"foreign redirect refused");}
        catch(InvalidDataException){Check(handler.Calls==1,"foreign redirect refused before second request");}
    }
    using(var client=new HttpClient(new PackageReply(HttpStatusCode.PartialContent,packageBytes,package.DownloadUri)))
    {
        try{await AppUpdates.DownloadVerifiedAsync(client,package,Path.Combine(stage,"partial-status"),default);Check(false,"HTTP 206 refused for full package");}
        catch(HttpRequestException){Check(true,"HTTP 206 refused for full package");}
    }
    using(var handler=new PackageReply(HttpStatusCode.OK,packageBytes,package.DownloadUri))
    using(var client=new HttpClient(handler))
    {
        try{await AppUpdates.DownloadVerifiedAsync(client,package,"relative-update-stage",default);Check(false,"relative staging path refused");}
        catch(InvalidDataException){Check(handler.Calls==0,"relative staging path refused before network");}
    }
    using(var handler=new PackageReply(HttpStatusCode.OK,packageBytes,package.DownloadUri))
    using(var client=new HttpClient(handler))
    {
        string unsafeStage=Path.Combine(AppContext.BaseDirectory,"update-stage-must-not-be-created-"+Guid.NewGuid().ToString("N"));
        try{await AppUpdates.DownloadVerifiedAsync(client,package,unsafeStage,default);Check(false,"application tree cannot be used as update staging");}
        catch(InvalidDataException){Check(handler.Calls==0&&!Directory.Exists(unsafeStage),"application tree cannot be used as update staging");}
    }
    var conflictPackage=package with {Version="v0.36.1",DownloadUri=new Uri("https://github.com/Drewlized/Godview/releases/download/v0.36.1/Godview-windows-x64.zip")};
    using(var client=new HttpClient(new PackageReply(HttpStatusCode.OK,packageBytes,conflictPackage.DownloadUri)))
    {
        string conflict=Path.Combine(stage,"conflict");
        string conflictPath=Path.Combine(conflict,conflictPackage.Version+"-"+conflictPackage.Sha256[..12]+"-"+conflictPackage.FileName);
        Directory.CreateDirectory(conflict);
        File.WriteAllText(conflictPath,"pre-existing unverified bytes");
        try{await AppUpdates.DownloadVerifiedAsync(client,conflictPackage,conflict,default);Check(false,"conflicting staged file is not overwritten");}
        catch(IOException){Check(File.ReadAllText(conflictPath)=="pre-existing unverified bytes","conflicting staged file is not overwritten");}
    }
    Check(!Directory.GetFiles(stage,"*.partial",SearchOption.AllDirectories).Any(),"failed downloads leave no partial package");
}
finally{Directory.Delete(stage,recursive:true);}
using(var cts=new CancellationTokenSource())
using(var client=new HttpClient(new Reply(HttpStatusCode.OK,Release())))
{
    cts.Cancel();
    try{await AppUpdates.CheckAsync(client,"0.35.0",cts.Token);Check(false,"cancellation");}
    catch(OperationCanceledException){Check(true,"caller cancellation preserved");}
}
Console.WriteLine($"SUMMARY {passed}/{passed} update discovery checks passed");
sealed class Reply(HttpStatusCode status,string body):HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(request.RequestUri!=AppUpdates.Feed||request.Method!=HttpMethod.Get||!request.Headers.UserAgent.Any())
            throw new Exception("Unexpected update request");
        return Task.FromResult(new HttpResponseMessage(status){Content=new StringContent(body)});
    }
}
sealed class PackageReply(HttpStatusCode status,byte[] body,Uri expected):HttpMessageHandler
{
    internal int Calls;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Calls++;
        if(request.RequestUri!=expected||request.Method!=HttpMethod.Get||!request.Headers.UserAgent.Any())
            throw new Exception("Unexpected package request");
        return Task.FromResult(new HttpResponseMessage(status){Content=new ByteArrayContent(body)});
    }
}
sealed class RedirectPackageReply(Uri expected,Uri location,byte[] body):HttpMessageHandler
{
    internal int Calls;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Calls++;
        if(request.Method!=HttpMethod.Get||!request.Headers.UserAgent.Any())throw new Exception("Unexpected redirected package request");
        if(Calls==1&&request.RequestUri==expected)
        {
            var response=new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location=location;
            return Task.FromResult(response);
        }
        if(Calls==2&&request.RequestUri==location)
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(body)});
        throw new Exception("An unapproved redirect target received a request");
    }
}
sealed class InterruptedPackageReply(Uri expected,byte[] prefix):HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(request.RequestUri!=expected||request.Method!=HttpMethod.Get||!request.Headers.UserAgent.Any())
            throw new Exception("Unexpected interrupted package request");
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(new InterruptedStream(prefix))});
    }
}
sealed class InterruptedStream(byte[] prefix):Stream
{
    bool sent;
    public override bool CanRead=>true;
    public override bool CanSeek=>false;
    public override bool CanWrite=>false;
    public override long Length=>throw new NotSupportedException();
    public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
    public override void Flush()=>throw new NotSupportedException();
    public override int Read(byte[] buffer,int offset,int count)
    {
        if(sent)throw new IOException("synthetic interrupted HTTP stream");
        sent=true;prefix.CopyTo(buffer,offset);return prefix.Length;
    }
    public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancellationToken=default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if(sent)throw new IOException("synthetic interrupted HTTP stream");
        sent=true;prefix.AsMemory().CopyTo(buffer);return ValueTask.FromResult(prefix.Length);
    }
    public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
    public override void SetLength(long value)=>throw new NotSupportedException();
    public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
}
