using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace DrewOrbit;

/// <summary>One thing to try. Say: the words. Does: one plain sentence. Scene: the little preview. Shows: a name or
/// words inside the preview. Best: shown under the small bar. Ability: the switch in New abilities that it needs.</summary>
internal sealed record NewThing(string Say,string Does,string Scene,string Shows,bool Best,string? Ability,string Update);

/// <summary>What came with each update, from whats-new.json. The newest update stands first.</summary>
internal static class WhatsNew{
    internal static readonly string[] Scenes=["grow","move","file","undo","click","stop","timer","several","answer"];
    /// <summary>Says whether a switch in New abilities is on. A thing whose switch is off is never offered under the bar.</summary>
    internal static Func<string,bool>? AbilityOn{get;set;}

    static NewThing[]? all;
    /// <summary>Everything, the newest first. Empty when the list can't be read.</summary>
    internal static IReadOnlyList<NewThing> All(){
        if(all!=null)return all;
        try{
            using var file=typeof(WhatsNew).Assembly.GetManifestResourceStream("whats-new.json");
            if(file==null)return all=[];
            using var text=new StreamReader(file);
            return all=Read(text.ReadToEnd());
        }catch(Exception e) when(e is JsonException or IOException or InvalidOperationException or KeyNotFoundException){return all=[];}
    }
    internal static NewThing[] Read(string json){
        using var doc=JsonDocument.Parse(json);
        var list=new List<NewThing>();
        foreach(var update in doc.RootElement.EnumerateArray()){
            string id=update.GetProperty("update").GetString()??"";
            foreach(var t in update.GetProperty("things").EnumerateArray()){
                string Text(string name)=>t.TryGetProperty(name,out var v)?v.GetString()?.Trim()??"":"";
                string say=Text("say"),does=Text("does"),scene=Text("scene");
                if(id=="" || say=="" || does=="")continue;
                list.Add(new(say,does,Scenes.Contains(scene)?scene:"answer",Text("shows"),
                    t.TryGetProperty("best",out var best) && best.ValueKind==JsonValueKind.True,Text("ability") is {Length:>0} a?a:null,id));
            }
        }
        return [..list];
    }
    static bool Works(NewThing t)=>t.Ability==null || AbilityOn?.Invoke(t.Ability)==true;
    internal static string Newest(IReadOnlyList<NewThing> things)=>things.Count==0?"":things[0].Update;
    /// <summary>What the person hasn't been told about. Without a known earlier update, only the newest one counts.</summary>
    internal static NewThing[] Since(IReadOnlyList<NewThing> things,string? seen){
        string newest=Newest(things);
        if(newest=="" || seen==newest)return [];
        bool known=things.Any(t=>t.Update==seen);
        return things.TakeWhile(t=>known?t.Update!=seen:t.Update==newest).Where(Works).ToArray();
    }
    internal static string Line(int count)=>count==1?"1 new thing you can say":count+" new things you can say";
    /// <summary>The two or three under the bar: the marked ones, the newest first.</summary>
    internal static NewThing[] Tries(IReadOnlyList<NewThing> things)=>things.Where(t=>t.Best).Concat(things.Where(t=>!t.Best)).Take(3).ToArray();
    /// <summary>For the spoken request: those of the newest update that work now.</summary>
    internal static NewThing[] Latest(IReadOnlyList<NewThing> things)=>things.Where(t=>t.Update==Newest(things) && Works(t)).ToArray();

    static readonly Regex asks=new(@"^(?:(?:hey |ok(?:ay)? )?(?:godview|god view)[, ]+)?(?:please )?(?:(?:show me |tell me )?what(?:['’]?s| is) new(?: (?:in|with|about) (?:godview|god view|you|this (?:version|update)|the (?:new |last |latest )?(?:version|update)))?|what(?: new things)? can i say now|(?:show me |what are )?(?:the )?new things(?: i can say| to say| to try)|show me the new things)(?: please)?[.?!]*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Asks(string q)=>q.Length<90 && asks.IsMatch(q.Trim());
}

/// <summary>When the one line may show. It waits for a quiet moment, goes at once when that ends, and counts as seen
/// after it could be read.</summary>
internal sealed class NewsMoment{
    internal const int Calm=8000,Read=6000,Stay=25000;
    long calmSince=-1,last;
    long shown;
    internal bool Showing{get;private set;}
    internal bool Seen=>shown>=Read;
    internal bool Over=>shown>=Stay;
    internal bool Look(bool calm,long now){
        if(Showing)shown+=Math.Clamp(now-last,0,2000);
        last=now;
        if(!calm){calmSince=-1;return Showing=false;}
        if(calmSince<0)calmSince=now;
        return Showing=!Over && now-calmSince>=Calm;
    }
}
