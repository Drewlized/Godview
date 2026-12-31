using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Supply one visible group in the order shown to the user. X/Y are control
// centers relative to the view (0..1, origin at upper left). No live UIA handles.
internal static class ControlMeaning
{
    internal sealed record Candidate(string Name, string Type, double X, double Y,
        string Nearby = "", string Help = "");
    internal enum Outcome { None, One, Several }
    internal sealed record Result(Candidate[] Matches)
    {
        public Outcome Status => Matches.Length switch { 0 => Outcome.None, 1 => Outcome.One, _ => Outcome.Several };
    }

    static string Words(string text) => Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();

    static string Canonical(string word) => word switch
    {
        "preferences" or "options" => "settings",
        "trash" or "remove" => "delete",
        "lookup" or "find" => "search",
        "favourite" or "favorite" => "bookmark",
        "reload" => "refresh",
        "previous" => "back",
        "hyperlink" => "link",
        _ => word
    };

    static string Role(string type) => Words(type) switch
    {
        "edit" or "textbox" or "text box" => "field",
        "hyperlink" => "link",
        "check box" => "checkbox",
        "tab item" => "tab",
        var role => role
    };

    static string[] Tokens(string words) => Words(words).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    static bool Covers(string[] query, string[] label) =>
        query.All(q => label.Any(l => Canonical(l) == Canonical(q) || (q.Length >= 4 && l.StartsWith(q, StringComparison.Ordinal))));

    static bool Describes(Candidate c, string[] query)
    {
        if (query.Length == 0) return true;
        var name = Tokens(c.Name);
        var help = name.Length == 0 ? Tokens(c.Help) : Array.Empty<string>();
        if (Covers(query, name) || Covers(query, help)) return true;
        // Context can distinguish repeated labels, but never nominates a control alone.
        var context = Tokens(c.Nearby);
        var own = name.Concat(help).ToArray();
        return query.Any(q => own.Contains(q)) && Covers(query, own.Concat(context).ToArray());
    }

    internal static Result Choose(string request, IReadOnlyList<Candidate> visible)
    {
        string q = Words(request);
        if (Regex.IsMatch(q, @"\b(stop|cancel|never|not|don t|dont|instead|except|then|or)\b"))
            return new([]);
        q = Regex.Replace(q, @"^(?:please )?(?:(?:could|would|can|will) you )?(?:please )?(?:(?:click|tap|press|select|choose|activate|pick|open)(?: on)? )?(?:the )?", "");
        q = Regex.Replace(q, @" (?:please|for me)$", "");

        var ordinal = Regex.Match(q, @"^(first|second|third|fourth|fifth|last|\d+(?:st|nd|rd|th))\b");
        int index = ordinal.Value switch
        {
            "" => 0, "first" => 1, "second" => 2, "third" => 3, "fourth" => 4,
            "fifth" => 5, "last" => -1,
            _ => int.TryParse(ordinal.Value[..^2], out int n) && n > 0 ? n : int.MaxValue
        };
        q = q[ordinal.Length..].Trim();

        var location = Regex.Match(q, @"\b(?:(?:at|on|in) (?:the )?)?(?:(?<y>top|upper|bottom|lower)(?: (?<x>left|right))?|(?<x>left|right))(?: hand)?(?: corner| side)?$");
        string x = location.Groups["x"].Value, y = location.Groups["y"].Value;
        if (location.Success) q = q[..location.Index].Trim();
        if (q == "one") q = "";
        var terms = Tokens(q);
        string? type = (terms.LastOrDefault() ?? "") switch
        {
            "button" or "link" or "hyperlink" or "field" or "textbox" or "tab" or "checkbox" => Role(terms[^1]),
            _ => null
        };
        if (type != null) terms = terms[..^1];
        if (terms.Length == 0 && type == null && !location.Success && index == 0) return new([]);

        var matches = visible.Where(c =>
            (type == null || Role(c.Type) == type) &&
            (x == "" || (x == "left" ? c.X is >= 0 and <= .33 : c.X is >= .67 and <= 1)) &&
            (y == "" || (y is "top" or "upper" ? c.Y is >= 0 and <= .33 : c.Y is >= .67 and <= 1)) &&
            Describes(c, terms)).ToArray();
        if (index == 0 || matches.Length == 0) return new(matches);
        if (index == -1) index = matches.Length;
        return index <= matches.Length ? new([matches[index - 1]]) : new([]);
    }
}
