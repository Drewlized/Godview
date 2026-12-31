using System.Drawing;
using DrewOrbit;

// Which sentences may turn the camera on, and what of a paper goes on a list. Made-up papers only, no camera.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else failed++;if(!ok)Console.WriteLine("FAIL "+name);}
string Show(PaperRequest? r)=>r==null?"none":r.List??"read";
foreach(var (q,want) in new[]{
    ("Read what I'm holding up","read"),("What am I holding up?","read"),("Can you read this paper I'm holding up?","read"),("read this letter in my hand","read"),
    ("what does this note I'm holding say?","read"),("read this with the camera","read"),("look at this through my webcam","read"),("What's on the card I'm showing you?","read"),
    ("read me the label on this bottle in front of the camera","none"),("scan the receipt I'm holding up","read"),
    ("Make a shopping list from the recipe I'm holding up","shopping"),("make a list of the ingredients in this recipe I'm holding","shopping"),
    ("turn this recipe I'm holding up into a shopping list","shopping"),("Can you turn what I'm holding up into a list?","shopping"),
    ("put the note I'm holding up on my to-do list","to-do"),("add everything on this paper in my hand to my shopping list","shopping"),
    ("add the ingredients from the recipe I'm holding up to my grocery list","shopping"),("make a packing list from the paper I'm holding","packing"),
    // The screen, another job, or no camera at all.
    ("read this","none"),("read this page","none"),("read the recipe","none"),("make a shopping list from this recipe","none"),("what does this say?","none"),
    ("turn this page into a list","none"),("open the camera","none"),("turn on the camera","none"),("take a picture with my camera","none"),("camera settings","none"),
    ("don't read what I'm holding up","none"),("read it when I'm holding it up","none"),("what is the camera on this phone like?","none"),
    ("I'm holding up a line","none"),("what's holding up my download?","none"),("show me the list","none"),("add milk to my shopping list","none"),
    // On the screen, or shown to others while the screen is shared.
    ("read this page here","none"),("read the page here","none"),("look at this page here","none"),("what does this form here say","none"),("read this letter here","none"),("check this bill here please","none"),("look at the menu here","none"),
    ("check the box here","none"),("check that box here","none"),("check the book here","none"),("make a list of the page here","none"),("turn this page here into a list","none"),("what am I showing","none"),("read what I'm showing","none"),("read this note now","none"),
    ("read what I'm showing you","read"),("what am I showing you","read"),("read what I'm showing to the camera","read"),("read this letter I'm holding up here","read"),("read what I'm holding up now","read"),
    ("record what I'm holding up","none"),("read the note","none"),("look at this","none"),
})Check(Show(PaperRequest.Read(q))==want,$"“{q}” is {Show(PaperRequest.Read(q))}, not {want}");

foreach(string q in new[]{"read what I'm holding up, write it in Notepad and save it","Read this letter in my hand and send it to Anna","make a shopping list from the recipe I'm holding up, add milk and save it","read what I'm holding up then search for it"})Check(PaperRequest.InMore(q),q+" is more than the paper");
foreach(string q in new[]{"read what I'm holding up","read this page, write it in Notepad and save it","what does this note I'm holding say?","open Notepad and write hello","I'm holding up well, thanks, and you"})Check(!PaperRequest.InMore(q),q+" isn't");
void List(string what,string[] want,params string[] lines){var got=PaperText.Entries(lines);Check(got.SequenceEqual(want),$"{what}: {string.Join(" | ",got)}");}
List("a printed recipe",["2 cups flour","1 1/2 tsp baking powder","3 eggs","salt","½ cup milk"],"Pancakes","Serves 4","Prep time: 10 minutes","Ingredients","2 cups flour, sifted","1 1/2 tsp baking powder","3 eggs (large)","salt","½ cup milk","Method","1. Mix the flour and the eggs in a bowl.","2. Heat the pan.");
List("no heading",["200 g butter","4 apples","1 lemon"],"Apple cake","200 g butter, soft","4 apples","1 lemon","Bake 40 minutes at 180 degrees","1. Mix the butter with the sugar until it is light.");
List("a written list",["Milk","Bread","Dog food","Batteries"],"Milk","Bread","Dog food","Batteries");
List("boxes and dashes",["milk","eggs","call the plumber"],"☐ milk","- eggs","• call the plumber");
List("numbers in front",["milk","eggs"],"1. milk","2) eggs");
List("a circle read as a letter",["milk","eggs"],"O milk","0 eggs");
List("a title above dashes",["milk","eggs","tea"],"For the weekend","- milk","- eggs","- tea");
List("a heading of a list",["milk","eggs"],"Shopping list","milk","eggs");
List("a comma that is a decimal point",["1.5 l water"],"Ingredients","1,5 l water");
List("twice the same",["eggs"],"Ingredients","eggs","Eggs");
List("only a long text",[],"Dear neighbour, thank you so much for looking after our garden while we were away this summer.");
Check(PaperText.Entries(Enumerable.Range(1,90).Select(i=>$"- thing number {i}").ToArray()).Length==PaperText.Most,"never more than the most");

(string,RectangleF) W(string t,float x,float y,float w=60,float h=20)=>(t,new(x,y,w,h));
void Rows(string what,string[] want,params (string,RectangleF)[] words){var got=PaperText.Lines(words);Check(got.SequenceEqual(want),$"{what}: {string.Join(" | ",got)}");}
Rows("two lines",["2 eggs","1 onion"],W("onion",80,42),W("2",10,10),W("eggs",80,12),W("1",10,40));
Rows("a paper held a little crooked",["2 cups flour","3 eggs"],W("2",10,10),W("cups",75,13),W("flour",140,16),W("3",10,45),W("eggs",75,48));
Rows("two columns",["a a","b","c","d","e","f"],W("a",10,10,20),W("a",35,10,20),W("b",10,40),W("c",10,70),W("d",400,10),W("e",400,40),W("f",400,70));
Rows("nothing",[]);
Check(PaperText.Say(["one","two"])=="one\ntwo" && PaperText.Say([string.Join(" ",Enumerable.Repeat("word",400))]).EndsWith("There is more on it."),"a long paper says that there is more");

// ---- the camera goes off, whatever happens
{
    int offs=0;long offAt=0;var watch=System.Diagnostics.Stopwatch.StartNew();
    Func<CancellationToken,Task<(Func<CancellationToken,Task<Sheet>>,Func<ValueTask>)>> Eye(Func<CancellationToken,Task<Sheet>> look,Func<Task>? opens=null,Func<Task>? closes=null)=>async _=>{
        if(opens!=null)await opens();return (look,async()=>{Interlocked.Increment(ref offs);offAt=watch.ElapsedMilliseconds;if(closes!=null)await closes();});};
    Task Never()=>new TaskCompletionSource().Task;
    async Task<Sheet> Hangs(CancellationToken _){await Never();return new();}
    Task<string[]> Words(Sheet s,CancellationToken _)=>Task.FromResult(new[]{"two cups of flour"});
    async Task<string> Run(Func<CancellationToken,Task<(Func<CancellationToken,Task<Sheet>>,Func<ValueTask>)>> eye,int limit,int stopAt=0,Func<Sheet,CancellationToken,Task<string[]>>? read=null){
        offs=0;offAt=0;watch.Restart();using var stop=new CancellationTokenSource();if(stopAt>0)stop.CancelAfter(stopAt);
        try{return string.Join("|",await PaperWatch.Read(eye,read??Words,TimeSpan.FromMilliseconds(limit),stop.Token));}
        catch(OperationCanceledException){return "stopped";}catch(InvalidOperationException e){return e.Message;}
    }
    string got=await Run(Eye(_=>Task.FromResult(new Sheet())),20000);Check(got=="two cups of flour" && offs==1,"read, and off once: "+got+" "+offs);
    Check(Sheet.Open==0,"every picture is dropped: "+Sheet.Open);
    got=await Run(Eye(Hangs),1500);Check(got==PaperWatch.TooLong && offs==1 && offAt is >=1400 and <2500,$"a look that never ends: off at the limit, {offAt} ms, {offs} times: {got}");
    got=await Run(Eye(Hangs),20000,1300);Check(got=="stopped" && offs==1 && offAt is >=1200 and <2300 && watch.ElapsedMilliseconds<2500,$"“stop” while a look hangs: off after {offAt} ms: {got}");
    got=await Run(Eye(_=>Task.FromResult(new Sheet())),1500,0,async(_,_)=>{await Never();return [];});Check(got==PaperWatch.TooLong && offs==1 && Sheet.Open==0,"a reading that never ends: "+got+" "+Sheet.Open);
    got=await Run(Eye(_=>throw new InvalidOperationException("The camera stopped.")),20000);Check(got=="The camera stopped." && offs==1,"an error: "+got);
    got=await Run(Eye(Hangs,null,Never),1200);Check(got==PaperWatch.Unsure && offs==1 && watch.ElapsedMilliseconds<4500,"it never says “off” when it can’t know: "+got);
    // It comes on after everything is over.
    var slow=new TaskCompletionSource();got=await Run(Eye(_=>Task.FromResult(new Sheet()),()=>slow.Task),700);Check(got==PaperWatch.Unsure && offs==0,"it doesn’t come on in time, and it doesn’t say “off”: "+got);
    slow.SetResult();await Task.Delay(400);Check(offs==1,"and when it still comes on, it goes off again");
    // A look that ends after the limit.
    var gate=new TaskCompletionSource();got=await Run(Eye(async _=>{await gate.Task;return new Sheet();}),1200);gate.SetResult();await Task.Delay(300);Check(Sheet.Open==0,"a late picture is dropped too");
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
sealed class Sheet:IDisposable{internal static int Open;internal Sheet()=>Interlocked.Increment(ref Open);public void Dispose()=>Interlocked.Decrement(ref Open);}
