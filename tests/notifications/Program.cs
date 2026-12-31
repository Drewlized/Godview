using DrewOrbit;
// Requests about notifications in people's own words, talk that must do nothing, and codes that must never be said. Nothing on this computer is read.
int failed=0,passed=0;void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
var now=new DateTimeOffset(2026,12,31,14,0,0,TimeSpan.Zero);
NotesRequest? Read(string q,bool recent=true)=>NotesRequest.Read(q,recent,t=>DelayRequest.QuietUntil(t,now,TimeZoneInfo.Utc));
string Short(NotesRequest? r)=>r==null?"":r.Kind.ToString().ToLowerInvariant()+(r.App==""?"":":"+r.App);
string dir="";for(var d=new DirectoryInfo(AppContext.BaseDirectory);d!=null && dir=="";d=d.Parent)if(Directory.Exists(Path.Combine(d.FullName,"tests","notifications")))dir=Path.Combine(d.FullName,"tests");
foreach(string file in args.Length>0?args:["open.tsv","closed.tsv"]){
    int right=0,n=0,wrong=0;
    foreach(string line in File.ReadLines(Path.Combine(dir,"notifications",file))){var c=line.Split('\t');n++;string got=Short(Read(c[0]));if(got==c[1])right++;else{if(got!="")wrong++;Console.WriteLine($"  {c[0]} -> \"{got}\", not {c[1]}");}}
    Console.WriteLine($"{file}: {right} of {n} right, {wrong} something else");if(right<n)failed++;
}
foreach(var (q,at) in new[]{("don't disturb me until six","18:00"),("leave me alone for half an hour","14:30"),("no notifications for the next hour","15:00"),("turn on do not disturb till 5 pm","17:00"),("mute my notifications for 20 minutes","14:20"),("do not disturb until tomorrow at 8 am","08:00")})
    Check(Read(q)?.Until?.ToString("HH:mm")==at,q+" "+Read(q)?.Until);
// Only after notifications were read.
foreach(string q in new[]{"clear them","open the last one","dismiss it","wipe those"})Check(Read(q,false)==null,"alone: "+q);
foreach(string q in new[]{"open the last file","clear the cache","open notification settings","how do I turn off notifications","what did he say","the notification was funny","I got a notification from my bank yesterday","don't clear my notifications","clear the table","what was that movie","open the slack channel","send a notification to Sam",
    "leave me alone","keep it quiet","remind me when I get a notification","tell me when a notification comes","what is a push notification service","read the last message","what was that song","she said clear all notifications","never open that notification","why did I get that notification"})
    Check(Read(q) is null,"nothing: "+q+" -> "+Short(Read(q)));
int talk=0;foreach(string list in new[]{"close-name/lines/tv.txt","meant-for-me/lines/unseen-talk.txt","meant-for-me/train/talk.txt","meant-for-me/train/talk-2.txt","meant-for-me/train/tv.txt"})foreach(string q in File.ReadLines(Path.Combine(dir,list))){talk++;if(Read(q,false) is {} r)Check(false,"talk: "+q+" -> "+Short(r));}
Console.WriteLine($"{talk} lines of talk");
// ---- Codes and passwords ----
foreach(var (t,b) in new[]{("Google","G-482913 is your Google verification code."),("Bank","Your code is 48 29 13"),("Sign in","Use 9912 to log in"),("Anna","the wifi password is tulip house"),("Steam","Code: K7RT2"),("Network key","bluehorse"),("Anna","my pin is 4417"),
    ("Ihr Bestätigungscode","773 201"),("Tulip-Regen","is your new password"),("Your password was reset to tulip",""),("Código","tu código es 9917"),("Microsoft","Your one-time passcode is seven seven one"),("Backup","recovery phrase: apple tree sun"),("Card","4111 1111 1111 1111"),
    ("Mail","KQXZPT is your code"),("Your code","KQXZPT"),("App","Enter ABCDEF to sign in"),("App","FB482913 is how you get in"),("Anna","wifi is bluehorse"),("Anna","the login for netflix is maria / sunflower"),("Anna","pw: tulip"),("Bank","Your TAN is KQX"),("Почта","Пароль: tulip"),("Почта","код: 9917"),("Shop","Sign in here: https://shop.example/magic/ab12cd34")}){
    string said=NotesSay.Last(new(1,"Mail",t,b,now),now,"");
    Check(said.Contains("don’t read it out") && !(t+" "+b).Split(' ').Where(w=>w.Any(char.IsDigit) || w is "tulip" or "bluehorse" or "KQXZPT" or "ABCDEF" or "sunflower" or "KQX" or "Tulip-Regen").Any(said.Contains),"secret: "+said);
}
Check(NotesSay.Safe("Parcel","Your order 48291377 arrives in 2027")=="Parcel: Your order (number left out) arrives in 2027","a long number is left out");
Check(NotesSay.Safe("Anna","Dinner at 7? Bring 12 plates")=="Anna: Dinner at 7? Bring 12 plates","ordinary words stay");
Check(NotesSay.Safe("Ben","can you do the code review today")!=null,"a code review is no code");
Check(NotesSay.Safe("Anna","482.913")=="Anna: (number left out)","digits with a dot");
Check(NotesSay.Safe("Shop","See https://shop.example/a1b2")=="Shop: See (a link)","an address is a link");
Check(NotesSay.Safe("Ben","MEETING moved to Friday")!=null && NotesSay.Safe("Slack","Anna is here")!=null,"capitals without a code word stay");
var ok=new Note(9,"Chat","Anna","ok",now);
Check(NotesSay.Shows(ok,["Chat","Anna","ok","5m"]) && !NotesSay.Shows(ok,["Chat","Anna","ok see you"]) && !NotesSay.Shows(ok,["Chat","Annabel","ok"]) && NotesSay.Shows(ok with{Body="one two three"},["Anna","one two","three"]),"whole pieces");
foreach(string q in new[]{"close this alert","dismiss that alert","delete this alert","click the alert","open the alert","what does the alert say","read the alert on the page"})Check(Read(q,false)==null,"an alert on a page: "+q);
foreach(string q in new[]{"close everything","delete everything","close all","clear all"})Check(Read(q)==null,"everything is not only notifications: "+q);
// ---- What is said ----
Note[] notes=[new(1,"Slack","Anna","Lunch?",now.AddMinutes(-9)),new(2,"Discord","Ben","join us",now.AddMinutes(-2)),new(3,"Google Chrome","Shop","Sale",now.AddHours(-3))];
Check(NotesSay.Last(NotesSay.From(notes,"")[0],now,"")=="Discord, 2 minutes ago: Ben: join us.","the newest one: "+NotesSay.Last(NotesSay.From(notes,"")[0],now,""));
Check(NotesSay.From(notes,"slack").Single().Id==1 && NotesSay.From(notes,"chrome").Single().Id==3 && NotesSay.From(notes,"anna").Single().Id==1 && NotesSay.From(notes,"teams").Length==0,"the program or person that was named");
Check(NotesSay.List([],now,"teams")=="There is no notification from teams.","none");
Console.WriteLine($"{passed} passed, {failed} failed");return failed;
