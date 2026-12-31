using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;
public static class PublicLibrary{
    public sealed record Query(string Topic,bool Github,bool Explicit,bool Refresh);
    public sealed record Entry(string Name,string Text,string Link,DateTime Retrieved);
    static readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(6),MaxResponseContentBufferSize=1024*1024};
    static PublicLibrary(){client.DefaultRequestHeaders.UserAgent.ParseAdd("Godview/1.0 (personal desktop reference lookup)");}
    static string Folder=>AppPaths.Data("References");
    public static Query? Parse(string q){
        q=q.Trim().TrimEnd('?','!','.');
        var m=Regex.Match(q,@"(?i)^(?:(?:please|can you|could you|would you|orbit) )*(?<verb>look up|research|check wikipedia for|search github for|find on github|tell me about|what is|what are|who was|who is|explain|define|what's|refresh research on) (?:the )?(?<topic>.{2,110}?)(?: (?<site>on github|online|on wikipedia))?$");
        if(!m.Success)return null;
        string topic=m.Groups["topic"].Value.Trim(),verb=m.Groups["verb"].Value.ToLowerInvariant();
        bool explicitQuery=m.Groups["site"].Success || Regex.IsMatch(verb,"look up|research|github|wikipedia");
        if(Regex.IsMatch(topic,@"(?i)[^\p{L}\p{N} .+#&'/-]|\b(?:i|my|your|you|me|he|she|his|her|our|their|we|this|that|it|here|there|these|those|cursor|password|pin|address|email|account|secret|token|key|credit|debit|bank|medical|diagnosis|ssn|private|clipboard|computer name|customer|client|file path|users|localappdata|screen|currently|time|today|now|weather|latest|price|stock|news|click|delete|send|paste|type|open and|remember|orbit)\b|\d{5,}|\d+\.\d+\.\d+"))return null;
        // "What is an IBAN" may be looked up. With a value behind it, it is somebody's own.
        if(SecretRule.Found(topic) && SecretRule.Valued(topic))return null;
        if(!explicitQuery && (topic.Length>54 || topic.Split(' ').Length>6 || Regex.IsMatch(topic,@"(?i)\b(?:windows settings|hear|playing|selected|doing|visible|display|window|looking|button|wrong|difference|meaning of)\b")))return null;
        return new(topic,verb.Contains("github") || m.Groups["site"].Value.EndsWith("github",StringComparison.OrdinalIgnoreCase),explicitQuery,verb.StartsWith("refresh"));
    }
    static string FileName(Query q)=>Path.Combine(Folder,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(q.Github+q.Topic.ToLowerInvariant())))+".ref");
    static bool Safe(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https" && u.Host is "en.wikipedia.org" or "github.com";
    public static Entry? Cached(Query q){
        try{var entry=JsonSerializer.Deserialize<Entry>(ProtectedData.Unprotect(File.ReadAllBytes(FileName(q)),null,DataProtectionScope.CurrentUser));
            return entry!=null && Safe(entry.Link)?entry:null;}catch{return null;}
    }
    public static void Forget(){
        if(!Directory.Exists(Folder))return;
        foreach(var f in Directory.EnumerateFiles(Folder,"*.ref"))if(Regex.IsMatch(Path.GetFileName(f),@"^[A-F0-9]{64}\.ref$"))File.Delete(f);
    }
    // Only the newest are kept, or the folder would grow for as long as Godview is used.
    internal const int Most=300;
    internal static IEnumerable<FileInfo> Old(IEnumerable<FileInfo> files)=>files.OrderByDescending(f=>f.LastWriteTimeUtc).Skip(Most);
    public static async Task<Entry?> Fetch(Query q,bool online,CancellationToken ct){
        var previous=Cached(q);
        if(!online || !q.Refresh && previous!=null && DateTime.UtcNow-previous.Retrieved<TimeSpan.FromDays(7))return previous;
        string term=Uri.EscapeDataString(q.Topic);
        string url=q.Github?"https://api.github.com/search/repositories?per_page=3&q="+term:
            "https://en.wikipedia.org/w/api.php?action=query&generator=search&gsrsearch="+term+"&gsrlimit=3&prop=extracts&exintro=1&explaintext=1&exsentences=4&format=json&formatversion=2";
        try{
            using var data=JsonDocument.Parse(await client.GetByteArrayAsync(url,ct).ConfigureAwait(false));
            var json=data.RootElement;
            Entry? result=null;
            if(q.Github){
                foreach(var repo in json.GetProperty("items").EnumerateArray()){
                    string? description=repo.GetProperty("description").GetString();
                    if(string.IsNullOrWhiteSpace(description))continue;
                    result=new(repo.GetProperty("full_name").GetString()!,description,repo.GetProperty("html_url").GetString()!,DateTime.UtcNow);break;
                }
            }else if(json.TryGetProperty("query",out var query)){
                foreach(var p in query.GetProperty("pages").EnumerateArray().OrderBy(x=>x.GetProperty("index").GetInt32())){
                    string? extract=p.GetProperty("extract").GetString();
                    if(string.IsNullOrWhiteSpace(extract))continue;
                    result=new(p.GetProperty("title").GetString()!,extract,"https://en.wikipedia.org/?curid="+p.GetProperty("pageid").GetInt64(),DateTime.UtcNow);break;
                }
            }
            if(result==null || !Safe(result.Link))return previous;
            result=result with{Text=result.Text[..Math.Min(1800,result.Text.Length)]};
            ct.ThrowIfCancellationRequested();
            // The answer counts, also when there is no room to keep it.
            try{
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(FileName(q),ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(result),null,DataProtectionScope.CurrentUser));
                foreach(var old in Old(new DirectoryInfo(Folder).EnumerateFiles("*.ref")))old.Delete();
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or CryptographicException){}
            return result;
        }catch(Exception)when(!ct.IsCancellationRequested){return previous;}
    }
}
