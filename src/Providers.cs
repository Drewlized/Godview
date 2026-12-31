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
internal sealed record Remote(string Provider,string Model,bool Vision,bool AllowWindow,string Secret,bool Talks=true)
{
    internal const string OpenAI="OpenAI",Claude="Claude";
    internal bool Premium=>Provider is OpenAI or Claude;
    public const string Router="OpenRouter",Google="Gemini",Auto="openrouter/free",Flash="gemini-3.1-flash-lite";
    static string PathName(string provider)=>AppPaths.Data("provider-"+provider.ToLowerInvariant()+".dat");
    public bool Valid=>Premium?Regex.IsMatch(Model,Provider==OpenAI?@"^gpt-[a-zA-Z0-9.\-]{1,80}$":@"^claude-[a-zA-Z0-9.\-]{1,80}$"):Provider==Google?Model==Flash:Provider==Router && (Model==Auto || Regex.IsMatch(Model,@"^[a-zA-Z0-9~._-]+/[a-zA-Z0-9._-]+:free$"));
    /// <summary>The key that was saved for this service. Only this Windows user can read it. It is never used without a click.</summary>
    public static Remote? Restore(string provider)
    {
        try{
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(PathName(provider)),null,DataProtectionScope.CurrentUser);
            var r=JsonSerializer.Deserialize<Remote>(bytes);
            if(r is {Valid:true} && r.Provider==provider)return r;
        }catch{}
        return null;
    }
    // Older versions kept one key for all services in provider.dat. Nothing reads it any more.
    public static void Forget(string provider){File.Delete(PathName(provider));File.Delete(AppPaths.Data("provider.dat"));}
    public static void Save(Remote r)
    {
        if(!r.Valid)throw new InvalidDataException("Select a supported model ID.");
        File.WriteAllBytes(PathName(r.Provider),ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(r),null,DataProtectionScope.CurrentUser));
        File.Delete(AppPaths.Data("provider.dat"));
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
    /// <summary>The line to the internet. A test puts its own there, so that it needs neither a key nor money.</summary>
    internal static Func<HttpMessageHandler> Wire=()=>new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false};
    static HttpClient NewClient()=>new(Wire()){Timeout=TimeSpan.FromSeconds(18)};
    public static async Task<List<(string,bool)>> Catalog(CancellationToken ct){
        using var http=NewClient();
        using var data=JsonDocument.Parse(await http.GetByteArrayAsync("https://openrouter.ai/api/v1/models",ct));
        var list=new List<(string,bool)>{(Auto,true)};
        foreach(var m in data.RootElement.GetProperty("data").EnumerateArray()){
            string id=m.GetProperty("id").ToString();
            if(!id.EndsWith(":free") || !new Remote(Router,id,false,false,"").Valid)continue;
            var p=m.GetProperty("pricing");
            if(p.GetProperty("prompt").ToString()!="0" || p.GetProperty("completion").ToString()!="0")continue;
            list.Add((id,m.GetProperty("architecture").GetProperty("input_modalities").EnumerateArray().Any(x=>x.ToString()=="image")));
        }
        return list;
    }
    public byte[] Payload(List<object> messages,bool plan){
        if(!Valid)throw new IOException("Unsupported model ID.");
        var body=new Dictionary<string,object>{{"messages",messages},{"model",Model},{"stream",true},{"max_tokens",plan?480:1200}};
        if(Provider==Claude)return ClaudeBody(messages,plan);
        if(Provider==OpenAI){
            body.Remove("max_tokens");body["max_completion_tokens"]=plan?1400:2400;body["store"]=false;body["stream_options"]=new{include_usage=true};
            if(Effort(Model,plan) is {} effort)body["reasoning_effort"]=effort;
        }
        if(Provider==Router)body["provider"]=new {max_price=new {prompt=0,completion=0,request=0,image=0}};
        if(plan)body["response_format"]=new {type="json_object"};
        return JsonSerializer.SerializeToUtf8Bytes(body);
    }
    /// <summary>How long OpenAI's models think first. Without it they think at length before the first word. The older ones don't know the setting.</summary>
    internal static string? Effort(string model,bool plan)=>model is "gpt-6.1-terra" or "gpt-6-luna"?plan?"low":"none":model.StartsWith("gpt-6",StringComparison.Ordinal)?"low":null;
    /// <summary>Models that are known to read pictures. A name typed by hand gets words only.</summary>
    internal static bool Sees(string model)=>model is "gpt-6.1-terra" or "gpt-6-luna" or "gpt-6.1-sol" or "gpt-4.1-mini" or "gpt-4.1" or "gpt-5-mini" || model.StartsWith("claude-",StringComparison.Ordinal);
    byte[] ClaudeBody(List<object> input,bool plan){
        var messages=new List<object>();string system="";
        foreach(var m in input){
            var node=JsonSerializer.SerializeToElement(m);
            var role=node.GetProperty("role").ToString();var content=node.GetProperty("content");
            if(role=="system"){system=content.ToString();continue;}
            var blocks=new List<object>();
            if(content.ValueKind==JsonValueKind.String)blocks.Add(new{type="text",text=content.ToString()});
            else foreach(var b in content.EnumerateArray()){
                if(b.GetProperty("type").ToString()=="text"){blocks.Add(b);continue;}
                string uri=b.GetProperty("image_url").GetProperty("url").ToString();
                if(!uri.StartsWith("data:image/jpeg;base64,"))throw new IOException("Claude needs a JPEG frame.");
                blocks.Add(new{type="image",source=new{type="base64",media_type="image/jpeg",data=uri.Split(',')[1]}});
            }
            messages.Add(new{role,content=blocks});
        }
        return JsonSerializer.SerializeToUtf8Bytes(new{model=Model,system,messages,max_tokens=plan?600:1200});
    }
    internal static bool KeyReads(string key)=>key.Length>=12 && key.All(c=>c is >='!' and <='~');
    internal static string Failure(int status)=>status switch{401 or 403=>"Check key and model access.",429=>"Rate limit or quota reached.",404=>"Model unavailable.",400=>"Check model ID, image and JSON support.",_=>"Service unavailable."};
    internal async Task<string> ClaudeReply(HttpClient client,byte[] body,CancellationToken ct,bool partial=false){
        using var content=new ByteArrayContent(body);content.Headers.ContentType=new("application/json");
        using var response=await client.PostAsync("v1/messages",content,ct);
        if(!response.IsSuccessStatusCode)throw new IOException(Claude+" · "+Failure((int)response.StatusCode));
        using var data=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        var result=string.Concat(data.RootElement.GetProperty("content").EnumerateArray().Where(b=>b.GetProperty("type").ToString()=="text").Select(b=>b.GetProperty("text").ToString()));
        string? reason=data.RootElement.TryGetProperty("stop_reason",out var stop) && stop.ValueKind==JsonValueKind.String?stop.GetString():null;
        result=Brain.Settle(result,reason,partial);
        return result.Length>0?result:throw new IOException("Claude returned no text.");
    }
    public async Task<string> Send(List<object> messages,bool plan,Action<string>? report,CancellationToken ct)
    {
        if(!Valid || !KeyReads(Secret))throw new IOException("Enter a valid API key in Models.");
        using var http=NewClient();
        http.BaseAddress=new Uri(Provider==OpenAI?"https://api.openai.com/":Provider==Claude?"https://api.anthropic.com/":Provider==Router?"https://openrouter.ai/api/":"https://generativelanguage.googleapis.com/v1beta/openai/");
        if(Provider!=Claude)http.DefaultRequestHeaders.Authorization=new("Bearer",Secret);
        using var wait=CancellationTokenSource.CreateLinkedTokenSource(ct);
        wait.CancelAfter(TimeSpan.FromSeconds(plan?12:24)); // The AI on this PC takes over after that.
        if(Provider==Claude){
            http.DefaultRequestHeaders.Add("x-api-key",Secret);http.DefaultRequestHeaders.Add("anthropic-version","2023-06-01");
            OnlineBudget.Add(this,null);
            return await ClaudeReply(http,Payload(messages,plan),wait.Token,!plan);
        }
        (long,long)? read=null;bool refused=false;
        try{
            return await Brain.Complete(http,Payload(messages,plan),report,wait.Token,Provider==Google?"chat/completions":"v1/chat/completions",Provider,partial:!plan,
                usage:u=>{if(u.TryGetProperty("prompt_tokens",out var a) && a.TryGetInt64(out long sent) && u.TryGetProperty("completion_tokens",out var b) && b.TryGetInt64(out long wrote))read=(sent,wrote);});
        }
        catch(IOException e)when(e.Message.StartsWith(Provider+" · ",StringComparison.Ordinal)){refused=true;throw;} // Turned away, so it costs nothing.
        finally{if(!refused)OnlineBudget.Add(this,read);}
    }
}
