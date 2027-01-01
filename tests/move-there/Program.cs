using System;using System.Collections.Generic;using System.Drawing;using System.Linq;
using DrewOrbit;

// Made-up people who point while they talk. Each one has their own speed, delay and unsteady hand.
int bad=0,checks=0;
void Is(bool ok,string what){checks++;if(!ok){bad++;Console.WriteLine("FAIL "+what);}}

foreach(var (say,want) in new (string,string)[]{
    ("Move this over there.","this|there||"),("put this there","this|there||"),("okay, put that one over here please","that|here||"),
    ("Move this window to that screen","this|that|window|"),("drag this file into that folder","this|that|file|"),("can you move that over there","that|there||"),
    ("move it over there","|there||it"),("put Spotify over there","|there||spotify"),("move the Notepad there","|there||notepad"),("send this to that monitor","this|that||"),
    ("this goes over there","this|there||"),("I want this over there","this|there||"),("throw this window up there","this|there|window|"),("copy this over there","this|there|copy|"),
    ("put this photo in here","this|-|-|"),("move the window over there","the|there|window|"),("let's put this right here","this|here||"),
    ("move this to the other screen","-"),("move there","-"),("open this","-"),("is this over there","-"),("don't move this over there","-"),("move the mouse over there","-"),
    ("put some music on there","-"),("this is over there","-"),("move this","-"),("who put this over there","-"),("I put this over there yesterday","-"),("get me out of here","-"),("get out of there","-"),
    ("bring me there","-"),("send my email there","-"),("type move this over there","-"),("what's over there","-"),("move this and that over there","-")}){
    var m=PointedWords.Read(say);string got=m==null?"-":$"{m.This}|{m.There}|{(m.Copy?"copy":m.Object)}|{m.App}";
    if(want.Contains("-|"))Is(m==null || m.Object=="file","reads «"+say+"» "+got);else Is(got==want,$"reads «{say}»: {got}, not {want}");
}

// ---- Word times worked out from the sound, against those of a speech model ----
// dotnet run -- --sound <folder>: *.f32 is 16 kHz sound, *.txt has the sentence and then one word and its start per line.
if(args is ["--sound",var folder,..]){
    var off=new List<(string Word,double Off,string File)>();
    foreach(string file in System.IO.Directory.GetFiles(folder,"*.txt")){
        var lines=System.IO.File.ReadAllLines(file);var bytes=System.IO.File.ReadAllBytes(System.IO.Path.ChangeExtension(file,"f32"));
        var sound=new float[bytes.Length/4];Buffer.BlockCopy(bytes,0,sound,0,sound.Length*4);
        var truth=lines.Skip(1).Where(l=>l.Contains('\t')).Select(l=>new WordTime(l.Split('\t')[0],long.Parse(l.Split('\t')[1]),0,0)).ToArray();
        var move=PointedWords.Read(lines[0]) ?? PointedWords.Read(lines[0][(lines[0].IndexOf(',')+1)..]);
        if(move==null){Console.WriteLine("not read: "+lines[0]);continue;}
        var guess=PointedWords.Find(PointedWords.Guess(lines[0],PointedWords.Voiced(sound),0),move);var real=PointedWords.Find(truth,move);
        if(guess is not {} g || real is not {} r)continue;
        off.Add(("this",g.This!.From-r.This!.From,file));off.Add(("there",g.There.From-r.There.From,file));
    }
    foreach(string word in new[]{"this","there"}){
        var d=off.Where(o=>o.Word==word).Select(o=>Math.Abs(o.Off)).Order().ToArray();
        Console.WriteLine($"{word,-6} {d.Length} clips, off by {d[d.Length/2]} ms in the middle, {d[(int)(d.Length*.9)]} ms at 90 %, {d[^1]} ms at most, {off.Where(o=>o.Word==word).Average(o=>o.Off):F0} ms on average");
    }
    foreach(var o in off.OrderByDescending(o=>Math.Abs(o.Off)).Take(6))Console.WriteLine($"  {o.Word} {o.Off} {o.File} {System.IO.File.ReadAllLines(o.File)[0]} {System.IO.File.ReadAllLines(o.File)[^1]}");
    return 0;
}

// ---- Mouse paths ----
var random=new Random(7);
double Between(double a,double b)=>a+random.NextDouble()*(b-a);
double Bell(double mean,double spread)=>mean+spread*Math.Sqrt(-2*Math.Log(1-random.NextDouble()))*Math.Cos(2*Math.PI*random.NextDouble());
// Four windows on two screens. The desktop is 9.
nint Window(Point p)=>p.X<960?(p.Y<540?1:2):p.X<1920?3:p.X<3000 && p.Y<800?4:9;
Desktop.Pointing Under(Point p)=>new(Window(p),p,new Rectangle(0,0,10,10),0,(uint)Window(p),"w");

(PointedWords.Places Got,Point A,Point B,string Note) Try(string text,string manner,int off,bool known,int hz=33)
{
    var words=text.Split(' ');long t=100_000;
    // The words, with small pauses and a longer one where the mouse travels.
    double pace=Between(.75,1.45);var times=new List<WordTime>();double at=t+1500;
    int thisAt=Array.FindIndex(words,w=>w is "this" or "that"),thereAt=Array.FindLastIndex(words,w=>w is "there" or "here" or "that");
    var voiced=new List<(int,int)>();double open=at;
    for(int i=0;i<words.Length;i++){
        double len=(90+words[i].Length*38)*pace*Between(.8,1.25);
        times.Add(new(words[i],(long)at,(long)(at+len),0));at+=len;
        double gap=i==thisAt?manner=="pause"?Between(300,1100):Between(0,120):i==thereAt-1 && manner=="pause"?Between(0,400):Between(0,60);
        if(gap>130){voiced.Add(((int)(open-t-1500),(int)(at-t-1500)));open=at+gap;}
        if(i<words.Length-1)at+=gap;
    }
    voiced.Add(((int)(open-t-1500),(int)(at-t-1500)));
    Point Free(int pad=60)=>new(random.Next(pad,3840-pad),random.Next(pad,1080-pad));
    Point first=Free(),second=Free();
    while(Math.Abs(first.X-second.X)+Math.Abs(first.Y-second.Y)<260)second=Free();
    // When the mouse is where. Hands are a little early or late.
    var stops=new List<(double Arrive,Point P)>();
    double leave=times[thisAt].To+Bell(60,110);
    if(manner=="early")leave=times[thisAt].From+Between(20,160);
    double travel=Between(220,620);
    double arriveA=manner=="arrives"?times[thisAt].From-Bell(60,90):t;
    if(manner=="arrives"){stops.Add((t,Free()));stops.Add((arriveA,first));}else stops.Add((t,first));
    double arriveB=Math.Max(leave+travel,times[thereAt].From+Bell(-60,170));
    if(manner=="slow")arriveB=times[thereAt].To+Between(100,480);
    double departB=arriveB-Math.Max(150,Math.Min(travel,arriveB-leave));
    if(manner=="stopover"){ // Rests somewhere on the way.
        double mid=(leave+arriveB)/2;Point m=new((first.X+second.X)/2+random.Next(-80,80),(first.Y+second.Y)/2);
        stops.Add((mid-60,m));stops.Add((Math.Max(arriveB,mid+350),second));
    }else stops.Add((arriveB,second));
    double end=Math.Max(at+430+Between(100,500),0);
    if(manner=="wanders")stops.Add((arriveB+Between(250,700)+travel,Free())); // Moves on soon after.
    // Sampling. Each leg starts at most 0.6 s before it arrives.
    var trail=new PointTrail();
    for(double x=t;x<=end;x+=1000.0/hz+Between(-4,9)){
        int k=stops.FindLastIndex(s=>s.Arrive<=x);Point p=stops[Math.Max(0,k)].P;
        if(k+1<stops.Count){
            var to=stops[k+1];double len=Math.Min(to.Arrive-Math.Max(stops[Math.Max(0,k)].Arrive,t),manner=="slow"?500:Math.Min(600,travel));
            if(to==stops[^1] && manner!="wanders" && manner!="stopover")len=arriveB-departB;
            if(manner=="wanders" && k+1==stops.Count-2)len=arriveB-departB;
            double f=(x-(to.Arrive-len))/Math.Max(1,len);
            if(f>0){f=f*f*(3-2*f);p=new((int)(p.X+(to.P.X-p.X)*f),(int)(p.Y+(to.P.Y-p.Y)*f));}
        }
        p.Offset((int)Bell(0,1.6),(int)Bell(0,1.6));
        trail.Add((long)x,p,()=>Under(p));
    }
    WordTime[] heard=known?[..times.Select(w=>w with{From=w.From+(long)Bell(0,off),To=w.To+(long)Bell(0,off),Loose=PointedWords.Known})]
        :PointedWords.Guess(text,[..voiced],t+1500+(long)Bell(0,off));
    var move=PointedWords.Read(text)!;var pair=PointedWords.Find(heard,move)!.Value;
    return (PointedWords.Match(trail.Since(t),pair.This,pair.There,heard[0].From,(long)end),first,second,string.Join(" ",trail.Since(t).Select(r=>r.ToString()))+" | "+string.Join(" ",times.Select(w=>w.Word+w.From)));
}
bool Near(PointTrail.Rest? r,Point p)=>r!=null && Math.Abs(r.Spot.X-p.X)<=250 && Math.Abs(r.Spot.Y-p.Y)<=250;
string[] sentences=["move this over there","put this there","okay put this one over here please","move this window over there","drag that over here","can you move this to that screen"];
bool show=args.Contains("-v");
Console.WriteLine($"{"",-26}{"right",8}{"asks",8}{"wrong",8}");
foreach(bool known in new[]{true,false}){
    int allRight=0,allWrong=0,all=0;
    foreach(string manner in new[]{"rests","pause","arrives","early","slow","stopover","wanders"}){
        int right=0,asks=0,wrong=0;
        foreach(string s in sentences)for(int i=0;i<60;i++){
            var (got,a,b,note)=Try(s,manner,known?60:90,known);
            bool ok=got.This!=null && got.There!=null && (got.This.Under!.Window==Window(a)) && Near(got.There,b);
            if(got.Sure && ok)right++;else if(!got.Sure)asks++;else{wrong++;if(show && i<8)Console.WriteLine($"  {manner} «{s}» {a}->{b} got {got.This} -> {got.There} | {note}");}
        }
        int n=right+asks+wrong;all+=n;
        if(manner is not ("stopover" or "wanders"))Is(right>=n*.9,manner+": mostly done without a question");
        Is(wrong<=n*.02,manner+": rarely the wrong place");allRight+=right;allWrong+=wrong;
        Console.WriteLine($"{(known?"word times, ":"guessed, ")+manner,-26}{right*100.0/n,7:F1}%{asks*100.0/n,7:F1}%{wrong*100.0/n,7:F1}%");
    }
    Console.WriteLine($"{(known?"word times":"guessed")+", all "+all,-26}{allRight*100.0/all,7:F1}%{"",8}{allWrong*100.0/all,7:F1}%");
    Is(allWrong*100.0/all<(known?1.0:1.0),"wrong moves stay rare");
}
// ---- A file and a folder a few rows apart in the same window ----
foreach(int rows in new[]{1,2,3,5,12})foreach(int travel in new[]{250,400,650}){
    var trail=new PointTrail();long t=100_000;var file=new Point(500,600);int away=rows*24;
    for(long x=t;x<t+2400;x+=33){
        double f=Math.Clamp((x-t-900)/(double)travel,0,1);f=f*f*(3-2*f);
        trail.Add(x,new(file.X+(int)Bell(0,1),file.Y-(int)(away*f)+(int)Bell(0,1)),()=>Under(file));
    }
    var got=PointedWords.Match(trail.Since(t),new("this",t+600,t+850,150),new("there",t+1300,t+1650,150),t+400,t+2400);
    Is(got.This is {} one && got.There is {} two && Math.Abs(one.Spot.Y-file.Y)<=11 && got.Sure && Math.Abs(two.Spot.Y-file.Y+away)<=11,$"{rows} rows apart in {travel} ms: {got.This} -> {got.There}");
}
// ---- Another window comes up under a mouse that stays still ----
{
    var trail=new PointTrail();long t=100_000;
    for(long x=t;x<t+3000;x+=33){long at=x;trail.Add(x,new(500,500),()=>new(at<t+1000?1:2,new(500,500),default,0,1,""));}
    Is(trail.Since(t).Length==2 && trail.Since(t)[^1].Under!.Window==2,"a new window under a still mouse is seen");
}
Console.WriteLine($"{checks-bad} of {checks} checks passed");return bad==0?0:1;

namespace DrewOrbit{
    public static partial class Desktop{
        static ControlIdentity? ReadControl(Pointing point)=>throw new InvalidOperationException("No UI Automation in the pointer trail fixture");
    }
}
