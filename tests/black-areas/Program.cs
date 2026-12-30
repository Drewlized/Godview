using System.Diagnostics;
using System.Drawing;
using DrewOrbit;

int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}
const int W=322,H=200;                       // The row length is padded to four bytes.
int stride=(W*3+3)/4*4;
byte[] Picture(Func<int,int,byte> shade){
    var p=new byte[stride*H];
    for(int y=0;y<H;y++)for(int x=0;x<W;x++)p.AsSpan(y*stride+x*3,3).Fill(shade(x,y));
    return p;
}
byte At(byte[] p,int x,int y)=>p[y*stride+x*3];
bool Video(int x,int y)=>x is >=40 and <280 && y is >=40 and <160;
bool Suspect(Func<int,int,bool> black)=>BlackAreas.Suspect(W,H,black);

Check(Suspect(Video),"a black video area is suspect");
Check(!Suspect((_,_)=>false) && !Suspect((x,y)=>y<10),"ordinary windows and thin black bars are not");

var app=Picture((x,y)=>Video(x,y)?(byte)0:(byte)200);
var shown=Picture((x,y)=>Video(x,y)?(byte)90:(byte)120);
var frame=app.ToArray();
int filled=BlackAreas.Fill(frame,shown,stride,8,0,W-8,H-8,[]);
Check(filled>0 && At(frame,150,100)==90,"the video area comes from the screen");
Check(Enumerable.Range(0,H).All(y=>Enumerable.Range(0,W).All(x=>Video(x,y) || At(frame,x,y)==200)),"nothing the app drew changes");

// The left border is invisible, so the screen shows another window there.
app=Picture((x,y)=>x<40?(byte)0:(byte)200);
frame=app.ToArray();
BlackAreas.Fill(frame,Picture((_,_)=>77),stride,24,0,W,H,[]);
Check(Enumerable.Range(0,H).All(y=>Enumerable.Range(0,24).All(x=>At(frame,x,y)==0)),"pixels outside the drawn window are never copied");
Check(At(frame,30,100)==77,"black inside the drawn window is filled");

// Hidden covers arrive as black in the screen copy.
frame=Picture((_,_)=>0);
Check(BlackAreas.Fill(frame,Picture((x,_)=>x<160?(byte)0:(byte)50),stride,0,0,W,H,[])>0 && At(frame,80,80)==0,"a hidden cover stays black");
frame=Picture((_,_)=>0);
Check(BlackAreas.Fill(frame,Picture((_,_)=>0),stride,0,0,W,H,[])==0,"a truly black page is unchanged");
frame=Picture((x,y)=>(x+y)%5==0?(byte)30:(byte)0);
Check(BlackAreas.Fill(frame,Picture((_,_)=>99),stride,0,0,W,H,[])==0,"text on black is left alone");
bool threw=false;try{BlackAreas.Fill(new byte[10],new byte[12],4,0,0,1,1,[]);}catch(ArgumentException){threw=true;}
Check(threw,"mismatched pictures are refused");
frame=Picture((_,_)=>0);
Rectangle[] covered=[new(100,60,50,50)];
BlackAreas.Fill(frame,Picture((_,_)=>77),stride,0,0,W,H,covered);
Check(Enumerable.Range(60,50).All(y=>Enumerable.Range(100,50).All(x=>At(frame,x,y)==0)) && At(frame,20,20)==77,"no block touching a window behind is filled");
Check(BlackAreas.MayShowThrough(0x80000,false,0) && BlackAreas.MayShowThrough(0x200000,false,0) && BlackAreas.MayShowThrough(0,true,0) &&
    BlackAreas.MayShowThrough(0,false,3) && !BlackAreas.MayShowThrough(0x100,false,1),"see-through window styles");

// The real Capture code. The window is 640 by 400 with a black video area.
const byte App=200,Film=90,Chat=33,Wall=60;
Rectangle film=new(100,100,400,200);
Scene Start()=>Scene.Now=new(){Window=new(50,50,640,400),Draw=(x,y)=>film.Contains(x,y)?(byte)0:App,OnScreen=(x,y)=>film.Contains(x,y)?Film:App};
byte Seen(int x,int y){Operator.Capture(1);return Scene.Now.Saved!.GetPixel(x,y).R;}
Start();Check(Seen(300,200)==Film && Seen(20,20)==App,"a video area is filled");
Start().Behind.Add(new(0,0,1000,800));Check(Seen(300,200)==0,"nothing is filled over a window behind");
Start().Behind.Add(new(50,50,250,400));
Scene.Now.OnScreen=(x,y)=>!film.Contains(x,y)?App:x<250?Chat:Wall;
Check(Seen(200,200)==0 && Seen(400,200)==Wall,"the part over a window behind stays black");
foreach(var (name,set) in new (string,Action<Scene>)[]{("layered",s=>s.Style=0x80000),("custom shape",s=>s.Shaped=true),("transparent backdrop",s=>s.Backdrop=3)}){
    set(Start());Check(Seen(300,200)==0 && Scene.Now.Copies==0,name+" window is never copied from the screen");
}
Start().DuringCopy=()=>Scene.Now.Behind.Add(new(0,0,1000,800));Check(Seen(300,200)==0,"a window that arrives behind during the copy counts");
Start().Behind.Add(new(700,0,50,50));Scene.Now.BehindFails=true;Check(Seen(300,200)==0,"an unreadable window behind means no fill");
Start().CopyError=new System.ComponentModel.Win32Exception(5);Check(Seen(20,20)==App && Seen(300,200)==0,"a refused screen copy keeps the app's own picture");
Start().Front=false;Check(Seen(20,20)==App,"a window that is not in front keeps the app's own picture");
Start().Draw=(_,_)=>0;Scene.Now.CopyError=new System.ComponentModel.Win32Exception(5);
threw=false;try{Seen(1,1);}catch(System.ComponentModel.Win32Exception){threw=true;}Check(threw,"an empty picture still reports the failed copy");
// The whole picture is blank. Only a window that cannot be see-through is copied.
foreach(byte blank in new byte[]{0,255}){
    Start().Draw=(_,_)=>blank;Check(Seen(300,200)==Film && Seen(20,20)==App,$"a blank game window (shade {blank}) is still read from the screen");
}
foreach(var (name,set) in new (string,Action<Scene>)[]{("layered",s=>s.Style=0x80000),("no surface of its own",s=>s.Style=0x200000),("custom shape",s=>s.Shaped=true),("transparent backdrop",s=>s.Backdrop=3)}){
    set(Start());Scene.Now.Draw=(_,_)=>0;Scene.Now.Behind.Add(new(0,0,1000,800));Scene.Now.OnScreen=(_,_)=>Chat;
    threw=false;try{Seen(300,200);}catch(InvalidOperationException){threw=true;}
    Check(threw && Scene.Now.Copies==0 && Scene.Now.Saved==null,$"blank window, {name}: what is behind is never copied");
}
Start().Style=0x80000;Scene.Now.Draw=(x,y)=>x is >51 and <97 && y is >39 and <52?(byte)30:(byte)255;
Check(Seen(60,45)==30 && Scene.Now.Copies==0,"a white page with a few words is not empty");
var big=new byte[3840*3*2160];var other=new byte[big.Length];Array.Fill(other,(byte)5);
BlackAreas.Fill(new byte[big.Length],other,3840*3,0,0,3840,2160,[]);
var clock=Stopwatch.StartNew();BlackAreas.Fill(big,other,3840*3,0,0,3840,2160,[]);
Console.WriteLine($"Filling a whole 3840x2160 picture took {clock.Elapsed.TotalMilliseconds:F1} ms here.");
Console.WriteLine(failed==0?"All passed":failed+" failed");
return failed==0?0:1;
