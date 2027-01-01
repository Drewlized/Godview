using DrewOrbit;

int cases = 0, abstentions = 0, failed = 0;
void Check(string heard, string? expected, string[] names, bool target = false)
{
    cases++;
    if (expected == null) abstentions++;
    SoundsAlike.Suggestion? Run(IEnumerable<string> choices) =>
        target ? SoundsAlike.FindTarget(heard, choices) : SoundsAlike.Find(heard, choices);
    var actual = Run(names);
    if (actual?.Name != expected || actual != Run(names.Reverse()) ||
        actual is not null && (!actual.RequiresConfirmation || actual.Confidence is not (> 0 and < 1)))
    {
        failed++;
        Console.WriteLine($"{heard} [{string.Join(", ", names)}] expected {expected ?? "nothing"}, got {actual?.ToString() ?? "nothing"}");
    }
}

// Different snapshots of open apps, installed titles, actions and visible controls.
(string Heard, string Name)[] examples = [
    ("open spotiffy", "Spotify"), ("open spatifie", "Spotify"), ("launch note bad", "Notepad"),
    ("switch to note pat", "Notepad"), ("open crome", "Chrome"), ("open krome", "Chrome"),
    ("launch thiscord", "Discord"), ("switch to dis kord", "Discord"), ("launch teems", "Teams"),
    ("open ex sell", "Excel"), ("open kalkulator", "Calculator"), ("switch to calculater", "Calculator"),
    ("open calender", "Calendar"), ("close out looke", "Outlook"), ("open fotoes", "Photos"),
    ("open fone link", "Phone Link"), ("launch fire foks", "Firefox"), ("open fyrefox", "Firefox"),
    ("open wikipidia", "Wikipedia"), ("open net fliks", "Netflix"), ("launch whats ap", "WhatsApp"),
    ("launch werd pad", "WordPad"), ("restore termenal", "Terminal"), ("open tele gramme", "Telegram"),
    ("launch reddet", "Reddit"), ("open git hab", "GitHub"), ("open steem", "Steam"),
    ("switch to dropp box", "Dropbox"), ("open slaak", "Slack"), ("launch twich", "Twitch"),
    ("please open the snipping toal.", "Snipping Tool"), ("open task maneger", "Task Manager"),
    ("open powwer point", "PowerPoint"), ("restore visual studio kode", "Visual Studio Code"),
    ("minimize micro soft edje", "Microsoft Edge"), ("maximize paintt", "Paint"),
    ("open libre offis", "LibreOffice"), ("open blenderr", "Blender"), ("open audasity", "Audacity"),
    ("open thunder berd", "Thunderbird"), ("open battle nett", "Battle Net"), ("launch steem deck", "Steam Deck"),
    ("switch to kwick time", "QuickTime"), ("exit win zipp", "WinZip"), ("quit photo shopp", "Photoshop"),
    ("tap paws", "Pause"), ("click the plai", "Play"), ("press knight", "Night"),
    ("choose rite", "Right"), ("click knead", "Need"), ("select knew", "New"),
    ("press reed", "Read"), ("choose see", "Sea"), ("click loane", "Loan"),
    ("click koat", "Coat"), ("press knight light", "Night Light"), ("select week", "Weak"),
    ("tap sail", "Sale"), ("select main", "Mane"), ("tap plane", "Plain"),
    ("click sun dae", "Sunday"), ("press kawl", "Call"), ("tap weigh", "Way"),
    ("choose pale", "Pail"), ("press floate", "Float"), ("select lain", "Lane"),
    ("choose meet", "Meat"), ("select reel", "Real"), ("choose stak", "Stack"),
    ("click heel", "Heal"), ("click tabble", "Table"), ("tap setings", "Settings"),
    ("click previus", "Previous"), ("tap forwerd", "Forward"), ("press rewinde", "Rewind"),
    ("tap vollume", "Volume"), ("click optiuns", "Options"), ("select privasy", "Privacy"),
    ("click profyle", "Profile"), ("press downlode", "Download"), ("tap uplode", "Upload"),
    ("click submitt", "Submit"), ("press deleat", "Delete"), ("tap chekk out", "Check Out"),
    ("click publissh", "Publish"), ("press purchese", "Purchase"), ("tap removve", "Remove"),
    ("tap sendd now", "Send Now"), ("click endd task", "End Task"), ("press cloze", "Close"),
    ("choose displayy", "Display"), ("click reffresh", "Refresh"), ("press faverites", "Favorites"),
    ("press eddit", "Edit"), ("click insett", "Inset"), ("tap conekt", "Connect"),
    ("click desconect", "Disconnect"), ("choose advansed", "Advanced"), ("click preveew", "Preview"),
    ("click openn", "Open"), ("tap resett", "Reset"), ("tap un mutee", "Unmute")
];
foreach (var (heard, name) in examples)
    Check(heard, name, ["Chat", "Format", name, "Music", "Record", "Archive"]);

foreach (string words in new[] {
    "stop", "stop it", "please stop", "cancel", "halt", "abort", "enough", "wait", "kill that",
    "don't open spotiffy", "never open spotiffy", "open not spotiffy", "please don't launch spotiffy",
    "open spotiffy then exit", "open spotiffy or something", "open spotiffy and steem", "no open spotiffy",
    "open spotiffy instead", "open spotiffy?", "open 'spotiffy'", "open “spotiffy”", "open spotiffy! stop",
    "type spotiffy", "search spotiffy", "find spotiffy", "say spotiffy", "dictate spotiffy",
    "write spotiffy", "spell spotiffy", "what is spotiffy", "spotiffy", "paws", "note bad",
    "I might open spotiffy", "how to open spotiffy", "I said click paws", "click stop", "press yes",
    "open spotify", "click pause", "open note pad", "launch chrome", "open my mail", "open windows",
    "open the door", "open notes", "open the next file", "open a new tab", "click it", "open this",
    "open the browser", "close that window", "click the first one", "open the last page", "click 3",
    "open chrome 2", "open c++", "open C#", "click zoom +", "click zoom -", "click %", "",
    "open", "open abc", "open note/bad", "open spotiffy\nclick paws", "open " + new string('a', 121)
})
    Check(words, null, ["Spotify", "Pause", "Notepad", "Chrome", "Nootes", "Dor", "Windoes", "Stop", "Yes"]);

Check("open fore", null, ["Four", "For"]);
Check("open steem", null, ["Steam", "STEAM"]);
Check("open crome", null, ["Chrome", "Chrome"]);
Check("click plaie", null, ["Play", "Plei"]);
Check("press knight", null, ["Night", "NighT"]);
Check("open teems", null, ["Teams", "Teems"]);
Check("open reds", null, []);
Check("open note bad", null, ["Notepad++"]);
Check("open spotiffy", null, ["Spotify 2"]);
Check("click cut", null, ["Cat", "Cute"]);
Check("click bit", null, ["Bite"]);
Check("click sand", null, ["Send"]);
Check("click mute", null, ["Unmute"]);
Check("click connect", null, ["Disconnect"]);
Check("press pay", null, ["Play"]);
Check("press gate", null, ["Get"]);
Check("click save", null, ["Safe"]);
Check("click sell", null, ["Seal"]);
Check("press knit", null, ["Knight"]);
Check("click sit", null, ["Set"]);
Check("paws", "Pause", ["Pause", "Play"], true);
Check("note bad", "Notepad", ["Notepad", "Notebook"], true);
Check("cancel", null, ["Kancel"], true);
Check("stop", null, ["Stopp"], true);
Check("wait", null, ["Weight"], true);
Check("type", null, ["Typpe"], true);
Check("knight", null, ["Night", "Nite"], true);
Console.WriteLine($"{cases - failed}/{cases} cases passed ({abstentions} expected abstentions), each in both candidate orders.");
return failed == 0 ? 0 : 1;
