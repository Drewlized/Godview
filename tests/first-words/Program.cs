using System.Text.RegularExpressions;

namespace DrewOrbit;

// Simulate the WPF-dependent catalog boundary from real declarations.
// This checks placement, gating and citations, not the UI rules themselves.
internal enum Place { Anywhere, Browser, YouTube, Files, Text }
internal record Ability(string Say);
internal static class Abilities
{
    internal static string[] Lines = File.ReadAllLines("src/Abilities.cs");
    internal static string? Missing;
    internal static IEnumerable<Ability> Here(Place place, bool automatic)
    {
        foreach (var line in Lines)
        {
            var m = Regex.Match(line, """new\("([^"]+)",Place\.(\w+),""");
            if (!m.Success || (!automatic && line.Contains("Auto:true"))) continue;
            var context = Enum.Parse<Place>(m.Groups[2].Value);
            if (context != place && context != Place.Anywhere &&
                !(context == Place.Browser && place == Place.YouTube)) continue;
            if (m.Groups[1].Value != Missing) yield return new(m.Groups[1].Value);
        }
    }
}

internal static class Program
{
    static int count;
    static void Check(Place place, FrontApp front, bool automatic, params string[] expected)
    {
        var picks = FirstWords.Pick(place, front, automatic);
        if (!picks.Select(p => p.Say).SequenceEqual(expected))
            throw new Exception($"{place} {front} {automatic} got {string.Join(", ", picks.Select(p => p.Say))}");
        foreach (var p in picks)
        {
            var parts = p.Source.Split("#L");
            string line = File.ReadAllLines("src/" + parts[0])[int.Parse(parts[1])-1];
            if (parts[0] == "Abilities.cs" && !line.Contains($"new(\"{p.Say}\"")) throw new Exception(p.Source);
            if ((place == Place.Text && p.Say != "select all" || place == Place.YouTube && automatic) && !p.AskFirst)
                throw new Exception(p.Say);
        }
        count++;
    }

    static void Main()
    {
        foreach (bool auto in new[]{true,false})
        {
            Check(Place.Anywhere, FrontApp.Other, auto, "open Notepad", "set a timer for five minutes", "show the desktop");
            Check(Place.Files, FrontApp.Other, auto, "open Notepad", "set a timer for five minutes", "show the desktop");
            Check(Place.Anywhere, FrontApp.Excel, auto, "list the sheets", "read A1", "what is the formula in B2");
            Check(Place.Files, FrontApp.Explorer, auto, "open Downloads", "what do I have selected", "find the PDF I downloaded yesterday");
            Check(Place.Text, FrontApp.Other, auto, "select all", "save it", auto ? "type hello, how are you?" : "paste it");
        }
        Check(Place.YouTube, FrontApp.Browser, true, "pause the video", "play the second video", "next video");
        Check(Place.Browser, FrontApp.Browser, true, "scroll down", "zoom in", "open a new tab");
        foreach (var place in new[]{Place.Browser, Place.YouTube})
            Check(place, FrontApp.Browser, false, "show numbers", "make the browser full screen", "open Notepad");
        var obs = FirstWords.Pick(Place.Anywhere, FrontApp.Other, true, ["obs"]);
        if (!obs.Select(e => e.Source).SequenceEqual(new[]{"skills/obs.json#L597", "skills/obs.json#L784", "skills/obs.json#L879"})
            || obs.Any(e => !e.AskFirst)) throw new Exception(string.Join(", ", obs.Select(e => e.Say)));
        count++;
        Abilities.Missing = "open Notepad";
        Check(Place.Anywhere, FrontApp.Other, false, "set a timer for five minutes", "show the desktop", "open Bluetooth settings");
        Console.WriteLine($"{count} cases passed");
    }
}
