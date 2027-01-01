using DrewOrbit;

const string expected="https://www.facebook.com/";
var log=new List<string>();
var attempt=new SiteLaunch(log.Add);
void Check(bool ok){
    if(!ok)throw new Exception(string.Join(", ",log));
}
Check(attempt.Timeout().Contains("visible browser"));
attempt.BrowserSeen();
Check(!attempt.Matches(expected,"unreadable"));
Check(attempt.Timeout().Contains("read a page address"));
foreach(string address in new[]{"http://facebook.com","https://facebook.com.invalid","https://facebook.com:444","https://secret@facebook.com"})
    Check(!attempt.Matches(expected,address));
Check(attempt.Timeout().Contains("confirm the requested site"));
for(int i=0;i<32;i++)Check(attempt.Matches(expected,"https://facebook.com/private"));
Check(attempt.Timeout().Contains("expected display"));
attempt.LostFocus();
Check(!attempt.Matches(expected,""));
Check(attempt.Timeout().Contains("lost focus"));
Check(log.SequenceEqual(new[]{"site timeout Waiting","site observed Browser","site timeout Browser",
    "site observed Address","site timeout Address","site observed Destination","site timeout Destination",
    "site observed FocusLost","site timeout FocusLost"}));
Check(!Desktop.LaunchHost(expected+"help",expected+"helper"));
Check(Desktop.LaunchHost(expected+"help",expected+"help/topic"));
Console.WriteLine("PASS site launch diagnostics, bounded trace and destination checks");
var timeouts=log.Where(s=>s.StartsWith("site timeout ")).Select(ActivitySummary.Describe).ToArray();
Check(timeouts.All(s=>s.Length>0) && timeouts.Distinct().Count()==5);
Check(ActivitySummary.Describe("click destination verified")=="Verified the linked page");
Check(ActivitySummary.Describe("click destination unconfirmed").Contains("Couldn’t confirm"));
Check(ActivitySummary.Describe("click input returned").Contains("unverified"));
Check(ActivitySummary.Describe("site timeout Address https://private.invalid")=="");
Check(ActivitySummary.Describe("request")=="Request started");
Console.WriteLine("PASS five timeout explanations, sent versus verified, unmatched and existing events");

string[] outcomes=[
    "focus verified","focus unavailable","focus choice required","focus launch requested","focus cancelled","focus deferred",
    "scroll verified","scroll unconfirmed","scroll unavailable","scroll cancelled","scroll deferred",
    "control planning timed out","control queue cleared","echo quiet playback",
    "thumbnail timed out","thumbnail matched","thumbnail not matched","request timed out"
];
var descriptions=outcomes.Select(ActivitySummary.Describe).ToArray();
Check(descriptions.All(s=>s.Length>0) && descriptions.Distinct().Count()==outcomes.Length);
Check(outcomes.All(s=>ActivitySummary.Describe(s+" Private title")==""));
Check(ActivitySummary.Describe("scroll unconfirmed").Contains("Couldn’t confirm"));
Check(ActivitySummary.Describe("focus launch requested").StartsWith("Asked Windows"));
Console.WriteLine("PASS distinct activity summaries for focus, scroll, control, echo and thumbnails");
