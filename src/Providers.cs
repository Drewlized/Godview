using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
internal sealed record Remote(string Provider,string Model,bool Vision,bool AllowWindow,string Secret)
{
    // Older connections already have an explicit AllowWindow setting, including false.
    public bool WindowChoicePending {get;init;}
    internal const string OpenAI="OpenAI",Claude="Claude";
    internal bool Premium=>Provider is OpenAI or Claude;
    public const string Router="OpenRouter",Google="Gemini",Auto="openrouter/free",Flash="gemini-3.1-flash-lite";
    static string PathName=>AppPaths.Data("provider.dat");
    public bool Valid=>Premium?Regex.IsMatch(Model,Provider==OpenAI?@"^gpt-[a-zA-Z0-9.\-]{1,80}$":@"^claude-[a-zA-Z0-9.\-]{1,80}$"):Provider==Google?Model==Flash:Provider==Router && (Model==Auto || Regex.IsMatch(Model,@"^[a-zA-Z0-9~._-]+/[a-zA-Z0-9._-]+:free$"));
    public static Remote? Restore()
    {
        try{
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(PathName),null,DataProtectionScope.CurrentUser);
            var r=JsonSerializer.Deserialize<Remote>(bytes);
            if(r is {Valid:true})return r;
        }catch{}
        return null;
    }
    public static void Save(Remote? r)
    {
        if(r==null){File.Delete(PathName);return;}
        if(!r.Valid)throw new InvalidDataException("Select a supported model ID.");
        File.WriteAllBytes(PathName,ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(r),null,DataProtectionScope.CurrentUser));
    }
    public override string ToString()=>Provider+" / "+Model;
    public static IEnumerable<(string Id,bool Vision)> Bundled(){
        yield return (Auto,true);
        using var reader=new StreamReader(typeof(Remote).Assembly.GetManifestResourceStream("free-models.txt")!);
        while(reader.ReadLine() is string s){
            var a=s.Trim().Split('|');
            if(a.Length==2)yield return (a[0],a[1]=="True");
        }
    }
    static HttpClient NewClient()=>new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(18)};
    // Keep a single budget across headers and body. ResponseHeadersRead alone
    // would end HttpClient's 18-second timeout as soon as headers arrived.
    static async Task<JsonDocument> BufferedJson(HttpClient client,string uri,byte[]? payload,int byteLimit,CancellationToken caller){
        caller.ThrowIfCancellationRequested();
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(caller);
        stop.CancelAfter(client.Timeout);
        var token=stop.Token;
        async Task<HttpResponseMessage> SendRequest(){
            using var request=new HttpRequestMessage(payload==null?HttpMethod.Get:HttpMethod.Post,uri);
            if(payload!=null){
                request.Content=new ByteArrayContent(payload);
                request.Content.Headers.ContentType=new("application/json");
            }
            return await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
        }
        using var response=await Brain.WaitForTransport(SendRequest(),token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if(!response.IsSuccessStatusCode)throw new IOException((payload==null?Router:Claude)+" · "+Failure((int)response.StatusCode));
        async Task<JsonDocument> ReadBody(){
            // Enforce the limit even for chunked replies with no Content-Length.
            await response.Content.LoadIntoBufferAsync(byteLimit,token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var bytes=await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return JsonDocument.Parse(bytes);
        }
        return await Brain.WaitForTransport(ReadBody(),token).ConfigureAwait(false);
    }
    public static async Task<List<(string,bool)>> Catalog(CancellationToken ct){
        using var http=NewClient();
        return await ReadCatalog(http,ct).ConfigureAwait(false);
    }
    internal static async Task<List<(string,bool)>> ReadCatalog(HttpClient http,CancellationToken ct){
        using var data=await BufferedJson(http,"https://openrouter.ai/api/v1/models",null,16*1024*1024,ct).ConfigureAwait(false);
        var list=new List<(string,bool)>{(Auto,true)};
        foreach(var m in data.RootElement.GetProperty("data").EnumerateArray()){
            ct.ThrowIfCancellationRequested();
            string id=m.GetProperty("id").ToString();
            if(!id.EndsWith(":free") || !new Remote(Router,id,false,false,"").Valid)continue;
            var p=m.GetProperty("pricing");
            if(p.GetProperty("prompt").ToString()!="0" || p.GetProperty("completion").ToString()!="0")continue;
            list.Add((id,m.GetProperty("architecture").GetProperty("input_modalities").EnumerateArray().Any(x=>x.ToString()=="image")));
        }
        ct.ThrowIfCancellationRequested();
        return list;
    }
    // The caller issues this only after local inspection and explicit consent
    // for this exact frame. Consume on attempt, even on validation failure.
    internal sealed class ImagePermit(string picture){
        string? pending=picture;
        internal string Take()=>Interlocked.Exchange(ref pending,null)
            ??throw new IOException("This image permission has expired.");
    }
    const string Jpeg="data:image/jpeg;base64,";
    public byte[] Payload(List<object> messages,bool plan,ImagePermit? permit=null){
        string? frame=permit?.Take();
        if(!Valid)throw new IOException("Unsupported model ID.");
        if(frame!=null && (!Vision || !AllowWindow || !frame.StartsWith("/9j/",StringComparison.Ordinal) ||
            !System.Buffers.Text.Base64.IsValid(frame)))throw new IOException("This image cannot be sent.");
        // Rebuild from inspected values only. Never forward caller-supplied
        // links, additional fields or a second serialization of a mutable object.
        var safe=new List<object>();
        string system="";
        bool userSeen=false,systemSeen=false;
        bool used=false;
        foreach(var message in messages){
            var item=JsonSerializer.SerializeToElement(message);
            string? role=item.GetProperty("role").GetString();
            if(role is not ("system" or "user" or "assistant"))throw new IOException("Unsupported message role.");
            if(frame!=null){
                if(role=="system" && !systemSeen && !userSeen)systemSeen=true;
                else if(role=="user" && !userSeen)userSeen=true;
                else throw new IOException("Image requests cannot include previous turns.");
            }
            var content=item.GetProperty("content");
            string text;
            bool image=false;
            if(content.ValueKind==JsonValueKind.String)text=content.GetString()!;
            else{
                if(content.ValueKind!=JsonValueKind.Array)throw new IOException("Unsupported message.");
                var parts=new StringBuilder();
                foreach(var part in content.EnumerateArray()){
                    string? kind=part.GetProperty("type").GetString();
                    if(kind=="image_url"){
                        if(frame==null || used || role!="user")throw new IOException("The picture was not authorized.");
                        string? uri=part.GetProperty("image_url").GetProperty("url").GetString();
                        if(uri==null || !uri.StartsWith(Jpeg,StringComparison.Ordinal) ||
                            !uri.AsSpan(Jpeg.Length).SequenceEqual(frame))throw new IOException("The picture changed.");
                        used=image=true;
                        continue;
                    }
                    if(kind!="text" || !part.TryGetProperty("text",out var value) || value.ValueKind!=JsonValueKind.String)
                        throw new IOException("Unsupported message.");
                    parts.Append(value.GetString());
                }
                text=parts.ToString();
            }
            if(CredentialText.Contains(text))throw new IOException("Private text cannot be sent to a provider.");
            if(text.Contains("data:image/",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Only text can be sent to a provider.");
            if(Provider==Claude && role=="system"){system=text;continue;}
            if(image){
                object picture=Provider==Claude
                    ?new{type="image",source=new{type="base64",media_type="image/jpeg",data=frame}}
                    :new{type="image_url",image_url=new{url=Jpeg+frame}};
                safe.Add(new{role,content=new object[]{picture,new{type="text",text}}});
            }else safe.Add(new{role,content=text});
        }
        if(frame!=null && !used)throw new IOException("The approved image was not supplied.");
        if(Provider==Claude)return JsonSerializer.SerializeToUtf8Bytes(new{model=Model,system,messages=safe,max_tokens=plan?600:1200});
        var body=new Dictionary<string,object>{{"messages",safe},{"model",Model},{"stream",true},{"max_tokens",plan?480:1200}};
        if(Provider==OpenAI){body.Remove("max_tokens");body["max_completion_tokens"]=plan?1400:2400;}
        if(Provider==Router)body["provider"]=new {max_price=new {prompt=0,completion=0,request=0,image=0}};
        if(plan)body["response_format"]=new {type="json_object"};
        return JsonSerializer.SerializeToUtf8Bytes(body);
    }
    internal static string Failure(int status)=>status switch{401 or 403=>"Check key and model access.",429=>"Rate limit or quota reached.",404=>"Model unavailable.",400=>"Check model ID, image and JSON support.",_=>"Service unavailable."};
    internal async Task<string> ClaudeReply(HttpClient client,List<object> messages,CancellationToken ct,bool partial=false,ImagePermit? permit=null){
        byte[] body=Payload(messages,!partial,permit);
        using var data=await BufferedJson(client,"v1/messages",body,4*1024*1024,ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        var result=string.Concat(data.RootElement.GetProperty("content").EnumerateArray().Where(b=>b.GetProperty("type").ToString()=="text").Select(b=>b.GetProperty("text").ToString()));
        string? reason=data.RootElement.TryGetProperty("stop_reason",out var stop) && stop.ValueKind==JsonValueKind.String?stop.GetString():null;
        ct.ThrowIfCancellationRequested();
        result=Brain.Settle(result,reason,partial);
        return result.Length>0?result:throw new IOException("Claude returned no text.");
    }
    public async Task<string> Send(List<object> messages,bool plan,Action<string>? report,CancellationToken ct,ImagePermit? permit=null)
    {
        if(!Valid || string.IsNullOrWhiteSpace(Secret) || Secret.Any(char.IsWhiteSpace))throw new IOException("Enter a valid API key in Models.");
        using var http=NewClient();
        http.BaseAddress=new Uri(Provider==OpenAI?"https://api.openai.com/":Provider==Claude?"https://api.anthropic.com/":Provider==Router?"https://openrouter.ai/api/":"https://generativelanguage.googleapis.com/v1beta/openai/");
        if(Provider!=Claude)http.DefaultRequestHeaders.Authorization=new("Bearer",Secret);
        using var wait=CancellationTokenSource.CreateLinkedTokenSource(ct);
        wait.CancelAfter(TimeSpan.FromSeconds(24));
        if(Provider==Claude){
            http.DefaultRequestHeaders.Add("x-api-key",Secret);http.DefaultRequestHeaders.Add("anthropic-version","2023-06-01");
            return await ClaudeReply(http,messages,wait.Token,!plan,permit);
        }
        return await Brain.Complete(http,Payload(messages,plan,permit),report,wait.Token,Provider==Google?"chat/completions":"v1/chat/completions",Provider,partial:!plan);
    }
}
