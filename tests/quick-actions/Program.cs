using System;
using System.Globalization;
using System.IO;
using System.Linq;
using DrewOrbit;

var now=new DateTime(2026,12,30,16,24,0);
string? Got(string q)
{
    if(ListAsk.Read(q) is {} l)return $"[list {l.Kind} {(l.Name==""?"-":l.Name)}] {l.Text}".Trim();
    if(QuickPc.Read(q) is {} p)return $"[{p.Kind} {p.Value}{(p.High>0?$" {p.Low}-{p.High}":"")}]";
    return QuickPage.Read(q,now) is {} g?$"[page] {g.Url} | {g.Say}":null;
}
if(args is ["speed",var some]){
    var q=File.ReadLines(some).Take(400).ToArray();
    foreach(int size in new[]{15,1000}){
        System.Text.RegularExpressions.Regex.CacheSize=size;foreach(string x in q)QuickAnswer.Knows(x);
        long t=System.Diagnostics.Stopwatch.GetTimestamp();foreach(string x in q)QuickAnswer.Knows(x);
        Console.WriteLine($"{size}: {System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds/q.Length:0.00} ms a sentence");
    }
    return 0;
}
if(args is ["lines",var file]){
    foreach(string line in File.ReadLines(file)){var w=line.Split('\t');string q=w.Length>2?w[2]:line;
        string? before=QuickAnswer.Read(q,now,TimeZoneInfo.Utc,CultureInfo.InvariantCulture)??QuickAnswer.Machine(q)??(CalendarAnswer.Read(q) is {} c?"[calendar "+c+"]":PageAnswer.Read(q) is {} a?$"[{a.Kind}{(a.Rain?" rain":"")}] {a.Search}":null);
        Console.WriteLine($"{(w.Length>2?w[1]:"")}\t{(before!=null?"known":(Got(q)!=null||QuickFree.Usual(q,now)!=null)?"new":"-")}\t{q}\t{before??Got(q)??(QuickFree.Usual(q,now) is {} same?"[as] "+same:null)}");}
    return 0;
}
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-US");
string Url(string rest)=>"[page] https://"+rest;
void Starts(string q,string want){string got=Got(q)??"nothing";Check(got.StartsWith(want,StringComparison.Ordinal),$"“{q}”: {got}   (wanted {want})");}

// Wednesday, December 30, 2026, 4:24 PM.
foreach(var (q,want) in new(string,string)[]{
    // Lists and notes.
    ("add milk to my shopping list","[list Add shopping] milk"),("Add milk, eggs and bread to the grocery list.","[list Add shopping] milk, eggs and bread"),("put call the bank on my to do list","[list Add to-do] call the bank"),("add call mom to my to-do list for today","[list Add to-do] call mom"),
    ("add to my shopping list: milk, eggs and bread","[list Add shopping] milk, eggs and bread"),("add tent to my camping list","[list Add camping] tent"),("add milk to my list","[list Add -] milk"),("what's on my shopping list","[list Read shopping]"),("read me my to do list","[list Read to-do]"),("what do I have on my packing list","[list Read packing]"),("is milk on my shopping list","[list Has shopping] milk"),
    ("remove milk from my shopping list","[list Remove shopping] milk"),("check milk off my shopping list","[list Remove shopping] milk"),("cross out bread from my shopping list","[list Remove shopping] bread"),("mark laundry as done on my to do list","[list Remove to-do] laundry"),("remove item two from my to do list","[list Remove to-do] item two"),
    ("clear my shopping list","[list Clear shopping]"),("delete my camping list","[list Clear camping]"),("what lists do I have","[list Which -]"),("start a shopping list","[list Create shopping]"),("create a list called Birthday gifts","[list Create birthday gifts]"),
    ("make a note that the garden gate is Blue","[list Add notes] the garden gate is Blue"),("take a note: call Sam","[list Add notes] call Sam"),("note to self, buy stamps","[list Add notes] buy stamps"),("read my notes","[list Read notes]"),("delete my last note","[list Remove notes]"),("delete all my notes","[list Clear notes]"),
    // This PC.
    ("what's my IP address","[fact ip]"),("what is my computer's name","[fact name]"),("what version of windows do I have","[fact windows]"),("how much RAM do I have","[fact ram]"),("what's my memory usage","[fact ram used]"),("what's my CPU usage","[fact cpu used]"),("what processor do I have","[fact cpu]"),("what graphics card is in this pc","[fact gpu]"),
    ("how long has my computer been on","[fact uptime]"),("what's my screen resolution","[fact resolution]"),("what wifi am I connected to","[fact network]"),("am I connected to the internet","[fact online]"),("is my internet working","[fact online]"),("what's my volume","[fact volume]"),
    ("turn on dark mode","[look dark]"),("switch to light mode","[look light]"),("turn off dark mode","[look light]"),("put my computer in dark mode","[look dark]"),("is dark mode on","[look read]"),
    ("open task manager","[tool Task Manager]"),("open the recycle bin","[tool the Recycle Bin]"),("show me the control panel","[tool Control Panel]"),("open device manager","[tool Device Manager]"),
    ("snap this window to the left","[half left]"),("put this window on the right half","[half right]"),("move the window to the left side of the screen","[half left]"),("empty the recycle bin","[tool the Recycle Bin]"),("record my screen","[tool Snipping Tool]"),("start recording my screen","[tool Snipping Tool]"),("run a speed test","[speed ]"),("what's my internet speed","[speed ]"),("how fast is my internet","[speed ]"),
    ("flip a coin","[chance coin]"),("roll a dice","[chance dice 1-6]"),("roll two dice","[chance dice 2-6]"),("roll a d20","[chance dice 1-20]"),("pick a number between one and ten","[chance number 1-10]"),("give me a random number between 5 and 50","[chance number 5-50]"),
    // Pages.
    ("add dentist to my calendar on friday at three",Url("calendar.google.com/calendar/render?action=TEMPLATE&text=Dentist&dates=20270101T150000/20270101T160000")),("schedule a meeting with Anna tomorrow at ten am",Url("calendar.google.com/calendar/render?action=TEMPLATE&text=Meeting%20with%20Anna&dates=20261231T100000/20261231T110000")),
    ("schedule lunch with Sam from 1 to 2:30 pm on January 5",Url("calendar.google.com/calendar/render?action=TEMPLATE&text=Lunch%20with%20Sam&dates=20270105T130000/20270105T143000")),("add Tom's birthday to my calendar on march 3rd",Url("calendar.google.com/calendar/render?action=TEMPLATE&text=Tom%27s%20birthday&dates=20270303/20270304")),
    ("create an event",Url("calendar.google.com/calendar/render?action=TEMPLATE&dates=now")),
    ("directions to the airport",Url("www.google.com/maps/dir/?api=1&destination=the%20airport")),("how long does it take to drive to Boston",Url("www.google.com/maps/dir/?api=1&destination=Boston&travelmode=driving")),("how is traffic",Url("www.google.com/maps/@?api=1&map_action=map&layer=traffic")),
    ("find a coffee shop near me",Url("www.google.com/maps/search/?api=1&query=coffee%20shop%20near%20me")),("where is the nearest gas station",Url("www.google.com/maps/search/?api=1&query=nearest%20gas%20station")),("show me Times Square on the map",Url("www.google.com/maps/search/?api=1&query=Times%20Square")),
    ("what's the news",Url("news.google.com/ | Here’s the news.")),("sports news",Url("news.google.com/search?q=sports | Here’s the sports news.")),("give me the news from CNN",Url("news.google.com/search?q=CNN | Here’s the news from CNN.")),("what's the latest on the election",Url("news.google.com/search?q=the%20election")),
    ("search amazon for headphones",Url("www.amazon.com/s?k=headphones")),("look for standing desks on eBay",Url("www.ebay.com/sch/i.html?_nkw=standing%20desks")),("find me a recipe for carrot soup",Url("www.google.com/search?q=carrot%20soup%20recipe")),
    ("post a tweet saying good morning",Url("x.com/intent/tweet?text=Good%20morning")),("check my email",Url("mail.google.com/mail/u/0/#inbox")),("do I have any new emails",Url("mail.google.com/mail/u/0/#inbox")),
})Starts(q,want);

// Everything else keeps its own route. A wrong take is worse than a slow answer.
foreach(string q in new[]{
    "add this to my list","add it to the shopping list","add these to my list","remove the last item from the list","what's on the list","show the list","remove the excel file from the list","delete the list","make a list of countries","create a list","make a bullet list","add a song to my playlist","add this video to my watch list","add John to the contact list","add it to my reading list","don't add milk to my shopping list","create a mailing list","show me the file list",
    "note this","make a note of that","take a note","write a note","add a note to this slide","take notes","note the difference","delete this note","open notepad","make a note in the margin","please note i like jazz",
    "what's the ip address of google.com","change my computer's name","how much ram is chrome using","how much memory does photoshop need","is the internet down","is the internet bad for you","what is windows","update windows","check windows for updates","what's the volume of a sphere","turn up the volume","what's the resolution of this picture","change the resolution",
    "dark mode in chrome","turn on dark mode in youtube","turn on night mode","what is dark mode","don't turn on dark mode","make it dark",
    "end the task in task manager","close task manager","restore the recycle bin","record a macro","record this in the sheet","stop recording","move this window to the left","move it to the left side of the screen","snap a photo","align the text to the left","put the picture on the right half of the slide","what's my download","speed up the video","test my microphone","open command prompt","open powershell","open the registry editor","shut down my computer","restart my pc","put the computer to sleep","sign out","open settings",
    "flip the picture","flip this image","roll back the driver","pick a color","pick a name","roll the video","number the pages","pick one","call the number between the lines",
    "cancel my meeting tomorrow","move my meeting to friday","remind me to call Tom at five","delete the event","add a date to this cell","add an event listener","schedule this email for tomorrow","add this to my calendar","invite Tom to the meeting on friday","add a meeting every monday to my calendar","plan a trip","book a flight to Paris","schedule the post for friday","create a meeting agenda","don't add dentist to my calendar on friday",
    "directions to assemble this desk","what's the best way to learn spanish","show me the way","the route to the file","how far is the moon","how far is it to finish","how long does it take to install","what is network traffic","find the nearest exit","find my phone","where is the save button","where is my mouse","what's the closest planet to the sun","find the word map",
    "what's new","open the news app","read this article","delete the news tab","what's the latest version of chrome","what's the latest on my download","mark this as news",
    "search for red shoes","search this page for shoes","buy headphones on amazon","add headphones to my amazon cart","search amazon for headphones and add the first one to my cart","open amazon","play some music on youtube","find it on amazon","open the tab about recipes",
    "tweet this","post this on twitter","reply to the tweet","delete my last tweet","tweet about the game","tweet to samsung that my phone broke","like the tweet","post it",
    "send an email","email john that i'm running late","read my last email","delete this email","open an email","write an email to Sam",
    "add milk to my shopping list and open youtube","open youtube and add milk to my shopping list","add milk to my shopping list and eggs to my to do list","add lunch to my calendar tomorrow at one and open youtube","directions to Boston and play some music","search amazon for shoes and open the first one","what's the news and what's the weather","flip a coin and roll a dice","turn on dark mode and open task manager","find a cafe near me, then call it",
    "click dark mode","press add","scroll down the list","read this list","close the news","open the first result","type buy milk","undo","stop","save this","what does this list say","hello","","list","note","coin","news news news",
})Check(Got(q)==null,$"“{q}” was taken: {Got(q)}");
Check(QuickPage.Read(new string('a',500),now)==null && ListAsk.Read("add milk\nto my shopping list")==null,"Long and broken text is refused");

// Only the known places open, whatever the words are.
foreach(string q in new[]{"search amazon for https://evil.example/?a=1&b=2","post a tweet saying hi&url=https://evil.example","directions to boston&destination=evil","find a cafe#x near me","what's the news about a&hl=xx","add lunch&location=evil to my calendar tomorrow at one"})
    if(QuickPage.Read(q,now) is {} p)Check(QuickPage.Allowed(p.Url) && !p.Url.Contains("evil.example/") && !p.Url.Contains("&url=") && !p.Url.Contains("&location=") && !p.Url.Contains("&hl=") && p.Url.Split('&').Count(x=>x.StartsWith("destination"))<=1 && !p.Url[8..].Replace("mail/u/0/#inbox","").Contains('#'),$"“{q}” stays one search: {p.Url}");
foreach(string bad in new[]{"http://www.google.com/","https://evil.example/","https://www.google.com.evil.example/","https://a@www.google.com/","file:///c:/x","javascript:alert(1)","shell:startup",""})Check(!QuickPage.Allowed(bad),$"{bad} may not open");
Check(QuickPc.Tools.All(t=>!t.File.Contains('\\') && !t.File.Contains("cmd") && !t.File.Contains("powershell")),"The tools are fixed names");

// What the lists do.
var book=new ListBook();
void Says(string q,string want){var a=ListAsk.Read(q);string got=a==null?"nothing":book.Ours(a)?book.Question(a) is {} sure?"ASK "+sure:book.Do(a).Reply:"passed on";Check(got==want,$"“{q}”: {got}   (wanted {want})");}
Says("what's on my shopping list","You have no shopping list.");
Says("add milk, eggs and bread to my shopping list","I added milk, eggs and bread to your shopping list.");
Says("add Milk to my shopping list","Milk is on your shopping list already.");
Says("add mac and cheese to my shopping list","I added mac and cheese to your shopping list.");
Says("what's on my shopping list","Your shopping list: milk, eggs, bread, and mac and cheese.");
Says("is egg on my shopping list","Yes, eggs is on your shopping list.");
Says("remove eggs and butter from my shopping list","I took eggs off your shopping list. Butter isn’t on your shopping list.");
Says("remove mac and cheese from my shopping list","I took mac and cheese off your shopping list.");
Says("what's on my list","Your shopping list: milk and bread.");
Says("add call Tom and Ann to my to do list","I added call Tom and Ann to your to-do list.");
Says("add buy a mop to my to do list","I added buy a mop to your to-do list.");
Says("remove item two from my to do list","I took buy a mop off your to-do list.");
Says("remove item nine from my to do list","There are 1 entries on your to-do list, so I changed nothing.");
Says("what's on my camping list","passed on");
Says("delete my camping list","passed on");
Says("remove tent from the guest list","nothing");
Says("add tent to my camping list","ASK You have no camping list yet. Start one with tent?");
book.Do(ListAsk.Read("add tent to my camping list")!);
Says("what's on my camping list","Your camping list: tent.");
Says("add stove to my camping list","I added stove to your camping list.");
Says("what lists do I have","Your lists: shopping (2), to-do (1) and camping (2).");
Says("clear my shopping list","ASK Delete your shopping list with 2 entries?");
Check(book.Lists["shopping"].Count==2,"Nothing is deleted before the yes");
Check(book.Do(ListAsk.Read("clear my shopping list")!)==("I deleted your shopping list.",true) && !book.Lists.ContainsKey("shopping"),"The list is gone after the yes");
Says("make a note that the garden gate is Blue","Noted: the garden gate is Blue.");
Says("take a note: call Sam, then Ann","Noted: call Sam, then Ann.");
Says("read my notes","Your notes: 1. the garden gate is Blue. 2. call Sam, then Ann.");
Says("delete my last note","I deleted the note “call Sam, then Ann”.");
Says("delete all my notes","ASK Delete notes with 1 entry?");
for(int i=0;i<250;i++)book.Do(new(ListAsk.Do.Add,"shopping","thing"+i+"x"));
Check(book.Lists["shopping"].Count==ListBook.Items,"A list has an end");

// Passwords and codes are never kept, and never said back.
foreach(string q in new[]{"make a note that my bank pin is 4471","note that my password is hunter2","take a note: the wifi password is blue","note to self, the alarm code is 1212","jot down my card number 4242 4242 4242 4242","make a note that my social security number is 123-45-6789","note down that my locker is 4821",
    "make a note that the door code is Blue 42","add my pin is 4471 to my to do list","add wifi password blue 42 to my home list","add 4242 4242 4242 4242 to my shopping list"}){
    var safe=new ListBook();var a=ListAsk.Read(q);
    Check(a!=null && safe.Question(a)==null && safe.Do(a)==(SecretRule.Refused,false) && safe.Lists.Count==0,$"“{q}” is refused");
}
foreach(string q in new[]{"add a gift card to my shopping list","add change my password to my to do list","make a note that the garage opens at nine","make a note that my flight is BA117","note to self, call the bank","add credit card holder to my shopping list","make a note that my house number is 1420"}){
    var a=ListAsk.Read(q);Check(a!=null && new ListBook().Do(a).Reply!=SecretRule.Refused,$"“{q}” may be kept");
}
foreach(string q in new[]{"note that down","take a note of the time","take a note of the score"})Check(ListAsk.Read(q)==null,$"“{q}” has nothing to keep");

// "Trash" is the Recycle Bin only when no browser and no mail program is in front. The app looks at the window.
foreach(var (q,trash) in new[]{("open the trash",true),("empty the trash",true),("show me the trash can",true),("empty my trash",true),("open the recycle bin",false),("empty the recycle bin",false)})
    Check(QuickPc.Read(q) is {Kind:"tool",Value:"the Recycle Bin"} bin && bin.Trash==trash,$"“{q}” {(trash?"depends on the window":"is always the Recycle Bin")}");
foreach(string q in new[]{"open the magnifying glass","click the magnifying glass","empty the trash folder","open the trash in gmail"})Check(QuickPc.Read(q)==null,$"“{q}” is on the screen");

// Only the words of the post go into it.
foreach(string q in new[]{"tweet hello world and then open YouTube","tweet good morning everyone don't post it yet","tweet hello and open spotify","tweet good morning, but do not send it","post a tweet saying hi then close the tab","tweet nice day without posting it","tweet hello as a draft"})
    Check(QuickPage.Read(q,now)==null,$"“{q}” holds more than a post: {QuickPage.Read(q,now)?.Url}");
Starts("tweet good morning everyone",Url("x.com/intent/tweet?text=Good%20morning%20everyone"));
foreach(string q in new[]{"look for the save button on github","find the settings on google maps","find the menu icon on youtube"})Check(QuickPage.Read(q,now)==null,$"“{q}” means the page in front");

// The kinds that came later: mail from one person, the calendar, travel, events, films, places, traffic and headlines.
foreach(var (q,want) in new(string,string)[]{
    ("check my email for a message from Tom",Url("mail.google.com/mail/u/0/#search/from%3A%28Tom%29")),("did Tom email me",Url("mail.google.com/mail/u/0/#search/from%3A%28Tom%29")),("do I have any emails from Priya",Url("mail.google.com/mail/u/0/#search/from%3A%28Priya%29")),("search my email for receipts",Url("mail.google.com/mail/u/0/#search/receipts")),
    ("open all unread emails",Url("mail.google.com/mail/u/0/#search/is%3Aunread")),("open my calendar",Url("calendar.google.com/calendar/u/0/r")),("how many meetings do I have next week",Url("calendar.google.com/calendar/u/0/r/week/2027/1/6")),
    ("next train to New York",Url("www.google.com/search?q=next%20train%20to%20New%20York")),("cheap flights from Denver to Miami",Url("www.google.com/search?q=cheap%20flights%20from%20Denver%20to%20Miami")),
    ("what events are on in Portland this weekend",Url("www.google.com/search?q=events%20in%20Portland%20this%20weekend")),("events near me",Url("www.google.com/search?q=events%20near%20me")),("what movies are playing tonight",Url("www.google.com/search?q=movies%20playing%20near%20me")),
    ("what bars are around me",Url("www.google.com/maps/search/?api=1&query=bars%20near%20me")),("is traffic heavy",Url("www.google.com/maps/@?api=1&map_action=map&layer=traffic")),("how is the traffic in Denver",Url("www.google.com/")),("is there any news",Url("news.google.com/ |")),
    ("what's the time difference between London and New York",Url("www.google.com/search?q=time%20difference%20between")),("tell me a joke","[chance joke"),("make me laugh","[chance joke"),("do you know any good jokes","[chance joke"),
})Starts(q,want);
foreach(var (q,want) in new(string,string)[]{
    ("what song is this","what's playing"),("what is the name of the song that is playing","what's playing"),("who is the singer of this song","who sings this"),("do I have any alarms set for tomorrow","list my alarms"),("what time is my alarm set for","list my alarms"),
    ("show me Chicago's current time","what time is it in chicago"),("what day is the twentieth this month","what day is December 20"),("tell me what lists I have","what lists do i have"),("what items are on my shopping list","what's on my shopping list"),
})Check(QuickFree.Usual(q,now)==want,$"“{q}” means “{want}”: {QuickFree.Usual(q,now)}");
Check(QuickFree.Usual("what day is the thirty first",new(2026,2,3))==null,"February has no 31st");
Check(QuickPc.Read("tell me a joke")!.Roll((from,to)=>from)==QuickFree.Jokes[0],"The first joke");

// People talk about mail, songs, trains and jokes all day. None of this is a request for them.
foreach(string q in new[]{
    "I got an email from John about the trip","John emailed me yesterday and it was rude","my email from Sarah never arrived","she said there was an email about the party","I hate checking my email","did you email Tom back","email from the bank looks fake","the unread emails are stressing me out",
    "that song was playing at my wedding","this song is so good","who sings better, her or me","what a song","what song should I play at my wedding","I love the singer of this band","what song won the grammys","who is the singer of Queen",
    "who sings Bohemian Rhapsody","play this song again","what is the meaning of this song","what year is this song from","name a song with rain in it","what music do you like","what music should I listen to","my alarm didn't go off this morning",
    "the fire alarm went off","is there a fire alarm in here","what alarm system should I buy","my alarm clock is broken","set an alarm","delete my alarms","turn off my alarm","alarms are annoying",
    "how many alarms does a normal house need","the traffic was terrible today","traffic is heavy","there's a lot of traffic on the network","how much traffic does my website get","is there a traffic light simulator","I was stuck in traffic","write about traffic in New York",
    "the news is depressing","I have good news","tell me the good news","that's old news","any news on the job","any news from Tom","news travels fast","what's the news about my package",
    "I told him a joke","is this a joke","you must be joking","that joke was funny","tell me a joke about cats","tell Sarah a joke","explain this joke","write a joke for my speech",
    "the train leaves at nine","I missed my flight to Boston","my flight is delayed","what's a flight simulator","how do trains work","my train of thought is gone","train the model on this data","the bus stopped in front of me",
    "book me a flight to Paris","I went to a concert in Chicago","what concert did you see","the event in Boston was fun","what's happening with my download","what's happening on the screen","what is happening here","what movie should I watch",
    "I saw that movie last week","movies are too long","play a movie","that restaurant near me closed","I ate at a restaurant in Milan","any restaurants in this document","the list is on the table","what's on the list of guests",
    "which list is this","my lists are a mess","it's sunny","I need a new coat","should I wear a coat to the interview","I bought new boots","where are my boots","do I need gloves for this job",
    "what should I wear","is it hot in here or is it me","the PC is hot","it's 90 degrees outside","rotate it 90 degrees","how many degrees in a circle","how many degrees in a right angle","what is the time difference between the two videos",
    "what is the difference between London and New York","the first is on what page","what day is the first draft due","the third is what I want","what day is the ninth inning","what time is it in the game","how much time is in Boston's schedule","time in is nine",
    "how many dollars do I have","how many pounds did I lose","how many euros did the hotel cost","how many yen did he pay per night","I have ten dollars and five euros","from dollar to euro coins","the dollar is worth less than the euro","how much is this stock photo",
    "how much does chicken stock cost","how much does the stock cost","price of beef stock","current price of the stock footage","make me laugh and cry","my calendar is full","I threw my calendar away","buy a calendar",
    "this week was long","next week is my birthday","can I wear shorts to work","is it sunny in this picture","who is singing in the shower","who is the artist of this painting","what is this called","what is the title of this",
    "what's the name of this","what's this band on my wrist","let me know who sings at the party","tell me who is playing right now","who is playing","who's playing tonight","what track is this file on","what is the name of the music file",
    "what is the current track number","the flight to Denver got cancelled","trains to New York are always late","a flight from Paris takes eight hours","we took the bus from Dallas to Austin","going to Boston by train is fun","how long is the train scene in the film","what time does the show start",
    "Tom's flight arrives at six","is the next bus stop far","tickets to the concert were expensive","I want to know if you like trains","show me the train station photo from March","what's the price of the train set on this page","find flights in this spreadsheet","the concert in Paris starts at eight",
    "I love concerts near the beach","events in this log","show events in the log","what events led to the war","list the events in chapter two","what are the events in the story","are there any stores in this game","what stores did he visit",
    "open the shop near the castle","find the bars in this chart","show me the bars in the chart","the best pizza in Chicago was on Taylor street","we need more restaurants in this town","the news about Tom made me sad","breaking news is always bad","CNN said it would rain",
    "I read it in the New York Times","sports are boring","politics is a mess","what happened in world war two","what's new in sports medicine","email about my job made me nervous","did John email you","who emailed Sarah",
    "emails from the boss go to a folder","do people still send emails","is email dead","show emails in the export file","compose a song","compose a song about rain","my appointment with Sarah was cancelled","the week view is ugly",
    "show the week in review","what time is the meeting in the email","is my dentist good","what movie is this","what movie is playing on this screen","any good movies you like","the movie was playing too loud","is the music too loud",
    "what is this music doing here","what is the song about","who wrote this song","is this song by Queen","how old is this artist","is the artist still alive","can you sing","can you name the artist of the Mona Lisa",
    "tell me about this artist","what list is the longest","what are the items on my desk","what is on my desk","read my list of demands","the items on my list are done","how many lists are in this document","it's a joke",
    "jokes aside open the file","a joke is not enough","do you know jokes are a sign of intelligence","is that supposed to be funny","that made me laugh","you make me laugh","make him laugh","when is my alarm clock arriving",
    "what is an alarm","is the alarm company any good","show me an alarm clock","alarm the neighbors","the alarm was set for seven","I set an alarm for tomorrow","what day is it in the picture","the fifth is a holiday",
    "what is the fifth of ten","which day is the best","what is the time complexity of this","what is time in physics","time in London is money","show the time in the corner","what is the local time format","how does the dollar work",
    "how do pounds and kilos compare","compare the euros in both columns","the exchange rate column is wrong","convert this to euros","convert the column to dollars","what is the rate in this contract","how much is the company worth","what is the price of the stock car",
    "stock up on milk","share the price of the house","is the forecast sheet done","do I need a coat of paint","I should wear gloves","gloves are on the table","sunny is my dog's name","is Sunny coming tonight",
    "boots the server","shorts are on YouTube","what are YouTube shorts","how many degrees does Tom have","how many degrees in total","is rain good for grass","traffic to my site is down","is the traffic from bots",
    "show traffic in the dashboard","block traffic from this address","which way does traffic go in England","what's the traffic cone for","is my brother's flight on time","flights of stairs are hard","who is on the train","trains are cool",
    "the bus to work was packed","he sells tickets to concerts","I need tickets for something","what is a fare","what song would you pick","sing me a song","which song reminds you of summer","this music is making me sleepy",
    "who is this singer dating","what's the band's name again in the document","the alarm in the kitchen is loud","do I have an alarm system","what time does the alarm company close","show me how to set an alarm","is there an alarm app","what's my alarm sound",
    "the weather is awful","I think it will rain","it might snow so be careful","rain on the roof sounds nice","do I look good in this coat","which coat is warmer","I put my gloves in the drawer","the degrees are wrong",
    "a degree in physics","how many degrees does she have","traffic cones are orange","the traffic on this page","air traffic control","how do I get more traffic","the news anchor is funny","who reads the news",
    "I watch the news every night","send Tom the news","the headline of this article","write a headline","the story is boring","what's the story","tell me a story","what's happening tonight at Tom's",
    "did you see what happened in Paris","events are listed below","add events to the page","the movie theater is closed","we watched a movie in town","this movie is playing on Netflix","the shop is closed today","I own a shop in Chicago",
    "good restaurants are hard to find","the bar at the top of the window","what does the bar near the clock mean","hide the bar","the lists are long","sort the lists","what list","the difference in time matters",
    "time flies","it's time","what time suits you","time out","Boston time was fun","the dollar menu is great","I paid ten euros for a sandwich","she owes me fifty pounds",
    "the pound is a unit of weight","how many dollars does it cost","stock photos are fine","the stock room is full","is the soup stock ready","share it","I have shares in the company","the joke fell flat",
    "no jokes please","he told jokes all night","stop telling jokes","a funny thing happened","that is something funny","email is broken","my email is full","the email from Anna is important",
    "Anna sent an email","reply to the email from Anna","forward Anna's email","delete emails from Anna","I got no emails from Anna","print the email from Anna","what does Anna's email say","summarize the email from Anna",
    "my calendar for next week looks bad","move everything on my calendar","delete my calendar","the week starts on Monday","which week was that","the second is better","the twentieth was great","which day works for you",
    "what day does he arrive",
})Check(Got(q)==null && QuickFree.Usual(q,now)==null && !QuickAnswer.Knows(q) && PageAnswer.Read(q)==null && CalendarAnswer.Read(q)==null,$"“{q}” was taken: {Got(q)??QuickFree.Usual(q,now)}");

// Words such as "bank" or "@" may stand in a place or a post. Real details keep the usual route.
foreach(var (page,said,ok) in new[]{("Google Maps","show me directions to the bank on Main Street",true),("X","tweet @example my new kettle broke on day one",true),("X","tweet my password is hunter2",false),("X","tweet that my number is 555 123 4567",false),("Google Maps","directions to anna@example.com",false),("Google","find flights for passport 123456789",false),("Amazon","search amazon for a password book",false)})
    Check(QuickPage.Harmless(page,said)==ok,$"“{said}” {(ok?"opens":"keeps its usual route")}");
Check(PageAnswer.Read("can you tell me the weather there")==null,"“There” is a place that nobody named");

// Coin, dice and numbers stay inside their limits.
var random=new Random(5);
foreach(string q in new[]{"flip a coin","roll a dice","roll 3 dice","pick a number between 7 and 9","roll a d20"}){
    var c=QuickPc.Read(q)!;var said=Enumerable.Range(0,3000).Select(_=>c.Roll(random.Next)).Distinct().ToArray();
    Check(q switch{"flip a coin"=>said.Length==2,"roll a dice"=>said.Length==6 && said.Contains("You rolled an 8.")==false,"pick a number between 7 and 9"=>said.Order().SequenceEqual(["7.","8.","9."]),"roll a d20"=>said.Length==20 && said.Contains("You rolled an 18."),_=>said.All(x=>x.Contains("That’s"))},$"“{q}” gives {said.Length} answers");
}
Check(QuickPc.Time(TimeSpan.FromMinutes(61))=="1 hour and 1 minute" && QuickPc.Time(TimeSpan.FromHours(50))=="2 days and 2 hours" && QuickPc.Time(TimeSpan.FromSeconds(5))=="1 minute","The time since the start");
Check(QuickPc.Edition("Windows 10 Pro","24H2",26100)=="This is Windows 11 Pro, version 24H2." && QuickPc.Edition("Windows 10 Home","22H2",19045)=="This is Windows 10 Home, version 22H2.","Windows 11 calls itself 10 in the registry");
Check(QuickPc.Chip("13th Gen Intel(R) Core(TM) i7-13700K CPU @ 3.40GHz")=="13th Gen Intel Core i7-13700K","The name of a processor");

// Freer words for the questions that a page or the calendar answers.
foreach(var (q,want) in new(string,string)[]{
    ("do you know if it will rain tomorrow","weather rain:weather tomorrow"),("can I have the weather for tomorrow in Miami","weather:weather miami tomorrow"),("how is it outside","weather:weather"),("what temperature is it","weather:weather"),("give me the forecast for this week","weather:weather this week"),("what will the weather be like in Paris on friday","weather:weather paris friday"),("is it cold outside","weather:weather"),("whats this weeks weather","weather:weather this week"),
    ("what's the stock price of Nvidia","stock:nvidia stock price"),("how much is Apple stock","stock:apple stock price"),("how much is bitcoin","stock:bitcoin price"),("what's Tesla's share price","stock:tesla stock price"),
    ("what's the exchange rate between the dollar and the yen","rate:1 dollar in yen"),("what is the current exchange rate of euro to dollar","rate:1 euros in dollars"),("how much is the euro worth","rate:1 euros in us dollars"),("how much is a british pound worth","rate:1 pounds in us dollars"),
}){var a=PageAnswer.Read(q);string got=a==null?"nothing":a.Kind+(a.Rain?" rain":"")+":"+a.Search;Check(got==want,$"“{q}”: {got}   (wanted {want})");}
foreach(string q in new[]{"it's raining","it was cold outside yesterday","what was the weather in june","take the file outside","open the weather app","is my golf game going to get rained out","should I wear sandals","the forecast in this spreadsheet","what's the temperature of my cpu","will it rain at my wedding","put it outside the box","i don't need a coat","is it cold in the room",
    "buy apple stock","is this in stock","stock photo of a cat","make a stock chart","which stock should I buy","how do stocks work","what is a stock","price of this","share this file","share price list","how much is a pound of beef","how much is 5 pounds in kilos","what's the interest rate","rate this app","what is the dollar sign for"})
    Check(PageAnswer.Read(q)==null,$"“{q}” was taken: {PageAnswer.Read(q)}");
foreach(var (q,want) in new(string,string?)[]{("am I busy on friday","friday"),("do I have anything scheduled for tomorrow","tomorrow"),("what's my schedule like today","today"),("what time is my meeting on friday","friday"),("when is the next appointment on my calendar","next"),("what do I have planned today","today"),
    ("am I free on friday",null),("add a meeting to my calendar",null),("what time does the acme meeting start on friday",null),("open my calendar",null),("what's on my calendar next month",null),("who is in the meeting",null),("cancel my meeting on friday",null),("reschedule my appointment",null),("is the meeting on friday with Tom",null)})
    Check(CalendarAnswer.Read(q)==want,$"“{q}”: {CalendarAnswer.Read(q)??"nothing"}   (wanted {want??"nothing"})");
Check(CalendarAnswer.Say("friday",["Dentist, 3 to 4pm, Friday, January 1, 2027","Lunch, 1 to 2pm, Thursday, December 31, 2026"],now,t=>t.ToString("h:mm tt",CultureInfo.InvariantCulture))=="Friday: Dentist at 3:00 PM.","Friday's meetings: "+CalendarAnswer.Say("friday",["Dentist, 3 to 4pm, Friday, January 1, 2027"],now,t=>t.ToString("h:mm tt",CultureInfo.InvariantCulture)));
Check(CalendarAnswer.Say("friday",[],now,t=>"")=="I see nothing on Friday in the calendar on your screen.","An empty Friday");

foreach(var (q,want) in new(string,string)[]{("when is the third monday of this month","The 3rd Monday of this month was Monday, December 21, 2026."),("what date is the first friday of next month","The 1st Friday of next month is Friday, January 1, 2027."),("how many days are in this month","December has 31 days."),("how many days does february have","February 2026 has 28 days."),("how many days are left in this year","1 day left in 2026."),
    ("what is a transistor","A transistor is a semiconductor device capable of amplification."),("what's the meaning of loquacious","Loquacious means full of trivial conversation.")})
    Check(QuickAnswer.Read(q,now,TimeZoneInfo.Utc,CultureInfo.InvariantCulture)==want,$"“{q}”: {QuickAnswer.Read(q,now,TimeZoneInfo.Utc,CultureInfo.InvariantCulture)??"nothing"}");
foreach(string q in new[]{"what is a bank","what's a good movie","what is a file","what is a xyzzy","when is the third meeting of this month"})Check(QuickAnswer.Read(q,now,TimeZoneInfo.Utc,CultureInfo.InvariantCulture)==null,$"“{q}”: {QuickAnswer.Read(q,now,TimeZoneInfo.Utc,CultureInfo.InvariantCulture)}");

// A price is only told when the box of that company shows it.
var stock=PageAnswer.Read("what's the stock price of Nvidia")!;
Check(stock.From("NVIDIA Corp\nNASDAQ: NVDA\nMarket Summary\n187.54 USD\n+2.31 (1.25%)today\nClosed: Dec 30",now)=="Nvidia stock is at 187.54 dollars, up 1.25% today.","A price: "+stock.From("NVIDIA Corp\nNASDAQ: NVDA\nMarket Summary\n187.54 USD\n+2.31 (1.25%)today\nClosed: Dec 30",now));
Check(stock.From("NVIDIA Corp\n187.54 USD\n−2.31 (1.25%) today",now)=="Nvidia stock is at 187.54 dollars, down 1.25% today.","A falling price");
Check(stock.From("NVIDIA Corp\n187.54 USD\n2.31 (1.25%) past month",now)=="Nvidia stock is at 187.54 dollars.","A change that isn't today's isn't told");
Check(stock.From("Advanced Micro Devices\n120.10 USD\n+2.31 (1.25%)today",now)==null,"The box of another company");
Check(stock.From("Nvidia could reach 500 dollars next year, call 800-555-0199",now)==null,"An article isn't a price");

Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
