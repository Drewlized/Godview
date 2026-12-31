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
    ("record what I'm holding up","none"),("read the note","none"),("look at this","none"),
})Check(Show(PaperRequest.Read(q))==want,$"“{q}” is {Show(PaperRequest.Read(q))}, not {want}");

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
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
