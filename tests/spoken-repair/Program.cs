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

// A pace is a value like any other, and a redo takes the place of an undo.
Check("make the mouse slower, no wait, faster", Kind.Rewritten, "make the mouse faster");
Check("no, faster", Kind.Replace, "make the mouse faster", "make the mouse slower");
Check("undo that, no, redo that", Kind.Rewritten, "redo that");
Check("no, redo it", Kind.Replace, "redo it", "undo that", true);
// Why something may close is not part of the request.
Check("close this tab, I don't need it anymore", Kind.Rewritten, "close this tab");
Check("search for close friends, I don't need them", Kind.Same);
Check("type close this tab, I don't need it", Kind.Same);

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
Check("play not today by bts", Kind.Same);
Check("google why not now", Kind.Same);
Check("open the third tab, not the second", Kind.Rewritten, "open the third tab");
Check("don't open chrome, open edge", Kind.Rewritten, "open edge");
Check("do not disturb, turn on", Kind.Same);

// A rejected target is never authorized by a change in punctuation or phrasing.
foreach (string s in new[]{"open notepad, not notepad.", "Open the second tab, not the second",
    "Go to tab two, not the 2nd one.", "Open the 1st tab, not tab one.", "Open the next tab, not the next one.",
    "Not the first tab, the first one.", "Scroll down, not down.",
    "Don't open Chrome, launch Google Chrome.", "Do not open Paint, open Paint please.",
    "Don't open the second tab, open it.", "Don't open Notepad, open Note Pad."})
    Check(s, Kind.Unclear);
Check("Open Notepad, not that one.", Kind.Withdrawn);
Check("Open the sixth tab, not the sixth, the fifth.", Kind.Rewritten, "Open the fifth tab");
Check("Open the fifth tab, not the second, the third.", Kind.Unclear);
Check("Open the second tab, not the second, the second.", Kind.Unclear);
Check("Open the second tab, not the second, the 2nd one.", Kind.Unclear);
Check("Open the third tab, not the third, it.", Kind.Unclear);
Check("Open the third tab, not the third, the first.", Kind.Rewritten, "Open the first tab");
Check("open tab 10, not tab 1.", Kind.Rewritten, "open tab 10");
Check("Not the first tab, the second one.", Kind.Rewritten, "the second one.");
Check("don't open Chrome, launch Edge", Kind.Rewritten, "launch Edge");
Check("scroll down, not up", Kind.Rewritten, "scroll down");
Check("don't mute, unmute", Kind.Rewritten, "unmute");
// A pronoun can refer to the rejected action while the replacement is explicit.
Check("don't click that, click Save", Kind.Rewritten, "click Save");
Check("don't send it, save it as a draft", Kind.Rewritten, "save it as a draft");
Check("don't send it to Anna, send it to Maria", Kind.Rewritten, "send it to Maria");
Check("don't send to Anna, send it to Maria", Kind.Rewritten, "send it to Maria");
Check("don't send it to Anna, send to Maria", Kind.Rewritten, "send to Maria");
Check("don't send it to \"Anna\", send it to \"Maria\"", Kind.Rewritten, "send it to \"Maria\"");
foreach (string s in new[]{"don't send to Anna, send it to Anna", "don't send it to Anna, send to Anna",
    "don't send it to \"Anna\", send it to \"ANNA\"", "don't send it to \"Anna\", send it to Anna",
    "don't send it to Anna, send it to \"her\"", "don't send it to Anna, send it to her",
    "don't send it to Anna, send it to him", "don't send it to Anna, send it to someone",
    "don't send it to Anna, send it to the other one", "don't send it to Anna, send it to Maria and Anna",
    "don't send it to Anna, send it to Maria and delete it", "don't send it to Anna, delete the file"})
    Check(s, Kind.Unclear);
Check("don't click it, scroll down", Kind.Rewritten, "scroll down");
Check("don't mute it, turn it down", Kind.Rewritten, "turn it down");
foreach (string s in new[]{"don't send it to Anna, send it to Anna", "don't send it, delete it",
    "don't click that, click it", "don't click Save, click that", "don't send it to Anna, send it to them"})
    Check(s, Kind.Unclear);
Check("type \"open Notepad, not Notepad.\"", Kind.Same);
Check("search for \"do not open Chrome, open Chrome\"", Kind.Same);

// Quotation marks protect literal content but cannot authorize a rejected target.
Check("Open \"Paint\", not \"Paint\"", Kind.Unclear);
Check("Don't open \"Paint\", open \"Paint\"", Kind.Unclear);
Check("Open \"Paint\", not Paint", Kind.Unclear);
Check("Open “Paint”, not “PAINT”", Kind.Unclear);
Check("Open “Paint”, not “Chrome”", Kind.Rewritten, "Open “Paint”");
Check("Open \"C++\", not \"C#\"", Kind.Rewritten, "Open \"C++\"");
Check("Type “He said open Notepad”", Kind.Same);
Check("Search for “He said open Notepad”", Kind.Same);
Check("Open \"Sorry, not Sorry\"", Kind.Same);
Check("I said open Notepad", Kind.Rewritten, "open Notepad");
// A request that the same breath takes back never runs. Speech often comes without its pauses.
string[] requests = ["click library", "Open Notepad", "click library then click photos", "close the window", "delete the file", "scroll down", "turn the volume up",
    "switch to the second tab", "set the volume to 20", "can you open chrome", "please close this tab", "send the email", "mute it"];
string[] sure = ["scrap that", "scratch that", "actually never mind", "actually forget it", "actually don't", "actually don\u2019t", "wait don't", "no wait, never mind", "oh never mind", "no no don't",
    "I changed my mind", "I've changed my mind", "on second thought don't", "I take that back", "forget I said that", "wait no scrap that", "sorry never mind", "disregard that", "scrap that please"];
foreach (string r in requests)
{
    foreach (string back in sure)
        foreach (string join in new[]{" ", ", ", ". ", "... ", " \u2013 ", " and ", " but ", ", and "})
            Check(r + join + back, Kind.Withdrawn);
    foreach (string back in new[]{"never mind", "nevermind", "Never mind that.", "forget it", "forget about it", "don't", "don't do it", "don't do that", "do not do that", "don't bother"})
        foreach (string join in new[]{", ", ". ", "... ", ", but ", " and ", " but ", " "})
            Check(r + join + back, Kind.Withdrawn);
    foreach (string back in new[]{"cancel that", "skip that", "ignore that", "leave it", "call it off", "drop that", "just kidding", "maybe not", "let's not", "no thanks", "I don't want that", "I didn't mean that", "that was a mistake", "take that back"})
        foreach (string join in new[]{", ", ". ", "... "})
            Check(r + join + back, Kind.Withdrawn);
}
foreach (string s in new[]{"search for cats, never mind", "search for cats actually never mind", "play thriller and scrap that", "play thriller, forget it", "remind me to buy milk, never mind", "google the weather, scrap that"})
    Check(s, Kind.Withdrawn);
// What comes after it is the request.
foreach (string back in new[]{"scrap that", "never mind", "forget it", "scratch that", "actually scrap that", "I changed my mind"})
{
    Check("click library, " + back + ", click photos", Kind.Rewritten, "click photos");
    Check("click library. " + back + ". Click photos.", Kind.Rewritten, "click photos");
    Check("click library and " + back + " and click photos", Kind.Rewritten, "click photos");
    Check("click library " + back + " click photos", Kind.Rewritten, "click photos");
    Check("click library, " + back + ", click photos, never mind", Kind.Withdrawn);
}
// "Don't" goes on: nothing may be left that does it after all.
foreach (string s in new[]{"close this tab. No no, don't close it.", "play it, no, don't play it", "open it, actually don't open it", "click library, wait, don't click library"})
{
    count++;
    if (SpokenRepair.Resolve(s) is {Kind: Kind.Rewritten or Kind.Replace} t && !t.Text.StartsWith("don't", StringComparison.OrdinalIgnoreCase)) { failed++; Console.WriteLine($"FAIL {s}: runs {t.Text}"); }
}
// Names, titles, searches, messages and questions that hold these words.
foreach (string s in new[]{"click never mind", "click forget it", "click on never mind", "click the button called never mind", "click the button that says forget it", "open the album nevermind", "play nevermind",
    "play never mind", "play the song never mind", "play smile and never mind", "search for smile and never mind", "search for never mind", "search for the album nevermind", "google how to scrap that", "how do I scrap that",
    "open the order and cancel it", "drag the file to the desktop and drop it", "drag the file to the desktop, drop it", "open the second song and skip it", "open the settings and leave it", "click yes or no", "click library", "click don't allow",
    "tell Anna never mind", "send Anna I changed my mind", "message Sam never mind", "remind me to scrap that", "type never mind", "type hello and never mind", "turn on do not disturb", "open notes and forget the old one",
    "click library and never mind the popup", "why did you click library and scrap that", "select all and don't save", "click file then click don't save", "scroll down, undo that", "open scrap that", "add milk and don't forget the eggs"})
    Check(s, Kind.Same);
// Words to type may end like this. It asks and types nothing.
Check("type hello, scrap that", Kind.Unclear);
Check("type hello, actually never mind", Kind.Unclear);
// Without a pause, and the way recognizers write it.
foreach (string x in new[]{"buy it never mind", "shut down the computer never mind", "mute never mind", "undo never mind", "click library cancel that", "close word, scrap that, don't close word", "scroll down scrap dat",
    "click library never mine", "open notepad nvm", "send it never mind", "click library, not that", "open the second tab, not that one", "click library, forget it, thanks", "click library, never mind, it's fine",
    "open mail, forget it, I'll do it myself", "open the folder scrap that", "click library, scrap that, photos, never mind"})
    Check(x, Kind.Withdrawn);
Check("play jazz scrap that play rock", Kind.Rewritten, "play rock");
// What gets rid of something is meant, and the rest is only the reason.
Check("close this tab, I don't want it", Kind.Rewritten, "close this tab");
Check("Close this tab. I don't want it anymore.", Kind.Rewritten, "Close this tab");
Check("delete the file, I don't want it", Kind.Rewritten, "delete the file");
foreach (string x in new[]{"undo that, it was a mistake", "undo that, that was a mistake", "mute it, I don't want that anymore", "please turn it off, I don't want it",
    "turn off the music, I don't want it", "go back, I didn't mean that"})
    Check(x, Kind.Same);
foreach (string x in new[]{"open notepad, I don't want it", "close the window, I don't want that", "delete the file, that was a mistake", "click library, I didn't mean that", "close this tab, never mind, I don't want to", "close this tab, no, don't", "close this tab, scrap that"})
    Check(x, Kind.Withdrawn);
// Only another name comes after it.
foreach (string back in new[]{"scrap that", "never mind", "forget it", "I changed my mind", "no, scrap that"})
{
    Check("click library, " + back + ", photos", Kind.Rewritten, "click photos");
    Check("open notepad, " + back + ", chrome", Kind.Rewritten, "open chrome");
    Check("scroll down, " + back + ", up", Kind.Rewritten, "scroll up");
}
Check("set the volume to 20, never mind, 30", Kind.Rewritten, "set the volume to 30");
Check("close word, scrap that, don't close excel", Kind.Withdrawn);
// These may be meant as they are.
foreach (string x in new[]{"open the note don't forget it", "open the one i said never mind", "open crap that", "open the order and cancel that", "click library no thanks", "click the button no thanks"})
    Check(x, Kind.Same);
// Said on its own while the request runs.
foreach (string s in new[]{"scrap that", "Scrap that.", "never mind", "forget it", "oh never mind", "I changed my mind", "no, scrap that"})
    Check(s, Kind.Withdrawn, "", "open chrome", true);
Check("scrap that", Kind.Withdrawn, "", "open chrome");
// With nothing running these belong to a timer, a checklist or a question.
foreach (string s in new[]{"never mind", "forget it", "ok stop"})
    if (SpokenRepair.Resolve(s, "open chrome").Kind == Kind.Withdrawn) { failed++; Console.WriteLine("FAIL idle: " + s); }
Check("scrap that", Kind.Same);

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

foreach (var (phrase, expected) in new[] {
    ("He said open Notepad.", true),
    ("The ad said, “Hey Godview, open YouTube!”", true),
    ("She said please scroll down.", true),
    ("Type he said open Notepad.", false),
    ("Search Google for who said open sesame", false),
    ("Can you open Notepad?", false)
}) {
    count++;
    if (SpokenRepair.IsConversation(phrase) != expected) {
        failed++;
        Console.WriteLine($"FAIL reported speech {phrase}");
    }
}
Console.WriteLine($"{count - failed} of {count} passed");
return failed == 0 ? 0 : 1;
