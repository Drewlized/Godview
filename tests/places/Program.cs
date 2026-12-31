using System.Drawing;
using System.Runtime.CompilerServices;
using DrewOrbit;

// Made-up displays: different sizes, scaling and heights, a gap between them, the taskbar on each side, and each display
// unplugged in turn. Runs the real rules for places. It opens no window.
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else if(++failed<=20)Console.WriteLine("FAIL "+what);}
(Rectangle Bounds,double Scale)[][] desks=[
    [(new(0,0,1920,1080),1)],
    [(new(0,0,3840,2160),1.5),(new(3840,300,1920,1080),1)],
    [(new(0,0,2560,1440),1.25),(new(-1080,-300,1080,1920),1),(new(2560,200,1366,768),1.5)],
    [(new(0,0,1920,1080),1),(new(2000,0,2880,1800),2)],              // With a gap between them.
    [(new(0,0,2560,1440),1),(new(300,-1080,1920,1080),1.75)]];
Rectangle Work(Rectangle b,double s,int side){int t=(int)(48*s);return side switch{
    0=>new(b.X,b.Y,b.Width,b.Height-t),1=>new(b.X,b.Y+t,b.Width,b.Height-t),2=>new(b.X+t,b.Y,b.Width-t,b.Height),3=>new(b.X,b.Y,b.Width-t,b.Height),_=>b};}
var random=new Random(7);
foreach(var desk in desks)for(int side=0;side<5;side++)for(int gone=-1;gone<desk.Length;gone++){
    if(gone>=0 && desk.Length==1)continue;
    var before=desk.Select(d=>(Work:Work(d.Bounds,d.Scale,side),d.Scale)).ToArray();
    var left=desk.Where((_,i)=>i!=gone).ToArray();
    var after=left.Select(d=>(Work:Work(d.Bounds,d.Scale,side),d.Scale)).ToArray();
    for(int i=0;i<before.Length;i++)Check(ReplyPlace.Stands(before[i].Work,before[i].Scale,after)==(i!=gone),"an answer goes to a new place only when its display went");
    if(gone<0)for(int other=0;other<5;other++)if(other!=side)
        Check(!ReplyPlace.Stands(before[0].Work,before[0].Scale,desk.Select(d=>(Work(d.Bounds,d.Scale,other),d.Scale))),"a moved taskbar gives an answer a new place");
    var bounds=left.Select(d=>d.Bounds).ToArray();
    for(int n=0;n<300;n++){
        var home=desk[random.Next(desk.Length)].Bounds;
        var thing=new Rectangle(home.X-60+random.Next(home.Width+60),home.Y-30+random.Next(home.Height+30),20+random.Next(300),16+random.Next(120));
        var (tip,on)=GuideLayout.Aim(thing,bounds);
        bool seen=bounds.Any(b=>b.IntersectsWith(thing));
        Check((on>=0)==seen,"an arrow exactly when some of it can be seen");
        if(on<0)continue;
        Check(bounds[on].Contains(tip) && thing.Contains(tip),"the tip is on the thing and on the display");
        double scale=left[on].Scale;var frame=GuideLayout.Frame(tip,after[on].Work,bounds[on],scale);
        Check(!frame.IsEmpty && bounds[on].Contains(frame) && frame.Contains(tip),"the arrow's picture stays on that display");
        // The answer about it, on the same display.
        var work=after[on].Work;var size=new Size(Math.Min((int)(460*scale),work.Width-(int)(40*scale)),(int)(96*scale));
        var about=thing.IntersectsWith(work)?thing:(Rectangle?)null;
        Check(ReplyPlace.Choose(work,size,scale,about,[],[]) is {} place && work.Contains(place),"the answer is whole and beside the taskbar");
    }
}
// Windows tells Godview about it, and everything that can be up is asked.
string src=Path.Combine(Path.GetDirectoryName(Here())!,"..","..","src");string Text(string f)=>File.ReadAllText(Path.Combine(src,f));
Check(Text("AtRest.cs").Contains("case 0x7E:PlacesChanged(true)") && Text("AtRest.cs").Contains("case 0x1A:PlacesChanged(false)"),"both messages arrive");
foreach(var part in new[]{"PollDock()","PlacePanel(","OwnPlaces.Again()","waitBoard?.Corner()","SyncEdges()","guideArrow","MoveReply(reply)","stepWords.Clear()","caption.Again(","ShowShot("})Check(Text("PlacesTurn.cs").Contains(part),"asked again: "+part);
Console.WriteLine($"places: {passed} passed, {failed} failed");return failed==0?0:1;
static string Here([CallerFilePath] string path="")=>path;
