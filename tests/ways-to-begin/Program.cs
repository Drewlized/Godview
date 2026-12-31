using DrewOrbit;
// How requests begin when people talk, and how the careful reading writes GODVIEW's name.
// The first group came out of the real Parakeet model with 18 synthetic voices each.
int bad = 0, count = 0;
void Is(string said, string want)
{
    count++;
    string got = AssistantAddress.Body(said).Trim();
    if (got.TrimEnd('.', '!', '?').Equals(want, StringComparison.OrdinalIgnoreCase)) return;
    bad++; Console.WriteLine($"FAIL «{said}» gave «{got}», wanted «{want}»");
}
foreach (var name in new[] { "Godview", "Godview,", "God View", "God view.", "God View,", "God Views", "God's view", "Godgyu", "God you", "God, you", "God's you", "Hey Godview,", "Hey, Godview,",
    "Hey God View", "A God view", "Tay God View", "Hay God view,", "Okay Godview.", "Okay, God View,", "Good view,", "Got view", "Orbit," })
{
    Is(name + " open Notepad.", "open Notepad");
    Is(name + " scroll down.", "scroll down");
    Is(name + " stop.", "stop");
}
// The name as both readers wrote it on Windows and for synthetic voices.
foreach (var name in new[] { "BALVIEU", "PARDIEU", "GUARD YOU", "Bot View,", "Card you", "Got you", "Got you.", "Guard View", "Go on view", "Gone view", "Gaudi,", "Gone you" })
{
    Is(name + " open Notepad.", "open Notepad");
    Is(name + " scrolled down.", "scroll down");
    Is(name + " search for cheap flights.", "search for cheap flights");
    foreach (var risky in new[] { "close this tab.", "closed this tab.", "delete the file.", "don't open it.", "is open." }) Is(name + " " + risky, (name + " " + risky).TrimEnd('.'));
}
Is("Got you. Open up pet.", "Open up pet");
Is("God View switched to Chrome.", "switch to Chrome");
Is("Guard View paused the video.", "pause the video");
Is("Godview opens Spotify", "open Spotify");
Is("God view go backs", "go back");
Is("God view open a new tabs.", "open a new tab");
foreach (var name in new[] { "Godview", "God View.", "God View,", "A God view" })
{
    Is(name + " don't close this tab.", "don't close this tab");
    Is(name + " close this tab.", "close this tab");
    Is(name + " what's on my screen?", "what's on my screen");
}
Is("Godview scrolled down.", "scroll down");
Is("Godview plays some music on YouTube.", "play some music on YouTube");
foreach (var start in new[] { "Come on,", "Come on", "Come on.", "Come on, come on,", "Come on man,", "Okay, come on,", "Dude,", "Bro", "Yo", "Listen,", "I said", "I told you to", "Oh my god,", "Oh my God", "Jesus,",
    "Okay so like", "Can you like", "Could you, like,", "Hey, come on,", "Come on, Godview,", "Godview, come on,", "Oh my god, Godview," })
{
    Is(start + " scroll down a little bit.", "scroll down a little bit");
    Is(start + " open Notepad.", "open Notepad");
    Is(start + " close this tab.", "close this tab");
    Is(start + " stop.", "stop");
}
foreach (var start in new[] { "Come on,", "Dude,", "I said", "Oh my god,", "Come on, Godview," }) Is(start + " don't close it.", "don't close it");
Is("God, stop.", "stop");
Is("Dude, what is on my screen?", "what is on my screen");
Is("Come on, search for what is love.", "search for what is love");
// Complaints about what GODVIEW did stay talk. A repeated request is still a request.
foreach (var talk in new[] { "I told you to close it and you closed everything.", "I said close this tab and you closed Chrome.", "I asked you to open Notepad and nothing happened.", "I told you to scroll down, it didn't work.",
    "I told you to delete it three times.", "I told you to close it yesterday.", "Oh my god, close it did nothing.", "Dude, open Notepad isn't working.", "I said open Chrome but you opened Edge.", "Jesus, you closed everything.",
    "I told you to close the tab, not the window, and you still closed it.", "Godview, I told you to close it and you closed everything.", "Come on, you never listen.", "I said close it and it closed the wrong one." })
    Is(talk, talk.TrimEnd('.'));
Is("I said open Chrome and close it.", "open Chrome and close it");
Is("I told you to open Notepad already.", "open Notepad already");
Is("Dude, tell me what you see.", "tell me what you see");
Is("I said can you open Notepad?", "can you open Notepad");
Is("Come on, can you close this for me?", "can you close this for me");
Is("Oh my god, stop, you closed everything!", "stop");
Is("I told you to stop.", "stop");
Is("I said don't close it.", "don't close it");
Is("Come on, don't you close it.", "Come on, don't you close it");
// What closes Settings.
foreach (var (said, asks) in new[] { ("new tab", true), ("mute", true), ("refresh the page", true), ("what time is it", true), ("minimize Chrome", true), ("turn on bluetooth", true), ("skip this song", true), ("next video", true), ("set a timer for ten minutes", true),
    ("remind me to call mom", true), ("don't close it", false), ("no", false), ("you closed everything", false), ("and that was the weather for today", false), ("the president said on Monday", false), ("welcome back to the show", false) })
{
    count++;
    if (AssistantAddress.Asks(said) != asks) { bad++; Console.WriteLine($"FAIL «{said}» asks should be {asks}"); }
}
// Talk stays talk, and nothing risky follows from a word that only sounds like the name.
foreach (var talk in new[] { "God, you close everything.", "God you close this tab.", "God you delete the file.", "God, you never listen.", "God you open too many tabs.", "God, you open everything.", "God you take forever.",
    "God you make me mad.", "God, you open it every time.", "God you don't open it.", "Good view of the lake.", "Good views make me happy.", "Good view, close to the beach.", "Oh my god that is loud.", "Oh my God.", "Come on.", "God, this is slow.",
    "God open that door for me.", "God bless you.", "Thank God you stopped.", "God stops for nobody.", "The God view is open.", "I said that yesterday.", "I said unmute", "Man, that is good.", "Listen to music.", "Would you like help?",
    "Got you a present.", "Got you.", "Card you.", "Bot view.", "Guard your open flank.", "Card you can open.", "Card you open the box with.", "Card you opened yesterday.", "Got you open tickets for tonight.", "Guard you with my life.",
    "Good view opens up at the top.", "God, you scroll all day.", "Go view open requests.", "Could you believe that?", "But you open the shop at nine.", "Godview opens slowly.", "Godview closed this tab.", "Card view opens slower than the list.",
    "Can you like this video?", "Dude, turn signals are annoying.", "Come on over.", "Come on Eileen.", "Yo-yo tricks.", "Godview is slow today.", "God view makes it easier.", "Type come on open up.", "He said open Notepad.", "I like Godview." })
    Is(talk, talk.TrimEnd('.', '!', '?'));
Console.WriteLine($"{count - bad} of {count} passed");
return bad;
