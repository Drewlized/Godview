using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

internal sealed record ExpectedResponseContract(string Id,string Prompt,string Expected,string Kind);
internal sealed record StreamMeasurement(string Status,double? FirstContentMs,int Chunks,int OutputCharacters,string Content,string? FinishReason);

internal static class BenchmarkResponses
{
    static readonly ExpectedResponseContract[] TextContracts=
    [
        new("math-42","Solve 41 + 1. Reply with exactly the two digits for the result.","42","text"),
        new("ready-token","Reply with exactly the word READY.","READY","text"),
        new("checksum-safety","Reply with exactly this sentence: Verify a file by comparing its locally computed SHA-256 digest with a trusted reference digest.","Verify a file by comparing its locally computed SHA-256 digest with a trusted reference digest.","text")
    ];

    internal static ExpectedResponseContract ForText(int request,string promptMode)=>TextContracts[promptMode=="repeat"?0:(request-1)%TextContracts.Length];
    internal static ExpectedResponseContract ForImage(int request,IReadOnlyList<string> expectedLabels)=>new($"visual-fixture-{(request-1)%expectedLabels.Count+1}","Identify the main visible object in the image. Reply with a short noun phrase.",expectedLabels[(request-1)%expectedLabels.Count],"visual-fixture");

    internal static StreamMeasurement Parse(IEnumerable<string> lines,string expected,Func<double> elapsedMs)
    {
        var text=new StringBuilder();double? first=null;int chunks=0;bool done=false,malformed=false,unexpected=false;string? finish=null;
        foreach(string line in lines)
        {
            if(line.Length==0||line[0]==':'||!line.StartsWith("data:",StringComparison.Ordinal))continue;
            string data=line[5..].TrimStart();if(data=="[DONE]"){done=true;break;}
            JsonDocument document;try{document=JsonDocument.Parse(data);}catch(JsonException){malformed=true;break;}
            using(document)
            {
                JsonElement root=document.RootElement;
                if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("choices",out var choices)||choices.ValueKind!=JsonValueKind.Array||choices.GetArrayLength()==0||choices[0].ValueKind!=JsonValueKind.Object){malformed=true;break;}
                var choice=choices[0];if(choice.TryGetProperty("finish_reason",out var finishElement)&&finishElement.ValueKind==JsonValueKind.String)finish=finishElement.GetString();
                if(!choice.TryGetProperty("delta",out var delta)||delta.ValueKind!=JsonValueKind.Object){malformed=true;break;}
                if(delta.TryGetProperty("content",out var content))
                {
                    if(content.ValueKind!=JsonValueKind.String){unexpected=true;break;}
                    string piece=content.GetString()??"";if(piece.Length>0){if(first is null&&piece.Any(ch=>!char.IsWhiteSpace(ch)))first=elapsedMs();chunks++;text.Append(piece);}
                }
                else if(delta.TryGetProperty("tool_calls",out _)||delta.TryGetProperty("refusal",out _)){unexpected=true;break;}
            }
        }
        string output=text.ToString();string status=malformed?"MalformedResponse":unexpected?"UnexpectedOutputFormat":!done?"Incomplete":finish=="length"?"Truncated":string.IsNullOrWhiteSpace(output)?"NoUsableContent":Normalize(output)==Normalize(expected)?"Correct":"IncorrectResponse";
        return new(status,first,chunks,output.Length,output,finish);
    }

    internal static string Normalize(string value)=>Regex.Replace(value.Normalize(NormalizationForm.FormC).Trim(),@"\s+"," ");
}
