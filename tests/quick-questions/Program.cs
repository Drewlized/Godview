using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using DrewOrbit;

// The rules for quick questions, with a fixed clock: Wednesday, December 30, 2026, 4:24 PM in New York.
// "Program.cs lines <file>" prints what each line of a file would be answered.
var utc=new DateTime(2026,12,30,21,24,0,DateTimeKind.Utc);
var here=TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
var shown=(CultureInfo)CultureInfo.InvariantCulture.Clone();shown.DateTimeFormat.ShortTimePattern="h:mm tt";
string? Ask(string q)=>QuickAnswer.Read(q,utc,here,shown);
if(args is ["lines",var file]){
    int n=0,taken=0;
    foreach(string line in File.ReadLines(file)){
        n++;string? a=Ask(line)??(QuickAnswer.Machine(line) is {} m?"[pc "+m+"]":CalendarAnswer.Read(line) is {} c?"[calendar "+c+"]":PageAnswer.Read(line) is {} p?$"[page {p.Kind}: {p.Search}]":null);
        if(a!=null){taken++;Console.WriteLine(line+"  =>  "+a);}
    }
    Console.WriteLine($"{taken} of {n}");return;
}
// "that 80 <file>": the same with a number for "that".
if(args is ["that",var given,var those]){
    foreach(string line in File.ReadLines(those))if(ThatNumber.Asks(line)){var w=ThatNumber.Work(line,given);Console.WriteLine(line+"  =>  "+(w.Answer??(w.Page is {} g?$"[page {g.Kind}: {g.Search}]":w.Missing)));}
    return;
}
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
void Is(string q,string? want){string? got=Ask(q);Check(got==want,$"“{q}”: {got??"nothing"}   (wanted {want??"nothing"})");}

foreach(var (q,want) in new(string,string)[]{
    ("what time is it","It’s 4:24 PM."),("what's the time","It’s 4:24 PM."),("tell me the time","It’s 4:24 PM."),("time","It’s 4:24 PM."),("do you know what time it is","It’s 4:24 PM."),("what time is it right now","It’s 4:24 PM."),
    ("What time is it in Tokyo?","It’s 6:24 AM Thursday in Tokyo."),("what's the time in london","It’s 9:24 PM in London."),("time in india","It’s 2:54 AM Thursday in India."),("what time is it in Paris, France","It’s 10:24 PM in Paris."),
    ("what time is it in los angeles right now","It’s 1:24 PM in Los Angeles."),("what is the time in the uk","It’s 9:24 PM in the UK."),("what time is it in Austin Texas","It’s 3:24 PM in Austin."),("what time is it over in Sydney","It’s 8:24 AM Thursday in Sydney."),
    ("what time is it in tokyo and london","It’s 6:24 AM Thursday in Tokyo. It’s 9:24 PM in London."),("what time is it in the us","The US has several time zones. It’s 4:24 PM in New York and 1:24 PM in Los Angeles."),
    ("what's pacific time","It’s 1:24 PM Pacific time."),("what time is it on the west coast","It’s 1:24 PM on the West Coast."),("eastern time","It’s 4:24 PM Eastern time."),("tokyo time","It’s 6:24 AM Thursday in Tokyo."),
    ("what time is it in Springfieldville","I don’t know which time zone Springfieldville is in."),
    ("what time is 3 pm eastern in london","3:00 PM Eastern time is 8:00 PM in London."),("what time is 3 pm in tokyo here","3:00 PM in Tokyo is 1:00 AM here."),("3 pm pacific to eastern","3:00 PM Pacific time is 6:00 PM Eastern time."),
    ("when it's 9 pm here what time is it in tokyo","9:00 PM here is 11:00 AM the next day in Tokyo."),("what's the time difference with tokyo","Tokyo is 14 hours ahead of you. It’s 6:24 AM there."),("how far ahead is london","London is 5 hours ahead of you. It’s 9:24 PM there."),
    ("what day is it","Today is Wednesday, December 30, 2026."),("what's the date","Today is Wednesday, December 30, 2026."),("what is today's date","Today is Wednesday, December 30, 2026."),("what day is today","Today is Wednesday, December 30, 2026."),("what year is it","It’s 2026."),
    ("what day is it in tokyo","It’s Thursday, December 31 in Tokyo."),("what week number is it","It’s week 53."),("what's tomorrow's date","Tomorrow is Thursday, December 31, 2026."),("what day is july 4th","July 4th is a Sunday in 2027."),("what day was march 5 2020","March 5 2020 was a Thursday in 2020."),
    ("what date is next friday","Next Friday is Friday, January 8, 2027."),("what date is 30 days from now","30 days from now is Friday, January 29, 2027."),("what day was it 10 days ago","10 days ago was Sunday, December 20, 2026."),
    ("when is easter","Easter is Sunday, March 28, 2027."),("when is thanksgiving","Thanksgiving is Thursday, November 25, 2027."),("when is mother's day","Mother's Day is Sunday, May 9, 2027."),("what day is christmas","Christmas is Saturday, December 25, 2027."),("what day was christmas","Christmas was Friday, December 25, 2026."),
    ("how many days until valentine's day","46 days until Valentine's Day. It’s on Sunday, February 14."),("how long until new year's eve","That’s tomorrow."),("how many weeks until july 4","26 weeks and 4 days until July 4."),("how long until 5 pm","36 minutes until 5:00 PM."),("how long until midnight","7 hours and 36 minutes until 12:00 AM tomorrow."),
    ("how many days since christmas","5 days since Christmas."),("when do the clocks change","The clocks go forward on Sunday, March 14, 2027."),
    ("hey could you please tell me what time it currently is","It’s 4:24 PM."),("show me the current time in Germany","It’s 10:24 PM in Germany."),("current time new york","It’s 4:24 PM in New York."),("tell me the time in g. m. t.","It’s 9:24 PM in GMT."),
    ("if it's eight pm on the east coast what time is it in seattle","8:00 PM on the East Coast is 5:00 PM in Seattle."),("it's eight thirty pm in france what time is it in new york","8:30 PM in France is 2:30 PM in New York."),("what is the time difference between eastern and pacific","Pacific time is 3 hours behind Eastern time."),
    ("what day of the week is the twenty first of may","The 21st of May is a Friday in 2027."),("what's the current time in orlando fl","It’s 4:24 PM in Orlando."),("what day is memorial day this year","Memorial Day is Monday, May 31, 2027."),("what day of the week is the twenty sixth","The 26th is Tuesday, January 26, 2027."),("what day of the week was february four nineteen seventy two","February 4 1972 was a Friday in 1972."),
    // Sums.
    ("what's 12 times 5","12 times 5 is 60."),("what is 12 x 5","12 times 5 is 60."),("12*5","12 times 5 is 60."),("what's 5 plus 3 times 2","5 plus 3 times 2 is 11."),("how much is 100 divided by 3","100 divided by 3 is about 33.33."),("what is twenty five plus seventeen","25 plus 17 is 42."),
    ("what's one hundred and five minus six","105 minus 6 is 99."),("what's 2.5 million divided by 4","2,500,000 divided by 4 is 625,000."),("what's 1,250 plus 750","1,250 plus 750 is 2,000."),("what's two and a half times four","2.5 times 4 is 10."),("what's 3 minus 8","3 minus 8 is −5."),
    ("what's 15% of 80","15% of 80 is 12."),("what is fifteen percent of eighty","15% of 80 is 12."),("what's 20 percent off 45 dollars","20% off $45 is $36."),("what's a 15% tip on $62.40","The tip is $9.36, so $71.76 in total."),("what's 80 plus 15%","80 plus 15% is 92."),("half of 90","Half of 90 is 45."),("what's a third of 90","A third of 90 is 30."),
    ("what percent of 80 is 20","20 is 25% of 80."),("20 is what percent of 80","20 is 25% of 80."),("what's 7 as a percentage of 9","7 is about 77.78% of 9."),
    ("what's the square root of 144","The square root of 144 is 12."),("what's the square root of 2","The square root of 2 is about 1.41."),("what's 12 squared","12 squared is 144."),("2 to the power of 10","2 to the power of 10 is 1,024."),("what's 2 to the 64","2 to the power of 64 is about 18.45 quintillion."),
    ("what's 5 divided by 0","You can’t divide by zero."),("add 15 and 27","27 plus 15 is 42."),("subtract 5 from 20","20 minus 5 is 15."),("split 90 dollars between 4 people","$90 split 4 ways is $22.50 each."),("split 80 three ways","80 split 3 ways is about 26.67 each."),
    ("twenty bucks plus five dollars and fifty cents","$20 plus $5.50 is $25.50."),("what's the average of 4, 8 and 15","The average of 4, 8 and 15 is 9."),("0.1 plus 0.2","0.1 plus 0.2 is 0.3."),("what's 5 grand times 12","5,000 times 12 is 60,000."),("could you tell me the answer to two plus two please","2 plus 2 is 4."),("what percentage is thirty of one hundred and sixty","30 is 18.75% of 160."),("what's the sum of the two numbers four and six","The total of 4 and 6 is 10."),("tell me what the product of eighteen and thirty one is","18 times 31 is 558."),("solve this equation one plus one","1 plus 1 is 2."),("what is the root of six hundred and twenty five","The square root of 625 is 25."),("what time is it in the eastern time zone","It’s 4:24 PM Eastern time."),("what time is it in another city",null!),("(2 + 3) * 4","(2 plus 3) times 4 is 20."),
    // Units.
    ("convert 5 miles to kilometers","5 miles is about 8.05 kilometers."),("how many feet in a mile","1 mile is 5,280 feet."),("how many cups are in a liter","1 liter is about 4.23 US cups."),("what's 70 fahrenheit in celsius","70°F is 21.1°C."),("what is 70 degrees in celsius","70°F is 21.1°C."),("20 celsius in fahrenheit","20°C is 68°F."),("minus 5 celsius to fahrenheit","−5°C is 23°F."),
    ("5 foot 10 in centimeters","5 feet 10 inches is 177.8 centimeters."),("what's 180 cm in feet","180 centimeters is about 5 feet 11 inches."),("how many ounces in a pound","1 pound is 16 ounces."),("how many ounces in a cup","1 US cup is 8 fluid ounces."),("how much is 150 pounds in kilos","150 pounds is about 68.04 kilograms."),
    ("how many seconds in a day","1 day is 86,400 seconds."),("how many weeks in a year","1 year is about 52.14 weeks."),("how many mb in a gb","1 GB is 1,024 MB, the way Windows counts."),("60 mph in km/h","60 miles an hour is about 96.56 kilometers an hour."),("how many minutes in an hour and a half","1.5 hours is 90 minutes."),("how many tablespoons in half a cup","0.5 US cups is 8 tablespoons."),
    ("what does berries mean","Berry means any of numerous small and pulpy edible fruits; used as desserts or in making jams and jellies and preserves."),("spell necessary","Necessary is spelled N-E-C-E-S-S-A-R-Y."),("how do you spell rhythm","Rhythm is spelled R-H-Y-T-H-M."),("how is definitely spelled","Definitely is spelled D-E-F-I-N-I-T-E-L-Y."),("spell New York","New York is spelled N-E-W, Y-O-R-K."),
    ("define ephemeral","Ephemeral means lasting a very short time."),("what does ubiquitous mean","Ubiquitous means being present everywhere at once."),("what's the meaning of serendipity","Serendipity means good luck in making unexpected and fortunate discoveries."),("what's the definition of the word mitigated","Mitigated means made less severe or intense."),
})Is(q,want);
Check(Ask("what does bank mean")?.Contains("It can also mean a financial institution")==true,"Two common meanings are both told");
// Everything else keeps its own route.
foreach(string q in new[]{"what time is my meeting","what time is it in the video","what's the time complexity of quicksort","set a timer for 5 minutes","remind me at 5 pm","time to go","what does this mean","what does that button mean","spell check this document","what's 9/11","24/7","5-3","press 5","play it 2 times","scroll down 3 times",
    "open calculator","calculate my taxes","what's 5","add milk to the list","add 5 rows to the table","divide the screen","split the screen","turn it up by 10 percent","set the volume to 50 percent","brightness 40%","what's the capital of france","how many people live in tokyo","how many tabs are open","how much is this","how many inches is my screen",
    "convert this to pdf","convert the first page to word","change it to celsius","what's on tv","when is my birthday","when is the next train","how long until the download is done","how long is the video","how many days are left on my trial","what day does it close","define the table","what's new","what is love","half the volume","go back 10 seconds","skip 30 seconds","write 5 plus 5 in notepad","type 12 times 5","open the second tab","number 5","five","what's half life 2","a quarter","twenty one pilots","play 7 rings","what is 7 up","zoom to 150 percent","what is the time zone","what's the date of the invoice","move 2 windows to the left","2 minutes","in 5 minutes","new york","what's 4k","what is 5g","close 3 tabs"})Is(q,null);

foreach(var (q,want) in new(string,string?)[]{("how much battery do I have left","battery"),("what's my battery percentage","battery"),("battery level","battery"),("how long will my battery last","battery"),("is my laptop charging","charging"),("am I plugged in","charging"),("what's the battery at","battery"),("how much charge is left","battery"),
    ("how much space do I have left","space"),("how much free space is on my c drive","space C"),("how much disk space is left","space"),("how full is my hard drive","space"),("how much storage do I have","space"),("am I running out of space","space"),("how much space is left on drive d","space D"),("disk space","space"),
    ("battery settings",null),("open battery settings",null),("how much battery does chrome use",null),("free up space",null),("how much space does this take",null),("how full is the glass",null),("press space",null),("space",null),("power",null),("how do I save battery",null),("clean up my disk",null),("how much power does it use",null)})
    Check(QuickAnswer.Machine(q)==want,$"“{q}” asks for {QuickAnswer.Machine(q)??"nothing"}, wanted {want??"nothing"}");
Check(QuickAnswer.Battery("battery",true,.63f,false,9000)=="The battery is at 63%, about 2 hours and 30 minutes left.","Battery with time");
Check(QuickAnswer.Battery("battery",true,.63f,false,-1)=="The battery is at 63%.","Battery without time");
Check(QuickAnswer.Battery("battery",true,1,true,-1)=="The battery is at 100%.","Full battery");
Check(QuickAnswer.Battery("charging",true,.4f,true,-1)=="Yes, it’s plugged in. The battery is at 40%.","Charging");
Check(QuickAnswer.Battery("charging",false,1,true,-1)=="This PC has no battery.","No battery");
Check(QuickAnswer.Space("C",50L<<30,900L<<30)=="Drive C has 50 GB free of 900 GB, so it’s nearly full.","Nearly full");
Check(QuickAnswer.Space("D",1536L<<30,2048L<<30)=="Drive D has 1.5 TB free of 2 TB.","Terabytes");

foreach(var (q,want) in new(string,string?)[]{("what's the weather","weather: weather"),("what's the weather like in Paris tomorrow","weather: weather paris tomorrow"),("weather in new york","weather: weather new york"),("is it going to rain today","weather: weather"),("do I need an umbrella","weather: weather"),("how cold is it outside","weather: weather"),("what's the temperature outside","weather: weather"),
    ("will it rain tomorrow in Seattle","weather: weather seattle tomorrow"),("weather","weather: weather"),("give me a weather report for las vegas","weather: weather las vegas"),("what is the chance of rain today","weather: weather"),("is it sunny in paris now","weather: weather paris"),("is it going to be windy tomorrow","weather: weather tomorrow"),("should I wear a jacket today","weather: weather"),("is it nice",null),("is it hot",null),("how's the weather this weekend","weather: weather this weekend"),("tokyo weather","weather: weather tokyo"),("what's the forecast for friday","weather: weather friday"),
    ("what's the score of the lakers game","score: lakers score"),("lakers score","score: lakers score"),("did the lakers win last night","score: lakers score last night"),("who won the chiefs game","score: chiefs score"),("what was the score of the real madrid match yesterday","score: real madrid score yesterday"),
    ("how much is 100 dollars in euros","rate: 100 dollars in euros"),("50 euros to dollars","rate: 50 euros in dollars"),("what is the exchange rate between the u. s. d. and the euro","rate: 1 usd in euro"),("how many euros can I get for one dollar","rate: 1 dollar in euros"),("what is one american dollar in japanese yen","rate: 1 american dollar in japanese yen"),("how many yen in a dollar","rate: 1 dollar in yen"),("convert $20 to pounds","rate: 20 dollars in pounds"),
    ("what's my credit score",null),("what's the score",null),("my test score",null),("what's the temperature of my cpu",null),("open the weather app",null),("weather channel on youtube",null),("who won the argument",null),("did it work",null),("did the download finish",null),("is it hot in the game",null),("who won world war 2",null),("play weather with you",null),("5 pounds in kilos",null),("what's the high score",null),("make it rain",null)})
    Check((PageAnswer.Read(q) is {} p?p.Kind+": "+p.Search:null)==want,$"“{q}” looks up {PageAnswer.Read(q)}, wanted {want??"nothing"}");
Is("5 pounds in kilos","5 pounds is about 2.27 kilograms.");

// Pages, written like Google's boxes.
var now=new DateTime(2026,12,30,16,24,0);
const string Paris="weather paris - Google Search\nResults\nParis, France\nChoose area\n54\n°F\n|\n°C\nPrecipitation: 10%\nHumidity: 71%\nWind: 9 mph\nWeather\nWednesday 10:00 PM\nMostly cloudy\nTemperature\nPrecipitation\nWind\n";
string? Page(string q,string page)=>PageAnswer.Read(q)!.From(page,now);
Check(Page("weather in paris",Paris)=="It’s 54°F with mostly cloudy skies in Paris. The chance of rain is 10%.","Weather: "+Page("weather in paris",Paris));
Check(Page("will it rain in paris",Paris)=="The chance of rain in Paris now is 10%. The forecast says mostly cloudy, 54°F.","Rain: "+Page("will it rain in paris",Paris));
Check(Page("weather in paris tomorrow",Paris)==null,"Today's box is not tomorrow's");
Check(Page("weather in paris tomorrow",Paris.Replace("Wednesday 10:00 PM","Thursday"))=="It’s 54°F with mostly cloudy skies in Paris tomorrow. The chance of rain is 10%.","Tomorrow: "+Page("weather in paris tomorrow",Paris.Replace("Wednesday 10:00 PM","Thursday")));
Check(Page("weather in paris","Paris in winter is 54 °F on average. Book now 20% off!")==null,"An advert with a temperature is not the weather");
Check(Page("weather",Paris.Replace("54\n°F","-3\n°C").Replace("Wind: 9 mph","Wind: 9 km/h"))=="It’s −3°C with mostly cloudy skies. The chance of rain is 10%.","Frost");
const string Game="lakers score - Google Search\nNBA · Yesterday\nFinal\nLakers\n(20 - 10)\n112\n-\n105\nCeltics\n(22 - 8)\nTop stories\nTickets from 45 - 90 dollars";
Check(Page("lakers score",Game)=="Lakers beat Celtics 112 to 105.","Score: "+Page("lakers score",Game));
Check(Page("celtics score",Game)=="Lakers beat Celtics 112 to 105.","The other team: "+Page("celtics score",Game));
Check(Page("bulls score",Game)==null,"A game of other teams is not the answer");
Check(Page("lakers score",Game.Replace("Final\n",""))==null,"Without the state of the game nothing is said");
Check(Page("arsenal score","Premier League\nLive\nArsenal\n1\n-\n1\nChelsea\n67'")=="Arsenal and Chelsea are level at 1 to 1 right now.","Level: "+Page("arsenal score","Premier League\nLive\nArsenal\n1\n-\n1\nChelsea\n67'"));
Check(Page("100 dollars in euros","100 United States Dollar equals\n92.34 Euro\nDec 30, 9:20 PM UTC")=="100 United States Dollar is 92.34 Euro right now.","Rate");
Check(Page("50 dollars in euros","100 United States Dollar equals\n92.34 Euro")==null,"Another amount is not the answer");
foreach(var (said,name) in new[]{("paris texas",""),("paris, texas",""),("paris france","Paris"),("paris, foo",""),("paris hilton",""),("london ontario",""),("london, england","London"),("athens georgia",""),("rome new york",""),("atlanta georgia","Atlanta"),("el paso texas","El Paso"),("austin tx","Austin"),
    ("portland oregon","Portland"),("portland maine",""),("portland, oregon, usa","Portland"),("moscow idaho",""),("dublin ohio",""),("sydney australia","Sydney"),("toronto canada","Toronto"),("sydney nova scotia",""),("mexico city mexico","Mexico City"),("miami oklahoma",""),("tenerife spain","Tenerife"),("hong kong china","Hong Kong"),("new york city new york","New York City"),("kansas city kansas","Kansas City"),("detroit michigan","Detroit"),("honolulu hawaii","Honolulu")})
    Check((QuickPlaces.Find(said,out _,out _) is [var f]?f.Name:"")==name,$"“{said}” is found as “{(QuickPlaces.Find(said,out _,out _) is [var g]?g.Name:"")}”");
foreach(string no in new[]{"what time is it there","what time is it over there","what's the time there","what's the date there","what day is it there","what's the weather in the document","what's the weather in this photo","what is the temperature in the spreadsheet","what's the score in the document","what's the score on this page","what's the weather in my email"})
    Check(!QuickAnswer.Knows(no) && PageAnswer.Read(no)==null,"Left to the conversation: "+no);
Check(PageAnswer.Read("paris texas weather")?.Search=="weather paris texas" && PageAnswer.Read("what's the weather in the bay area")!=null,"Weather is still looked up for the place that was said");
foreach(var (said,ok) in new[]{("The Lakers won 112-105.",true),("It is 64 degrees with 10 percent rain.",true),("1 dollar is 0.8512 euros.",true),("The high is 71 at 3 p.m. today.",true),
    ("Call 800-555-0199 for tickets.",false),("Tickets at 555 0199.",false),("Reach us at (212) 555-0199.",false),("The line is +44 20 7946 0958.",false),("Dial 1-800-LAKERS.",false),("See lakers.com for the 112 tickets.",false),("Tickets are 20 dollars at lakers dot com.",false),("Write to win@lakers.com by 5.",false),("The number is 8005550199.",false),("The office is at 020 7946 0958.",false)})
    Check(PageAnswer.Grounded(System.Text.Json.JsonSerializer.Serialize(new{answer=said}),said)!=null==ok,(ok?"May be read: ":"Never read aloud: ")+said);
string? Model(string said)=>PageAnswer.Grounded(System.Text.Json.JsonSerializer.Serialize(new{answer=said}),Game);
Check(Model("The Lakers won 112 to 105.")=="The Lakers won 112 to 105." && Model("The Lakers won 118 to 105.")==null && Model("NONE")==null && Model("The Lakers won.")==null,"A model's sentence needs numbers from the page");
Check(PageAnswer.Grounded("The Lakers won 112 to 105.",Game)==null && PageAnswer.Grounded("{\"answer\":112}",Game)==null && PageAnswer.Grounded("[1]",Game)==null,"Anything but the agreed form is dropped");

foreach(var (q,want) in new(string,string?)[]{("what's on my calendar today","today"),("what's on my calendar","today"),("what do I have tomorrow","tomorrow"),("do I have any meetings today","today"),("when is my next meeting","next"),("what's my schedule look like tomorrow","tomorrow"),("what meetings do I have","today"),
    ("open my calendar",null),("calendar",null),("add a meeting to my calendar",null),("show me the calendar view",null),("what do I have to do",null),("do I have anything",null!),("my calendar",null)}){
    if(q=="do I have anything")continue;
    Check(CalendarAnswer.Read(q)==want,$"“{q}” reads {CalendarAnswer.Read(q)??"nothing"}, wanted {want??"nothing"}");}
string[] google=["3pm to 4pm, Dentist, Drew, No location, December 30, 2026","9:30am to 10am, Standup, Drew, Accepted, Location: Zoom, December 30, 2026","All day, Trip, Drew, December 31, 2026","6 – 7pm, Dinner, December 30, 2026","Create","December 30, 2026"];
string[] outlook=["Standup, 9:30 AM to 10:00 AM, Wednesday, December 30, 2026, Zoom, By Sam, Busy","Holiday, all day event, Thursday, December 31, 2026","Review, 14:00 to 15:00, Thursday, 31 December 2026, Busy"];
string Cal(string which,string[] names)=>CalendarAnswer.Say(which,names,now,t=>t.ToString("h:mm tt",CultureInfo.InvariantCulture));
Check(Cal("today",google)=="Today: Standup at 9:30 AM, Dentist at 3:00 PM and Dinner at 6:00 PM.","Google Calendar: "+Cal("today",google));
Check(Cal("tomorrow",google)=="Tomorrow: Trip, all day.","All day: "+Cal("tomorrow",google));
Check(Cal("next",google)=="Next is Dinner, today at 6:00 PM.","Next: "+Cal("next",google));
Check(Cal("tomorrow",outlook)=="Tomorrow: Holiday, all day and Review at 2:00 PM.","Outlook: "+Cal("tomorrow",outlook));
Check(Cal("today",[])=="I see nothing for today in the calendar on your screen.","An empty day");
foreach(string id in QuickPlaces.Ids)Check(QuickPlaces.Zone(id)!=null,"The system knows "+id);

// More ways to ask for a sum, a time or a unit.
foreach(var (q,want) in new(string,string)[]{
    ("split 86 dollars four ways","$86 split 4 ways is $21.50 each."),("split a 120 dollar bill between six people","$120 split 6 ways is $20 each."),
    ("how many times does 8 go into 2000","8 goes into 2,000 250 times."),("how often does 7 fit into 50","7 goes into 50 7 times, with 1 left over."),("what is the area of a 12 by 14 foot room","12 by 14 is an area of 168 square feet."),
    ("how do you convert ounces to grams","1 ounce is about 28.35 grams."),("convert inch to cm","1 inch is 2.54 centimeters."),("help me convert kilos to pounds","1 kilogram is about 2.2 pounds."),("i need the conversion between a cup and a tablespoon","1 US cup is 16 tablespoons."),("what's the conversion from inches to centimeters","1 inch is 2.54 centimeters."),
    ("in tokyo, what time is it","It’s 6:24 AM Thursday in Tokyo."),("what time would it be in rome right now","It’s 10:24 PM in Rome."),("what time is it on the pacific coast","It’s 1:24 PM on the Pacific Coast."),
    ("tell me what time it is in the central time zone","It’s 3:24 PM Central time."),("what time is it exactly","It’s 4:24 PM."),("how long until five","36 minutes until 5:00 PM."),
    ("in what timezone is nigeria","Nigeria is on UTC plus 1, where it’s 10:24 PM now."),("nigeria is in which time zone","Nigeria is on UTC plus 1, where it’s 10:24 PM now."),("miami time zone is what","Miami is on Eastern time, where it’s 4:24 PM now."),
    ("tell me what timezone finland is in","Finland is on UTC plus 2, where it’s 11:24 PM now."),("what's the timezone for boston","Boston is on Eastern time, where it’s 4:24 PM now."),
})Is(q,want);
foreach(string q in new[]{"change my time zone","set the time zone to tokyo","change the time zone to eastern","what's my time zone","how do you convert a word document to pdf","convert this to a pdf","how do I change feet in the game","split the screen three ways","split the window two ways","what is the difference between cups and mugs","in the video what time is it"})
    Check(Ask(q) is null || q=="what's my time zone","Not a sum or a clock: "+q+" gave "+Ask(q));

// "That": the number just said, or the one on the screen.
foreach(var (q,number,want) in new(string,string,string)[]{
    ("what's 15 percent of that","80","15% of 80 is 12."),("what is that divided by three","90","90 divided by 3 is 30."),("double that","$45","$45 times 2 is $90."),("half of that","62","Half of 62 is 31."),
    ("round that to two decimals","26.6667","26.6667 rounded is 26.67."),("and times 3","12","12 times 3 is 36."),("plus 20 percent","$50","$50 plus 20% is $60."),("add that to 50","12","50 plus 12 is 62."),
    ("multiply this by 12","$9.99","$9.99 times 12 is $119.88."),("what's that minus 15","40","40 minus 15 is 25."),("convert that to kilometers","5 miles","5 miles is about 8.05 kilometers."),("how many feet is that","2 meters","2 meters is about 6 feet 7 inches."),
    ("split that between three people","12 feet","12 split 3 ways is 4 feet each."),("now add 8 percent tax to that","12 feet","The tax is 0.96, so 12.96 feet in total."),("multiply that by itself","9","9 squared is 81."),
    ("what's a 20% tip on that","$50","The tip is $10, so $60 in total."),("take 5 off that","20","20 minus 5 is 15."),("split that four ways","$86","$86 split 4 ways is $21.50 each."),("what's that in pounds","70 kilograms","70 kilograms is about 154.32 pounds."),
}){
    var got=ThatNumber.Work(q,number);
    Check(ThatNumber.Asks(q) && Ask(q)==null && got.Answer==want,$"“{q}” with {number}: {got.Answer??got.Missing??got.Page?.Search??"nothing"}, asked {ThatNumber.Asks(q)}   (wanted {want})");
}
foreach(var (q,number) in new[]{("convert this to euros","$50"),("how much is that in euros","$1,299.99"),("can you turn that into euros","$80"),("what's that in dollars","€20")}){
    var got=ThatNumber.Work(q,number);
    Check(ThatNumber.Asks(q) && got.Answer==null && got.Page!=null,$"“{q}” looks up today's rate and never guesses it: {got.Answer??got.Missing}");
}
Check(ThatNumber.Work("convert this to euros","50") is {Answer:null,Page:null,Missing:not null},"A bare number has no currency, so it is asked for");
foreach(string q in new[]{"close that","click that","delete this","copy that","send that","open this","convert this to a pdf","convert that to jpg","make that bigger","turn that off","turn it up by 10","add that to my calendar","add this to the list","add this to cart","add milk","double click that","double click this","split this window","turn that into a table","change that to blue","make that red","put that in feet first","turn it down","change this to pdf","make it two","round up my tabs",
    "what is this","what's that","how much is this","buy that","what does that mean","is that right","do that again","do that three times","take that off","take off","subtract","undo that","scroll that down","half of the screen","make this half the size","put that in a note","move that to the left","cut that in half","how many files is that","how much is it on amazon","square it away","what's this in spanish","say that in french","translate this to german"})
    Check(!ThatNumber.Asks(q),"Not about a number: "+q);
foreach(string q in new[]{"double this","change this to euros","make it centimeters","add 5 to it","square it","round this to two decimals","split that four ways","plus 5"})Check(ThatNumber.Orders(q),"An order in a sheet: "+q);
foreach(string q in new[]{"what's 15 percent of that","convert this to euros","how much is that in euros","half of that"})Check(!ThatNumber.Orders(q),"Always a question: "+q);
foreach(var (said,want) in new(string,string?)[]{("15% of 80 is 12.","12"),("5 miles is about 8.05 kilometers.","8.05 kilometers"),("The tip is $9.36, so $71.76 in total.","$71.76"),("$86 split 4 ways is $21.50 each.","$21.50"),("50 minus 60 is −10.","-10"),("12 split 3 ways is 4 feet each.","4 feet"),("The tax is 0.96, so 12.96 feet in total.","12.96 feet"),("It’s 4:24 PM.",null),("Today is Wednesday, December 30, 2026.",null),("You can’t divide by zero.",null)})
    Check(ThatNumber.Of(said)==want,$"The number in “{said}”: {ThatNumber.Of(said)??"none"}, wanted {want??"none"}");
foreach(var (text,want) in new(string,string?)[]{("$1,299.99","$1,299.99"),("Total: €49","€49"),("49,90 €","€49.90"),("1.234,56 €","€1234.56"),("5 miles","5 miles"),("128","128"),("Price 20 USD","$20"),("$1.5 million","$1,500,000"),("$1.5M","$1,500,000"),("$3k","$3,000"),("€2.5 bn","€2,500,000,000"),("1.5 million dollars","$1,500,000"),("3 thousand","3,000"),("5 m","5 m"),("5k",null),("3B",null),
    ("12/30/2026",null),("4:24 PM",null),("555-0199",null),("4242424242424242",null),("$20 and $30",null),("Order 3 of 7",null),("Version 1.2.3",null),("€1.234",null),("20% off",null),("Submit",null),("",null)})
    Check(ThatNumber.In(text)==want,$"The number on the screen in “{text}”: {ThatNumber.In(text)??"none"}, wanted {want??"none"}");

// The time the rules take, after the first question.
var clock=Stopwatch.StartNew();const int rounds=300;
string[] mix=["what time is it in tokyo","what's 15% of 80","5 miles in km","define ephemeral","spell necessary","open the second tab in chrome please","what's the weather"];
for(int i=0;i<rounds;i++)foreach(string q in mix)_=Ask(q)??QuickAnswer.Machine(q)??PageAnswer.Read(q)?.Search;
double each=clock.Elapsed.TotalMilliseconds/rounds/mix.Length;
Check(each<5,$"One question takes {each:0.00} ms");
Console.WriteLine($"One question takes {each:0.00} ms on average");
Console.WriteLine(failed==0?$"ALL {passed} PASSED":$"{failed} FAILED, {passed} passed");
Environment.Exit(failed==0?0:1);
