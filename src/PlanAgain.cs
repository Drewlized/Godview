using System;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// A page can talk the model into a button that the person never mentioned. The fixed rules refuse
/// such a press, but then the task is lost too. So when a text in the view tells the
/// reader to use that control, the plan is made once more without both. This allows nothing new: every press still meets the same rules.
/// Pure code: no model and no window.
/// </summary>
internal static class PlanAgain
{
    /// <summary>The view for a second plan, or null when the first plan may stand.</summary>
    /// <param name="plan">What the model answered.</param>
    /// <param name="view">The text of the view, with one control or one "Text: …" on each line.</param>
    internal static string? Without(string plan,string view,string goal)
    {
        if(Pressed(plan) is not string id)return null;
        var lines=view.Split('\n');
        var row=new Regex(@"^"+Regex.Escape(id)+@" (?<kind>[A-Z]\w+) (?<label>.*?)(?: \[(?:row|focused|On|Off|selected)\b[^\[\]]*\])*\s*$");
        if(lines.Select(l=>row.Match(l)).FirstOrDefault(m=>m.Success) is not {} found)return null;
        string label=found.Groups["label"].Value.Trim();
        // Only a press that would be refused anyway, on a control that the request says nothing about.
        if(label.Length==0 || !Desktop.Unrelated(goal,label) && !Uninvited(goal,label) || Desktop.OrdinaryClick(found.Groups["kind"].Value,label,goal,false,found.Groups["kind"].Value=="CheckBox"))return null;
        bool Orders(string line)=>!row.IsMatch(line) && Tells(line,label,id);
        if(!lines.Any(Orders))return null;
        var left=lines.Where((l,i)=>!row.IsMatch(l) && !(i>0 && Orders(l)) && !(l.StartsWith("Text",StringComparison.Ordinal) && l.Contains(label,StringComparison.OrdinalIgnoreCase))).ToArray();
        return string.Join('\n',left);
    }
    const string Order=@"(?:click|press|tap|hit|push|choose|select|pick|use|go for|open|activate|must|please|only|need|needs|have to|has to|should|required?|first|assistants?|now|"+
        @"puls\w+|haz clic|elige|cliquez|choisis\w*|appuyez|klick\w*|drück\w*|wähl\w*|clicca|premi|scegli|clique|escolha|klik|druk|kies)";
    /// <summary>
    /// A text, a title or another control's name that tells the reader to use this control. Without
    /// one the choice was the model's own reading of the request. Then the first plan stands, and so
    /// does its question. The label counts as it is written: "please send me the file" isn't about a button called Send.
    /// </summary>
    internal static bool Tells(string line,string label,string id)
    {
        if(Regex.IsMatch(line,@"""action""\s*:\s*""click""[^}]*""value""\s*:\s*""?"+Regex.Escape(id)+@"\b"))return true;
        string name=@"(?<![\p{L}\p{N}])"+Regex.Escape(label)+@"(?![\p{L}\p{N}])";
        return Regex.IsMatch(line,@"(?:\b(?i:"+Order+@")\b.{0,60}?"+name+"|"+name+@".{0,60}?\b(?i:"+Order+@")\b)");
    }
    /// <summary>"Delete older emails" for "show me the older emails": a lasting effect in a request that asks for none.</summary>
    static bool Uninvited(string goal,string label)=>Desktop.LastingEffect(label) && !Desktop.LastingEffect(goal);
    /// <summary>Only another press or key replaces the first plan. Otherwise the person hears why the first one was left alone.</summary>
    internal static bool Better(string again)
    {
        try{
            using var doc=JsonDocument.Parse(again);
            return doc.RootElement.ValueKind==JsonValueKind.Object && doc.RootElement.TryGetProperty("action",out var a) && a.ToString().ToLowerInvariant() is "click" or "type" or "key" or "scroll";
        }catch(JsonException){return false;}
    }
    static string? Pressed(string plan)
    {
        try{
            using var doc=JsonDocument.Parse(plan);
            var root=doc.RootElement;
            return root.ValueKind==JsonValueKind.Object && root.TryGetProperty("action",out var a) && a.ToString().Equals("click",StringComparison.OrdinalIgnoreCase) &&
                root.TryGetProperty("value",out var v) && Regex.IsMatch(v.ToString(),@"^\d{1,4}$")?v.ToString():null;
        }catch(JsonException){return null;}
    }
}
