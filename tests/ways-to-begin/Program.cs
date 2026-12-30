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
// Talk stays talk, and nothing risky follows from a word that only sounds like the name.
foreach (var talk in new[] { "God, you close everything.", "God you close this tab.", "God you delete the file.", "God, you never listen.", "God you open too many tabs.", "God, you open everything.", "God you take forever.",
    "God you make me mad.", "God, you open it every time.", "God you don't open it.", "Good view of the lake.", "Good views make me happy.", "Good view, close to the beach.", "Oh my god that is loud.", "Oh my God.", "Come on.", "God, this is slow.",
    "God open that door for me.", "God bless you.", "Thank God you stopped.", "God stops for nobody.", "The God view is open.", "I said that yesterday.", "I said unmute", "Man, that is good.", "Listen to music.", "Would you like help?",
    "Can you like this video?", "Dude, turn signals are annoying.", "Come on over.", "Come on Eileen.", "Yo-yo tricks.", "Godview is slow today.", "God view makes it easier.", "Type come on open up.", "He said open Notepad.", "I like Godview." })
    Is(talk, talk.TrimEnd('.', '!', '?'));
Console.WriteLine($"{count - bad} of {count} passed");
return bad;
