using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The one switch for choosing an entry that the person named exactly, such as "click View, then click Rulers", without a question
/// where today there is one. Off in ordinary updates. The person agreed to it for one test version only.
/// Deleting, sending, buying, passwords, own words, guesses by the model and anything unclear ask with it too.
/// </summary>
internal static class NamedAtOnce
{
    internal static bool On=false;

    /// <summary>For the walk through menus: the entry was said by its name, and it only changes the view or goes back with one Undo.</summary>
    internal static bool Covers(string label,MenuRequest ask)=>On && !ask.Guessed && !ask.OwnWords &&
        ask.Steps.Any(s=>MenuRequest.Fits(s,label)>=2) &&
        // Viewers of a stream or a recording see every change of the picture.
        (ask.App.Equals("obs64",StringComparison.OrdinalIgnoreCase)?EntryWords.ViewOnly(label):EntryWords.Plain(label) || Desktop.HarmlessMenuName(label));
}
