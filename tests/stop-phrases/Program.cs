using DrewOrbit;

// The real stop rules. Words only, no task and no microphone.
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}

foreach(string q in new[]{"stop Godview","Stop Godview.","stop god view","please stop Godview now","stop it Godview","stop orbit","cancel that, Godview","can you stop Godview?","stop","stop right there","stop the task","o k stop","okay stop"})
    Check(StopRequest.Is(q),$"“{q}” stops everything");
foreach(string q in new[]{"kill it","kill the task","kill this task","call it off","call off the task","no, call it off","please kill it now","end it","end the task","scrap that","drop it","that's enough"}){
    Check(SpokenRepair.Resolve(q,"open Notepad",active:true) is {Kind:SpokenRepair.Kind.Withdrawn},$"“{q}” ends the running task");
    Check(!StopRequest.Is(q),$"“{q}” does not close live voice when nothing runs");
    Check(SpokenRepair.Interrupts(q),$"“{q}” holds the task while it is checked");
}
foreach(string q in new[]{"stop Godview from opening at startup","how do I stop Godview?","is Godview stopped?","stop the music","kill the lights","kill Chrome","kill the Chrome task","end the call","drop it in the folder","call it off-white","call the office","end this meeting","what does kill it mean?","scratch that itch","stop watching"}){
    Check(!StopRequest.Is(q) && !StopRequest.Enough(q),$"“{q}” keeps its own meaning");
}
// "Cancel" in a box: at once when it only throws the box away, with a question when it can end something.
void Box(bool wanted,string title,string buttons,string words=""){Check(CancelRule.OnlyClosesTheBox(title,buttons.Split('|'),words.Split('|'))==wanted,$"box “{title}”: {buttons} {words}");}
Box(true,"Settings","OK|Cancel|Apply","General|Audio|Sample Rate|Desktop Audio");Box(true,"Save As","&Save|Cancel","File name:|Save as type:");Box(true,"Preferences","Save|Cancel","Privacy|Show media changes");
Box(true,"Open","Open|Cancel","File name:");Box(true,"Print","Print|Cancel","Copies|Pages");Box(true,"Options","OK|Cancel","Playlist order".Replace("order","style"));Box(true,"Rename","OK|Cancel","New name");
Box(false,"Your order","OK|Cancel");Box(false,"Checkout","Apply|Cancel","Promo code");Box(false,"Booking 4711","Save|Cancel");Box(false,"Subscription","OK|Cancel","Ends on 3 May");Box(false,"Payment details","Save|Cancel");
Box(false,"Confirm","OK|Cancel","Total $25");Box(false,"Setup","OK|Cancel","Installing files");Box(false,"Settings","Continue|Cancel");Box(false,"Copy","Cancel","Copying 12 files");Box(false,"Meeting","Save|Cancel","Cancel this event for everyone");Box(false,"Call","OK|Cancel","Call in progress");
foreach(var (title,words) in new[]{("Exporting video","Rendering frame 1200 of 9000"),("Encoder","Encoding, 12 minutes left"),("Mail","Sending message 3 of 40"),("Sync","Synchronizing files"),("7-Zip","Extracting archive"),("Recorder","Recording 00:42:10"),("Disk","Checking disk, stage 2 of 5"),("Export","45%"),("Rendering “trip.mp4”",""),("Working","Looking for updates…|Searching…")})Box(false,title,"Save|OK|Cancel",words);
Box(true,"Settings","OK|Cancel|Apply","Recording|Streaming|Recording Path|Encoding|Advanced");Box(false,"Export","Cancel");
void Fields(bool wanted,string what,params CancelField[] fields)=>Check(CancelRule.OnlyClosesTheBox("Edit",["Save","Cancel"],["Name"],fields)==wanted,what);
string much=string.Join(" ",Enumerable.Repeat("a long comment",12));
Fields(false,"a long text that was typed",new CancelField("Comment",much,false));Fields(true,"a short one",new CancelField("Comment","Nice",false));Fields(true,"the name of a file",new CancelField("File name:",much,false),new CancelField("File name:","invoice 25%.pdf",false));
Fields(false,"an amount that is only shown",new CancelField("","Total $25",true));Fields(false,"a job that shows its state in a field",new CancelField("Log","file 3 of 40",true));Fields(true,"an amount that they typed",new CancelField("Budget","$25",false));
foreach(string q in new[]{"cancel","Cancel.","please cancel","click cancel","press the cancel button","hit cancel please"})Check(CancelRule.Asked(q),q);
foreach(string q in new[]{"cancel my order","cancel the booking","don't cancel","cancel the timer","click cancel subscription","is it cancelled","cancel that meeting"})Check(!CancelRule.Asked(q),q);
Console.WriteLine($"Stop phrase checks: {passed} passed, {failed} failed.");
return failed==0?0:1;
