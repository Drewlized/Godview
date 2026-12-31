using System;
using System.Linq;
using static DrewOrbit.ControlMeaning;

Candidate[] view =
[
    new("Preferences", "Button", .15, .13),
    new("", "Button", .86, .14, Help: "Refresh page"),
    new("Annual report for maritime transport in the Pacific region", "Hyperlink", .4, .42),
    new("Annual report on regional rail transport", "Hyperlink", .4, .53),
    new("Download", "Button", .15, .8, "Marketing"),
    new("Download", "Button", .85, .8, "Finance"),
    new("Search", "Edit", .5, .18),
    new("Search", "Button", .6, .18),
    new("Remove", "Button", .52, .92)
];
int count = 0;
void Check(string request, params int[] expected)
{
    var result = Choose(request, view);
    var actual = result.Matches.Select(c => Array.IndexOf(view, c)).ToArray();
    var outcome = expected.Length switch { 0 => Outcome.None, 1 => Outcome.One, _ => Outcome.Several };
    if (result.Status != outcome || !actual.SequenceEqual(expected))
        throw new Exception($"{request}: expected [{string.Join(",", expected)}], got [{string.Join(",", actual)}]");
    count++;
}

foreach (string prefix in new[] { "", "please click on the ", "could you tap the ", "select " })
{
    Check(prefix + "settings", 0);
    Check(prefix + "prefer", 0);
    Check(prefix + "reload", 1);
    Check(prefix + "refresh page button", 1);
    Check(prefix + "maritime transport", 2);
    Check(prefix + "annual pacific link", 2);
    Check(prefix + "rail report", 3);
    Check(prefix + "annual report", 2, 3);
    Check(prefix + "transport link", 2, 3);
    Check(prefix + "download", 4, 5);
    Check(prefix + "marketing download", 4);
    Check(prefix + "download finance", 5);
    Check(prefix + "search", 6, 7);
    Check(prefix + "find field", 6);
    Check(prefix + "search button", 7);
    Check(prefix + "delete", 8);
    Check(prefix + "second one", 1);
    Check(prefix + "first link", 2);
    Check(prefix + "second download", 5);
    Check(prefix + "one at the top right", 1);
    Check(prefix + "download on the left", 4);
    Check(prefix + "bottom right", 5);
    Check(prefix + "missing");
    Check(prefix + "third link");
    Check(prefix + "marketing");
    Check(prefix + "download tax");
    Check(prefix + "settings tab");
    Check(prefix + "not search");
}
Check("");
Check("the one");
Check("stop");
Check("don't press delete");
Check("click reload then delete");
Check("please press the 4th one", 3);
Check("last button", 8);
Check("the one in the upper left corner", 0);
Check("the one at the bottom", 4, 5, 8);
Check("download at the top");
Check("RELOAD, please!", 1);
Check("trans", 2, 3);
Check("port");
Check("search link");
Check("0th button");
Check("99th one");
view = [
    new("Edit", "Button", .2, .2),
    new("Recipient", "Edit", .2, .4),
    new("Unmute", "Button", .3, .4, Help: "Turn off mute"),
    new("↻", "Button", .6, .4, Help: "Reload")
];
Check("edit", 0);
Check("edit button", 0);
Check("recipient textbox", 1);
Check("mute");
Check("unmute", 2);
Check("refresh", 3);
view = [];
Check("first one");
Check("top right");
Console.WriteLine($"Passed {count} control selection cases.");
