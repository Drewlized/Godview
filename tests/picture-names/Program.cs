using System.Diagnostics;
using System.Drawing;
using DrewOrbit;

// Made-up pictures only: finds drawn buttons and boxes, and tells whether an action arrived.
int failed=0,count=0;
void Check(bool ok,string name){count++;if(!ok){failed++;Console.WriteLine("FAIL "+name);}}
const int W=1280,H=800;
byte[] Page(byte paper=245){var p=new byte[W*H];Array.Fill(p,paper);return p;}
void Fill(byte[] p,Rectangle r,byte v){for(int y=Math.Max(0,r.Top);y<Math.Min(H,r.Bottom);y++)for(int x=Math.Max(0,r.Left);x<Math.Min(W,r.Right);x++)p[y*W+x]=v;}
void Frame(byte[] p,Rectangle r,byte v){Fill(p,new(r.X,r.Y,r.Width,1),v);Fill(p,new(r.X,r.Bottom-1,r.Width,1),v);Fill(p,new(r.X,r.Y,1,r.Height),v);Fill(p,new(r.Right-1,r.Y,1,r.Height),v);}
void Ring(byte[] p,int cx,int cy,int r,byte v){for(int y=-r;y<=r;y++)for(int x=-r;x<=r;x++)if(x*x+y*y is var d && d<=r*r && d>=(r-3)*(r-3))p[(cy+y)*W+cx+x]=v;}
// Letters as short strokes, so they have edges like real text.
(string,RectangleF) Word(byte[] p,string text,int x,int y,byte v=30){for(int i=0;i<text.Length;i++){Fill(p,new(x+i*9,y,2,14),v);Fill(p,new(x+i*9,y+6,6,2),v);}return (text,new(x,y,text.Length*9-3,14));}
bool At(PictureShapes.Shape s,int x,int y)=>Math.Abs(s.Box.Left+s.Box.Width/2-x)<=3 && Math.Abs(s.Box.Top+s.Box.Height/2-y)<=3;

foreach(bool dark in new[]{false,true}){
    string on=dark?" on a dark page":"";
    byte paper=dark?(byte)25:(byte)245,ink=dark?(byte)220:(byte)40;
    var p=Page(paper);var words=new List<(string,RectangleF)>();
    Ring(p,60,60,12,ink);Ring(p,120,60,12,ink);words.Add(Word(p,"Library",150,53,ink));
    Frame(p,new(600,300,44,44),ink);Ring(p,622,322,9,ink);
    Frame(p,new(200,500,420,40),dark?(byte)90:(byte)170);words.Add(Word(p,"Search",214,513,ink));
    for(int i=0;i<30;i++)words.Add(Word(p,"story",700+i%6*70,520+i/6*30,ink));
    var found=PictureShapes.Find(p,W,H,words);
    Check(found.Icons.Count==3,$"three icons are found{on}, not {found.Icons.Count}");
    Check(found.Icons.Any(i=>At(i,60,60) && i.Words==""),"an icon alone has no words"+on);
    Check(found.Icons.Any(i=>At(i,120,60) && i.Words=="Library"),"an icon beside a word names it as a hint"+on);
    Check(found.Icons.Count(i=>At(i,622,322))==1,"a frame and its drawing are one button"+on);
    Check(found.Boxes.Count==1 && found.Boxes[0].Words=="Search" && At(found.Boxes[0],410,520),"the empty text box is found with its hint"+on);
}
{
    var p=Page();var words=new List<(string,RectangleF)>();
    Frame(p,new(100,100,500,40),150);for(int i=0;i<7;i++)words.Add(Word(p,"wording",110+i*69,113));
    Check(PictureShapes.Find(p,W,H,words).Boxes.Count==0,"a full row of text is not an empty box");
    Check(PictureShapes.Find(Page(),W,H,[]) is {Icons.Count:0,Boxes.Count:0},"an empty page has nothing");
    var noisy=Page();var r=new Random(1);for(int i=0;i<noisy.Length;i++)noisy[i]=(byte)r.Next(256);
    var time=Stopwatch.StartNew();var busy=PictureShapes.Find(noisy,W,H,[]);
    Check(busy.Icons.Count<=PictureShapes.Most && time.ElapsedMilliseconds<3000,"a busy picture ends in time: "+time.ElapsedMilliseconds+" ms");
    Check(PictureShapes.Find(new byte[5],W,H,[]) is {Icons.Count:0},"a broken picture has nothing");
}
byte[] G(byte[] p)=>PictureProof.Grid(p,W,H);
PictureProof.Change See(Action<byte[]> after,Action<byte[]>? second=null,int x=500,int y=500){var a=Page();var b=Page();second?.Invoke(b);var c=(byte[])b.Clone();after(c);return PictureProof.Compare(G(a),G(b),G(c),x,y);}
Check(See(_=>{})==PictureProof.Change.None,"no change");
Check(See(p=>Fill(p,new(630,395,24,20),200))==PictureProof.Change.OnlyThere,"a button that lights up proves little");
Check(See(p=>Fill(p,new(100,100,300,200),90))==PictureProof.Change.Elsewhere,"a new panel is a change");
Check(See(p=>Word(p,"Settings",100,100))==PictureProof.Change.Elsewhere,"one new word is a change");
Check(See(p=>Fill(p,new(300,300,2,18),0))==PictureProof.Change.None,"a blinking cursor is not a change");
Check(See(p=>Fill(p,new(900,100,300,200),200),p=>Fill(p,new(900,100,300,200),120))==PictureProof.Change.None,"a playing video is not a change");
Check(PictureProof.Compare([],[],[],0,0)==PictureProof.Change.None,"a missing picture is no proof");
Check(PictureProof.Clicked("Play",PictureProof.Change.None).Contains("nothing changed") && PictureProof.Clicked("",PictureProof.Change.Elsewhere).Contains("the marked spot"),"each result has its own words");

Check(PictureProof.Shows("Meet me at noon","Notes","Notes Meet me at noon"),"typed words are seen");
Check(PictureProof.Shows("Tomorrow evening","Plan","Plan Tomorrcw evening"),"one misread letter is fine");
Check(!PictureProof.Shows("Meet me at noon","Meet me at noon","Meet me at noon"),"words that were there before prove nothing");
Check(!PictureProof.Shows("Transfer 500 to Sam","","Transfer 900 to Sam") && PictureProof.Shows("Transfer 500 to Sam","","Transfer 500 to Sam") && !PictureProof.Shows("call 555201","","call 555301"),"a different number is not what was typed");
Check(PictureProof.Clicked("Library",PictureProof.Change.OtherWindow).Contains("can’t tell"),"another app in front is no proof");
Check(PictureProof.Shows("noon","noon","noon noon"),"the same word a second time counts");
Check(!PictureProof.Shows("Meet me at noon","Notes","Notes Find in page") && !PictureProof.Shows("...","","..."),"other words prove nothing");
Check(PictureProof.Start("hello big world")==("hello"," big world") && PictureProof.Start("ok")==("ok","") && PictureProof.Start("Donaudampfschifffahrt").First.Length==12,"the first word goes alone");
Check(PictureProof.Start("12345678901😀x") is var (f,m) && !char.IsHighSurrogate(f[^1]) && f+m=="12345678901😀x","a symbol is never cut in half");
Check(PictureProof.HiddenBox("Edit",true,1,1,false,true,null) && PictureProof.HiddenBox("Group",true,0,0,false,true,false),"the hidden box of a drawn page");
Check(!PictureProof.HiddenBox("Edit",false,300,30,false,true,false),"an ordinary box has its own way");
Check(!PictureProof.HiddenBox("Edit",true,1,1,true,true,false) && !PictureProof.HiddenBox("Edit",true,1,1,false,false,false) && !PictureProof.HiddenBox("Edit",true,1,1,false,true,true),"passwords, turned off and read-only boxes stay out");
Check(PictureProof.EditorWindow("Scintilla","new 1 - Notepad++",false) && PictureProof.EditorWindow("SALFRAME","Untitled 1 — LibreOffice Writer",false) && PictureProof.EditorWindow("EditArea","My notes",true),"a window that takes typed text without a text box");
Check(!PictureProof.EditorWindow("SALFRAME","Untitled 1 — LibreOffice Calc",false) && !PictureProof.EditorWindow("Qt5152QWindowIcon","OBS",false) && !PictureProof.EditorWindow("ConsoleWindowClass","Prompt",true),"a sheet, a plain window and a console are left alone");
foreach(string kind in new[]{"Window","Pane","Button"})Check(!PictureProof.HiddenBox(kind,true,0,0,false,true,false),kind+" never takes text");
Check(!PictureProof.HiddenBox("Document",true,0,0,false,true,null),"a page that doesn't say it can be edited stays out");
(string,RectangleF)[] shown=[("LIBRARY",new(100,20,80,16)),("Play",new(100,200,40,16)),("Show",new(300,20,40,16)),("more",new(346,20,40,16)),("Play",new(500,300,40,16)),("now",new(546,300,30,16)),
    ("Settings",new(700,20,70,16)),("Settings",new(700,400,70,16)),("Install",new(900,20,60,16)),("Our",new(100,500,30,16)),("store",new(136,500,40,16))];
bool Plain(string label,string request,float x,float y)=>PictureSpot.Plain(label,request,shown,new(x,y));
Check(Plain("LIBRARY","library",130,28) && Plain("Show more","show more",340,28),"clear and harmless names need no question");
Check(Plain("Play","play",110,208),"\"Play now\" is another button than \"Play\"");
Check(!Plain("Settings","settings",730,28),"a name that stands there twice is asked");
Check(!Plain("Play","library",110,208) && !Plain("LIBRARY","",130,28),"a name nobody asked for is asked");
Check(!Plain("Store","store",150,508),"a word inside a longer text is asked");
Check(!Plain("Library","library",110,208) && !Plain("Library","library",600,600),"two readings that differ are asked");
foreach(string risky in new[]{"Install","Buy","Send","Delete","Remove","Sign out","Log in","Subscribe","Update","Download","Submit","Post","Accept","OK","Yes","Continue","Close","Add to cart","Play for $5","Start","Join","Call","Uninstall","Reset","Save","","1ibrary"})
    Check(!PictureSpot.Plain(risky,risky,[(risky,new(10,10,60,16))],new(30,18)),"“"+risky+"” is asked");
Console.WriteLine(failed==0?$"PASS {count} picture name checks":failed+" failed");
return failed;
