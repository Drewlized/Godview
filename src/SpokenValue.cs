using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Reads a complete English value slot, never a command or permission to act.
/// Like DelayRequest.Read, the caller supplies the reference instant and zone.
/// Percent uses percentage points. Positions count from one at the indicated end.
/// Time alone has no implied date. Unclear results must never be scheduled.
/// </summary>
internal sealed record SpokenValue(SpokenValue.Kind Type, decimal? Value = null, string? Unit = null,
    DateOnly? Date = null, TimeOnly? Time = null, DateTimeOffset? Instant = null,
    TimeSpan? Duration = null, TimeOnly? Alternative = null, decimal? Height = null)
{
    internal enum Kind { Unclear, Number, Amount, Percent, Size, Position, Date, Time, DateTime, Duration }
    static readonly SpokenValue Unknown = new(Kind.Unclear);
    static readonly CultureInfo English = CultureInfo.InvariantCulture;
    static readonly string[] Small = "zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split();
    static readonly string[] Tens = "_ _ twenty thirty forty fifty sixty seventy eighty ninety".Split();
    static readonly string[] Ordinals = "_ first second third fourth fifth sixth seventh eighth ninth tenth eleventh twelfth thirteenth fourteenth fifteenth sixteenth seventeenth eighteenth nineteenth".Split();

    internal static SpokenValue Read(string? text, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 180) return Unknown;
        string s = Regex.Replace(text.Trim().ToLowerInvariant(), @"\s+", " ");
        s = Regex.Replace(s, "(?<=[a-z])-(?=[a-z])", " ");
        try
        {
            if (Number(s) is decimal n) return new(Kind.Number, n);
            if (SplitYear(s, false) is int year) return new(Kind.Number, year);
            if (Position(s) is {} p) return p;
            if (Measure(s) is {} m) return m;
            if (Span(s) is {} d) return d;
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
            return Calendar(s, today, zone);
        }
        catch (ArgumentOutOfRangeException) { return Unknown; }
        catch (OverflowException) { return Unknown; }
    }

    static int? Pair(string s)
    {
        int small = Array.IndexOf(Small, s);
        if (small >= 0) return small;
        var words = s.Split(' ');
        int ten = Array.IndexOf(Tens, words[0]);
        if (ten < 2) return null;
        if (words.Length == 1) return ten * 10;
        int tail = Array.IndexOf(Small, words[1]);
        return words.Length == 2 && tail is >= 1 and <= 9 ? ten * 10 + tail : null;
    }

    static int? Whole(string s)
    {
        if (Regex.IsMatch(s, "^[0-9]{1,9}$")) return int.Parse(s, English);
        if (Pair(s) is int simple) return simple;
        foreach (var (word, scale) in new[] { ("million", 1000000), ("thousand", 1000), ("hundred", 100) })
        {
            var parts = Regex.Split(s, $" {word}(?: |$)");
            if (parts.Length == 1) continue;
            if (parts.Length != 2 || Whole(parts[0]) is not int high || high < 1 ||
                high > (scale == 100 ? 9 : 999)) return null;
            string tail = parts[1];
            if (tail.Length == 0) return high * scale;
            if (tail.StartsWith("and ", StringComparison.Ordinal)) tail = tail[4..];
            return Whole(tail) is int low && low > 0 && low < scale ? high * scale + low : null;
        }
        return null;
    }

    static int? SplitYear(string s, bool dated)
    {
        // In an untyped slot “ten thirty” can be a clock. Don't return 1030.
        // Two spoken pairs are never a way to infer a price or a quantity.
        int split = s.IndexOf(' ');
        return split > 0 && Pair(s[..split]) is int century and >= 10 and <= 20 &&
            Pair(s[(split + 1)..]) is int year and >= 10 && (dated || year >= 60) ? century * 100 + year : null;
    }

    static decimal? Number(string s)
    {
        if (s.StartsWith("minus ", StringComparison.Ordinal)) return -Unsigned(s[6..]);
        if (s.StartsWith("negative ", StringComparison.Ordinal)) return -Unsigned(s[9..]);
        if (s.StartsWith('-')) return -Unsigned(s[1..]);
        return Unsigned(s);
    }

    static decimal? Unsigned(string s)
    {
        // Limit significant digits before decimal parsing to avoid implicit rounding.
        if (Regex.IsMatch(s, @"^[0-9]{1,9}(?:\.[0-9]{1,9})?$"))
            return decimal.Parse(s, English);
        if (s is "half" or "a half" or "one half") return .5m;
        if (s is "a quarter" or "one quarter") return .25m;
        if (s == "three quarters") return .75m;
        if (s.EndsWith(" and a half", StringComparison.Ordinal)) return Whole(s[..^11]) + .5m;
        var pieces = s.Split(" point ");
        if (pieces.Length == 1) return Whole(s);
        if (pieces.Length != 2 || Whole(pieces[0]) is not int whole) return null;
        decimal result = whole, place = .1m;
        foreach (string digit in pieces[1].Split(' '))
        {
            if (place < .000000001m || Whole(digit) is not int n || n > 9 || digit.Length > 1 && char.IsDigit(digit[0])) return null;
            result += n * place;
            place /= 10;
        }
        return result;
    }

    static int? Ordinal(string s)
    {
        int index = Array.IndexOf(Ordinals, s);
        if (index > 0) return index;
        var parts = s.Split(' ');
        if (parts.Length == 2 && Pair(parts[0]) is int ten and >= 20 && ten % 10 == 0 &&
            Array.IndexOf(Ordinals, parts[1]) is int one and >= 1 and <= 9) return ten + one;
        if (s.EndsWith("ieth", StringComparison.Ordinal) && Array.IndexOf(Tens, s[..^4] + "y") is int t and >= 2) return t * 10;
        if (!Regex.IsMatch(s, "^[1-9][0-9]{0,5}(st|nd|rd|th)$")) return null;
        int n = int.Parse(s[..^2], English);
        string suffix = n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return s[^2..] == suffix ? n : null;
    }

    static SpokenValue? Position(string s)
    {
        var m = Regex.Match(s, @"^(?:the )?(.+?)( to last| from the end)?(?: one| item)?$");
        string word = m.Groups[1].Value;
        if (word == "last" && !m.Groups[2].Success) return new(Kind.Position, 1, "end");
        return Ordinal(word) is int n ? new(Kind.Position, n, m.Groups[2].Success ? "end" : "start") : null;
    }

    static SpokenValue? Measure(string s)
    {
        var money = Regex.Match(s, @"^(.+?) (dollars?|euros?)(?: and (.+) cents?)?$");
        if (money.Success)
        {
            if (Unsigned(money.Groups[1].Value) is not decimal amount || amount * 100 % 1 != 0) return Unknown;
            if (money.Groups[3].Success)
            {
                if (amount % 1 != 0 || Whole(money.Groups[3].Value) is not int cents || cents > 99) return Unknown;
                amount += cents / 100m;
            }
            // Preserve "dollar" without inferring a country or exchange rate.
            return new(Kind.Amount, amount, money.Groups[2].Value.TrimEnd('s'));
        }
        var m = Regex.Match(s, @"^(.+?)(?: (percent|per cent|pixels?|bytes?|kilobytes?|megabytes?|gigabytes?|inches|inch|centimeters?|millimeters?|grams?|kilograms?|liters?)| ?(%|px|kb|mb|gb))$");
        if (!m.Success) return null;
        string unit = m.Groups[2].Value + m.Groups[3].Value;
        string number = m.Groups[1].Value;
        if (unit is "%" or "percent" or "per cent")
            return Number(number) is decimal percent ? new(Kind.Percent, percent, "%") : Unknown;
        unit = unit switch {
            "kb" => "kilobyte", "mb" => "megabyte", "gb" => "gigabyte", "px" => "pixel",
            "inches" => "inch", _ => unit.TrimEnd('s')
        };
        var axes = number.Split(" by ");
        if (Unsigned(axes[0]) is not decimal value) return Unknown;
        if (unit is "gram" or "kilogram" or "liter") return axes.Length == 1 ? new(Kind.Amount, value, unit) : Unknown;
        if (axes.Length == 1) return new(Kind.Size, value, unit);
        return axes.Length == 2 && !unit.EndsWith("byte", StringComparison.Ordinal) && Unsigned(axes[1]) is decimal height
            ? new(Kind.Size, value, unit, Height: height) : Unknown;
    }

    static SpokenValue? Span(string s)
    {
        if (s.StartsWith("in ", StringComparison.Ordinal)) s = s[3..];
        decimal total = 0;
        long previous = long.MaxValue;
        while (s.Length > 0)
        {
            var m = Regex.Match(s, @"^(.+?) (weeks?|days?|hours?|minutes?|seconds?)(?= |$)");
            if (!m.Success) return null;
            long scale = m.Groups[2].Value.TrimEnd('s') switch {
                "week" => 7 * TimeSpan.TicksPerDay, "day" => TimeSpan.TicksPerDay,
                "hour" => TimeSpan.TicksPerHour, "minute" => TimeSpan.TicksPerMinute,
                _ => TimeSpan.TicksPerSecond
            };
            if (scale >= previous) return Unknown;
            previous = scale;
            decimal? count = m.Groups[1].Value switch {
                "a" or "an" => 1m, "half an" or "half a" => .5m,
                "a quarter of an" or "a quarter of a" => .25m,
                "three quarters of an" or "three quarters of a" => .75m,
                var words => Unsigned(words)
            };
            if (count is not decimal n) return Unknown;
            s = s[m.Length..].TrimStart();
            if (s == "and a half" && n % 1 == 0) { n += .5m; s = ""; }
            if (s.StartsWith("and ", StringComparison.Ordinal)) s = s[4..];
            decimal ticks = n * scale;
            if (ticks % 1 != 0) return Unknown;
            total += ticks;
        }
        return new(Kind.Duration, Duration: TimeSpan.FromTicks(checked((long)total)));
    }

    static DateOnly? Day(string s, DateOnly today)
    {
        if (s == "today") return today;
        if (s == "tomorrow") return today.AddDays(1);
        if (s == "yesterday") return today.AddDays(-1);
        if (DateOnly.TryParseExact(s, "yyyy-MM-dd", English, DateTimeStyles.None, out var iso)) return iso;
        int space = s.IndexOf(' ');
        if (space < 1) return null;
        int month = Array.FindIndex(English.DateTimeFormat.MonthNames, x =>
            x.Equals(s[..space], StringComparison.OrdinalIgnoreCase)) + 1;
        if (month == 0) return null;
        // A spoken year may span words. Require a unique day/year boundary.
        DateOnly? found = null;
        for (int i = space + 1; i < s.Length; i++)
        {
            if (s[i] != ' ') continue;
            string part = s[(space + 1)..i];
            if (part.EndsWith(',')) part = part[..^1];
            string yearText = s[(i + 1)..];
            int? day = Ordinal(part) ?? Whole(part);
            if (day is not int d || d is < 1 or > 31 ||
                (Whole(yearText) ?? SplitYear(yearText, true)) is not int year || year is < 1000 or > 9999) continue;
            if (found != null) return null;
            found = new DateOnly(year, month, d);
        }
        return found;
    }

    static SpokenValue Calendar(string s, DateOnly today, TimeZoneInfo zone)
    {
        if (Day(s, today) is DateOnly only) return new(Kind.Date, Date: only);
        DateOnly? date = null;
        var parts = s.Split(" at ");
        if (parts.Length == 2)
        {
            date = Day(parts[0], today);
            if (date == null) return Unknown;
            s = parts[1];
        }
        else if (Regex.Match(s, @"^(.+) (today|tomorrow|yesterday)$") is { Success: true } tail)
        {
            date = Day(tail.Groups[2].Value, today);
            s = tail.Groups[1].Value;
        }
        if (parts.Length == 1 && s.StartsWith("at ", StringComparison.Ordinal)) s = s[3..];
        TimeOnly time;
        if (s is "noon" or "midday") time = new(12, 0);
        else if (s == "midnight") time = new(0, 0);
        else
        {
            var m = Regex.Match(s, @"^(half past |(?:a )?quarter (?:past|to) )?([a-z]+|[0-9]{1,2})(?::([0-9]{2})| (o'clock|fifteen|thirty|forty five))? ?([ap]\.?m\.?)?$");
            if (!m.Success || Whole(m.Groups[2].Value) is not int h || h > 23) return Unknown;
            string lead = m.Groups[1].Value;
            if (lead != "" && (m.Groups[3].Success || m.Groups[4].Success)) return Unknown;
            int minutes = m.Groups[3].Success ? int.Parse(m.Groups[3].Value, English) :
                m.Groups[4].Value switch { "fifteen" => 15, "thirty" => 30, "forty five" => 45, _ => 0 };
            int delta = lead switch { "" => 0, "half past " => 30, "quarter to " or "a quarter to " => -15, _ => 15 };
            if (m.Groups[5].Success)
            {
                if (h is < 1 or > 12) return Unknown;
                h = h % 12 + (m.Groups[5].Value[0] == 'p' ? 12 : 0);
            }
            else if (h is >= 1 and <= 12 && !m.Groups[2].Value.StartsWith('0'))
            {
                var first = new TimeOnly(h % 12, minutes).AddMinutes(delta);
                return new(Kind.Unclear, Date: date, Time: first, Alternative: first.AddHours(12));
            }
            if (date != null && h == 0 && delta < 0) return Unknown;
            time = new TimeOnly(h, minutes).AddMinutes(delta);
        }
        if (date is not DateOnly day) return new(Kind.Time, Time: time);
        var local = day.ToDateTime(time);
        // Never move a missing hour or choose an offset from a repeated hour.
        if (zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local)) return new(Kind.Unclear, Date: day, Time: time);
        return new(Kind.DateTime, Date: day, Time: time, Instant: new DateTimeOffset(local, zone.GetUtcOffset(local)));
    }
}
