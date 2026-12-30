using System;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// A page can talk the model into a button that the person never mentioned. The fixed rules refuse
/// such a press, but then the task is lost too. So the plan is made once more without that control
/// and without the text that names it. This allows nothing new: every press still meets the same rules.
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
        var left=lines.Where(l=>!row.IsMatch(l) && !(l.StartsWith("Text",StringComparison.Ordinal) && l.Contains(label,StringComparison.OrdinalIgnoreCase))).ToArray();
        return left.Length<lines.Length?string.Join('\n',left):null;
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
