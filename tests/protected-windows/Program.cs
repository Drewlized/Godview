using System.Drawing;
using DrewOrbit;
using static DrewOrbit.ScreenMask;

// Which pixels are blacked out, checked point by point. No window is used.
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;}
Rectangle R(int l,int t,int r,int b)=>Rectangle.FromLTRB(l,t,r,b);
Pane Plain(Rectangle a)=>new(a,false,[a]);
Pane Glass(Rectangle a)=>new(a,false,[]);
Pane Secret(Rectangle a)=>new(a,true,[a]);
bool At(Rectangle[] hidden,int x,int y)=>hidden.Any(h=>h.Contains(x,y));

Check(Hidden([]).Length==0 && Hidden([Plain(R(0,0,100,100))]).Length==0,"nothing to hide without a protected window");
Check(Hidden([Secret(R(10,10,50,50)),Plain(R(0,0,100,100))]).SequenceEqual([R(10,10,50,50)]),"a protected window in front is hidden whole");
Check(Hidden([Plain(R(0,0,100,100)),Secret(R(10,10,50,50))]).Length==0,"a fully covered protected window leaves the front window readable");
Check(Hidden([Glass(R(0,0,100,100)),Secret(R(10,10,50,50))]).SequenceEqual([R(10,10,50,50)]),"a see-through window covers nothing");
var part=Hidden([Plain(R(30,0,100,100)),Secret(R(10,10,50,50))]);
Check(At(part,29,20) && !At(part,30,20) && At(part,10,10),"only the visible part is hidden");
var corners=Hidden([new(R(0,0,100,100),false,Rounded(R(0,0,100,100))),Secret(R(0,0,100,100))]);
Check(At(corners,2,2) && At(corners,97,97) && !At(corners,50,5) && !At(corners,5,50),"what shows behind rounded corners is hidden");
Check(At(Hidden([new(R(0,0,10,10),false,Rounded(R(0,0,10,10))),Secret(R(0,0,10,10))]),5,5),"a tiny window in front covers nothing");

// Compare with a plain pixel by pixel answer on many random layouts.
var random=new Random(7);
for(int round=0;round<400;round++){
    var panes=Enumerable.Range(0,random.Next(1,9)).Select(_=>{
        int x=random.Next(-20,50),y=random.Next(-20,50);var a=new Rectangle(x,y,random.Next(1,50),random.Next(1,50));
        return random.Next(3) switch{0=>Secret(a),1=>Plain(a),_=>Glass(a)};
    }).ToArray();
    var display=R(-10,-10,60,60);
    var local=On(display,Hidden(panes));
    bool same=true;
    for(int x=display.Left;x<display.Right;x++)for(int y=display.Top;y<display.Bottom;y++){
        bool expected=false;
        foreach(var p in panes){
            if(!p.Area.Contains(x,y))continue;
            if(p.Guarded)expected=true;
            if(p.Solid.Length>0)break;
        }
        same&=At(local,x-display.Left,y-display.Top)==expected;
    }
    if(!same)throw new Exception("random layout "+round);
}
passed++;

var many=Enumerable.Range(0,400).Select(i=>Plain(new Rectangle(i%20*10,i/20*10,3,3))).Append(Secret(R(0,0,200,200)));
Check(Hidden(many).SequenceEqual([R(0,0,200,200)]),"a layout too detailed to follow hides the whole window");
Check(On(R(-1920,0,0,1080),[R(-100,50,200,150),R(300,0,400,50)]).SequenceEqual([R(1820,50,1920,150)]),"a display left of the main one gets its own part only");
Console.WriteLine($"PASS {passed} protected window checks");
