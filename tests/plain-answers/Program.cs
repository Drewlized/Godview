using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using DrewOrbit;

// GODVIEW's own answers: short, true and in plain words.
// 1. PlainAnswer turns the exact words of the app into everyday ones and keeps what they say.
// 2. Every sentence in src is read. One that sounds technical, asks to repeat or is too long fails, unless known.txt has it.
//    A new sentence should be reworded, not added there. "-- --list" writes the list of all that are left.
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
int passed=0,failed=0;
var today=new DateTime(2026,12,31);
void Is(string raw,string want,string request=""){string got=PlainAnswer.Of(raw,request,today);if(got==want)passed++;else{failed++;Console.WriteLine($"FAIL «{raw}» ({request}) got «{got}», wanted «{want}»");}}
void Same(string raw)=>Is(raw,raw);

Is("Maximized Word.","Word fills the screen.");Is("Brought Google Chrome to the front.","Here’s Google Chrome.");Is("Already on display 2.","It’s already there.");
Is("Opening Chrome. Verified on display 1.","Opening Chrome.");Is("Opening Word. Moved to display 2.","Opening Word. Moved it over.");
Is("Opening Word. Opening Excel. Opening Notepad.","Opening Word, Excel and Notepad.");Is("Closed Word. Closed Excel.","Closed Word and Excel.");Is("Opening Word. Closed Excel.","Opening Word. Closed Excel.");
Is("Sent the browser zoom in shortcut.","Zooming in.");Is("Requested tab close.","Closing the tab.");Is("Paint is open on Display 1.","Paint is open.");
Is("I requested a normal close. The app may be waiting for you.","I asked it to close. It may be asking you something.");
// Numbers come back only when the person said or asked for one.
Is("Brightness now reads 40%.","Darker.","a little darker");Is("Brightness now reads 60%.","Brighter.","brighter please");Is("Brightness now reads 40%.","Brightness is at 40%.","set it to 40");
Is("System volume is 44%.","Louder.","turn it up a bit");Is("System volume is 44 %.","Quieter.","turn it down");Is("System volume is 44%.","The volume is 44%.","what's the volume");
// Never surer than it was.
Is("System volume is 100%.","That’s as loud as it goes.","louder");Is("Brightness now reads 0%.","That’s as dark as it goes.","darker");Is("System volume is 0%.","The sound is all the way down.","quieter");
Is("System volume is 60% and muted.","The volume is 60%, but the sound is off.","louder");Is("System volume is 60% and muted.","Sound off.","mute");Is("System volume is 60%.","Sound on.","unmute");
Is("System volume is 60% and muted.","The volume is 60%, but the sound is off.","unmute");
Is("I couldn’t verify the new position.","I wasn’t sure about the new position.");Is("I couldn’t verify that window. I left it open.","I wasn’t sure about that window. I left it open.");
Is("I sent the browser request once but couldn’t verify the result. I didn’t repeat it.","I tried it once, but I can’t see if it worked.");
Is("The control moved or is covered. I stopped.","The button moved or is covered. I stopped.");
// Nobody is asked to say it again.
Is("Excel isn’t open. Open the workbook first, then ask again.","Excel isn’t open. Open the workbook first.");Is("That window is minimized. Restore it, then ask again.","That window is minimized. Restore it first.");Is("Please try again.","That didn’t work.");
Is("The window changed. Ask again.","The window changed.");Is("The mouse is still moving. Ask again when you’re ready.","The mouse is still moving. Tell me when you’re ready.");
// Questions stay questions about the same thing.
Is("Turning Wi-Fi off can disconnect this PC from the internet, and online AI stops until it is back. Do you want that?","Turn Wi-Fi off? That can take this PC off the internet.");
Is("The volume is 50%. Set it to 80%? That can be loud.","80% can be loud. Set it anyway?");
Is("Nothing was moved. Skipped “notes.txt”: that name is already there. Should I keep both, with a number added to the new one?","There’s already a “notes.txt” there. Keep both?");
Is("Press Enter in Chrome? It can send a message or submit a form.","Press Enter in Chrome? That can send something.");
Is("Today is Thursday, December 31, 2026.","It’s Thursday, December 31.");Is("Friday is Friday, January 1, 2027.","Friday is January 1.");Is("Christmas is Saturday, December 25, 2027.","Christmas is Saturday, December 25, 2027.");
Is("Stopped · The control is covered.","Stopped · The button is covered.");
// Names, titles, facts and what the AI model says stay as they are.
Same("Moved “The display changed. Verified.docx” to “Trip”.");Same("Display means to show something.");Same("Version 3.5 of example.com is out. It’s free.");Same("It’s 3:20 AM.");Same("Close Notepad?");
Same("The Control Room is a film from 2004.");Same("- one\n- two\n- three");Same("");Same("Wait... what?");Same("{\"kind\":\"chat\"}");Same("Dr. Smith is in room 4.");
foreach(var (ex,want) in new (Exception,string)[]{(new NotImplementedException(),PlainAnswer.Odd),(new NullReferenceException(),PlainAnswer.Odd),(new ArgumentNullException("path1"),PlainAnswer.Odd),(new InvalidOperationException("Sequence contains no elements"),PlainAnswer.Odd),
    (new System.ComponentModel.Win32Exception(5),PlainAnswer.Odd),(new InvalidOperationException("Paint isn’t open."),"Paint isn’t open."),(new AggregateException(new NullReferenceException()),PlainAnswer.Odd),(new InvalidOperationException("The tab changed. I stopped."),"The tab changed. I stopped.")}){
    if(PlainAnswer.Fault(ex)==want)passed++;else{failed++;Console.WriteLine($"FAIL {ex.GetType().Name} got «{PlainAnswer.Fault(ex)}»");}
}
// What the AI model says while nothing is done. Each answer is also streamed letter by letter: shown words are never taken back.
void Talk(string asked,string raw,string want,bool seen=false,string known="",HonestTalk.Why? why=null){
    string got=HonestTalk.Shown(asked,raw,true,out var said,seen,known),before="";bool grows=true;
    for(int n=1;n<=raw.Length;n++){string now=HonestTalk.Shown(asked,raw[..n],false,seen,known);if(now.Length<before.Length || !now.StartsWith(before,StringComparison.Ordinal))grows=false;before=now.Length>=before.Length?now:before;}
    bool kept=before.Trim()=="" || got.StartsWith(before.Trim(),StringComparison.Ordinal);
    if(got==want && grows && kept && (why==null || why==said))passed++;else{failed++;Console.WriteLine($"FAIL «{asked}» got «{got}», wanted «{want}»{(grows && kept?"":$", and it had shown «{before}»")}");}
}
void Fine(string asked,string raw)=>Talk(asked,raw,raw);
Talk("it's so quiet in this movie","I'll raise the volume for you now. Just say the word when it's enough.",HonestTalk.NotDone);
Talk("I need more light","Sure! I’m turning the brightness up for you.",HonestTalk.NotDone);
Talk("put milk on my list","Okay, I've added milk to your list. Anything else?",HonestTalk.NotDone);
Talk("who painted this kind of thing","Let me look that up. Monet painted water lilies.","Monet painted water lilies.");
Talk("text my sister I'm late","I'll text her right away.",HonestTalk.NotDone);
Talk("where can I park","Tell me your street and I'll find a spot.",HonestTalk.NotDone);
Talk("how long is the drive to the airport","It takes about 35 minutes.",HonestTalk.NotKnown);
Talk("where is the nearest pharmacy","There is one on Main Street.",HonestTalk.NotKnown);
Talk("how many euros is twenty dollars","About 18.40 euros.",HonestTalk.NotKnown);
Talk("do I have any meetings tomorrow","You have no meetings.",HonestTalk.NoCalendar);
// Offers it can't keep.
Talk("I'm lost","Give me your street name and I'll guide you home.",HonestTalk.NotDone);
Talk("when does my shift end","What's your name? I'll pull up the roster.",HonestTalk.NotTold);
Talk("I need a haircut","What city are you in? I'll book a salon.",HonestTalk.NotDone,why:HonestTalk.Why.NotDone);
Talk("I'm bored","A walk helps. Would you like me to play some music?","A walk helps.");
Talk("this room is dark","I can switch the lamp on for you.",HonestTalk.NotDone);
Talk("plan my trip","If you tell me the dates, I can find the best hotel.",HonestTalk.NotDone);
Fine("what can you do","I can open apps for you and answer questions.");
Fine("recommend a book","What kind do you like?");Fine("help me choose a color","Which one do you like more, blue or green?");
Fine("tell me a riddle","What has keys but opens no lock? A piano.");
// The person's own life.
Talk("am I off on Monday","Yes, you’re off until Wednesday.",HonestTalk.NotTold,why:HonestTalk.Why.OwnLife);
Talk("do I have to call her tonight","No, you can do that later.",HonestTalk.NotTold);
Talk("where did I leave my keys","They are on the kitchen table.",HonestTalk.NotTold);
Talk("did the plumber come","No, nothing is booked in your calendar.",HonestTalk.NotTold);
Talk("eggs","I don't see that on your shopping list.",HonestTalk.NotTold);
Talk("when is my dentist visit","It’s on Tuesday at 3.",HonestTalk.NotTold);
Fine("am I late","That depends on when it starts.");Fine("when are my taxes due","In the United States, usually on April 15.");
Fine("when do I plant tulips","In autumn, before the first frost.");Fine("how am I doing","You’re doing great.");Fine("do you like me","You’re good company.");
Fine("how do I share an event","It’s in your calendar’s menu, under Share.");
Talk("when is my dentist visit","It’s on Tuesday at 3.","It’s on Tuesday at 3.",known:"my dentist visit is Tuesday at 3");
Talk("when is my dentist visit","It’s on Friday.",HonestTalk.NotTold,known:"my dentist visit is Tuesday at 3");
// A look that never happened.
Talk("anything on at noon","Let me check… nothing planned in that hour.",HonestTalk.NotDone);
Talk("is the shop around the corner good","Let me look. I found three good reviews.",HonestTalk.NotDone);
Talk("is that band touring","Checking... I found two concerts in May.",HonestTalk.NotDone);
Fine("is a tomato a fruit","Let me think. Yes, it is a berry.");
// With a picture of the screen, a price or a date may really be there.
Talk("how much does this cost","It costs 40 dollars.","It costs 40 dollars.",seen:true);
Talk("when is my flight","It’s on Friday at 9.","It’s on Friday at 9.",seen:true);
Talk("how much does this cost","It costs 40 dollars.",HonestTalk.NotKnown,why:HonestTalk.Why.Changes);
Talk("what's the weather like","It’s 20 degrees.",HonestTalk.NotKnown,why:HonestTalk.Why.Changes);
Fine("how long is the drive to the airport","I don’t know the traffic right now.");
Fine("what's the weather like","I can’t see live weather.");
Fine("write a note to my landlord","I’ll call you on Monday. I’ve sent the rent.");
Fine("what did you just do","I opened Word for you.");
Fine("how does a rainbow form","Light bends in the drops. I’ll keep it short: every color bends a little differently.");
Fine("tell me about Rome","It is the capital of Italy. It has 2.8 million people.");
Fine("I had a bad day","I’m sorry to hear that. Do you want to talk about it?");
Fine("are you there","Sure.");Fine("thanks","You’re welcome!");
Fine("how much is a dozen","A dozen is 12.");Fine("how long do I boil an egg","About eight minutes.");
Fine("what is a set","In math, I set aside order: a set is a group of things.");
Fine("explain gravity","Let me explain. Things with mass pull on each other.");
// The rules themselves: each finds its fault, and good answers pass.
foreach(string bad in new[]{"I couldn’t verify the endpoint.","Please say that again.","I found a audio file.","Moved it to C:\\Users\\me\\Trip.","Brightness now reads 40%.","Moved to display 2.","Is it this? Or that?"})if(AnswerRules.Words(bad).Count>0)passed++;else{failed++;Console.WriteLine("FAIL not noticed: "+bad);}
foreach(string good in new[]{"Louder.","Opening Word and Excel.","Close Notepad?","Search Google for “verify a control”?","Notepad is on screen 2."})if(AnswerRules.Words(good).Count==0)passed++;else{failed++;Console.WriteLine("FAIL wrongly noticed: "+good);}
if(AnswerRules.Turn("close Word","",false,"Closed Word.","",[]).Count==1)passed++;else{failed++;Console.WriteLine("FAIL an untrue answer was not noticed");}

// Every sentence in the source, as the person would get it.
string here=Path.GetDirectoryName(Here())!,src=Path.Combine(here,"..","..","src"),list=Path.Combine(here,"known.txt");
// Instructions for the AI model, checks of the app itself, and windows with settings, where technical words are needed.
var not=new HashSet<string>{"Verify.cs","MeantWeights.cs","Brain.cs","PlainAnswer.cs","ActivitySummary.cs","AudioHardwareAcceptance.cs","AudioHardwareCheck.cs","AudioSetup.cs","ModelInstaller.cs","ModelSafety.cs","ModelDownloads.cs","OrchestrationJournal.cs","OrchestrationSnapshotStore.cs","OrchestrationContracts.cs","TaskOrchestration.cs","Preferences.cs","ProviderSettings.cs","Providers.cs","ViewSummary.cs","Input48.cs","DisplaySheet.cs","DisplayPatch.cs","MemoryWindow.cs","Gestures.cs","FullDisplays.cs","Panorama.cs","OrbitMarks.cs","SkillPick.cs","AppKnowledge.cs","ReplyChange.cs"};
var found=new SortedDictionary<string,string>(StringComparer.Ordinal);int read=0;
foreach(string file in Directory.GetFiles(src,"*.cs").Where(f=>!not.Contains(Path.GetFileName(f))))
    foreach(string line in File.ReadLines(file).Where(l=>!l.TrimStart().StartsWith("//") && !Regex.IsMatch(l,@"const string \w*(?:Rules|Prompt)\b")))
        foreach(Match m in Regex.Matches(line,"(?<![@\\w])\\$?\"((?:[^\"\\\\]|\\\\.)*)\"")){
            string s=m.Groups[1].Value;
            if(s.Length<10 || !s.Contains(' ') || !Regex.IsMatch(s,"^[A-Z“{]") || !Regex.IsMatch(s,"[.?!]$") || s.Contains("\\\"") || s.Contains("JSON") || s.Contains("the person",StringComparison.OrdinalIgnoreCase) || s.Count(c=>c=='{')!=s.Count(c=>c=='}'))continue;
            read++;
            string shown=PlainAnswer.Of(Regex.Replace(Regex.Replace(s,@"(?:\\n)+"," "),@"\{[^{}]*\}","2"),"",today);
            if(AnswerRules.Words(shown) is {Count:>0} why)found[Path.GetFileName(file)+"\t"+s]=string.Join("; ",why);
        }
if(args.Contains("--list")){File.WriteAllLines(list,found.Select(f=>f.Key));Console.WriteLine(found.Count+" written");foreach(var f in found)Console.WriteLine(f.Value+"\t"+f.Key);return 0;}
var known=File.Exists(list)?File.ReadAllLines(list).ToHashSet():[];
foreach(var f in found.Where(f=>!known.Contains(f.Key))){failed++;Console.WriteLine($"FAIL new sentence [{f.Value}] {f.Key}");}
if(read<1000){failed++;Console.WriteLine("FAIL only "+read+" sentences were read");}
Console.WriteLine($"{passed} passed, {failed} failed. {read} sentences read, {found.Count} older ones still to reword.");
return failed==0?0:1;
static string Here([CallerFilePath]string path="")=>path;
