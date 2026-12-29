using System;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace DrewOrbit;
internal static class AppKnowledge{
    static string Key(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+","");
    static readonly Lazy<Dictionary<string,string>> data=new(()=>{
        var d=new Dictionary<string,string>();
        foreach(string row in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"catalog.tsv"))){
            var p=row.Split('\t');if(p.Length!=4)continue;
            var tags=p[3].Split(", ").Where(t=>Regex.IsMatch(t,@"^[A-Za-z0-9 _+-]{2,32}$")).Distinct().Take(8);
            var desc=p[0]+" ("+p[1]+"). Tags: "+string.Join(", ",tags);
            foreach(var name in new[]{p[0],p[1],p[2]}){
                string key=Key(name);if(key.Length<3)continue;
                if(d.TryGetValue(key,out var old) && old!=desc)d[key]="";else d[key]=desc;
            }
        }
        return d;
    });
    internal static string Expand(string s)=>Key(s) switch{
        "internetdownloader" or "internetdownloadmanager" or "idm" or "eyedeem"=>"Internet Download Manager",
        "opensky" or "openskyapp"=>"Opensky",
        "chatgpt" or "chatgptapp"=>"ChatGPT",
        "obs" or "obsstudio"=>"OBS Studio",
        _=>s
    };
    internal static string? Ask(string q){
        var m=Regex.Match(q,@"(?i)^(?:(?:can you |could you )?(?:tell me |explain )?)?(?:what (?:is|does)|what's|tell me about|explain) (?:the |my )?(?:app |program )?(.+?)(?: app| program)?(?: do| for| used for)?[?.!]*$");
        if(!m.Success)return null;
        var app=Expand(m.Groups[1].Value);
        return Key(app) switch{
            "opensky"=>"OpenSky is a voice-controlled desktop assistant that uses AI to interact with apps and the screen.",
            "internetdownloadmanager"=>"Internet Download Manager, also called IDM, handles downloads and can schedule or resume transfers.",
            "obsstudio"=>"OBS Studio records and streams video from sources such as windows, displays and cameras.",
            "benson"=>"Benson is a desktop voice assistant for interacting with your computer.",
            "freefall"=>"Freefall is a voice assistant project with streaming audio processing.",
            _=>data.Value.GetValueOrDefault(Key(app))
        };
    }
    internal static string? Explain(string q){
        var item=Ask(q);
        if(string.IsNullOrEmpty(item))return null;
        if(!item.Contains(". Tags: "))return item;
        var parts=item.Split(". Tags: ");
        return parts[0]+(parts[1].Length>0?" is listed in the Windows package catalog under "+parts[1]+".":" is in the Windows package catalog. It has no descriptive tags here.");
    }
    internal static string SpeechName(string text){
        text=AssistantAddress.Body(text);
        var m=Regex.Match(text,@"(?i)^((?:(?:can|could|would) you |please |so |hey orbit,? )*(?:open|launch|start|bring up|switch to) (?:my |the )?)(.+?)( please| for me)?([?.!]*)$");
        if(!m.Success)return text;
        var name=m.Groups[2].Value;var known=Expand(name);
        return name==known?text:m.Groups[1].Value+known+m.Groups[3].Value+m.Groups[4].Value;
    }
}
