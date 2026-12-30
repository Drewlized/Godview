using System;
using System.Text.RegularExpressions;
using System.Threading;

namespace DrewOrbit;

internal static class CardDurationEvidence
{
    internal const int Missing = -1, Conflict = -2;
    // Preserve malformed and multiple markers as conflicts even on other cards.
    static readonly Regex Marker = new(@"(?<![\d:])(?:[0-9]+\s*:\s*)+[0-9]+(?![\d:])");
    static readonly Regex Valid = new(@"^(?:([0-9]{1,2}):)?([0-9]{1,2}):([0-5][0-9])$");

    // A time mixed with another constraint, or an invalid time, is not a
    // visual-only request. Never let a model guess which duration was meant.
    const string DurationNumber=@"(?:[0-9]{1,2}|(?:twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)(?: (?:one|two|three|four|five|six|seven|eight|nine))?|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen)";
    internal static readonly Regex SpokenLength=new(
        $@"\b(?:(?<m>{DurationNumber}) minutes?(?: (?:and )?(?<s>{DurationNumber}) seconds?)?|(?<s>{DurationNumber}) seconds?)\b");
    internal static bool HasDuration(string goal) =>
        Regex.IsMatch(goal, @"(?i)\d\s*:\s*\d|\b(?:minutes?|seconds)\b") ||
        goal.Contains("second",StringComparison.OrdinalIgnoreCase) &&
        SpokenLength.IsMatch(Regex.Replace(goal.ToLowerInvariant(),@"[-\s]+"," "));
    internal static bool NeedsClarification(string goal, int requested) =>
        requested <= 0 && HasDuration(goal);

    // An uncertain label may still be resolved by pixels. A conflict cannot.
    internal static bool CanMatch(int[] labels,int requested){
        if(requested<=0 || labels.Length is 0 or >12)return false;
        int hits=0;
        bool missing=false;
        foreach(int value in labels){
            if(value==Missing)missing=true;
            else if(value<=0)return false;
            else if(value==requested && ++hits>1)return false;
        }
        return hits==1 || missing;
    }

    internal static int Read(string text)
    {
        var marker = Marker.Match(text);
        if (!marker.Success) return Missing;
        if (marker.NextMatch().Success) return Conflict;
        var time = Valid.Match(Regex.Replace(marker.Value, @"\s+", ""));
        if (!time.Success) return Conflict;
        int minutes = int.Parse(time.Groups[2].Value);
        bool hours = time.Groups[1].Success;
        if (hours && minutes >= 60) return Conflict;
        int seconds = (hours ? int.Parse(time.Groups[1].Value) * 3600 : 0)
            + minutes * 60 + int.Parse(time.Groups[3].Value);
        return seconds > 0 ? seconds : Conflict;
    }

    internal static int Combine(int previous, int next) =>
        previous == Missing ? next : next == Missing || previous == next ? previous : Conflict;

    internal static bool ReusePrinted(string original, string current) =>
        !string.IsNullOrEmpty(original) && string.Equals(original, current, StringComparison.Ordinal);

    internal static int Select(int[] labels, int[] printed, int requested, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (requested <= 0 || labels.Length is 0 or >12 || labels.Length != printed.Length)
            return Conflict;
        int selected = Missing;
        for (int i = 0; i < printed.Length; i++)
        {
            if (printed[i] <= 0 || (labels[i] != Missing && labels[i] != printed[i]))
                return Conflict;
            if (printed[i] != requested) continue;
            if (selected != Missing) return Conflict;
            selected = i;
        }
        return selected;
    }
}
