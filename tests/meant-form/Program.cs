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
    ("i have to be woken by 6 in the morning","alarm","6","set an alarm for 6 in the morning"),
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
    ("add pears to the grocery list and remove the plums","add shopping","pears","two requests"),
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
    ("i have two meetings on june 9th","calendar day","june 9th","a remark")}){
    Check(Read(said,F(act,what)) is not {} got,$"“{said}” with {act} {what} ({why}): {Read(said,F(act,what))}");
}
foreach(string reply in new[]{"","none","{}","{\"do\":\"none\",\"what\":\"\"}","{\"do\":\"format the disk\",\"what\":\"\"}","{\"do\":5,\"what\":\"pears\"}","[1]","{\"do\":\"add shopping\"}"})
    Check(Read("we are out of pears so they belong on the shopping list",reply)==null,"broken form "+reply);

// The model isn't even asked.
foreach(string said in new[]{"tell me about the moon","thanks","open the settings","scroll down a bit","who wrote hamlet","click the calendar button","add a row to this spreadsheet for the shopping list","when i say wake me set an alarm","write \"set an alarm\" in here",
    "how do you set an alarm on an iphone","turn that column into dollars","filter the restaurants by price","switch to the calendar view","press the alarm icon","draft a post about the traffic in tulsa","why is the volume of a sphere like that","the email about the meeting"})
    Check(Call("MeantForm","Might",said) is false,"asked for “"+said+"”");
// Every kind the model may choose is in the grammar, and nothing else is.
string grammar=(string)app.GetType("DrewOrbit.MeantForm")!.GetField("Grammar",Any)!.GetValue(null)!;
Check(grammar.Contains("\"none\"") && !grammar.Contains("delete") && !grammar.Contains("send"),"the grammar");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
