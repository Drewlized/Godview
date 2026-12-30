using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal static class CardDurationEvidence
{
    internal const int Missing = -1, Conflict = -2;
    // Preserve malformed and multiple markers as conflicts even on other cards.
    static readonly Regex Marker = new(@"(?<![\d:])(?:[0-9]+\s*:\s*)+[0-9]+(?![\d:])");
    static readonly Regex Valid = new(@"^(?:([0-9]{1,2}):)?([0-9]{1,2}):([0-5][0-9])$");

    // Never truncate fractional times or ignore a second, malformed clock.
    static readonly Regex UnsupportedClock = new(@"\d\s*[：∶]\s*\d|\d\s*:\s*:\s*\d|\d\s*:\s*\d+[.,]\d|\d[.,]\d+\s*:\s*\d");

    // Spoken lengths, matched against lowercase words without punctuation.
    const string Count = @"(?:[0-9]{1,3}|(?:twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)(?: (?:one|two|three|four|five|six|seven|eight|nine))?|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen)";
    const string Length = $@"(?:(?<m>{Count}) minutes?(?: (?:and )?(?<s>{Count}) seconds?)?|(?<s>{Count}) seconds?)";
    const string Card = "(?:video|clip|one|preview|thumbnail)";
    internal static readonly Regex SpokenLength = new($@"\b{Length}\b", RegexOptions.CultureInvariant);
    // The length must describe the card itself. "The video about ten minute
    // meals" is a title, "play the second video" is a position, and "a five
    // minute video" asks for any video of that length.
    static readonly Regex SpokenCard = new(
        $@"(?<!\ban? )\b{Length}(?: long)? {Card}\b(?! (?:about|of|on|by|from|called|titled|named)\b)|\b{Card} (?:that s |that is |with |lasting )?{Length}(?: long)?(?: please| for me)?$",
        RegexOptions.CultureInvariant);
    internal static bool SpokenDuration(string goal) =>
        (goal.Contains("minute", StringComparison.OrdinalIgnoreCase) || goal.Contains("second", StringComparison.OrdinalIgnoreCase)) &&
        SpokenCard.IsMatch(Regex.Replace(goal.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim());

    // A time mixed with another constraint, or an invalid time, is not a
    // visual-only request. Never let a model guess which duration was meant.
    internal static bool NeedsClarification(string goal, int requested) =>
        UnsupportedClock.IsMatch(goal) || requested <= 0 && (Regex.IsMatch(goal, @"\d\s*:\s*\d") || SpokenDuration(goal));

    // Retry only a completely blank crop. A malformed or competing label
    // is evidence, even when another scale might return a usable time.
    internal static async Task<int> ReadCrop(int scale,
        Func<int,Task<string>> read,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string caption=await read(scale).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if(scale==3 && string.IsNullOrWhiteSpace(caption)){
            // Native pixels avoid resampling the same thin glyphs twice.
            caption=await read(1).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
        }
        return Read(caption);
    }

    // An animated player may show elapsed or remaining time in place of length.
    // Keep ordinary title separators ("Lake - 3:15") and total-duration labels.
    // OCR can lose one side of an elapsed/total pair. A remaining slash
    // still disqualifies the clock, even when the other side is unreadable.
    static readonly Regex ProgressBefore = new(
        @"(?:\b(?:remaining|elapsed)(?:\s+time)?\s*[:=]?\s*|(?<!\S)[-−]|(?:\A\s*-|[−/／⁄])\s*)\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex ProgressAfter = new(
        @"^\s*(?:(?:remaining|elapsed|left)\b|[/／⁄]|of\b\s*(?:\z|[\d?…:–—-]))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static int Read(string text)
    {
        if (UnsupportedClock.IsMatch(text)) return Conflict;
        var marker = Marker.Match(text);
        if (!marker.Success) return Missing;
        if (marker.NextMatch().Success ||
            ProgressBefore.IsMatch(text.AsSpan(0,marker.Index)) ||
            ProgressAfter.IsMatch(text.AsSpan(marker.Index+marker.Length))) return Conflict;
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
