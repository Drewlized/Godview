using System.Drawing;
using DrewOrbit;
using S=DrewOrbit.ReplyStyle;

int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
const double Wid=333;
double Wide(string t)=>t.Length*9;
const string Short="It opens the export menu.";
string Long=string.Join(" ",Enumerable.Range(1,70).Select(i=>"word"+i));

// Text
{
    Check(ReplyText.Clean("**Bold** and `code`\r\n\r\n* x\u202E  y")=="Bold and code\n* x y","marks and hidden characters go: "+ReplyText.Clean("**Bold** and `code`\r\n\r\n* x\u202E  y"));
    Check(ReplyText.Clean("2 * 3 = 6, file_name")=="2 * 3 = 6, file_name","a multiplication sign stays");
    var pages=ReplyText.Pages(Long,Wid,Wide);
    string essay=string.Join(" ",Enumerable.Range(1,700).Select(i=>"word"+i));var book=ReplyText.Pages(essay,Wid,Wide);
    Check(string.Join(" ",book.SelectMany(p=>p).Select(r=>r.Text))==essay && book.Length>6,"a very long answer goes on to its end: "+essay.Length+" letters on "+book.Length+" pages");
    Check(pages.All(p=>p.Length<=S.Lines) && pages.SelectMany(p=>p).All(r=>r.Width<=Wid) && string.Join(" ",pages.SelectMany(p=>p).Select(r=>r.Text))==Long,"nothing is lost across lines and plates");
    for(int n=1;n<=S.Lines*S.Pages;n++){
        string words=string.Join("\n",Enumerable.Range(1,n).Select(i=>"Row "+i));var some=ReplyText.Pages(words,Wid,Wide);
        Check(string.Join("\n",some.SelectMany(p=>p).Select(r=>r.Text))==words && (n==1 || some[^1].Length>1) && some.All(p=>p.Length<=S.Lines+1) && some.Length==(n==S.Lines+1?1:(n+S.Lines-1)/S.Lines),$"no page with one line left over: {n}");
    }
    Check(ReplyText.Pages("a\nb\nc\nd\ne\nf\ng",Wid,Wide,S.Lines+1) is [{Length:6},{Length:1}],"rows that are written stay on their page while the reply grows");
    var address=ReplyText.Pages("https://example.com/"+new string('a',200),Wid,Wide);
    Check(address.SelectMany(p=>p).All(r=>r.Width<=Wid) && string.Concat(address.SelectMany(p=>p).Select(r=>r.Text)).Length==220,"a long address is broken");
    var face="👩‍👩‍👧";Check(string.Concat(ReplyText.Pages(string.Concat(Enumerable.Repeat(face,80)),Wid,Wide).SelectMany(p=>p).Select(r=>r.Text)).Length==80*face.Length &&
        ReplyText.Pages(string.Concat(Enumerable.Repeat(face,80)),Wid,Wide).SelectMany(p=>p).All(r=>r.Text.Length%face.Length==0),"joined emoji are never cut");
    var endless=ReplyText.Pages(string.Join(" ",Enumerable.Repeat("again",9000)),Wid,Wide);
    Check(endless.Length==S.Pages && endless[^1][^1].Text.EndsWith('…') && endless[^1][^1].Width<=Wid,"a very long reply ends with a mark");
    // Streaming: lines that are finished do not change.
    for(int n=20;n<Long.Length-10;n+=17){
        var a=ReplyText.Pages(Long[..n],Wid,Wide).SelectMany(p=>p).ToArray();var b=ReplyText.Pages(Long[..(n+9)],Wid,Wide).SelectMany(p=>p).ToArray();
        Check(a.SkipLast(1).Select(r=>r.Text).SequenceEqual(b.Take(a.Length-1).Select(r=>r.Text)),"earlier lines stay when the reply grows "+n);
    }
    Check(ReplyText.Speed(20,S.Trail)==42 && Math.Abs(ReplyText.Speed(1000,S.Trail)-S.LongPace)<.01 && ReplyText.Speed(250,S.Trail) is >24 and <42,"very long replies are written slower");
    foreach(int n in new[]{5,42,150,330}){
        double writing=n*1000/ReplyText.Speed(n,S.Trail),total=writing+ReplyText.Hold(n,writing);
        Check(total>=n*1000/S.ReadLetters && ReplyText.Hold(n,writing)>=S.HoldLeast,$"{n} letters stay long enough to read: {total:0} ms");
    }
    Check(ReplyText.Whole("שלום") && ReplyText.Whole("مرحبا") && !ReplyText.Whole("Grüße, 你好"),"joined and right-to-left scripts appear whole");
}
// Motion
foreach(double scale in new[]{1,1.25,1.5,2,3})foreach(var look in new[]{S.Trail,S.Ink,S.Trail.At(.25),S.Ink.At(2)}){
    string at=look.Name+" at "+scale;
    var rows=ReplyText.Pages(Short,Wid*scale,t=>Wide(t)*scale)[0];
    var m=new ReplyMotion(rows,scale,look,ReplyText.Speed(Short.Length,look));
    double em=S.Font*scale;
    Check(S.Crisp(scale)*S.Font%2<.001 && Math.Abs(S.Crisp(scale)/scale-1)<.06 && (S.RowHeight(em)-S.Baseline(em))*2==S.RowHeight(em)-(int)Math.Round(S.Capital*em),"even text size, and capitals in the middle of a line, "+at);
    Check(Math.Abs(m.Size.Height-em*(S.Row+2*look.Top))<=2 && Math.Abs(m.Size.Width-rows[0].Width-2*look.Side*em)<=1,"the background is only as big as the words need, "+at);
    Check(m.At(0).Radius==0 && m.At(look.Appear).Radius>m.Radius*.99,"the circle grows, "+at);
    Check(Math.Abs(m.Written-m.Begins-Short.Length*1000/look.Letters)<1,"writing speed, "+at);
    double last=-1;bool ahead=true,forward=true,inside=true;
    for(double t=m.Begins;t<m.Written;t+=5){
        var a=m.At(t);forward&=a.Circle.X>=last;last=a.Circle.X;
        double part=(t-m.Begins)/(m.Written-m.Begins);
        ahead&=m.Ink(0,Math.Min(1,part+.03),t)==0 && a.Circle.X>=m.Text(0).X+rows[0].Width*part-.01 && Math.Abs(a.Circle.Y-m.Size.Height/2)<.01;
        inside&=!look.Slides || a.Circle.X<=a.Plate.Right && a.Plate.Right<=m.Size.Width+.01;
    }
    Check(ahead && forward && inside,"the circle runs beside the words, ahead of the letters, "+at);
    var rest=m.At(m.Quiet-look.Shrink-1);
    if(look.Slides){
        Check(Math.Abs(rest.Circle.X-m.Radius-rest.Plate.Right-S.Gap*em)<2*scale && Math.Abs(rest.Plate.Width-m.Size.Width)<.1 && rest.Core<.01,"it slides out, closes and rests beside the plate, "+at);
        double most=Enumerable.Range(0,400).Max(i=>m.At(m.Written+look.Leave+look.Settle*i/400d).Circle.X);
        Check(most>rest.Circle.X+.3 && most+m.Radius<=m.Size.Width+m.Room,"it swings a little too far and stays inside its window, "+at);
        Check(m.At(m.Written+look.Leave*.4).Neck>.3 && m.At(m.Written+look.Leave+1).Neck==0,"the neck stretches and snaps, "+at);
    }else Check(Math.Abs(rest.Circle.X-m.Text(0).X-rows[0].Width-S.Ahead*em)<.01 && rest.Neck==0,"it rests at the last letter, "+at);
    Check(rest.Radius>m.Radius*.99 && m.At(m.Quiet+1).Radius==0 && m.Ink(0,1,m.Leaves-1)==1 && m.Leaves>=m.Quiet,"it shrinks and the text stays, "+at);
    Check(m.At(m.Leaves-1).Wiped==0 && Math.Abs(m.At(m.Leaves+look.Wipe/2).Wiped-.5)<.01 && m.At(m.Ends).Wiped==1,"then it is wiped, "+at);
    // At 60 frames a second nothing moves far in one frame.
    var many=new ReplyMotion(ReplyText.Pages(Long,Wid*scale,t=>Wide(t)*scale)[0],scale,look,look.Letters);
    foreach(var x in new[]{m,many}){
        var prior=x.At(0);double worst=0;double step=2*42/look.Letters;
        for(double t=step;t<x.Leaves;t+=step){var a=x.At(t);worst=Math.Max(worst,Math.Max(ReplyTrip.Distance(a.Circle,prior.Circle),prior.Plate.Width==0?0:Math.Abs(a.Plate.Width-prior.Plate.Width)));prior=a;}
        Check(worst<x.Size.Width*.07+6*scale,$"no jumps, {at}: {worst:0.0} of {x.Size.Width:0}");
        for(double t=0;t<x.Ends;t+=7)if(x.NextChange(t) is var next && next>t+8 && next<x.Leaves)
            Check(x.At(t).Circle==x.At(next-1).Circle && x.At(t).Plate==x.At(next-1).Plate && x.At(t).Radius==x.At(next-1).Radius,"nothing changes while the timer sleeps");
    }
    Check(many.At(many.TimeOf(many.Letters/2)).Plate.Height<many.Size.Height && Math.Abs(many.At(many.Leaves).Plate.Height-many.Size.Height)<.1,"the plate grows line by line");
    for(int n=0;n<=many.Letters;n+=9)Check(Math.Abs(many.LettersAt(many.TimeOf(n))-n)<=1,"time and letters agree "+n);
    var still=new ReplyMotion(rows,scale,look,42,true);
    Check(still.At(0).Plate.Size==still.Size && still.Ink(0,1,0)==1 && still.At(0).Radius==0 && still.At(still.Leaves).Wiped==1 && still.Ends==still.Leaves && still.Quiet==0,"without animations it simply appears and goes");
    var grown=new ReplyMotion(rows,scale,look,42,false,10);Check(grown.Ink(0,.2,grown.Begins)==1 && grown.Ink(0,.9,grown.Begins)==0,"letters that were there stay when the reply grows");
}
{
    var fast=S.Trail.At(2);Check(fast.Letters==84 && fast.Travel==250 && S.Trail.At(double.NaN)==S.Trail && S.Trail.At(99)==fast,"the speed changes every movement, within limits");
    Check(S.Trail is {Letters:42,Fade:240,Turn:160,Rest:1200,Shrink:100,Wipe:180,Travel:500,Arc:.14,Circle:.86,Tail:5,Line:.16} && S.Trail.Plate.A==0,"Trail has the chosen values");
    // The approved page "Floating reply styles". Both looks are finished: a change here needs a new yes.
    Check(S.Trail is {Appear:200,Core:.33,Rim:.1,Arrow:350,Ring:400,Side:.15,Top:.1} && S.Trail.Dot==S.Dark && S.Trail.Text==S.Dark && S.Trail.Halo==Color.White && S.Trail.Stroke==Color.FromArgb(255,46,126),"Trail looks as approved");
    Check(S.Ink is {Appear:120,Opens:250,Letters:57,Fade:30,Turn:120,Rest:1000,Shrink:100,Wipe:150,Travel:450,Arc:.14,Arrow:350,Ring:400} && S.Ink.Leave+S.Ink.Settle==650 && S.Ink.Leave==230,"Ink moves as approved");
    Check(S.Ink is {Circle:.84,Open:.77,RingOut:1.33,Tail:0,Rim:0,Corner:.84,Side:.6,Top:.18,Line:.18} && S.Ink.Text==Color.White && S.Ink.Dot.ToArgb()==Color.Black.ToArgb() && S.Ink.Stroke==Color.FromArgb(255,210,63) && S.Gap==.45 && S.Overshoot==.14,"Ink looks as approved");
    {
        var rows=ReplyText.Pages(Short,Wid,Wide)[0];var m=new ReplyMotion(rows,1,S.Ink,57);double em=S.Font;var a=m.At(S.Ink.Appear);var o=m.At(S.Ink.Appear+200);
        Check(a.Core<.01 && a.Plate.Width==0 && Math.Abs(a.Radius-m.Radius)<.01,"it arrives as a plain black circle");
        Check(Math.Abs(o.Radius*2-1.33*em)<.01 && Math.Abs(o.Core-.77*em)<.01 && Math.Abs(o.Circle.X-o.Radius)<.01,"it opens into the ring, where the plate will begin");
        Check(Math.Abs(m.At(m.Begins).Plate.Height-m.Size.Height)<.5 && Math.Abs(m.At(m.Written).Radius-m.Radius*1.12)<.01,"the plate grows out of it, and the circle gets smaller while it writes");
        double far=m.At(m.Written+350).Circle.X,rest=m.At(m.Written+650).Circle.X;Check(Math.Abs(far-rest-.14*em)<.01 && Enumerable.Range(0,650).All(i=>m.At(m.Written+i).Circle.X<=far+.01),"it goes a little too far and comes back");
    }
    Check(S.Ink.Plate.ToArgb()==Color.FromArgb(255,0,0,0).ToArgb(),"Ink is solid black");
}
// The way to the text
{
    Point to=new(500,700);var ring=new Rectangle(900,600,60,60);
    var plain=new ReplyTrip(to,S.Trail,18,true,null,null);
    Check(plain.At(0).Size==0 && plain.At(200).Size==1 && plain.Ends==S.Trail.Appear && Enumerable.Range(0,600).All(t=>plain.At(t).At==(PointF)to) && plain.Ring.Length==0,"it grows at the first letter and comes from nowhere else");
    var marked=new ReplyTrip(to,S.Trail,18,true,ring,(new(700,690),new(895,640)));
    double tip=0;for(double t=0;t<marked.Ends;t+=4)tip=Math.Max(tip,ReplyTrip.Distance(marked.At(t).At,marked.At(t+4).At));
    Check(tip<60,"no jumps on the way "+tip);
    Check(ReplyTrip.Distance(marked.At(0).At,new(700,690))<.01,"it begins beside the words, not somewhere else");
    double drawn=Enumerable.Range(0,3000).First(t=>marked.ArrowPart(t)>=1),round=Enumerable.Range(0,3000).First(t=>marked.RingPart(t)>=1);
    Check(drawn<round && round<marked.Ends && marked.RingPart(drawn)<.01 && marked.HeadPart(marked.Ends)==1,"arrow first, then the ring, then the words");
    Check(marked.Ring.All(p=>ReplyTrip.Distance(p,new(930,630)) is >26 and <34) && ReplyTrip.Upto(marked.Ring,.5).Length is >20 and <50 && ReplyTrip.Upto(marked.Ring,0).Length==0,"the ring goes around the thing");
    Check(new ReplyTrip(to,S.Trail,18,false,null,null) is {Ends:0} here && here.At(0).At==(PointF)to,"already there");
    // "Where is …": the arrow alone.
    var pointed=new ReplyTrip(to,S.Trail,18,true,null,(new(700,690),new(895,640)));
    Check(pointed.Ring.Length==0 && pointed.Arrow.Length>0 && pointed.Drawn(pointed.Ends) && !pointed.Drawn(S.Trail.Appear) && pointed.Ends<marked.Ends && marked.Drawn(marked.Ends),"an arrow without a ring is drawn to its end, and sooner");
    foreach(var q in new[]{"where is the save button","Where’s the total?","wheres my cart","show me where the download is","where do I click"})Check(ReplyTrip.ArrowAlone(q),"arrow alone: "+q);
    foreach(var q in new[]{"what does this mean","which plan is cheapest","is it everywhere"})Check(!ReplyTrip.ArrowAlone(q),"with a ring: "+q);
}
// Place
Rectangle one=new(0,0,1920,1040),left=new(-2560,-200,2560,1400);
foreach(var (work,scale) in new[]{(one,1d),(one,1.5),(left,1.5),(new Rectangle(1920,0,1080,1880),1.25)}){
    Size size=new((int)(420*scale),(int)(110*scale));
    var free=ReplyPlace.Choose(work,size,scale,null,[],[])!.Value;
    Check(work.Contains(free) && Math.Abs(free.Left+free.Width/2-work.Left-work.Width/2)<=1 && free.Bottom<work.Bottom,"low in the middle of its display "+work);
    int room=(int)(31*scale),words=size.Width-room;
    int Off(Rectangle r)=>Math.Abs(2*r.Left+words-2*work.Left-work.Width);
    Check(ReplyPlace.Choose(work,size,scale,null,[],[],null,null,room) is {} exact && work.Contains(exact) && Off(exact)<=1,"the words are centered, not the words with the circle beside them");
    Check(ReplyPlace.Choose(work,size,scale,null,[],[],place=>Off(place)<=1?2:0,null,room) is {} stays && Off(stays)<=1,"a little behind the words does not move them out of the middle");
    var bar=new Rectangle(free.Left+50,free.Top+20,200,120);
    Check(ReplyPlace.Choose(work,size,scale,null,[bar],[]) is {} beside && work.Contains(beside) && !beside.IntersectsWith(bar),"never over the small bar");
    var random=new Random(3);
    for(int i=0;i<200;i++){
        var about=new Rectangle(work.Left+random.Next(work.Width-60),work.Top+random.Next(work.Height-40),20+random.Next(200),20+random.Next(80));about.Intersect(work);
        var r=ReplyPlace.Choose(work,size,scale,about,[],[])!.Value;
        Check(work.Contains(r) && !r.IntersectsWith(about),$"beside what it explains, not over it: {about} {r}");
        var ring=Rectangle.Inflate(new Rectangle(about.Left+about.Width/2,about.Top+about.Height/2,1,1),(int)(30*scale),(int)(30*scale));
        if(ReplyPlace.Arrow(r,ring,scale) is {} arrow)Check(!r.Contains(arrow.Tip) && Math.Abs(Math.Sqrt(Math.Pow(arrow.Tip.X-ring.Left-ring.Width/2d,2)+Math.Pow(arrow.Tip.Y-ring.Top-ring.Height/2d,2))-30*scale-4*scale)<3*scale,"the arrow ends at the ring");
    }
}
{
    Size size=new(420,110);
    ReplyPlace.Cover Win(int x,int y,int w,int h,bool avoid)=>new(new(x,y,w,h),avoid);
    Check(ReplyPlace.Choose(one,size,1,null,[],[Win(0,0,1920,1080,true)])==null,"a private window or a game that fills the display: no reply there");
    Check(ReplyPlace.Choose(one,size,1,null,[],[Win(0,0,1920,1080,false),Win(0,0,1920,1080,true)])!=null,"a private window behind another one does not matter");
    var r=ReplyPlace.Choose(one,size,1,null,[],[Win(400,500,1100,540,true),Win(0,0,1920,1080,false)])!.Value;
    Check(!r.IntersectsWith(new(400,500,1100,540)),"a smaller private window is avoided "+r);
    Check(ReplyPlace.Choose(new(0,0,300,200),size,1,null,[],[])==null,"no room");
    Check(ReplyPlace.Grow(new(1700,1000),size,one,1) is var g && one.Contains(new Rectangle(g,size)) && ReplyPlace.Grow(new(300,300),size,one,1)==new Point(300,300),"a growing reply moves only when it must");
}
// Requests
void Asks(string q,string? display,string rest="",bool unclear=false,bool back=false){var w=ReplyDisplay.Read(q);Check(display==null?w==null:w!=null && w.Display==display && w.Rest==rest && w.Unclear==unclear && w.Back==back,$"“{q}”: {w}");}
Asks("go to monitor 1","display 1");
Asks("Can you go to the monitor number 1?","display 1");
Asks("oh yeah, can you go to the other screen","other display");
Asks("Hey Godview, go to screen two","display two");
Asks("move over to the left monitor please","left display");
Asks("answer on the other screen","other display");
Asks("I want you to respond on the right-hand monitor","right display");
Asks("reply on the left one","left display");
Asks("show your answers on display 2 from now on","display 2");
Asks("go to the laptop","laptop display");
Asks("go to monitor 1 and show me what this is","display 1","show me what this is");
Asks("can you go to the other screen and tell me what's there","other display","tell me what's there");
Asks("go to the second monitor and read the error","second display","read the error");
Asks("show me what this is on monitor 2","display 2","show me what this is");
Asks("what is this on the left screen","left display","what is this");
Asks("show me what this is over there","","show me what this is over there",unclear:true);
Asks("what's that over there?","","what's that over there",unclear:true);
Asks("go over to that screen","","",unclear:true);
Asks("answer over there","",unclear:true);
Asks("come back","",back:true);Asks("follow me again","",back:true);Asks("answer here","",back:true);
foreach(string no in new[]{"move to the other monitor","switch to monitor 2","slide to the left screen","go to YouTube","go to the second one","go to the next page","switch to the other one","move this window to monitor 1","move it to the left screen","move the mouse to monitor 1","write hello on monitor 1","show a note saying hi on display 2",
    "open Chrome on the left screen","what is on monitor 2","what is the date in the Outlook email on the left screen","don't go to monitor 1","how do I go to monitor 2","go to line 2","reply on the thread","reply to Anna","show me the second one","put the window on the left screen",
    "talk about monitor 2","scroll down","go back","what is this","close the window on monitor 1","take a screenshot of display 1","switch to Outlook","answer the phone","show numbers on the left screen","type hello on the right screen"})Asks(no,null);
foreach(var (rest,question) in new[]{("show me what this is","What is on display 2?"),("what's there","What is on display 2?"),("tell me what's there","What is on display 2?"),("read the error","read the error on display 2"),("circle the export button","circle the export button on display 2"),("open Paint","open Paint"),("read the left screen","read the left screen"),("",""),("what is this over there","What is on display 2?")})
    Check(ReplyDisplay.Question(rest,2)==question,$"“{rest}” becomes “{ReplyDisplay.Question(rest,2)}”");
// A calm place for text without a background
{
    var gray=new byte[480*260];var noise=new Random(5);
    for(int y=0;y<260;y++)for(int x=0;x<480;x++)gray[y*480+x]=(byte)(x<340?noise.Next(256):250);
    var busy=new ReplyBusy(gray,480,260,one);
    Check(busy.Level(new(100,100,300,60))==10 && busy.Level(new(1500,100,300,60))==0,"busy and calm are told apart");
    var calm=ReplyPlace.Choose(one,new(330,80),1,null,[],[],busy.Level)!.Value;
    Check(busy.Level(calm)==0,"text goes where little is behind it "+calm);
    Check(ReplyPlace.Choose(one,new(330,80),1,new(200,200,60,60),[],[],busy.Level) is {} near && near.Left<700,"but stays near what it explains");
    var chosen=ReplyPlace.Choose(one,new(330,80),1,null,[],[],null,ReplyPlace.At(one,1,0,0))!.Value;
    Check(chosen.Location==new Point(18,18),"a chosen place comes first");
    foreach(var (x,y) in new[]{(0d,0d),(1d,0d),(0d,1d),(1d,1d),(.5,0d)})foreach(var bar in new Rectangle[]{new(0,0,424,552),new(1496,0,424,552),new(748,0,424,190),new(0,860,238,190)}){
        Size big=new(700,190);var wish=new Rectangle(ReplyPlace.At(one,1,x,y)(big),big);
        var got=ReplyPlace.Choose(one,big,1,null,[bar],[],_=>10,ReplyPlace.At(one,1,x,y))!.Value;
        Check(!got.IntersectsWith(bar) && (wish.IntersectsWith(bar)?got.X==wish.X || got.Y==wish.Y:got==wish) && Math.Abs(got.X-wish.X)+Math.Abs(got.Y-wish.Y)<600,$"at the named place, or right beside the bar: {x},{y} {bar} {got}");
    }
    Check(ReplyPlace.Choose(one,new(330,80),1,null,[],[new(new(0,0,500,300),true)],null,ReplyPlace.At(one,1,0,0)) is {} other && !other.IntersectsWith(new(0,0,500,300)),"but never over a private window");
}
// Changing it by voice or typing
{
    void Says(string q,ReplyChange.Kind? kind,string value="",bool showing=true,bool acted=false,bool faded=false){var c=ReplyChange.Read(q,showing,acted,faded);Check(kind==null?c==null:c!=null && c.Kind==kind && c.Value==value,$"“{q}” is {c}");}
    foreach(string q in new[]{"make it bigger","Can you make the text bigger?","make that a little bit larger","bigger","make the font bigger please","increase the font size","even bigger","expand it","make it a lot bigger"})Says(q,ReplyChange.Kind.Bigger);
    foreach(string q in new[]{"make it smaller","smaller","make your text smaller","shrink it"})Says(q,ReplyChange.Kind.Smaller);
    Says("make it normal size",ReplyChange.Kind.NormalSize);
    Says("change the style",ReplyChange.Kind.Style);Says("use another style",ReplyChange.Kind.Style);Says("use ink",ReplyChange.Kind.Style,"Ink");Says("use ink",null,"",false);Says("switch to ink",null,"",true,false,true);Says("use the ink style",ReplyChange.Kind.Style,"Ink",false);
    // The answer has gone and an app is in front.
    foreach(string q in new[]{"increase the font size","make the words red","make this bigger","bigger","make the text bigger","change the style","normal size","change the color","write in red","make the font smaller"}){Says(q,null,"",true,false,true);Check(ReplyChange.Read(q,true)!=null,"while it is up: "+q);}
    Says("make it bigger",ReplyChange.Kind.Bigger,"",true,false,true);Says("make the answer bigger",ReplyChange.Kind.Bigger,"",true,false,true);Says("make your text bigger",ReplyChange.Kind.Bigger,"",true,false,true);Says("make it red",ReplyChange.Kind.Color,"red",true,false,true);Says("make the last reply smaller",null,"",true,false,true);
    Says("switch to the trail style",ReplyChange.Kind.Style,"Trail",false);Says("change the style to ink",ReplyChange.Kind.Style,"Ink",false);
    Says("make it red",ReplyChange.Kind.Color,"red");Says("change the color of the text to blue",ReplyChange.Kind.Color,"blue");Says("change color of the fonts",null);Says("change the color of the fonts",ReplyChange.Kind.AskColor);
    Says("change the color",ReplyChange.Kind.AskColor);Says("turn it grey",ReplyChange.Kind.Color,"gray");Says("make your text green",ReplyChange.Kind.Color,"green",false);Says("normal color",ReplyChange.Kind.NormalColor);
    Says("move it there",ReplyChange.Kind.Move,"there");Says("put it over here",ReplyChange.Kind.Move,"there");Says("move it to the top left",ReplyChange.Kind.Move,"top left");Says("put it in the bottom right corner",ReplyChange.Kind.Move,"bottom right");
    // "This" and a named screen mean the window that the person looks at.
    foreach(var window in new[]{"drag this over to screen two","move this to monitor 2"})Check(ReplyChange.Read(window,true)==null,"the window, not the answer: "+window);
    Says("move the answer to the other screen",ReplyChange.Kind.Move,"display:other display");Says("move it to monitor 2",ReplyChange.Kind.Move,"display:display 2");Says("put it in the middle",ReplyChange.Kind.Move,"middle");Says("move it to the left screen",ReplyChange.Kind.Move,"display:left display");
    Says("make the text faster",ReplyChange.Kind.Faster);Says("write slower",ReplyChange.Kind.Slower,"",false);
    Says("take it away",ReplyChange.Kind.Clear);Says("hide the text",ReplyChange.Kind.Clear);
    foreach(string q in new[]{"make it bigger","make the text bigger","make it red","move it to the other screen","move it there","change the style","change the color","hide it","bigger"})Says(q,null,"",false);
    foreach(string q in new[]{"make it bigger","move it to the other screen","hide it","make it red"})Says(q,null,"",true,true);
    foreach(string q in new[]{"make the text bigger","make the font smaller","bigger text","bigger","normal size","change the color","make the words red"})Says(q,null,"",true,true);
    foreach(string q in new[]{"make your text bigger","make the reply bigger","make the answer bigger"})Says(q,ReplyChange.Kind.Bigger,"",true,true);
    Says("make the text bigger",ReplyChange.Kind.Bigger);
    foreach(string q in new[]{"move this window to the left","move the window to monitor 2","open ink","what is ink","delete it","close it","make it a pdf","make the window bigger","don't make it bigger","how do I make it bigger","move it to the trash","put it in my calendar","send it to Anna","make the volume louder",
        "make the pointer faster","faster","slower","make it slower","write hello","write in the box","change the wallpaper","show it to me","turn it up","turn it off","left","top","take a screenshot"})Says(q,null);
    Check(ReplyChange.Color("red please")=="red" && ReplyChange.Color("make it grey")=="gray" && ReplyChange.Color("Notepad")==null,"the answer to which color");
    Check(ReplyChange.Corners("top left")==(0,0) && ReplyChange.Corners("bottom right")==(1,1) && ReplyChange.Corners("middle")==(.5,.5) && ReplyChange.Corners("top")==(.5,0) && ReplyChange.Corners("right")==(1,.5),"corners");
}
// The saved choice
{
    Check(ReplyChoice.Checked(null)==new ReplyChoice() && ReplyChoice.Checked(new("Card",double.NaN,5,"plaid"))==new ReplyChoice() && ReplyChoice.Checked(new("ink",9,1.3,"red"))==new ReplyChoice("Ink",2,1.3,"red"),"broken values fall back");
    Check(ReplyChoice.Step(1,1)==1.3 && ReplyChoice.Step(2.2,1)==2.2 && ReplyChoice.Step(.75,-1)==.75,"sizes in steps with ends");
    Check(new ReplyChoice().Style==S.Trail && new ReplyChoice("Ink").Style==S.Ink,"no color means the normal look");
    foreach(var color in S.Colors){
        double L(Color c){double f(double v){v/=255;return v<=.03928?v/12.92:Math.Pow((v+.055)/1.055,2.4);}return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}
        double Contrast(Color a,Color b){double x=L(a),y=L(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
        var trail=new ReplyChoice("Trail",1,1,color.Name).Style;var ink=new ReplyChoice("Ink",1,1,color.Name).Style;
        Check(Contrast(trail.Text,trail.Halo)>=4.5 && Contrast(ink.Text,ink.Plate)>=4.5 && ink.Plate==S.Ink.Plate,$"{color.Name} stays easy to read: {Contrast(trail.Text,trail.Halo):0.0} {Contrast(ink.Text,ink.Plate):0.0}");
    }
}
// Which display answers go to
{
    ReplyHome.Screen[] both=[new(1,"A",new(0,0,1920,1080)),new(2,"B",new(1920,0,1920,1080))],single=[both[0]];
    string? Two(string w)=>w.Contains("2")||w.Contains("two")||w.Contains("right")||w.Contains("other")||w.Contains("second")?"B":w.Contains("1")||w.Contains("one")||w.Contains("left")?"A":throw new InvalidOperationException();
    (string? Reply,string Q) Say(ReplyHome h,string q,long now=0,ReplyHome.Screen[]? on=null,bool about=false){h.NewTurn();var r=h.Turn(ref q,()=>on??both,Two,_=>about,now);return(r,q);}
    var h=new ReplyHome();
    Check(Say(h,"go to monitor 2").Reply!.Contains("display 2") && h is {Home:"B",Once:"B"},"a display on its own lasts");
    var next=Say(h,"what time is it");
    Check(next is {Reply:null,Q:"what time is it"} && h is {Home:"B",Once:null},"and the next answer stays there");
    var there=Say(h,"go to monitor 1 and show me what this is");
    Check(there is {Reply:null,Q:"What is on display 1?"} && h is {Home:"B",Once:"A"},"a question counts once");
    Check(Say(h,"come back").Reply!=null && h.Home==null,"come back ends it");
    var ask=Say(h,"show me what this is over there",1000);
    Check(ask.Reply!.Contains("1 is on the left") && ask.Reply.Contains("2 is on the right") && ask.Reply.Contains('?') && h.Once==null,"unclear asks with numbers and places: "+ask.Reply);
    var picked=Say(h,"the right one",2000);
    Check(picked is {Reply:null,Q:"What is on display 2?"} && h.Once=="B" && h.Home==null,"the choice goes on with the first question");
    Say(h,"answer over there",1000);
    Check(Say(h,"two",2000).Reply!.Contains("display 2") && h.Home=="B","a number is an answer too");
    h=new();Say(h,"answer over there",1000);
    Check(Say(h,"two",46001) is {Reply:null,Q:"two"} && h.Once==null,"after 45 seconds the question is gone");
    Say(h,"answer over there",1000);Say(h,"open Notepad",2000);
    Check(Say(h,"two",3000) is {Reply:null,Q:"two"},"another request drops the question");
    Say(h,"show me what this is over there",1000);h.Forget();
    Check(Say(h,"two",2000) is {Reply:null,Q:"two"} && h.Once==null,"stop takes the question back");
    foreach(string act in new[]{"go to monitor 7 and delete the selected file","go to monitor 7 and tell me what this is and then send it"}){
        Check(Say(h,act,1000) is {Reply:null} on && on.Q==act && Say(h,"two",2000) is {Reply:null,Q:"two"},"a request that does something never waits for an answer: "+act);}
    Check(Say(h,"go to monitor 7").Reply!.Contains("Which screen") && h.Home==null,"a display that isn’t there is asked about");
    Check(Say(h,"show me what this is over there",0,single) is {Reply:null} && h.Once=="A","with one display there is nothing to ask");
    Check(Say(h,"go to monitor 7",0,single).Reply=="I only see one screen.","and it says so");
    Say(h,"what is on display 2",0,both,true);Check(h.Once=="B" && h.Home==null,"a question about a display is answered there");
    Check(Say(h,"go to YouTube") is {Reply:null,Q:"go to YouTube"},"a site is not a display");
    string Under(string q,string device){string said=q;var home=new ReplyHome();Check(home.Turn(ref said,()=>both,Two,_=>false,0,()=>device)==null && home.Once==device && home.Home==null,"the pointer shows which display: "+q);return said;}
    Check(Under("what is this over there","B")=="what is this over there" && Under("what's there over there","B") is var there2 && Under("show me what this is over there","A")=="What is on display 1?","a thing under the pointer keeps its words, a display is named");
    string three=ReplyDisplay.Ask([(1,new(0,0,100,100)),(2,new(100,0,100,100)),(3,new(200,0,100,100))]);
    Check(three.Contains("2 is in the middle"),"three in a row: "+three);
}
Console.WriteLine($"{(failed==0?"PASS":"FAILED "+failed+", passed")} {passed} floating reply checks");
return failed==0?0:1;
