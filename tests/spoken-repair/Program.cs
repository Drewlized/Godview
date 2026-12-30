using DrewOrbit;
using Kind = DrewOrbit.SpokenRepair.Kind;

// Runs on any system: dotnet run --project tests/spoken-repair
int failed = 0, count = 0;
void Check(string said, Kind kind, string meant = "", string prior = "", bool busy = false)
{
    count++;
    var turn = SpokenRepair.Resolve(said, prior, busy);
    if (kind == Kind.Same) meant = said;
    if (turn.Kind == kind && turn.Text.Equals(meant, StringComparison.OrdinalIgnoreCase)) return;
    failed++;
    Console.WriteLine($"FAIL {(prior == "" ? "" : $"[{prior}{(busy ? ", busy" : "")}] ")}{said}: wanted {kind} \"{meant}\", got {turn.Kind} \"{turn.Text}\"");
}

// Complete requests that end in a preposition run at once.
foreach (string s in new[]{"show me what this button is for", "google what is aloe vera good for", "play the song I was listening to",
    "open the app I was talking to", "show me the folder I saved it to", "find out who this email is from", "google what is glass made of"})
    Check(s, Kind.Same);
// Real pauses still wait for the target.
foreach (string s in new[]{"open the", "go back to", "switch to", "search for", "take me to", "search for how to", "google how do I get to",
    "google what is the capital of", "look for a", "search youtube for"})
    Check(s, Kind.Unfinished, s);

// Units and names are not hesitations.
foreach (string s in new[]{"google 9 mm socket size", "search for ER season 2", "play ER on youtube", "set the margin to 5 mm please",
    "set the margin to five mm please", "search for mm to inches"})
    Check(s, Kind.Same);
Check("open um the calculator", Kind.Rewritten, "open the calculator");
Check("open er the calculator", Kind.Rewritten, "open the calculator");
Check("play er, thriller", Kind.Rewritten, "play thriller");
Check("search for um cats", Kind.Rewritten, "search for cats");

// Titles repeat words. Commands stutter.
foreach (string s in new[]{"play go go power rangers", "play turn turn turn", "play up up and away", "play that that by psy", "play sorry, not sorry"})
    Check(s, Kind.Same);
Check("play play despacito", Kind.Rewritten, "play despacito");
Check("go go back", Kind.Rewritten, "go back");
Check("open the the third tab tab", Kind.Rewritten, "open the third tab");

// "Not now" puts the request off.
foreach (string s in new[]{"open notepad, not now", "open notepad, not yet", "open notepad not now", "close the window, not right now"})
    Check(s, Kind.Withdrawn);
// Taking it back at the end, with or without the pause in the transcript.
foreach (string s in new[]{"Click Library and scrap that.", "Click Library and Scrap That.", "click library, scrap that", "click library then click photos and scratch that",
    "open notepad and never mind", "open notepad but forget it", "scroll down, call it off"})
    Check(s, Kind.Withdrawn);
foreach (string s in new[]{"play smile and never mind", "search for smile and forget it", "google how to scrap that", "open the order and cancel it", "open scrap that",
    "type click library and scrap that", "click scrap that", "open the folder and scrap the old one", "how do I click library and scrap that"})
    Check(s, Kind.Same);
Check("play not today by bts", Kind.Same);
Check("google why not now", Kind.Same);
Check("open the third tab, not the second", Kind.Rewritten, "open the third tab");
Check("don't open chrome, open edge", Kind.Rewritten, "open edge");
Check("do not disturb, turn on", Kind.Same);

foreach (string prior in new[]{"open chrome", "set volume to 20", "search youtube for cats"})
    foreach (bool busy in new[]{false, true})
    {
        // A new question or task is not a target for the earlier request.
        foreach (string task in new[]{"tell me a joke", "explain this page", "what time is it"})
            Check("actually, " + task, Kind.Replace, task, prior, busy);
        Check("sorry what's the weather", Kind.Same, "", prior, busy);
        Check("wait, how do I save this", busy ? Kind.Replace : Kind.Same, "how do I save this", prior, busy);
        // Asking for a moment never becomes a value or a name.
        foreach (string pause in new[]{"wait 5 seconds", "wait a minute", "hang on one second", "hold on a second"})
            Check(pause, busy ? Kind.Withdrawn : Kind.Same, "", prior, busy);
        Check("sorry about that", Kind.Same, "", prior, busy);
        Check("sorry, one more thing", Kind.Same, "", prior, busy);
        // Taking it back is never sent on as a request.
        Check("actually never mind", Kind.Withdrawn, "", prior, busy);
        Check("no, never mind", Kind.Withdrawn, "", prior, busy);
    }

// Corrections keep working.
Check("no, edge", Kind.Replace, "open edge", "open chrome");
Check("actually, how about edge", Kind.Replace, "open edge", "open chrome");
Check("wait, 30", Kind.Replace, "set volume to 30", "set volume to 20", true);
Check("wait, the second", Kind.Replace, "open the second tab", "open the first tab", true);
Check("wait, ten minutes", Kind.Replace, "set timer to ten minutes", "set timer to five minutes", true);
Check("no, how to tie a tie", Kind.Replace, "search youtube for how to tie a tie", "search youtube for cats");
Check("no, what's on my screen", Kind.Same, "", "search youtube for cats");
Check("actually, dogs", Kind.Replace, "search youtube for dogs", "search youtube for cats");
Check("don't", Kind.Replace, "don't", "open chrome", true);

Console.WriteLine($"{count - failed} of {count} passed");
return failed == 0 ? 0 : 1;
