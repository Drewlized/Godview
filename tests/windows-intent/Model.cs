using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using DrewOrbit;

// Optional: ask a real llama-server the same question the app asks, and record its raw answers.
//   dotnet run -- http://127.0.0.1:8099 [dev|held]
static class Model
{
    // The same grammar as Brain.RouteFormat.
    const string Format="""
{"type":"json_schema","json_schema":{"name":"route","strict":true,"schema":{"oneOf":[
{"type":"object","properties":{"kind":{"enum":["chat","control","see"]},"value":{"const":""}},"required":["kind","value"],"additionalProperties":false},
{"type":"object","properties":{"kind":{"enum":["app","site","search","youtube","system","navigation","art","view","link"]},"value":{"type":"string"}},"required":["kind","value"],"additionalProperties":false}]}}}
""";
    internal static Func<string,string,CancellationToken,Task<string>> At(string server){
        var http=new HttpClient(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromMinutes(3)};
        return async(system,user,token)=>{
            var body=new JsonObject{["model"]="local",["id_slot"]=0,["temperature"]=0,["max_tokens"]=210,["response_format"]=JsonNode.Parse(Format),
                ["messages"]=new JsonArray(new JsonObject{["role"]="system",["content"]=system},new JsonObject{["role"]="user",["content"]=user})};
            var reply=await http.PostAsJsonAsync(server+"/v1/chat/completions",body,token);
            reply.EnsureSuccessStatusCode();
            return (await reply.Content.ReadFromJsonAsync<JsonObject>(token))!["choices"]![0]!["message"]!["content"]!.ToString().Replace("\n"," ");
        };
    }
}
