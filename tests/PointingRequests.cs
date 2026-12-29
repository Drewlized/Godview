#:property PublishAot=false
// After publishing, run from the repo root with .NET 10:
// dotnet run --file tests/PointingRequests.cs -- artifacts/program/DrewOrbit.dll
// Exercise the published grammar without starting WPF or dispatching input.
using System.Reflection;

var assembly = Assembly.LoadFrom(Path.GetFullPath(args.Single()));
Func<string,T> Bind<T>(string type, string method) =>
    assembly.GetType("DrewOrbit." + type, true)!
        .GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<string,T>>();

var fluent = Bind<string>("Desktop", "FluentAction");
var sites = Bind<string>("SpokenSites", "Normalize");
var command = Bind<string>("Actions", "CommandText");
var pointed = Bind<bool>("Desktop", "AtPointer");
var normalize = Bind<string>("RequestForm", "Normalize");

(string input, string expected)[] requests = [
    ("Open this", "open this"),
    ("Can you please open this?", "open this"),
    ("Could you bring that up?", "open that"),
    ("Let's take a look at this", "take a look at this"),
    ("Would you mind, um, opening this?", "open this"),
    ("Do you mind uh clicking on that link?", "click on that link"),
    ("Could you, um, bring that one up?", "open that one"),
    ("Um, could you please select this button?", "select this button"),
    ("Would you mind pressing that button?", "press that button"),
    ("Could you please, uh, tap this one?", "tap this one"),
    ("Mind taking a look at that?", "take a look at that")
];
string[] held = [
    "Um, opening this", "Uh, clicking that link", "Um, open \"this\"",
    "Um, could you not open this?", "Would you mind not pressing that button?",
    "Don't open this", "Should we, um, open this?", "What if I say open this?",
    "We were talking about opening this", "Um, open this or that",
    "Um, open this then click that", "Um, open this instead of that",
    "Um, stop opening this", "Um, open this, no, that", "Um, open this twice",
    "Type um, open this", "Search for um, open this", "Copy um, open this",
    "Um, open this link about cats", "Um, could you open YouTube?",
    "Um, could you open the first tab?", "Would you mind pressing delete?"
];
int failures = 0;
foreach (bool speech in new[]{false, true}) {
    string Route(string input) => command(sites(speech ? fluent(input) : input));
    int misses = 0, falseMatches = 0;
    foreach (var (input, expected) in requests) {
        string result = Route(input);
        if (pointed(result) && expected.Equals(result, StringComparison.OrdinalIgnoreCase)) continue;
        Console.WriteLine($"Missed {input} -> {result}");
        misses++;
    }
    foreach (string input in held) {
        if (!pointed(Route(input)) && normalize(input) == input) continue;
        Console.WriteLine($"Unexpected match or rewrite for {input}");
        falseMatches++;
    }
    Console.WriteLine($"{(speech ? "Transcript" : "Typed")} routes: {requests.Length-misses}/{requests.Length} correct, {falseMatches}/{held.Length} unexpected");
    failures += misses + falseMatches;
}
return failures == 0 ? 0 : 1;
