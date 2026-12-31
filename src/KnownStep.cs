using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// What a job is made of when its controls are known beforehand: from the person's own words,
// from a skill, or later from a job that was shown once. There is no place in it for a screen
// position, a picture or a permission. What needs a question today still needs it.
internal enum KnownDo{Press,Double,Right,Set,Fill,Key,Wait,Yours}

// See: any of these is on the screen afterwards. Gone: none of these is left. Title: any of these
// words is in the window's title. Unsure: nothing can show it, so the result is never called checked.
internal sealed record KnownCheck(string[]? See=null,string[]? Gone=null,string[]? Title=null,bool Unsure=false);

// Name: exact names from Windows, any of them. Role: Windows' kind, such as "TabItem".
// In: the name of the group, menu or dialog around it, needed only when two look alike.
// Text: the words for Fill, or what the person has to do for Yours. "{thing}" is filled in from the request.
// Match: "starts" when the name is only the beginning, such as "{person}" for "Anna, last message ...".
// Then: what shows that the step worked. Unless: skipped when this is on the screen already.
// Maybe: skipped when the control does not come. Not: a longer name that was said, so the control is not the one that was meant when that is there too.
internal sealed record KnownStep(KnownDo Do,string[]? Name=null,string Role="",string In="",string Text="",string Key="",
    bool? On=null,KnownCheck? Then=null,int Wait=5000,bool Maybe=false,string Match="",KnownCheck? Unless=null,string Not="");

internal static class KnownSteps{
    internal const int Most=40,LongestWait=30_000,ShortestWait=200,MostText=800,MostName=200,MostNames=8;
    static readonly HashSet<string> roles=new(["Button","SplitButton","TabItem","MenuItem","Edit","Document","ComboBox","ListItem","TreeItem","Hyperlink","RadioButton","CheckBox","DataItem","Text","Slider","Spinner","Image","Custom","Group","Pane"],StringComparer.Ordinal);
    static readonly Regex keys=new(@"^(?:Ctrl\+)?(?:Shift\+)?(?:Alt\+)?(?:[A-Z0-9]|F(?:[1-9]|1[0-2])|Home|End|PageUp|PageDown|Up|Down|Left|Right|Tab|Space|Plus|Minus|Comma|Period|Slash|NumPlus|LeftBracket|RightBracket)$|^(?:Esc|Enter|Alt)$",RegexOptions.CultureInvariant);
    // These close, end, erase, print or sign out, open a private window, or belong to Windows itself.
    static readonly Regex refused=new(@"^(?:(?:Ctrl\+)?(?:Shift\+)?Alt\+(?:F4|Tab|Space|Esc)|Ctrl\+(?:Shift\+)?(?:W|Q|F4|P)|Ctrl\+Shift\+(?:N|Delete|Tab)|Ctrl\+(?:Shift\+)?Alt\+.*)$",RegexOptions.CultureInvariant);
    // Without Ctrl or Alt these are typed text, so they may go out only when no text box has the keyboard.
    internal static bool Typed(string key)=>Regex.IsMatch(key,@"^(?:Shift\+)?(?:[A-Z0-9]|Space|Plus|Minus|Comma|Period|Slash|NumPlus|LeftBracket|RightBracket)$",RegexOptions.CultureInvariant);
    internal static bool Allowed(string key)=>keys.IsMatch(key) && !refused.IsMatch(key);
    static readonly Regex slot=new(@"\{([^{}]*)\}",RegexOptions.CultureInvariant);
    static readonly Regex slotName=new(@"^[a-z][a-z0-9_]{0,23}$",RegexOptions.CultureInvariant);

    // One button can be any of these to Windows, and help pages don't say which.
    static readonly string[] buttons=["Button","SplitButton","MenuItem"];
    internal static string[] Kinds(string role)=>buttons.Contains(role)?buttons:[role];
    // The controls that a step can mean, from those with its name. Another kind of button will do too, because
    // the kind in a step is often a guess. So with one of each in different places, it means both, and that is
    // unclear. One inside the other is one button.
    internal static T[] Meant<T>(string role,IReadOnlyList<T> named,Func<T,string> kind,Func<T,System.Drawing.Rectangle>? box=null){
        var exact=named.Where(c=>kind(c)==role).ToArray();
        var all=named.Where(c=>Kinds(role).Contains(kind(c))).ToArray();
        return exact.Length==0 || box!=null && all.Except(exact).Any(o=>!exact.Any(e=>box(e).IntersectsWith(box(o))))?all:exact;
    }

    static readonly JsonSerializerOptions reading=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        Converters={new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase,false)}};
    // Unknown fields are an error, so a misspelt "then" is not a step without a check.
    internal static KnownStep[] Read(string json)=>JsonSerializer.Deserialize<KnownStep[]>(json,reading)??throw new JsonException("No steps.");

    internal static IEnumerable<string> Slots(IEnumerable<KnownStep> steps)=>
        steps.SelectMany(Texts).SelectMany(t=>slot.Matches(t).Select(m=>m.Groups[1].Value)).Distinct();
    static IEnumerable<string> Texts(KnownStep s)=>[..s.Name??[],s.In,s.Text,..Words(s.Then),..Words(s.Unless)];

    static string[] Words(KnownCheck? c)=>c==null?[]:[..c.See??[],..c.Gone??[],..c.Title??[]];
    static int Parts(KnownCheck? c)=>c==null?0:(c.See?.Length>0?1:0)+(c.Gone?.Length>0?1:0)+(c.Title?.Length>0?1:0)+(c.Unsure?1:0);

    // Everything that is wrong, in words for the one who wrote it. Empty means that it can run.
    // It does not say that a step is harmless. That is asked at every step, when it runs.
    internal static List<string> Problems(IReadOnlyList<KnownStep> steps,bool filled=false){
        var found=new List<string>();
        if(steps.Count is 0 or >Most)found.Add($"A job has 1 to {Most} steps.");
        for(int i=0;i<steps.Count;i++){
            var s=steps[i];
            void Bad(string what)=>found.Add($"Step {i+1}: {what}");
            var names=s.Name??[];
            bool finds=s.Do is KnownDo.Press or KnownDo.Double or KnownDo.Right or KnownDo.Set or KnownDo.Fill;
            if(!Enum.IsDefined(s.Do))Bad("unknown kind of step.");
            if(finds && names.Length==0)Bad("it needs the name of a control.");
            if(!finds && (names.Length>0 || s.Role.Length>0 || s.In.Length>0))Bad("only a step that uses a control has a name, role or group.");
            if(finds && s.Role.Length==0)Bad("it needs the role of the control.");
            if(s.Role.Length>0 && !roles.Contains(s.Role))Bad($"“{s.Role}” is not a role that can be used.");
            if(names.Length>MostNames || Texts(s).Any(t=>t.Length>(t==s.Text?MostText:MostName)))Bad("too many or too long names.");
            if(names.Concat(Words(s.Then)).Concat(Words(s.Unless)).Any(n=>slot.Replace(n,"x").All(c=>!char.IsLetterOrDigit(c))))Bad("a name needs a letter or a digit.");
            if(Texts(s).Any(t=>slot.Replace(t,"").AsSpan().ContainsAny('{','}') || slot.Matches(t).Any(m=>!slotName.IsMatch(m.Groups[1].Value))))Bad("a slot looks like {thing}.");
            if(Texts(s).Any(t=>t.Any(char.IsControl)))Bad("no line breaks or control characters.");
            if((s.Do is KnownDo.Fill or KnownDo.Yours)!=(s.Text.Length>0))Bad("“text” belongs to fill and yours, and they need it.");
            if((s.Do==KnownDo.Set)!=(s.On!=null))Bad("“on” belongs to set, and it needs it.");
            if((s.Do==KnownDo.Key)!=(s.Key.Length>0))Bad("“key” belongs to key, and it needs it.");
            if(s.Key.Length>0 && !Allowed(s.Key))Bad($"the key “{s.Key}” is not allowed.");
            if(s.Wait is <ShortestWait or >LongestWait)Bad($"“wait” is {ShortestWait} to {LongestWait} ms.");
            int checks=Parts(s.Then);
            if(s.Then!=null && checks!=1)Bad("“then” has one of “see”, “gone”, “title” and “unsure”.");
            if(s.Then?.Unsure==true && (s.Do==KnownDo.Wait || i<steps.Count-1))Bad("only the last step can be “unsure”, because the next one would build on it.");
            if(s.Do==KnownDo.Wait && checks!=1)Bad("a wait needs “then”.");
            if(s.Match is not ("" or "starts") || s.Match!="" && (s.Do!=KnownDo.Press || !filled && !names.All(n=>slot.IsMatch(n) || s.Role is "Button" or "Edit" && n.Length>=5)))Bad("“match” can only be “starts”, for a press with a slot in its name, or a button or field whose name ends with the folder it is about.");
            if(s.Unless!=null && (Parts(s.Unless)!=1 || !(s.Unless.See?.Length>0) || s.Do is KnownDo.Wait or KnownDo.Yours))Bad("“unless” needs “see”, and can't skip a wait or a step of the person.");
            if(s.Unless!=null && names.Any(FastScope.Answer))Bad("“unless” can't skip a question.");
            if(s.Do is KnownDo.Set or KnownDo.Fill && s.Then!=null)Bad("set and fill are read back, so they have no “then”.");
            // The next step's own control can be the proof. Something has to be.
            if(s.Do is KnownDo.Press or KnownDo.Double or KnownDo.Right or KnownDo.Key && checks==0 &&
                !(i+1<steps.Count && steps[i+1] is {Maybe:false,Do:KnownDo.Press or KnownDo.Double or KnownDo.Right or KnownDo.Set or KnownDo.Fill}))Bad("nothing shows that it worked. Add “then”.");
            if(checks==1 && (s.Then!.See??[]).Any(n=>names.Contains(n,StringComparer.OrdinalIgnoreCase)))Bad("the check is its own name, which was there before.");
            if(s.Maybe && s.Do!=KnownDo.Press)Bad("only a press can be “maybe”.");
            if(s.Maybe && names.Any(FastScope.Answer))Bad("a “maybe” step can't give permission or an answer.");
            if(s.Maybe && i==steps.Count-1)Bad("the last step can't be “maybe”.");
        }
        return found;
    }

    // Values come from the person's request. One that could change the meaning of a step gives null.
    internal static KnownStep[]? Fill(IReadOnlyList<KnownStep> steps,IReadOnlyDictionary<string,string> values){
        if(Slots(steps).Any(n=>!values.TryGetValue(n,out var v) || string.IsNullOrWhiteSpace(v) || v.Length>MostName || v.Any(c=>char.IsControl(c) || c is '{' or '}')))return null;
        string Put(string t)=>slot.Replace(t,m=>values[m.Groups[1].Value]);
        string[]? All(string[]? t)=>t?.Select(Put).ToArray();
        KnownCheck? Check(KnownCheck? c)=>c==null?null:c with{See=All(c.See),Gone=All(c.Gone),Title=All(c.Title)};
        var ready=steps.Select(s=>s with{Name=All(s.Name),In=Put(s.In),Text=Put(s.Text),Then=Check(s.Then),Unless=Check(s.Unless)}).ToArray();
        return Problems(ready,true).Count==0?ready:null;
    }
}
