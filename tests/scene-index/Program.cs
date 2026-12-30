using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Text.RegularExpressions;
using DrewOrbit;

int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    passed++;Console.WriteLine("PASS "+name);
}
static Rectangle R(int x,int y,int w,int h)=>new(x,y,w,h);
static string[] Names(string s)=>[Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim()];
static SceneWord[] Line(params (string text,Rectangle box)[] words)=>words.Select(w=>new SceneWord(w.text,w.box)).ToArray();
static bool Mine(Point p)=>true;
var random=new Random(11);

// Changed pixels
{
    var size=new Size(1000,700);int stride=4000;
    var frame=new byte[stride*700];Array.Fill(frame,(byte)240);
    var eye=new SceneChange(size);
    Check(eye.Update(frame,stride,0).Sum(r=>r.Width*r.Height)==700_000,"the first frame is all new");
    Check(eye.Update(frame,stride,10).Count==0,"an identical frame is no change");
    bool found=true,tight=true;
    for(int i=0;i<500;i++){
        int x=random.Next(1000),y=random.Next(700);
        frame[y*stride+x*4+random.Next(3)]^=(byte)random.Next(1,256);
        var c=eye.Update(frame,stride,20);
        found&=c.Count==1 && c[0].Contains(x,y);
        tight&=c.Sum(r=>r.Width*r.Height)<=SceneChange.Tile*SceneChange.Tile;
    }
    Check(found && tight,"500 one-pixel changes are each found within one tile");
    frame[3]^=255;
    Check(eye.Update(frame,stride,30).Count==0,"the unused byte is not a change");
    frame[0]^=1;frame[650*stride+3900]^=1;
    Check(eye.Update(frame,stride,40).Count==2,"distant changes stay separate");
    bool refused=false;try{eye.Update(frame.AsSpan(0,100),stride,50);}catch(ArgumentException){refused=true;}
    Check(refused,"a short frame is refused");
}
{
    var frame=new byte[256*4*256];var eye=new SceneChange(new Size(256,256));
    long t=0;eye.Update(frame,1024,t);
    void Run(int ms,int offset){for(long end=t+ms;t<end;t+=170){frame[offset]++;eye.Update(frame,1024,t);}}
    Run(3000,0);
    Check(eye.Restless(t).Count==0,"three seconds of scrolling is not restless");
    Run(4000,0);
    Check(eye.Restless(t) is [var r] && r==R(0,0,64,64),"seven seconds of motion is restless, in its own tile");
    Check(eye.Restless(t+3000).Count==0,"motion that ended is forgotten");
}

// Lookups
var screen=R(-1920,-200,1920,1080);
SceneIndex Ready(out long read){
    var x=new SceneIndex(Names);
    x.Changed([screen],0);read=x.Version;
    return x;
}
SceneIndex Known(){
    var x=Ready(out long v);
    x.PublishControls(screen,v,[("Save","Button",R(-1900,-150,80,30)),("Cancel","Button",R(-1800,-150,80,30))]);
    x.PublishText(screen,v,[Line(("Quarterly",R(-1900,0,90,20)),("report",R(-1800,0,60,20)))]);
    return x;
}
{
    var x=Ready(out long v);
    Check(x.Find("save",screen,Mine).Match==SceneMatch.Stale,"an unread screen gives no answer");
    x.PublishControls(screen,v,[("Save","Button",R(-1900,-150,80,30))]);
    Check(x.Find("save",screen,Mine).Match==SceneMatch.Stale,"controls alone are not a whole read");
    x.PublishText(screen,v,[]);
    var f=x.Find("save",screen,Mine);
    Check(f.Match==SceneMatch.Unique && f.Box==R(-1900,-150,80,30) && f.Source==SceneRead.Controls,"a control is found at a negative position");
    Check(x.Find("print",screen,Mine).Match==SceneMatch.Missing,"an absent name is missing only after a whole read");
    Check(x.Find("save",R(0,0,500,500),Mine).Match==SceneMatch.Missing,"another window's control is out of scope");
    Check(x.Find("save",screen,_=>false).Match==SceneMatch.Missing,"a covered control is not a match");
}
{
    var x=Known();
    var f=x.Find("quarterly report",screen,Mine);
    Check(f.Match==SceneMatch.Unique && f.Box==R(-1900,0,160,20) && f.Source==SceneRead.Text,"a phrase covers exactly its words");
    Check(x.Find("report",screen,Mine).Box==R(-1800,0,60,20),"one word in a line gives that word's box");
    Check(x.Find("quarter",screen,Mine).Match==SceneMatch.Missing,"part of a word is not a match");
    Check(x.Find("",screen,Mine).Match==SceneMatch.Missing,"an empty name is not a match");
    x.Changed([R(-1000,500,64,64)],100);
    Check(x.Find("save",screen,Mine).Match==SceneMatch.Stale,"an unread change elsewhere could be a second match");
    Check(x.Find("save",R(-1920,-200,400,400),Mine).Match==SceneMatch.Unique,"a change outside the window does not matter");
}
{
    var x=Known();
    x.Changed([R(-1856,-150,64,64)],100);
    Check(x.Find("cancel",screen,Mine).Match==SceneMatch.Stale && x.Next(SceneRead.Controls,screen,1000,150)!=Rectangle.Empty,"a touched control is removed and queued");
    long v=x.Version;
    x.PublishControls(screen,v,[("Save","Button",R(-1900,-150,80,30)),("Cancel","Button",R(-1700,-150,80,30))]);
    x.PublishText(screen,v,[]);
    Check(x.Find("cancel",screen,Mine).Box==R(-1700,-150,80,30),"a moved control is found at its new place");
    Check(x.Count.Gaps==0,"a whole read leaves no gaps");
}
{
    // A line longer than the changed tile must be read again in full.
    var x=Known();
    x.Changed([R(-1792,0,64,64)],100);
    var area=x.Next(SceneRead.Text,screen,1000,150);
    Check(area.Contains(R(-1900,0,160,20)),"the unchanged start of a changed line is read again");
    x.PublishText(area,x.Version,[Line(("Quarterly",R(-1900,0,90,20)),("results",R(-1800,0,60,20)))]);
    x.PublishControls(screen,x.Version,[]);
    Check(x.Find("quarterly results",screen,Mine).Match==SceneMatch.Unique && x.Find("quarterly report",screen,Mine).Match==SceneMatch.Missing,"changed text replaces the old line");
}
{
    var x=Ready(out long old);
    x.Changed([R(-1900,-150,64,64)],50);
    x.PublishControls(screen,old,[("Save","Button",R(-1900,-150,80,30)),("Help","Button",R(-900,300,80,30))]);
    x.PublishText(screen,old,[]);
    Check(x.Find("save",screen,Mine).Match==SceneMatch.Stale,"a read that began before a change cannot publish that area");
    Check(x.Find("help",R(-1000,200,400,400),Mine).Match==SceneMatch.Unique,"the rest of that read is kept");
    // Old text that slipped in would hide the new text read from the same place.
    var y=Ready(out long before);
    y.Changed([R(-1920,0,256,64)],50);
    y.PublishText(screen,before,[Line(("Before",R(-1900,0,90,20)))]);
    y.PublishText(screen,y.Version,[Line(("After",R(-1900,0,90,20)))]);
    y.PublishControls(screen,y.Version,[]);
    Check(y.Find("after",screen,Mine).Match==SceneMatch.Unique && y.Find("before",screen,Mine).Match==SceneMatch.Missing,"text read before a change is not kept");
    x.Clear();
    x.PublishControls(screen,old,[("Save","Button",R(-1900,-150,80,30))]);
    x.PublishText(screen,old,[Line(("Private",R(-1900,0,90,20)))]);
    Check(x.Count is (0,0),"a read that outlived the session is discarded");
}
{
    var x=Ready(out long v);
    x.PublishControls(screen,v,[("Edit","Button",R(-1900,0,50,20)),("Edit","Button",R(-1900,90,50,20)),("Row","ListItem",R(-1000,0,400,40)),("Row","Hyperlink",R(-990,5,50,20)),
        ("Twice","Button",R(-500,0,50,20)),("Twice","Button",R(-500,0,50,20))]);
    x.PublishText(screen,v,[Line(("Open",R(-1900,300,40,20)),("or",R(-1850,300,20,20)),("open",R(-1820,300,40,20)))]);
    Check(x.Find("edit",screen,Mine) is {Match:SceneMatch.Ambiguous,Candidates:2},"two controls with one name are ambiguous");
    Check(x.Find("row",screen,Mine).Box==R(-990,5,50,20),"a row gives way to the link inside it");
    Check(x.Find("twice",screen,Mine).Match==SceneMatch.Unique,"one control reported twice is one control");
    Check(x.Find("open",screen,Mine).Match==SceneMatch.Ambiguous,"a word seen twice in one line is ambiguous");
}
{
    // Video in one place, a caret in another.
    var x=Known();
    x.SetRestless([R(-640,0,640,400)]);
    x.Changed([R(-640,0,640,400)],100);
    Check(x.Find("save",screen,Mine) is {Match:SceneMatch.Unique,Motion:true},"a video elsewhere marks the answer but does not block it");
    Check(x.Next(SceneRead.Text,screen,9000,150).IsEmpty,"a playing video is not read again and again");
    x.SetRestless([R(-1900,-150,64,64)]);
    x.Changed([R(-1900,-150,64,64)],200);
    Check(x.Find("save",R(-1920,-200,400,400),Mine) is {Match:SceneMatch.Unique,Motion:true},"a caret does not erase the control around it");
    x.SetRestless([]);
    Check(x.Find("save",R(-1920,-200,400,400),Mine).Match==SceneMatch.Stale,"once motion ends the area must be read");
}
{
    var x=Ready(out long v);
    x.PublishControls(screen,v,[]);x.PublishText(screen,v,[]);
    x.Changed([R(-1900,0,64,64)],1000);
    Check(x.Next(SceneRead.Text,screen,1100,150).IsEmpty,"a change is left to settle");
    Check(x.Next(SceneRead.Text,screen,1150,150)==R(-1900,0,64,64),"a settled change is ready");
    x.Changed([R(-1836,0,64,64),R(-100,700,64,64)],1000);
    Check(x.Next(SceneRead.Text,screen,2000,150)==R(-1900,0,128,64),"neighbours are read together and distant changes are not");
    for(int i=0;i<700;i++)x.Changed([R(-1900+i%40*40,i/40*50,20,20)],2000+i);
    var scattered=Known();
    scattered.Changed(Enumerable.Range(0,100).Select(i=>R(-1900+i*18,-100+i*9,8,8)).ToArray(),1);
    Check(scattered.Count.Gaps<5 && scattered.Find("quarterly report",screen,Mine).Match==SceneMatch.Stale,"a scattered change is treated as one area");
    Check(x.Count.Gaps<=513 && x.Find("save",screen,Mine).Match==SceneMatch.Stale,"many small changes stay bounded and unread");
}
{
    // Coverage is exact: every point is either in a gap or was read.
    bool exact=true;
    for(int trial=0;trial<300 && exact;trial++){
        var from=R(random.Next(50),random.Next(50),random.Next(1,80),random.Next(1,80));
        var hole=R(random.Next(50),random.Next(50),random.Next(1,80),random.Next(1,80));
        var parts=SceneIndex.Subtract(from,hole).ToArray();
        for(int y=0;y<130;y++)for(int px=0;px<130;px++)
            exact&=parts.Count(p=>p.Contains(px,y))==(from.Contains(px,y) && !hole.Contains(px,y)?1:0);
    }
    Check(exact,"300 random subtractions cover every point once");
}

// Reading text
{
    var parts=SceneText.Split(Line(("Save",R(0,0,40,16)),("as",R(46,0,16,16)),("Cancel",R(140,0,50,16)))).ToArray();
    Check(parts.Length==2 && parts[0].Length==2 && parts[1][0].Text=="Cancel","buttons in a row are separate names");
    Check(SceneText.Place(10,20,30,12,0,R(-500,100,200,100))==R(-490,120,30,12),"a word is placed on the desktop");
    var turned=SceneText.Place(180,45,20,10,Math.PI/180,R(0,0,200,100));
    Check(Math.Abs(turned.Top+turned.Height/2-51)<=1,"a tilted read is turned back");
}

// The record
{
    var unique=new SceneFind(SceneMatch.Unique,R(100,100,80,30),SceneRead.Controls,1,false);
    Check(SceneLedger.Judge(unique,R(100,100,80,30))==SceneVerdict.Agree,"the same place agrees");
    Check(SceneLedger.Judge(unique,R(150,110,1,1))==SceneVerdict.Agree,"a point inside the control agrees");
    Check(SceneLedger.Judge(unique,R(300,100,80,30))==SceneVerdict.Elsewhere,"another place disagrees");
    Check(SceneLedger.Judge(unique,null)==SceneVerdict.OnlyIndex,"an answer where Godview asked is recorded");
    Check(SceneLedger.Judge(unique with{Match=SceneMatch.Stale},R(0,0,9,9))==SceneVerdict.Unread && SceneLedger.Judge(unique with{Match=SceneMatch.Ambiguous},R(0,0,9,9))==SceneVerdict.Unsure &&
        SceneLedger.Judge(unique with{Match=SceneMatch.Missing},R(0,0,9,9))==SceneVerdict.NotFound && SceneLedger.Judge(unique with{Match=SceneMatch.Missing},null)==SceneVerdict.BothAsk,"declines are told apart");
    // The type cannot be given text, apart from the path of its own file.
    var methods=typeof(SceneLedger).GetMethods(BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly).Where(m=>!m.IsPrivate);
    Check(methods.Any() && methods.SelectMany(m=>m.GetParameters()).All(p=>p.ParameterType!=typeof(string) && p.ParameterType!=typeof(object)),"no recording method accepts text");
    string folder=Path.Combine(Path.GetTempPath(),"scene-"+Guid.NewGuid().ToString("N")),file=Path.Combine(folder,"log.txt");
    try{
        var ledger=new SceneLedger(file,2000);
        var at=new DateTime(2026,12,30,15,0,0,DateTimeKind.Utc);
        ledger.Lookup(at,SceneVerdict.Agree,SceneRoute.Named,unique,.25,90,0);
        string line=File.ReadAllText(file);
        Check(line=="2026-12-30T15:00:00Z lookup verdict=Agree today=Named source=Controls candidates=1 motion=False lookupMs=0.25 frameAgeMs=90 gaps=0\n","a lookup line holds only fixed words and numbers");
        ledger.Cost(at,5,0,0);ledger.Frame(3);ledger.Read(SceneRead.Text,40);ledger.Cost(at.AddSeconds(30),5,0,0);
        Check(File.ReadAllLines(file).Length==1,"cost is recorded at most once a minute");
        ledger.Cost(at.AddMinutes(1),5,0,0);
        Check(File.ReadAllLines(file)[1].EndsWith("cost frames=1 frameP95Ms=3.0 textReads=1 textP95Ms=40 controlReads=0 controlP95Ms=0 items=5 gaps=0 failures=0"),"cost is summarised");
        for(int i=0;i<100;i++)ledger.Lookup(at,SceneVerdict.Agree,SceneRoute.Named,unique,.25,90,0);
        Check(new FileInfo(file).Length is >1500 and <=2000,"the file stops at its limit");
    }finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
}

// The trial cannot act. This reads the source, because the class needs Windows to run.
{
    string root=AppContext.BaseDirectory;
    while(!File.Exists(Path.Combine(root,"src","SceneShadow.cs")))root=Path.GetDirectoryName(root)??throw new Exception("Source not found.");
    string code=File.ReadAllText(Path.Combine(root,"src","SceneShadow.cs"));
    Check(!Regex.IsMatch(code,@"SendInput|SetCursorPos|mouse_event|PostMessage|SendMessage|SetForegroundWindow|SetFocus|\.Invoke\(|\.Select\(\)|\.Toggle\(|SetValue|Operator\.(?!Sequence)|Process\.Start|File\.|Http"),"the trial calls nothing that acts, writes a file or reaches a network");
    Check(!Regex.IsMatch(code,@"CopyFromScreen|PrintWindow|BitBlt|Operator\.Capture|CaptureMoment"),"the trial takes no picture of its own");
    Check(code.Contains("GetEnvironmentVariable(\"ORBIT_SCENE_SHADOW\")==\"1\"?new():null"),"the trial is off unless asked for");
    var uses=Directory.GetFiles(Path.Combine(root,"src"),"*.cs").Where(f=>Path.GetFileName(f)!="SceneShadow.cs")
        .SelectMany(File.ReadAllLines).Where(l=>Regex.IsMatch(l,@"\bshadow\?|AskScene|CompareScene|SceneHeard")).Select(l=>l.Trim()).Order().ToArray();
    Check(uses.SequenceEqual(new[]{"Desktop.CompareScene(indexed,h,plan);","shadow?.Clear();","shadow?.Observe(layout,version,unread);","var unread=shadow?.Unread()??[];","unread=[..unread,..shadow?.Unread()??[]];","if(!standby && CurrentAttempt())Desktop.SceneHeard(()=>!standby,token);","var indexed=i==0?Desktop.AskScene(h,purpose):null;"}.Order()),"Godview uses it in seven places and never reads its answer");
    // The pictures it reads: blacked out first, then published, then observed.
    string source=File.ReadAllText(Path.Combine(root,"src","Panorama.cs"));
    string sampler=source[source.IndexOf("static void SamplePanels",StringComparison.Ordinal)..source.IndexOf("static bool Latest(",StringComparison.Ordinal)];
    int At(string part){int at=sampler.IndexOf(part,StringComparison.Ordinal);if(at<0 || sampler.IndexOf(part,at+1,StringComparison.Ordinal)>=0)throw new Exception("Expected once: "+part);return at;}
    Check(At("var before=ProtectedAreas()")<At("CopyFromScreen") && At("CopyFromScreen")<At("before.Concat(ProtectedAreas())") && At("before.Concat(ProtectedAreas())")<At("Blacken(g,parts)") &&
        At("Blacken(g,parts)")<At("(spare,panels,fresh)=") && At("(spare,panels,fresh)=")<At("shadow?.Observe"),"protected windows are black before the index can see a picture");
    Check(At("var unread=shadow?.Unread()")<At("CopyFromScreen") && At("CopyFromScreen")<At("unread=[..unread") && At("unread=[..unread")<At("shadow?.Observe"),"private windows are looked for before and after every copy");
    string take=code[code.IndexOf("Rectangle> Take(",StringComparison.Ordinal)..code.IndexOf("static Rectangle Placed",StringComparison.Ordinal)];
    Check(take.IndexOf("ScenePrivacy.Blacken(",StringComparison.Ordinal) is >0 and var dark && dark<take.IndexOf("Change.Update(seen",StringComparison.Ordinal) && dark<take.IndexOf("eye.Pixels",StringComparison.Ordinal) && Regex.Matches(take,"Scan0").Count==1,"the index compares and keeps only the blacked out copy");
    Check(Regex.IsMatch(code,@"window=h;\s+if\(!Open\(h\)\)return false;") && Regex.IsMatch(code,@"!Open\(h\)\)return null;"),"controls in a private window are not read or looked up");
    var samplers=Directory.GetFiles(Path.Combine(root,"src"),"*.cs").Where(f=>File.ReadAllText(f).Contains("SamplePanels(")).Select(Path.GetFileName).Order().ToArray();
    Check(samplers.SequenceEqual(new[]{"Panorama.cs","SceneShadow.cs"}),"without the trial nothing copies the displays by itself");
    Check(Regex.IsMatch(code,@"if\(!awake\(\)\)\{stop\.Cancel\(\);DropPanels\(\);break;\}\s+SamplePanels"),"a round that meets standby drops everything before another copy");
}

// Private browser windows
{
    var p=new ScenePrivacy();ScenePrivacy.Key chrome=new(10,1),hidden=new(11,1);
    Check(!p.Readable(chrome) && !p.Readable(hidden),"a browser window stays out until it is proven normal");
    var a=p.Due(0)!.Value;var b=p.Due(0)!.Value;
    Check(a.Key!=b.Key && p.Due(0)==null,"each window is asked about once");
    p.Answer(a.Key==chrome?a:b,true);p.Answer(a.Key==chrome?b:a,false);
    Check(p.Readable(chrome) && !p.Readable(hidden) && p.Due(long.MaxValue)==null,"both clear answers are kept");
    p.Keep(new HashSet<nint>{11});
    Check(!p.Readable(chrome) && p.Due(0)!.Value.Key==chrome,"a closed window's answer is forgotten, because its number can be used again");
    Check(!p.Readable(new(11,2)) ,"another program with the same window number starts from nothing");
    p=new();p.Readable(chrome);int asks=0;
    for(long t=0;t<3_600_000;t+=100)if(p.Due(t) is {} due){asks++;p.Answer(due,null);}
    Check(asks is >10 and <25 && !p.Readable(chrome),"an unclear answer keeps the window out, and is asked again ever less often: "+asks+" times in an hour");
    p=new();p.Readable(chrome);var late=p.Due(0)!.Value;p.Clear();p.Readable(chrome);p.Answer(late,true);
    Check(!p.Readable(chrome),"an answer from before everything was dropped is not used");

    // A page, then the same page behind a private window, then without it.
    var size=new Size(320,192);var page=new byte[320*192*4];Array.Fill(page,(byte)200);
    var eye=new SceneChange(size);eye.Update(page,1280,0);
    var shown=(byte[])page.Clone();for(int i=0;i<shown.Length;i+=7)shown[i]=(byte)random.Next(256);
    var window=R(64,64,128,64);
    var masks=ScreenMask.On(R(0,0,320,192),ScreenMask.Hidden([new(window,true,[])]));
    var raw=(byte[])shown.Clone();ScenePrivacy.Blacken(shown,1280,masks);
    bool black=true,rest=true;
    for(int y=0;y<192;y++)for(int i=0;i<1280;i++){int at=y*1280+i;if(window.Contains(i/4,y))black&=shown[at]==0;else rest&=shown[at]==raw[at];}
    Check(black && rest,"every pixel of the private window is black and the rest stays");
    var masked=(byte[])page.Clone();ScenePrivacy.Blacken(masked,1280,masks);
    Check(eye.Update(masked,1280,10) is [var gone] && gone==window && eye.Update(masked,1280,20).Count==0,"the private window counts as one change, and what happens inside it as none");
    Check(eye.Update(page,1280,30) is [var back] && back==window,"the area is read again when the window is gone");
}

// Rounds of looking, on a pretend clock.
{
    var trigger=new SceneTrigger();
    Check(!trigger.More(0) && !trigger.More(1_000_000),"nothing runs before the first sound");
    Check(trigger.Sound(1000) && !trigger.Sound(1030) && !trigger.Sound(2000),"one sound starts one round, and later sounds only extend it");
    Check(trigger.More(2000+SceneTrigger.Tail-1) && !trigger.More(2000+SceneTrigger.Tail),"a round ends by itself after the last sound");
    Check(trigger.End(9000,false) && trigger.Sound(20000),"the next sound starts a new round");
    trigger.Sound(24100);
    Check(!trigger.End(24101,false) && !trigger.Sound(24200),"a sound at the very end keeps the round going");
    Check(trigger.End(24201,true) && trigger.Sound(24202),"a stopped round ends at once and a new one can start");
    // Every 32 ms of an hour with three short requests.
    var hour=new SceneTrigger();long looking=0;int rounds=0;bool on=false;
    for(long t=32;t<3_600_000;t+=32){
        if(t%1_200_000<2000 && hour.Sound(t)){rounds++;on=true;}
        if(on){looking+=32;if(!hour.More(t) && hour.End(t,false))on=false;}
    }
    Check(rounds==3 && looking<20_000,$"an hour with three requests looks for {looking/1000} s, in {rounds} rounds");
    // A sound from another thread is never left without a round.
    for(int i=0;i<3000;i++){
        var shared=new SceneTrigger();shared.Sound(0);
        bool started=false,ended=false;
        var other=Task.Run(()=>started=shared.Sound(10_000));
        while(!ended && !other.IsCompleted)ended=shared.End(10_000,false);
        other.Wait();
        if(!ended)ended=shared.End(10_000,false);
        if(ended && !started)throw new Exception("lost sound in round "+i);
    }
    Check(true,"no sound from another thread is lost in 3,000 rounds");
}

// Cost, printed for the record. Not a pass condition, because machines differ.
{
    var size=new Size(2560,1600);var frame=new byte[2560*1600*4];random.NextBytes(frame);
    var eye=new SceneChange(size);eye.Update(frame,10240,0);
    double Ms(Action act){var t=new List<double>();for(int i=0;i<60;i++){var c=Stopwatch.StartNew();act();t.Add(c.Elapsed.TotalMilliseconds);}t.Sort();return t[30];}
    Console.WriteLine($"TIME unchanged 2560x1600 frame {Ms(()=>eye.Update(frame,10240,0)):F2} ms");
    var x=Ready(out long v);
    x.PublishControls(screen,v,Enumerable.Range(0,1500).Select(i=>("Item "+i,"Button",R(-1900+i%30*60,-190+i/30*20,50,16))));
    x.PublishText(screen,v,Enumerable.Range(0,1500).Select(i=>Line(("word",R(-1900+i%30*60,-190+i/30*20,20,16)),(""+i,R(-1878+i%30*60,-190+i/30*20,20,16)))));
    Console.WriteLine($"TIME lookup among 3,000 items {Ms(()=>x.Find("item 1499",screen,Mine)):F2} ms");
    // Small tiles over every item are the slowest way to clear the index.
    var tiles=Enumerable.Range(0,30*17).Select(i=>R(-1920+i%30*64,-200+i/30*64,64,64)).ToArray();
    var clock=Stopwatch.StartNew();x.Changed(tiles,1);
    Console.WriteLine($"TIME change under 3,000 items {clock.Elapsed.TotalMilliseconds:F2} ms, once");
}
Console.WriteLine($"{passed} checks passed.");
