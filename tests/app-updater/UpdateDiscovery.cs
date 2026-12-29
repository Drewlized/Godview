using System.Net;
using System.Net.Http;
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
