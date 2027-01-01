using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

/// <summary>Display only. Never feed help text back into command handling.</summary>
internal static class FirstWords
{
    internal sealed record Example(string Say, string Source, bool AskFirst = false);

    // Use PlaceOf and DirectFront on the same foreground window. Explorer's
    // process also hosts the taskbar, where there is no folder selection.
    internal static Example[] Pick(Place place, FrontApp front, bool automatic, string[]? enabledSkillApps = null)
    {
        if (place == Place.Files && front != FrontApp.Explorer) place = Place.Anywhere;
        var available = Abilities.Here(place, automatic).Select(a => a.Say).ToHashSet();
        return Ordered(place, front, available, enabledSkillApps ?? []).OfType<Example>().Take(3).ToArray();
    }

    static IEnumerable<Example?> Ordered(Place place, FrontApp front, HashSet<string> available, string[] apps)
    {
        Example? FromCatalog(string say, int line, bool askFirst = false) =>
            available.Contains(say) ? new(say, $"Abilities.cs#L{line}", askFirst) : null;

        if (place == Place.Anywhere && front == FrontApp.Other && apps.FirstOrDefault() == "obs")
        {
            foreach (var (say, id, line) in new[] {
                ("open stats", "obs.stats", 597),
                ("open multiview", "obs.multiview", 784),
                ("open the plugin manager", "obs.plugins", 879)
            })
                if (SkillFinder.Possible(say) &&
                    SkillFinder.Find(say, apps) is { Mode: SkillMode.Do } found &&
                    found.Skill.Id == id && found.Skill.Proven && SkillBook.Ready(found.Skill, found.Mode))
                    yield return new(say, $"skills/obs.json#L{line}", true);
        }
        if (place == Place.Anywhere && front == FrontApp.Excel)
        {
            foreach (var (say, verb, line) in new[] {
                ("list the sheets", SheetVerb.Sheets, 286),
                ("read A1", SheetVerb.Read, 290),
                ("what is the formula in B2", SheetVerb.Formula, 279)
            })
                if (DirectRequest.Read(say, front, DateTime.Now)?.Sheets is [var job] && job.Verb == verb)
                    yield return new(say, $"ExcelRequest.cs#L{line}");
        }
        if (place == Place.Files)
        {
            yield return FromCatalog("open Downloads", 57);
            const string selected = "what do I have selected";
            if (DirectRequest.Read(selected, front, DateTime.Now)?.Files is [{Verb: FileVerb.Count}])
                yield return new(selected, "ExplorerRequest.cs#L210");
            yield return FromCatalog("find the PDF I downloaded yesterday", 58);
        }
        if (place == Place.Text)
        {
            yield return FromCatalog("select all", 51);
            yield return FromCatalog("save it", 53, true);
            yield return FromCatalog("type hello, how are you?", 54, true);
            yield return FromCatalog("paste it", 55, true);
        }
        if (place == Place.YouTube)
        {
            yield return FromCatalog("pause the video", 36, true);
            yield return FromCatalog("play the second video", 35, true);
            yield return FromCatalog("next video", 37, true);
        }
        if (place is Place.Browser or Place.YouTube)
        {
            yield return FromCatalog("scroll down", 39);
            yield return FromCatalog("zoom in", 44);
            yield return FromCatalog("open a new tab", 40);
            yield return FromCatalog("show numbers", 41);
            yield return FromCatalog("make the browser full screen", 49);
        }
        yield return FromCatalog("open Notepad", 63);
        yield return FromCatalog("set a timer for five minutes", 60);
        yield return FromCatalog("show the desktop", 66);
        yield return FromCatalog("open Bluetooth settings", 67);
    }
}
