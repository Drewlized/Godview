using DrewOrbit;
using K = DrewOrbit.SpokenValue.Kind;

var now = new DateTimeOffset(2024, 2, 28, 23, 0, 0, TimeSpan.Zero);
var utc = TimeZoneInfo.Utc;
int tested = 0, failed = 0;
void Check(string phrase, SpokenValue expected, DateTimeOffset? reference = null, TimeZoneInfo? zone = null)
{
    var actual = SpokenValue.Read(phrase, reference ?? now, zone ?? utc);
    tested++;
    if (actual == expected) return;
    failed++;
    Console.Error.WriteLine($"{phrase} at {reference}: expected {expected}, got {actual}");
}

string[] units = "zero one two three four five six seven eight nine".Split();
string[] teens = "ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split();
string[] decades = "twenty thirty forty fifty sixty seventy eighty ninety".Split();
string[] ranks = "first second third fourth fifth sixth seventh eighth ninth".Split();
for (int i = 0; i < 10; i++)
{
    Check(units[i], new(K.Number, i));
    Check(teens[i], new(K.Number, 10 + i));
    Check($"zero point {units[i]} five", new(K.Number, i / 10m + .05m));
    if (i == 0) continue;
    Check($"the {ranks[i - 1]} one", new(K.Position, i, "start"));
    Check($"the {ranks[i - 1]} to last one", new(K.Position, i, "end"));
    Check($"{units[i]} hours and fifteen minutes", new(K.Duration, Duration: TimeSpan.FromMinutes(i * 60 + 15)));
}
for (int i = 0; i < decades.Length; i++)
{
    for (int j = 0; j < 10; j++)
    {
        string words = decades[i] + (j == 0 ? "" : " " + units[j]);
        int n = (i + 2) * 10 + j;
        Check(words + " percent", new(K.Percent, n, "%"));
        if (j > 0) Check(decades[i] + "-" + ranks[j - 1], new(K.Position, n, "start"));
    }
}

foreach (var (s, n) in new (string, decimal)[] {
    ("nineteen ninety nine", 1999), ("one hundred and two", 102),
    ("three million four hundred thousand and six", 3400006), ("minus four", -4),
    ("negative six point two five", -6.25m), ("-0.000000001", -.000000001m),
    ("one and a half", 1.5m), ("three quarters", .75m), ("a quarter", .25m),
    ("Ninety-Seven", 97), ("one thousand one hundred eleven", 1111)
}) Check(s, new(K.Number, n));

Check("four dollars and ninety nine cents", new(K.Amount, 4.99m, "dollar"));
Check("one euro and five cents", new(K.Amount, 1.05m, "euro"));
Check("7.50 dollars", new(K.Amount, 7.5m, "dollar"));
Check("half percent", new(K.Percent, .5m, "%"));
Check("12.75%", new(K.Percent, 12.75m, "%"));
Check("one hundred and five per cent", new(K.Percent, 105m, "%"));
Check("one and a half kilograms", new(K.Amount, 1.5m, "kilogram"));
Check("twenty liters", new(K.Amount, 20, "liter"));
Check("one point five gigabytes", new(K.Size, 1.5m, "gigabyte"));
Check("256MB", new(K.Size, 256, "megabyte"));
Check("1920 by 1080 pixels", new(K.Size, 1920, "pixel", Height: 1080));
Check("one by two inches", new(K.Size, 1, "inch", Height: 2));
Check("one hundred pixels", new(K.Size, 100, "pixel"));
Check("the last one", new(K.Position, 1, "end"));
Check("third from the end", new(K.Position, 3, "end"));
Check("21st", new(K.Position, 21, "start"));
Check("the 112th item", new(K.Position, 112, "start"));
Check("the thirtieth", new(K.Position, 30, "start"));

foreach (var (s, seconds) in new (string, decimal)[] {
    ("in an hour and a half", 5400), ("an hour", 3600), ("a quarter of an hour", 900),
    ("three quarters of an hour", 2700), ("half a minute", 30), ("one and a half hours", 5400),
    ("two days five hours and ten seconds", 190810), ("one week", 604800),
    ("0.0000001 seconds", .0000001m), ("one minute and a half", 90)
}) Check(s, new(K.Duration, Duration: TimeSpan.FromTicks((long)(seconds * TimeSpan.TicksPerSecond))));

Check("half past three", new(K.Unclear, Time: new(3, 30), Alternative: new(15, 30)));
Check("a quarter to nine tomorrow", new(K.Unclear, Date: new(2024, 2, 29), Time: new(8, 45), Alternative: new(20, 45)));
Check("quarter past twelve", new(K.Unclear, Time: new(0, 15), Alternative: new(12, 15)));
Check("noon", new(K.Time, Time: new(12, 0)));
Check("midnight", new(K.Time, Time: new(0, 0)));
Check("half past three pm", new(K.Time, Time: new(15, 30)));
Check("a quarter to nine a.m.", new(K.Time, Time: new(8, 45)));
Check("quarter to twelve pm", new(K.Time, Time: new(11, 45)));
Check("23:59", new(K.Time, Time: new(23, 59)));
Check("07:05", new(K.Time, Time: new(7, 5)));
Check("nine forty five pm", new(K.Time, Time: new(21, 45)));
Check("12am", new(K.Time, Time: new(0, 0)));
Check("12pm", new(K.Time, Time: new(12, 0)));
Check("February twenty-ninth, 2000", new(K.Date, Date: new(2000, 2, 29)));
Check("2024-02-29", new(K.Date, Date: new(2024, 2, 29)));
Check("January first twenty twenty four", new(K.Date, Date: new(2024, 1, 1)));
Check("ten thirty", new(K.Unclear, Time: new(10, 30), Alternative: new(22, 30)));
Check("December thirty first nineteen ninety nine", new(K.Date, Date: new(1999, 12, 31)));
Check("February twenty ninth two thousand and twenty four", new(K.Date, Date: new(2024, 2, 29)));
Check("April 30th 2024", new(K.Date, Date: new(2024, 4, 30)));
Check("yesterday", new(K.Date, Date: new(2024, 2, 27)));
foreach (int year in new[] { 1900, 2000, 2023, 2024, 2100 })
    for (int month = 1; month <= 12; month++)
    {
        var first = new DateTimeOffset(year, month, 1, 0, 0, 0, TimeSpan.Zero);
        Check("tomorrow", new(K.Date, Date: new(year, month, 1)), first.AddDays(-1));
    }

// Real US Eastern transition rules. An elapsed hour stays 3600 s even across a gap or fold.
var east = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
var spring = new DateTimeOffset(2024, 3, 10, 6, 30, 0, TimeSpan.Zero);
var fall = new DateTimeOffset(2024, 11, 3, 4, 30, 0, TimeSpan.Zero);
Check("today at 2:30 am", new(K.Unclear, Date: new(2024, 3, 10), Time: new(2, 30)), spring, east);
Check("today at 1:30 am", new(K.Unclear, Date: new(2024, 11, 3), Time: new(1, 30)), fall, east);
Check("3:30 am today", new(K.DateTime, Date: new(2024, 3, 10), Time: new(3, 30),
    Instant: spring.AddHours(1)), spring, east);
Check("today at 2:30 am", new(K.DateTime, Date: new(2024, 11, 3), Time: new(2, 30),
    Instant: fall.AddHours(3)), fall, east);
Check("today", new(K.Date, Date: new(2024, 3, 9)), spring.AddHours(-3), east);
Check("in one hour", new(K.Duration, Duration: TimeSpan.FromHours(1)), spring, east);
Check("in one hour", new(K.Duration, Duration: TimeSpan.FromHours(1)), fall, east);
Check("tomorrow", new(K.Unclear), DateTimeOffset.MaxValue);

foreach (var s in new[] {
    "", " ", "stop", "stop five", "five stop", "yes", "send five dollars", "buy two",
    "delete the last one", "cancel in an hour", "one or two", "twenty twenty four", "nineteen ninety nine dollars", "three, no four", "roughly five",
    "11st", "22th", "13rd", "zeroth", "0th", "first or second", "second last maybe",
    "three twenty one", "one two", "twenty zero", "one hundred hundred", "one hundred and",
    "zero million", "minus minus five", "two point ten", "one point", "1.1234567891", "1e6",
    "ten dollars and one hundred cents", "1.25 dollars and two cents", "2.001 euros", "five bucks",
    "a few minutes", "several days", "one month", "one minute two minutes", "two seconds one hour",
    "an hour and", "0.00000001 seconds", "999999999 weeks", "999999999.999999999 weeks",
    "1/2/24", "tomorrow morning", "February 29 1900", "February 29 2100", "2023-02-29",
    "april thirty first 2024", "january first", "today at 25:00", "12:60", "16 pm",
    "quarter past three:15 pm", "noon pm", "tomorrow at noon today", "today or tomorrow", "today at at noon", "tomorrow at quarter to twelve am",
    "minus five inches", "two by three bytes", "50%%", "one by two by three pixels", new string('x', 200)
}) Check(s, new(K.Unclear));

Console.WriteLine($"{tested} checked, {failed} failures");
return failed == 0 ? 0 : 1;
