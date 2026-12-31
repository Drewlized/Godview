// The live view of the front window: when it reads, and that what it read ahead gives the same answer as reading now.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using DrewOrbit;
using Windows.Media.Ocr;

int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else failed++;if(!ok)Console.WriteLine("FAIL "+what);}
var window=new Size(1920,1080);
Rectangle[] At(int x,int y,int w=64,int h=64)=>[new(x,y,w,h)];

// ---- When to read
{
    var s=new Stillness();s.Fresh(10_000);
    Check(!s.Ready(10_100),"a new window is not read at once");
    Check(s.Ready(10_150),"a new window is read when it stands still");
    Check(!s.Ready(20_000),"nothing changed, nothing is read again");
    Check(s.Rest(20_000,500)==500,"a still window lets it sleep");
    Check(s.Changed(At(100,100),window,20_100) && !s.Ready(20_200) && s.Ready(20_250),"one change, one reading");
    for(int t=0;t<1000;t+=30)Check(s.Changed(At(0,t%900),window,30_000+t) && !s.Ready(30_010+t),"not while it scrolls");
    Check(s.Ready(31_200),"after the scroll");
    Check(!s.Changed(At(5000,5000),window,40_000) && !s.Ready(41_000),"a change outside the window doesn't count");
}
{   // A video of 640 x 360 plays, and a new line appears beside it.
    var s=new Stillness();s.Fresh(0);int early=0,late=0;s.Ready(200);
    for(int t=1000;t<20_000;t+=33){s.Changed(At(0,0,640,360),window,t);if(s.Ready(t+20)){if(t<7000)early++;else late++;}}
    Check(early<=1 && late==0,$"a video is read once at most, when it has played for a while ({early}, {late})");
    bool news=s.Changed(At(1200,700),window,20_000);int reads=0;
    for(int t=20_010;t<22_000;t+=33){s.Changed(At(0,0,640,360),window,t);if(s.Ready(t+5))reads++;}
    Check(news && reads==1,$"new words beside a playing video are read once ({reads})");
    Check(!s.Ready(22_100),"the video has only just stopped");
    Check(s.Ready(23_400) && !s.Ready(30_000),"a video on pause is read once");
}
{   // A cursor blinks for a minute.
    var s=new Stillness();s.Fresh(0);s.Ready(200);int reads=0;
    for(int t=1000;t<61_000;t+=10){if(t%530<10)s.Changed(At(300,300),window,t);if(s.Ready(t))reads++;}
    Check(reads is >2 and <20,$"a blinking cursor is read a few times at first, then not any more ({reads})");
    reads=0;for(int t=61_000;t<121_000;t+=10){if(t%530<10)s.Changed(At(300,300),window,t);if(s.Ready(t))reads++;}
    Check(reads==0,$"and never again in the next minute ({reads})");
    Check(s.Changed(At(900,900),window,121_000) && s.Ready(121_200),"a real change beside the cursor still counts");
}
{   // Never a busy loop.
    var s=new Stillness();var luck=new Random(5);s.Fresh(0);long t=0;int turns=0;
    while(t<60_000){if(luck.Next(12)==0)s.Changed(At(luck.Next(1800),luck.Next(1000)),window,t);s.Ready(t);t+=s.Rest(t,500);turns++;}
    Check(turns<4000,$"it wakes {turns/60.0:0} times a second at most");
}

{   // Something moves elsewhere on the display all the time, as on Drew's PC, and the mouse moves. The window stands still.
    foreach(bool cursor in new[]{false,true}){
        var s=new Stillness();s.Fresh(0);long t=0,readAt=-1;int turns=0,reads=0,news=0;
        while(t<60_000){
            IReadOnlyList<Rectangle> here=t>=30_000 && readAt<0?At(500,500):cursor && t/530!=(t-Stillness.AfterOther)/530?At(300,300):[];
            if(t>=30_000 && readAt<0)readAt=0;
            var turn=s.Turn(true,here,window,t,false);turns++;if(turn.News)news++;
            if(turn.Read){reads++;if(readAt==0)readAt=t;}
            t+=turn.Pause;
        }
        Check(turns<=9*60,$"at most nine looks a second ({turns/60.0:0.0})");
        Check(readAt is >30_000 and <30_400,$"new words are read soon all the same (after {readAt-30_000} ms)");
        Check(reads<(cursor?20:3),$"and not again and again ({reads})");
    }
    var still=new Stillness();still.Fresh(0);still.Turn(false,[],window,200,false);int asleep=0;
    for(long t=300;t<60_300;t+=still.Rest(t,500)){still.Turn(false,[],window,t,false);asleep++;}
    Check(asleep<=121,$"a display on which nothing moves wakes it twice a second ({asleep/60.0:0.0})");
    var busy=new Stillness();busy.Fresh(0);
    Check(!busy.Turn(true,[],window,1000,true).Read && busy.Turn(true,[],window,2000,false).Read,"what waits while it rests is read afterwards");
}

// ---- The same answer as without it
var words=new List<(string Text,RectangleF Box)>();
OcrEngine.Scene=(_,tile)=>words.Where(w=>tile.Contains(Rectangle.Round(w.Box))).Select(w=>(w.Text,w.Box));
int stamp=0;Bitmap.Paint=_=>stamp;
var never=CancellationToken.None;
string Plain(DetailReader.Result r)=>$"{r.Text}|{r.X}|{r.Y}|{r.MatchBounds}|{string.Join(";",r.Twins??[])}";
var random=new Random(7);var names=new[]{"save","open","cancel","search","file","edit","settings"};
int same=0,free=0,rounds=400;
for(int round=0;round<rounds;round++){
    var size=new Size(random.Next(300,4000),random.Next(200,2600));
    words=Enumerable.Range(0,random.Next(1,30)).Select(_=>(names[random.Next(names.Length)],new RectangleF(random.Next(size.Width-90),random.Next(size.Height-30),80,20))).ToList();
    stamp=round+1;string label=random.Next(5)==0?"":names[random.Next(names.Length)];
    DetailReader.ForgetAhead();
    var seen=new List<DetailReader.Word>();var ahead=new List<DetailReader.Word>();
    string now=Plain(await DetailReader.Read(new(size.Width,size.Height),label,never,false,seen));
    await DetailReader.Ahead(new(size.Width,size.Height),()=>true,never);
    int before=OcrEngine.Reads;
    if(now==Plain(await DetailReader.Read(new(size.Width,size.Height),label,never,false,ahead)) && seen.SequenceEqual(ahead))same++;
    if(OcrEngine.Reads==before)free++;
}
Check(same==rounds,$"same answer after reading ahead: {same} of {rounds}");
Check(free>=rounds*.98,$"nothing read twice: {free} of {rounds}");

// ---- Never an older picture
words=[("save",new(100,100,80,20))];stamp=9001;DetailReader.ForgetAhead();
var shot=new Bitmap(1000,700);
Check(await DetailReader.Ahead(shot,()=>true,never)==2,"both sizes are read ahead");
Check(await DetailReader.Ahead(shot,()=>true,never)==0,"the same picture isn't read again");
stamp=9002;words=[("save",new(500,400,80,20))];
var moved=await DetailReader.Read(shot,"save",never);
Check(moved.X is >530 and <550 && moved.Y is >400 and <420,"one changed pixel and it is read again");
stamp=9001;int reads2=OcrEngine.Reads;await DetailReader.Read(shot,"save",never);
Check(OcrEngine.Reads==reads2,"known again when the old picture is back");
DetailReader.ForgetAhead();await DetailReader.Read(shot,"save",never);
Check(OcrEngine.Reads>reads2,"forgotten when it is told to forget");
Check(await DetailReader.Ahead(shot,()=>false,never)==0,"stops when the window changed");
int alone=OcrEngine.Reads;await DetailReader.Read(shot,"save",never);await DetailReader.Read(shot,"save",never);
Check(OcrEngine.Reads-alone==4,"a request itself leaves nothing behind");

// ---- The memory itself
{
    var m=new WordMemory<string>();var wait=new TaskCompletionSource<string>();
    var first=m.Keep("a",()=>wait.Task);int started=0;
    var second=m.Keep("a",()=>{started++;return Task.FromResult("b");});
    Check(started==0 && ReferenceEquals(first,second),"a reading that is going on is shared");
    wait.SetResult("x");Check(await second=="x","and gives its words");
    _=m.Keep("bad",()=>Task.FromException<string>(new InvalidOperationException()));
    Check(m.Find("bad")==null,"a failed reading is not kept");
    for(int i=0;i<100;i++)_=m.Keep("k"+i,()=>Task.FromResult("v"));
    Check(m.Count==WordMemory<string>.Most && m.Find("k99")!=null && m.Find("k0")==null,"it stays small and drops the oldest");
    _=m.Keep("late",()=>{m.Clear();return Task.FromResult("v");});
    Check(m.Count==0,"cleared while reading: nothing is kept");
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
