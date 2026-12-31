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

// A beginning that breaks off and starts over is said once. Two whole requests stay two.
Check("Set A, set an alarm for seven.", Kind.Rewritten, "set an alarm for seven.");
Check("Set 8. Set an alarm for 7.", Kind.Rewritten, "set an alarm for 7.");
Check("Open the open the calculator.", Kind.Rewritten, "open the calculator.");
Check("Can you? Can you scroll down?", Kind.Rewritten, "can you scroll down?");
Check("Search. Search YouTube for cat videos.", Kind.Rewritten, "search YouTube for cat videos.");
Check("Search search YouTube for cat videos.", Kind.Rewritten, "search YouTube for cat videos.");
Check("Turn the turn the volume down.", Kind.Rewritten, "turn the volume down.");
Check("Close the close this window.", Kind.Rewritten, "close this window.");
Check("Open my, uh, open my email.", Kind.Rewritten, "open my email.");
Check("Go to go back.", Kind.Rewritten, "go back.");
Check("Go to, go back.", Kind.Rewritten, "go back.");
Check("Scroll, scroll down.", Kind.Rewritten, "scroll down.");
Check("I want to, I want to open Chrome.", Kind.Rewritten, "I want to open Chrome.");
Check("What's the what's the weather tomorrow?", Kind.Rewritten, "what's the weather tomorrow?");
Check("Send a send a message to Maria.", Kind.Rewritten, "send a message to Maria.");
Check("Remind me to remind me to call Maria.", Kind.Rewritten, "remind me to call Maria.");
Check("Set a timer for set a timer for ten minutes.", Kind.Rewritten, "set a timer for ten minutes.");
Check("Can you open my, um, open my email?", Kind.Rewritten, "can you open my email?");
Check("Go to the, go to the next tab.", Kind.Rewritten, "go to the next tab.");
foreach (string s in new[]{"Scroll down, scroll down.", "Open Word, open WordPad.", "Search for search engines", "Open the calculator, open the browser.", "Open the open office document", "Type the, type the best one", "Write write hello", "Go to Google, go to YouTube", "Close the tab, close the window", "Turn it on, turn it up", "Undo, undo that", "Click next, click next", "Next, next tab", "Delete this, delete that.", "Write to Maria, write to John", "Search for to be or not to be", "Close the tab with the close button"})
    Check(s, Kind.Same);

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
// "For me" is no name that could be replaced.
Check("tap courses for me, hmm no, documents", Kind.Rewritten, "tap documents");
Check("open my podcasts for me, I mean updates", Kind.Rewritten, "open my updates");
Check("hit windows, I mean credits", Kind.Rewritten, "hit credits");
Check("press audio for me, hmm no, memory", Kind.Rewritten, "press memory");
Check("jump to updates, no wait, drive", Kind.Rewritten, "jump to drive");
Check("press the save button, I mean print", Kind.Rewritten, "press the print");
Check("open the settings for me", Kind.Same);
// The last thing is dropped and the next one is asked for.
Check("never mind, close it", Kind.Replace, "close it");
Check("actually, never mind. Close it.", Kind.Replace, "Close it.", "open Notepad");
Check("oh never mind, open Word", Kind.Replace, "open Word", "open Notepad", true);
Check("no don't, just minimize Spotify", Kind.Replace, "minimize Spotify", "close Spotify");
Check("no, on Tuesday", Kind.Same, "no, on Tuesday", "search Google for running shoes");
Check("no, tomorrow", Kind.Replace, "search Google for weather tomorrow", "search Google for weather today");
Check("not lion, tiger", Kind.Replace, "search YouTube for tiger videos", "search YouTube for lion videos");
Check("never mind and close Word", Kind.Replace, "close Word");
Check("scratch that, open Excel", Kind.Replace, "open Excel", "open Word", true);
Check("never mind", Kind.Withdrawn, "", "open Word", true);
Check("play Nevermind, the album", Kind.Same);
foreach (string s in new[]{"never mind, I don't want to close it", "never mind, I'll close it", "never mind, closing it", "never mind, please don't close it", "never mind, can you not close it"})
    Check(!SpokenRepair.Resolve(s, "open Word").Text.StartsWith("close", StringComparison.OrdinalIgnoreCase) ? "ok" : s, Kind.Same);
// Why something may close is not part of the request.
Check("close this tab, I don't need it anymore", Kind.Rewritten, "close this tab");
Check("search for close friends, I don't need them", Kind.Same);
Check("type close this tab, I don't need it", Kind.Same);

// "Make it bigger" is a second request, not another name for the first one.
foreach (string s in new[]{"open Notepad, make it bigger and turn the volume down", "open Word, make it full screen", "play some jazz, make it louder",
    "play some jazz, make it a little quieter", "open Notepad, make it bigger", "open the calculator and make it smaller", "write an email to Tom, make it friendly",
    "open Chrome, make that full screen", "open Paint, make it half the screen", "play the next video, make it go faster",
    "open Notepad, make it wider and scroll down", "open Word, make it full screen and type hello"})
    Check(s, Kind.Same);

foreach (string s in new[]{"wake me at six, make it half past six"})
    if (SpokenRepair.Resolve(s) is not {Kind: Kind.Rewritten} t || !t.Text.Contains("half")) { failed++; Console.WriteLine("FAIL still a correction: " + s + " became " + SpokenRepair.Resolve(s)); }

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
// "Don't, just" never lets a close or a delete through, also not as the second half.
foreach (string s in new[]{"don't, just minimize Spotify and close Chrome", "don't, just minimize Spotify, then delete the file", "don't, just move it to the trash", "don't, just hide it and empty the recycle bin"})
    Check(s, Kind.Same, "", "close Spotify");
Check("don't, just minimize Spotify", Kind.Replace, "minimize Spotify", "close Spotify");
Check("not lion, tiger", Kind.Same, "", "search for dandelion tea");
Check("not lion, tiger", Kind.Replace, "search for sea tiger and tiger cub", "search for sea lion and lion cub");

// Corrections in the middle: a time, a day, a place, an opposite, a name. Compared without capitals and punctuation.
void Middle(string said, string meant)
{
    static string Plain(string s) => string.Join(' ', new string(s.ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    var turn = SpokenRepair.Resolve(said); count++;
    string got = turn.Kind is Kind.Withdrawn ? "" : turn.Kind is Kind.Unclear ? "?" : turn.Text;
    if (Plain(got) == Plain(meant) && (meant != "?" || got == "?")) return;
    failed++; Console.WriteLine($"FAILED: {said} -> {turn.Kind}: {turn.Text} (meant {meant})");
}
Middle("Wake me up at seven, no, at eight.", "Wake me up at eight");
Middle("Set an alarm for 6 a.m., sorry, 7 a.m.", "Set an alarm for 7 a.m.");
Middle("Remind me on Monday, I mean Tuesday, to call the bank.", "Remind me on Tuesday to call the bank");
Middle("Remind me tonight, no wait, tomorrow morning, to water the plants.", "Remind me tomorrow morning to water the plants");
Middle("Move this file to my desktop, no, to my documents.", "Move this file to my documents");
Middle("Save it in downloads, I mean in pictures.", "Save it in pictures");
Middle("Turn off Wi-Fi, no, Bluetooth.", "Turn off Bluetooth");
Middle("Turn on the night light, no wait, dark mode.", "Turn on the dark mode");
Middle("Turn Bluetooth on, no, off.", "Turn Bluetooth off");
Middle("Make the text bigger, no, smaller.", "Make the text smaller");
Middle("Make it louder, I mean quieter.", "Make it quieter");
Middle("Make the window wider, sorry, narrower.", "Make the window narrower");
Middle("Find flights to Madrid, I mean Barcelona.", "Find flights to Barcelona");
Middle("Search for hotels in Berlin, no wait, Hamburg.", "Search for hotels in Hamburg");
Middle("How long is the drive from Boston to Chicago, sorry, Detroit?", "How long is the drive from Boston to Detroit");
Middle("What time is it in Tokyo, no, Seoul?", "What time is it in Seoul");
Middle("Open the pictures folder, no, videos.", "Open the videos folder");
Middle("Go to the settings page, no, profile.", "Go to the profile page");
Middle("Open Chrome, no wait, Edge, and go to Gmail.", "Open Edge, and go to Gmail");
Middle("Play jazz, no, rock, and turn the volume up.", "Play rock, and turn the volume up");
Middle("Open Word, no, Excel and make a new sheet.", "Open Excel and make a new sheet");
Middle("Close Word, no, Excel.", "Close Excel");
Middle("Click the red button, no, the green one.", "Click the green one");
Middle("Mute the sound, actually, next song.", "next song");
Middle("Open Notepad, type hi there, no wait, type bye.", "Open Notepad, type bye");
Middle("Scroll down three pages, no, two.", "Scroll down two pages");
Middle("Show me the photos from Monday, no, from Sunday.", "Show me the photos from Sunday");
Middle("Send this to Maria, sorry, to Marta.", "Send this to Marta");
Middle("Set the brightness to 80, no, 60 percent.", "Set the brightness to 60 percent");
Middle("Go back, no, forward.", "Go forward");
Middle("Press Enter, no, Escape.", "Press Escape");
Middle("Copy this to my folder, no, to the desktop.", "Copy this to the desktop");
Middle("Play No, No, No by Dawn Penn.", "Play No, No, No by Dawn Penn.");
Middle("Type I'm coming at five, no, six.", "Type I'm coming at five, no, six.");
Middle("Text Anna I'll be there at five, no, at six.", "Text Anna I'll be there at five, no, at six.");
Middle("Is it on Monday, or no, on Tuesday?", "Is it on Tuesday");
Middle("Search for yes or no questions.", "Search for yes or no questions.");
Middle("There is no meeting on Monday.", "There is no meeting on Monday.");
Middle("I told him at five, no, wait, that was yesterday.", "I told him at five, no, wait, that was yesterday.");
Middle("Turn it on, no, I'll do it.", "?");
Middle("Open Paris, Texas, no, Wings of Desire.", "Open Wings of Desire");
Middle("Remind me at nine, sorry, at ten, to take my pills.", "Remind me at ten to take my pills");
Middle("Remind me on Friday, no wait, on Saturday, to buy milk.", "Remind me on Saturday to buy milk");
Middle("Set a timer for five minutes, no, ten minutes.", "Set a timer for ten minutes");
Middle("Turn off the lights, no, the TV.", "Turn off the TV");
Middle("Enable airplane mode, I mean battery saver.", "Enable battery saver");
Middle("Make this window smaller, no wait, bigger.", "Make this window bigger");
Middle("Turn the sound up, no, down.", "Turn the sound down");
Middle("Turn dark mode off, sorry, on.", "Turn dark mode on");
Middle("Directions from Vienna to Salzburg, I mean Innsbruck.", "Directions from Vienna to Innsbruck");
Middle("Show me hotels in Rome, or rather Florence.", "Show me hotels in Florence");
Middle("Search YouTube for guitar lessons, no wait, piano lessons, and open the first one.", "Search YouTube for piano lessons, and open the first one");
Middle("Email this to Peter, no, to Paul.", "Email this to Paul");
Middle("Move the window to the left, no, to the right.", "Move the window to the right");
Middle("Open the settings app, no, calculator.", "Open the calculator app");
Middle("Open my music folder, I mean pictures.", "Open my pictures folder");
Middle("Open Excel, no wait, Word, and write a letter.", "Open Word, and write a letter");
Middle("Click on the first link, no, the second one.", "Click on the second one");
Middle("Press Tab, no wait, Enter.", "Press Enter");
Middle("Open Firefox, no, Chrome, no, Edge.", "Open Edge");
Middle("Translate no into Spanish.", "Translate no into Spanish.");
Middle("Play the song Wait by Maroon 5.", "Play the song Wait by Maroon 5.");
Middle("Search for songs from Prince, no Michael Jackson.", "Search for songs from Michael Jackson");
Middle("Book a table for two, no kids.", "Book a table for two, no kids.");
Middle("Turn on the subtitles, no sound.", "Turn on the subtitles, no sound.");
Middle("Search for recipes with chicken, no nuts.", "Search for recipes with chicken, no nuts.");
Middle("Find a hotel in Paris, no smoking.", "Find a hotel in Paris, no smoking.");
Middle("Turn it up, wait, turn it down.", "turn it down");
Middle("Open the file, wait five seconds, and close it.", "Open the file, wait five seconds, and close it.");
Middle("Click Save, wait, then close it.", "Click Save and then close it");
Middle("Get me directions to the airport, no wait, to the train station.", "Get me directions to the train station");
Middle("Set the alarm for half past six, no, seven.", "Set the alarm for seven");
Middle("Remind me next Monday, no, next Wednesday, about the dentist.", "Remind me next Wednesday about the dentist");
Middle("Schedule a call with Tom on Thursday, I mean Friday.", "Schedule a call with Tom on Friday");
Middle("What's the weather tomorrow, no, on Sunday?", "What's the weather on Sunday");
Middle("Put this in the folder called work, no, in the one called home.", "Put this in the one called home");
Middle("Share this with Lisa, sorry, with Laura.", "Share this with Laura");
Middle("Drag this to the left side, no, to the right side.", "Drag this to the right side");
Middle("Search Amazon for a keyboard, I mean a mouse.", "Search Amazon for a mouse");
Middle("Look up flights from London to Oslo, no, Stockholm.", "Look up flights from London to Stockholm");
Middle("Make the font larger, no, smaller.", "Make the font smaller");
Middle("Turn the brightness down, wait, no, up.", "Turn the brightness up");
Middle("Disable notifications, no wait, Bluetooth.", "Disable Bluetooth");
Middle("Switch to the second tab, no, the third one.", "Switch to the third tab");
Middle("Open Outlook, sorry, Teams, and start a meeting.", "Open Teams, and start a meeting");
Middle("Close this tab, no, this window.", "Close this window");
Middle("Show me restaurants near me, no, coffee shops.", "Show me coffee shops");
Middle("Play something relaxing, no, something upbeat.", "Play something upbeat");
Middle("Rename this file to budget, no, to invoice.", "Rename this file to invoice");
Middle("Print two copies, I mean three.", "Print three copies");
Middle("Set a timer for ten, no, fifteen minutes.", "Set a timer for fifteen minutes");
Middle("Zoom in, no, zoom out.", "zoom out");
Middle("Open the pictures folder, wait, no, the videos folder.", "Open the videos folder");
Middle("Take a screenshot, no wait, record the screen.", "record the screen");
Middle("Click cancel, no, click okay.", "click okay");
Middle("Send the photo to Mike, no wait, to Dad, and close the window.", "Send the photo to Dad, and close the window");
Middle("Delete this file, no, don't.", "");
Middle("Move the meeting from Monday to Tuesday, no, Wednesday.", "Move the meeting from Monday to Wednesday");
Middle("How far is it from Paris to Lyon, I mean Nice?", "How far is it from Paris to Nice");
Middle("Who won the game yesterday, sorry, today?", "Who won the game today");
Middle("Turn off Bluetooth and Wi-Fi, no, only Bluetooth.", "Turn off Bluetooth");
Middle("Say no to the meeting on Monday, no, on Tuesday.", "Say no to the meeting on Monday, no, on Tuesday.");
Middle("Write I like cats, no, dogs.", "Write I like cats, no, dogs.");
Middle("Search for Wait Wait Don't Tell Me.", "Search for Wait Wait Don't Tell Me.");
Middle("Open No Country for Old Men on Netflix.", "Open No Country for Old Men on Netflix.");
Middle("Play Sorry by Justin Bieber.", "Play Sorry by Justin Bieber.");
Middle("Search for what does no cap mean.", "Search for what does no cap mean.");
Middle("What does I mean to say mean in German?", "What does I mean to say mean in German?");
Middle("Play Rather Be, actually, by Clean Bandit.", "Play Rather Be by Clean Bandit");
Middle("Turn on Do Not Disturb, actually, for an hour.", "Turn on Do Not Disturb for an hour");
Middle("Open Chrome, no wait, open Spotify.", "open Spotify");
Middle("Open Chrome no wait open Spotify", "open Spotify");
Middle("Open Chrome, no, Spotify.", "Open Spotify");
Middle("Open Chrome, I mean Spotify.", "Open Spotify");
Middle("Open Chrome, sorry, Edge.", "Open Edge");
Middle("Set the volume to fifty, no, thirty percent.", "Set the volume to thirty percent");
Middle("Set the volume to 50, no 30 percent.", "Set the volume to 30 percent");
Middle("Turn the volume up, no, down.", "Turn the volume down");
Middle("Turn it up, I mean down.", "Turn it down");
Middle("Search YouTube for cats, no, dogs.", "Search YouTube for dogs");
Middle("Search YouTube for cat videos, no wait, dog videos.", "Search YouTube for dog videos");
Middle("Search Google for, um, cheap flights to Paris, I mean Rome.", "Search Google for cheap flights to Rome");
Middle("Go to the second tab, no, the third.", "Go to the third tab");
Middle("Go to the second tab, no the third one.", "Go to the third tab");
Middle("Close this tab, actually no, leave it.", "");
Middle("Close Chrome, wait, no, don't.", "");
Middle("Open Notepad and type hello, no, type goodbye.", "Open Notepad and type goodbye");
Middle("Open Notepad, no actually open Word and type hello.", "open Word and type hello");
Middle("Play the first video, no, the second one.", "Play the second video");
Middle("Set a timer for ten minutes, no, make that fifteen.", "Set a timer for fifteen minutes");
Middle("Set a timer for ten minutes, sorry, fifteen minutes.", "Set a timer for fifteen minutes");
Middle("Remind me at five, no, six, to call mom.", "Remind me at six to call mom");
Middle("Remind me tomorrow, no, on Friday to pay rent.", "Remind me on Friday to pay rent");
Middle("Scroll down, no, up.", "Scroll up");
Middle("Scroll down, wait, up.", "Scroll up");
Middle("Move this window to the left, no, right.", "Move this window to the right");
Middle("Move this window to my left screen, I mean my right screen.", "Move this window to my right screen");
Middle("Click Save, no, Save as.", "Click Save as");
Middle("Click on settings, no wait, on profile.", "Click on profile");
Middle("Open the downloads folder, no, documents.", "Open the documents folder");
Middle("Open my documents, or no, my pictures.", "Open my pictures");
Middle("Send an email to Anna, no, to Maria.", "Send an email to Maria");
Middle("Open YouTube and search for cooking, no, baking.", "Open YouTube and search for baking");
Middle("Open YouTube, search for pasta, no wait, pizza, and play the first one.", "Open YouTube, search for pizza, and play the first one");
Middle("Turn on Bluetooth, no, Wi-Fi.", "Turn on Wi-Fi");
Middle("Turn on Bluetooth, no, turn it off.", "Turn off Bluetooth");
Middle("Make it brighter, no, darker.", "Make it darker");
Middle("Pause the music, actually, next song.", "next song");
Middle("Zoom in, no, out.", "Zoom out");
Middle("Open Spotify, scratch that, open YouTube.", "open YouTube");
Middle("Open Discord, never mind.", "");
Middle("What's the weather in Paris, I mean London?", "What's the weather in London");
Middle("Open Chrome, or rather Firefox.", "Open Firefox");
Middle("Open Chrome, not Chrome, Edge.", "Open Edge");
Middle("Delete the first file, no, the last one.", "Delete the last file");
Middle("Tell Anna no, I can't come to the party.", "Tell Anna no, I can't come to the party.");
Middle("Send Peter a message saying no, not today.", "Send Peter a message saying no, not today.");
Middle("Email Tom that I mean Tuesday, not Monday.", "Email Tom that I mean Tuesday, not Monday.");
Middle("Reply to Lisa, sorry, I'm late.", "Reply to Lisa, sorry, I'm late.");
Middle("Set a reminder for Friday that says no, thanks.", "Set a reminder for Friday that says no, thanks.");
Middle("Delete all files from Monday, no, from Tuesday.", "Delete all files from Tuesday");
Middle("Empty the recycle bin, no, wait.", "");
Middle("Send it to Anna, no, to everyone.", "Send it to everyone");
Middle("Send it to Anna, actually, to Maria too.", "Send it to Anna, actually, to Maria too.");
Middle("Close the window, no, it's cold in here.", "?");
Middle("Set the volume to thirty, no, that's too loud.", "?");
Middle("Find a flight to Rome, no, Anna wants to go to Venice.", "?");
Middle("Create a list called yes, no, maybe.", "Create a list called yes, no, maybe.");
Middle("Create a folder named Wait, Actually.", "Create a folder named Wait, Actually.");
Middle("Turn it off, on, off.", "Turn it off, on, off.");
Middle("Remind me to tell Tom no, on Monday.", "Remind me to tell Tom no, on Monday.");
Middle("Buy tickets to Berlin, no, to Munich, for two people.", "Buy tickets to Munich for two people");
Middle("Send ten dollars to Anna, no, to Maria.", "Send ten dollars to Maria");
Middle("Send this to Anna and Maria, no, to Peter.", "Send this to Peter");
Middle("Send this to Anna at work, no, at home.", "Send this to Anna at home");
Middle("Search for the movie Sorry, Wrong Number.", "Search for the movie Sorry, Wrong Number.");
Middle("Play Hold On, We're Going Home.", "Play Hold On, We're Going Home.");
Middle("Play Wait, by M83.", "Play Wait, by M83.");
Middle("Text Bob at five, no, six.", "Text Bob at five, no, six.");
Middle("Rename it to draft two, no, draft three.", "Rename it to draft three");

// Taken back stays taken back, and what isn't a correction starts nothing else.
foreach (string said in new[] { "Delete the file, wait a second, don't.", "Delete that, wait a moment, never mind.", "Send it, wait a second, cancel that.", "Close the window, wait a second, not that one.", "Send it to Anna, no rush, actually don't.", "Delete the photos, no pets, forget it.", "Delete it, no problem, never mind." }) Middle(said, "");
Middle("Delete the file, wait until tomorrow.", "?");
foreach (string said in new[] { "Send an email to Anna saying I'm coming on Monday, sorry, on Tuesday.", "Email Anna that the party is at five, no, at six.", "Comment great work on Monday, no, on Tuesday.", "Open the file, wait five seconds, and close it." }) Middle(said, said);
foreach (string said in new[] { "Open Notepad and type meet me at five, no, at six.", "Turn on Bluetooth, no need.", "Turn off the Wi-Fi, sorry about that.", "Turn on the lights, wait, why?", "Send the photo to Anna, wait, to whom?", "Save the file, wait, add a title." })
{
    var turn = SpokenRepair.Resolve(said); count++;
    if (turn.Kind is Kind.Same or Kind.Unclear) continue;
    failed++; Console.WriteLine($"FAILED: {said} -> {turn.Kind}: {turn.Text} (meant no other target)");
}
Middle("Send the file to Tom, hold on, don't send it.", "");
Middle("Send it to Anna, no, to Maria, no, don't.", "");
Middle("Turn on Bluetooth, no, Wi-Fi, never mind.", "");
Middle("Delete all mails from Tom, no, from Anna, wait, leave them.", "?");
Middle("Buy the red shoes, no, the blue ones, wait, forget it.", "");
Middle("Send Anna the file, no worries.", "Send Anna the file, no worries.");
Middle("Turn off the PC at ten, no, at eleven.", "Turn off the PC at eleven");
Middle("Remind me at five, no, six, no, forget it.", "");
Middle("Turn on Bluetooth, no, thanks.", "?");
Middle("Send an email to Anna about the party on Monday, no, on Tuesday.", "Send an email to Anna about the party on Monday, no, on Tuesday.");

// What can't be taken back never goes on beside the order that replaces it.
Middle("Send the email, no, open Spotify.", "open Spotify");
Middle("restart the computer, actually, open Notepad", "open Notepad");
Middle("empty the recycle bin, no, close Chrome", "close Chrome");
Middle("buy the ticket, wait, close the tab", "close the tab");
foreach (string s in new[]{"send a message hello, no, open the door", "send the message no open the door", "send the email, no, send it tomorrow", "send the email, no, delete it"}) Middle(s, s);

Console.WriteLine($"{count - failed} of {count} passed");
return failed == 0 ? 0 : 1;
