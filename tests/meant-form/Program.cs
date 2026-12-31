using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

// Usage: MeantForm <built app folder> [file with id, kind, sentence, -, form, request in tabs]
// The AI model fills in a form for an everyday request. This checks what the program lets such a form do, with the
// person's words and a form that is right, wrong or made up. No model, window, sound or input is used.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var app=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists));
const BindingFlags Any=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
object? Call(string type,string name,params object?[] a)
{
    var m=app.GetType("DrewOrbit."+type,true)!.GetMethods(Any).FirstOrDefault(m=>m.Name==name && m.GetParameters() is var p && p.Length>=a.Length && p.Skip(a.Length).All(x=>x.HasDefaultValue) && p.Take(a.Length).Zip(a).All(z=>z.Second==null || z.First.ParameterType.IsInstanceOfType(z.Second)))
        ??throw new Exception($"{type}.{name} is gone");
    return m.Invoke(null,[..a,..m.GetParameters().Skip(a.Length).Select(p=>p.DefaultValue)]);
}
object? Part(object? o,string name)=>o?.GetType().GetField(name)?.GetValue(o)??o?.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(o);
var now=new DateTime(2026,12,30,16,24,0);
// Which older rule takes the finished request. It must be one of the everyday ones.
string? Taker(string said)
{
    string cmd=(string)Call("Actions","CommandText",said)!;
    if(Call("DelayCommand","Read",said) is {} d)return "timers, "+d;
    if(Call("DelayRequest","Read",said,new DateTimeOffset(now,TimeSpan.Zero),TimeZoneInfo.Utc) is {} wait && (Part(wait,"Item1")??Part(wait,"Item2")) is {} w)return "timers, "+w;
    if(Call("ListAsk","Read",cmd) is {} l)return "lists, "+l;
    if(Call("QuickPage","Read",cmd,now) is {} g)return "page, "+Part(g,"Url");
    if(Call("CalendarAnswer","Read",cmd) is {} c)return "calendar, "+c;
    if(Call("QuickAnswer","Read",cmd,now.ToUniversalTime(),TimeZoneInfo.Utc,CultureInfo.InvariantCulture) is {} q)return "answer, "+q;
    if(Call("VolumeRequest","Read",said) is {} v)return "volume, "+v;
    return null;
}
string? Read(string said,string reply)
{
    if(Call("MeantForm","Might",said) is not true)return null;
    var r=Call("MeantForm","Read",reply,said,now);
    return r==null?null:(string?)Part(r,"Said")??(Part(r,"Answer") is string a?"[says] "+a:"[page] "+Part(Part(r,"Page"),"Url"));
}
if(args.Length>1){
    foreach(string line in File.ReadLines(args[1])){var w=line.Split('\t');if(w.Length>5 && w[5]!="" && !w[5].StartsWith("https") && !w[5].StartsWith("I don"))Console.WriteLine($"{w[1]} | {w[2]} | {w[5]} | {Taker(w[5])??"NOBODY"}");}
    return 0;
}
string F(string act,string what="")=>JsonSerializer.Serialize(new Dictionary<string,string>{["do"]=act,["what"]=what});
// What a right form leads to, and that an older rule takes the finished request. Volume and coins have their own turn.
foreach(var (said,act,what,want) in new(string,string,string,string)[]{
    ("could an alarm be put in for quarter to 7 tomorrow","alarm","quarter to 7","set an alarm for quarter to 7 tomorrow"),
    ("i already bought milk, take it off the shopping list","remove shopping","milk","remove milk from my shopping list"),
    ("yesterday i forgot milk, add it to the shopping list","add shopping","milk","add milk to my shopping list"),
    ("i have to be woken by 6 in the morning","alarm","6","set an alarm for 6 in the morning"),
    ("lets get a timer going","timer","","set a timer"),
    ("lets set a timer real quick","timer","","set a timer"),
    ("i gotta set a timer for 25 minutes","timer","25 minutes","set a timer for 25 minutes"),
    ("put olives on the grocery list unless they are already there","add shopping","olives","add olives to my shopping list"),
    ("make sure the alarm is set for 6 am","alarm","6 am","set an alarm for 6 am"),
    ("which are the reminders i've set","reminders","","what reminders do I have"),
    ("i am starving, where could we go","nearby","food","[page] https://www.google.com/maps/search/?api=1&query=restaurants%20near%20me"),
    ("how long will the drive to my destination be","route","my destination","[says] I don’t know where you’re going. I need the place."),
    ("does the climate in oslo feel warm on friday","weather","oslo on friday","[page] https://www.google.com/search?q=weather%20oslo%20on%20friday"),
    ("get a countdown going for 12 minutes","timer","12 minutes","set a timer for 12 minutes"),
    ("we are out of oat milk so it belongs on the shopping list","add shopping","oat milk","add oat milk to my shopping list"),
    ("we are out of bin liners and want them put on my shopping list","add shopping","bin liners","add bin liners to my shopping list"),
    ("when does our flight board","flight","board","[says] I don’t know which flight is yours. I need the airline and the flight number."),
    ("the grocery list should lose the pears, take them off","remove shopping","pears","remove pears from my shopping list"),
    ("does the grocery list mention pears anywhere","check shopping","pears","is pears on my shopping list"),
    ("give me the contents of the grocery list","read shopping","","what's on my shopping list"),
    ("the grocery list can be wiped, everything","clear shopping","","clear my shopping list"),
    ("water the ferns should go with my other chores, add it","add todo","water the ferns","add water the ferns to my to-do list"),
    ("run down the chores i have left","read todo","","what's on my to-do list"),
    ("which reminders are still waiting for me","reminders","","what reminders do I have"),
    ("is watering the ferns one of my reminders, check","check todo","watering the ferns","what reminders do I have"),
    ("how full does my schedule look on the 9th of june","calendar day","9th of june","what's on my calendar for june 9th"),
    ("how full does my schedule look tomorrow","calendar day","tomorrow","what's on my calendar tomorrow"),
    ("any appointments between 2 and 4 today","find meeting","between 2 and 4","what's on my calendar today"),
    ("which day was it that i have the appointment with dr. okafor","find meeting","okafor","[page] https://calendar.google.com/calendar/u/0/r/search?q=okafor"),
    ("there should be a meeting with priya at 3 pm tomorrow, put it in","new meeting","with priya at 3 pm tomorrow","[page] https://calendar.google.com/calendar/render?action=TEMPLATE&text=Meeting%20with%20priya&dates=20261231T150000/20261231T160000"),
    ("do we need umbrellas for the rain in oslo on friday","weather","oslo on friday","[page] https://www.google.com/search?q=weather%20oslo%20on%20friday%20rain"),
    ("has flight zz482 landed yet, or when","flight","zz482","[page] https://www.google.com/search?q=zz482%20flight%20status"),
    ("so when is my flight supposed to land","flight","my flight","[says] I don’t know which flight is yours. I need the airline and the flight number."),
    ("about how long is it to the zoo in tulsa by bus","route","the zoo in tulsa by bus","[page] https://www.google.com/maps/dir/?api=1&destination=zoo%20in%20tulsa&travelmode=transit"),
    ("i am starving, somewhere with ramen","nearby","ramen","[page] https://www.google.com/maps/search/?api=1&query=ramen%20near%20me"),
    ("we could eat, where to","nearby","eat","[page] https://www.google.com/maps/search/?api=1&query=restaurants%20near%20me"),
    ("did people like the gnocchi at bella's","reviews","gnocchi at bella's","[page] https://www.google.com/search?q=gnocchi%20at%20bella%27s%20reviews"),
    ("are the roads into tulsa clogged","traffic","tulsa","[page] https://www.google.com/search?q=traffic%20tulsa"),
    ("how many euros would 30 pounds get me","money","30 pounds","[page] https://www.google.com/search?q=how%20many%20euros%20would%2030%20pounds%20get%20me"),
    ("the clock in oslo shows what time","city time","oslo","what time is it in oslo"),
    ("the next holiday that is coming, which one","holiday","","what is the next holiday"),
    ("the next free day i get is when","holiday","","what is the next holiday"),
    ("make the volume go up to seventy percent","volume","up","turn the volume to seventy"),
    ("get the volume to 4 for me","volume","4","[says] I need the volume in percent, such as 40 percent."),
}){
    string? got=Read(said,F(act,what));
    Check(got==want,$"“{said}”: {got??"nothing"}   (wanted {want})");
    if(got!=null && got[0]!='[')Check(Taker(got)!=null,$"nobody takes “{got}”");
}
Check(Read("a coin toss should settle it, use a coin",F("coin"))=="flip a coin","coin");
Check(Read("throw some dice, the 20 sided ones",F("die","20"))=="roll a 20 sided dice","die");
Check(Read("this is a little too loud, the sound",F("volume","down"))=="turn the volume down","volume down");

// The form is wrong or made up. Then nothing comes of it, and the request keeps its usual route.
foreach(var (said,act,what,why) in new(string,string,string,string)[]{
    ("does the grocery list mention pears anywhere","add shopping","pears","a question adds nothing"),
    ("does the grocery list mention pears anywhere","clear shopping","","a question clears nothing"),
    ("does the grocery list mention pears anywhere","check shopping","apples","a word that nobody said"),
    ("give me the contents of the grocery list","remove shopping","contents","no word for removing"),
    ("start a new shopping list for the party","add shopping","party","a new list"),
    ("the alarm at 7 can be switched off","alarm","7","the opposite of a new alarm"),
    ("which alarm is it at 7","alarm","7","a question about an alarm"),
    ("i need an alarm at 7 am and at 9 am","alarm","7 am","two alarms"),
    ("the alarm went off at 7 again","alarm","7","a remark"),
    ("don't add pears to the grocery list","add shopping","pears","a refusal"),
    ("never mind the shopping list, no pears","remove shopping","pears","a refusal"),
    ("the reminder was far too late","reminders","","a remark"),
    ("i love the restaurants near the harbor","nearby","restaurants near the harbor","a remark"),
    ("the traffic was awful near tulsa","traffic","tulsa","a remark"),
    ("the volume of orders should go up","volume","up","another volume"),
    ("what temperature is the oven at","weather","oven","another temperature"),
    ("book a flight to oslo","flight","oslo","buying"),
    ("do you have meeting rooms at 3","new meeting","3","a room"),
    ("cancel the meeting with priya","new meeting","priya","the opposite"),
    ("i want an alarm each monday at 7","alarm","monday at 7","a repeating alarm would ring only once"),
    ("put some item on the grocery list","add shopping","item","nothing was named"),
    ("the chores of this weekend can be erased from my list","clear todo","","only a part of the list"),
    ("order the groceries for this week","read shopping","","an order"),
    ("check whether friday is free, then add a reminder for the fair","reminders","","a new reminder"),
    ("i should leave a bad review for bella's","reviews","bella's","writing one"),
    ("if i have 40 dollars and spend 12, how many dollars remain","money","40 dollars","arithmetic"),
    ("whats the time difference to oslo","city time","oslo","not a clock time"),
    ("turn the volume down when the film is over","volume","down","later, not now"),
    ("how far is it from the harbor to the zoo","route","zoo","the start would be lost"),
    ("view the calendar for july","calendar day","july","the calendar on the open page"),
    ("the ones with 4 stars, reviews only","reviews","4 stars","a filter on the open page"),
    ("some other currency","money","other currency","no currency"),
    ("put a task on friday morning","add todo","friday morning","only a time"),
    ("the to-do list needs friday morning","add todo","friday morning","only a time"),
    ("view when the timer rings","timer","","a question about a timer"),
    ("set the timer for the new task","timer","the new task","no length"),
    ("phone the closest bakery","nearby","bakery","a call"),
    ("my flight was late again","flight","flight","a remark"),
    ("the euro fell against the dollar","money","euro against the dollar","a remark"),
    ("i have two meetings on june 9th","calendar day","june 9th","a remark"),
    ("she added eggs to the grocery list yesterday","add shopping","eggs","somebody else did it"),
    ("i always put milk on the shopping list","add shopping","milk","a habit"),
    ("i told her to take the bread off the shopping list","remove shopping","bread","told to somebody"),
    ("nothing feels better than to clear my to-do list","clear todo","","a remark"),
    ("do you know when their appointment is","find meeting","their","nobody was named"),("maybe I can get you an appointment with the dentist","find meeting","dentist","an offer to somebody"),("let us begin with your alarm","alarm","","about somebody's alarm"),
    ("i have an alarm at 7","alarm","7","it is there already"),
    ("the timer says ten minutes","timer","ten minutes","a remark"),
    ("okay, I'll set a timer for 20 minutes and start the rice","timer","20 minutes","the person does it"),
    ("fine, I'll make an appointment on Monday","new meeting","Monday","the person does it"),
    ("we'll put soap on the shopping list later","add shopping","soap","the person does it"),
    ("that will be eight dollars","money","eight dollars","a price"),
    ("eight euros each","money","eight euros","a price"),
    ("five hundred dollars!","money","five hundred dollars","a price"),
    ("you have an appointment with Dr. Hill","find meeting","Dr. Hill","said to somebody"),
    ("what is on your calendar","calendar day","","somebody else's calendar"),
    ("let me check and see how the calendar looks","calendar day","","the person does it"),
    ("i have to stop at the grocery store and buy some snacks","add shopping","snacks","no list is meant"),
    ("where does that bus go","route","bus","a bus on the street"),
    ("did they enjoy the restaurant","reviews","the restaurant","no name"),
    ("is milk off the shopping list","remove shopping","milk","a question"),
    ("milk can come off the shopping list later","remove shopping","milk","for later"),
    ("where is this bus going","route","this bus","a bus on the street"),
    ("he needs a reminder of what he promised","reminders","","a remark"),
    ("it is too loud in here and I can't think","volume","down","the room"),
    ("this party is too loud for me","volume","down","the room"),
    ("the music was louder last time","volume","louder","a remark"),
    ("i have a meeting with my lawyer tomorrow","new meeting","with my lawyer tomorrow","it is there already"),
    ("mark all tasks as done","clear todo","","done is not deleted"),
    ("delete all tasks","clear todo","","the tasks of the open window"),
    ("hold the timer","timer","","a timer that runs"),
    ("start the timer in the game","timer","","another timer"),
    ("bid 40 dollars","money","40 dollars","a deed"),
    ("pay 20 dollars","money","20 dollars","a deed"),
    ("show the tasks assigned to me","read todo","","the tasks of the open window"),
    ("turn up the volume of my voice in the recording","volume","up","the volume of a recording")}){
    Check(Read(said,F(act,what)) is not {} got,$"“{said}” with {act} {what} ({why}): {Read(said,F(act,what))}");
}
// Refused, over already, or somebody else's doing: whatever form the model fills in, nothing changes.
string[] changes=["add shopping","remove shopping","clear shopping","add todo","remove todo","clear todo","alarm","timer","new meeting","volume"];
foreach(string said in new[]{
    "no milk on the shopping list please","I would rather not have milk on my shopping list","nobody should add milk to my shopping list","stop adding milk to my shopping list","avoid putting candy on the shopping list",
    "I already took milk off my shopping list","milk is off my shopping list now","hold off on adding milk to my shopping list","keep all of my shopping list","leave everything on my shopping list","print all of my shopping list",
    "can you read everything on my shopping list","my wife cleared the whole shopping list","I have to wake up at 6 tomorrow, no alarm needed","I have an alarm at 7 already","I need the alarm at 7 gone","my alarm woke me at 6 like I want",
    "give me a reason to wake up at 6","the neighbors are too loud","the volume was too low in the movie","my mic volume is too low","turn down the offer, it sounds loud","turn the brightness up and the sound off",
    // New ones, written after the repair.
    "no more bread on the grocery list","I'd rather leave rice on the shopping list","there is nothing on my shopping list","my son put chips on the shopping list","we took the eggs off the grocery list","Sarah already cleared the shopping list",
    "please leave the to-do list alone","the kids erased my to-do list","don't you dare clear my to-do list","skip the shopping list today","save everything on the shopping list","how expensive is everything on my shopping list",
    "no alarm for tomorrow please","I set an alarm for 7 already","my old alarm at 5 is gone","it is pointless to set an alarm for 5","my dog wakes me at 6 without an alarm","he had an alarm set for 8",
    "no timer for the eggs","the timer for ten minutes is over","my sister set a timer for five minutes","the dog is loud","the music outside is too loud","the bass is too loud","the sound of the movie was low",
    "no meeting with Sam tomorrow","we had a meeting with Sam at 3","my boss put a meeting with Sam at 3","I would not schedule a meeting with Sam at 3"})
    foreach(string act in changes)foreach(string what in new[]{"","milk","bread","rice","eggs","chips","candy","6","7","5","8","ten minutes","five minutes","up","down","sam at 3","sam tomorrow","everything"})
        if(what=="" || said.Contains(what,StringComparison.OrdinalIgnoreCase) || act=="volume")
            Check(Read(said,F(act,what)) is not {} got,$"“{said}” with {act} {what}: {Read(said,F(act,what))}");
// Asked for all the same.
foreach(var (said,act,what,want) in new(string,string,string,string)[]{
    ("take milk off my shopping list","remove shopping","milk","remove milk from my shopping list"),
    ("I bought the milk so take it off my shopping list","remove shopping","milk","remove milk from my shopping list"),
    ("I no longer need milk on my shopping list","remove shopping","milk","remove milk from my shopping list"),
    ("I need an alarm for 7 in the morning","alarm","7","set an alarm for 7 in the morning"),
    ("wipe my whole shopping list","clear shopping","","clear my shopping list"),
    ("the sound is too low","volume","up","turn the volume up"),
    ("would you add milk to the shopping list","add shopping","milk","add milk to my shopping list"),
    ("a meeting with Sam at 3 should be in my calendar","new meeting","Sam at 3","[page] https://calendar.google.com/")}){
    string? got=Read(said,F(act,what));Check(got!=null && got.StartsWith(want,StringComparison.Ordinal),$"“{said}”: {got??"nothing"}   (wanted {want})");
}
// Two changes in one sentence: both halves, each by itself, and an older rule takes the second one too.
string? Both(string said,string reply)=>Call("MeantForm","Might",said) is true && Call("MeantForm","Read",reply,said,now) is {} r?Part(r,"Said")+" + "+Part(r,"Then"):null;
foreach(var (said,act,what,want) in new(string,string,string,string)[]{
    ("take the leeks off the grocery list and put turnips on it","remove shopping","leeks","remove leeks from my shopping list + add turnips to my shopping list"),
    ("the grocery list needs turnips so add turnips and then remove the leeks","add shopping","turnips","add turnips to my shopping list + remove leeks from my shopping list"),
    ("cross mow the lawn off my chores and add rake the leaves instead","remove todo","mow the lawn","remove mow the lawn from my to-do list + add rake the leaves to my to-do list"),
    ("i need an alarm at 6 am tomorrow and another one for 7:15 am","alarm","6 am","set an alarm for 6 am tomorrow + set an alarm for 7:15 am tomorrow")}){
    string? got=Both(said,F(act,what));Check(got==want,$"“{said}”: {got}, expected {want}");
    foreach(string part in want.Split(" + "))Check(Taker(part)!=null,"nobody takes “"+part+"”");
}
foreach(var (said,act,what,why) in new(string,string,string,string)[]{
    ("take the leeks off the grocery list and add it","remove shopping","leeks","nothing named"),
    ("take the leeks off the grocery list and remove the turnips and add rice","remove shopping","leeks","three changes"),
    ("take the leeks off the grocery list and add a reminder","remove shopping","leeks","a reminder isn't an item"),
    ("wake me with an alarm at 6 and another at 7","alarm","6","two open questions"),
    ("take the leeks off the grocery list and delete the whole list","remove shopping","leeks","emptying needs its own question")})
    Check(Both(said,F(act,what)) is not {} got,$"“{said}” ({why}): {Both(said,F(act,what))}");
foreach(string reply in new[]{"","none","{}","{\"do\":\"none\",\"what\":\"\"}","{\"do\":\"format the disk\",\"what\":\"\"}","{\"do\":5,\"what\":\"pears\"}","[1]","{\"do\":\"add shopping\"}"})
    Check(Read("we are out of pears so they belong on the shopping list",reply)==null,"broken form "+reply);

// The model isn't even asked.
foreach(string said in new[]{"tell me about the moon","thanks","open the settings","scroll down a bit","who wrote hamlet","click the calendar button","add a row to this spreadsheet for the shopping list","when i say wake me set an alarm","write \"set an alarm\" in here",
    "how do you set an alarm on an iphone","turn that column into dollars","filter the restaurants by price","switch to the calendar view","press the alarm icon","draft a post about the traffic in tulsa","why is the volume of a sphere like that","the email about the meeting","message sam when is the meeting with priya","ask anna what time the flight lands"})
    Check(Call("MeantForm","Might",said) is false,"asked for “"+said+"”");
// Every kind the model may choose is in the grammar, and nothing else is.
string grammar=(string)app.GetType("DrewOrbit.MeantForm")!.GetField("Grammar",Any)!.GetValue(null)!;
Check(grammar.Contains("\"none\"") && !grammar.Contains("delete") && !grammar.Contains("send"),"the grammar");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
