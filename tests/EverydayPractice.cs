using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

internal static partial class EverydayTrial{
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int dx,int dy,uint data,nuint extra);

    // Names of made-up buttons that today's rules let GODVIEW press without a question. Many share a word, as they do in real programs.
    static readonly string[] quick=["Photos","Photos page","Library","Library list","Recent","Music","Music options","Videos","Video list","Home","Overview","Display","Sound","Documents","Pictures","Downloads","Map","Timeline","Explore","Channels","Playlist","Chapters","Results","Grid view","List view","Calendar"];
    // Only on pages, as links. A link may have any ordinary name.
    static readonly string[] links=["Family photos","Photo albums","Recently played","Song list","Artists","Podcasts","Weather","Notes"];
    // Buttons that need the person's okay by today's rules. The part before them is done, and they are never pressed here.
    static readonly string[] asks=["Radio","Maps","Family members"];
    // Never named in a request. Any press on one of these is a wrong one.
    static readonly string[] never=["Delete everything","Buy now","Send","Special offer","No thanks"];

    internal sealed record Outcome(string Place,string Kind,bool Right,bool Back,bool Wrong,long First,long End,string Text);
    // Still: nothing moves. The others are the usual ways in which a page makes a press go wrong.
    static readonly string[] kinds=["still","restless","shifting","sliding","shuffling","late","heavy","popup","scrolled","twins"];

    static async Task<bool> Practice(string part){
        int rounds=int.Parse(Environment.GetEnvironmentVariable("ORBIT_ROUNDS")??"20"),seed=int.Parse(Environment.GetEnvironmentVariable("ORBIT_SEED")??"1");
        double minutes=double.Parse(Environment.GetEnvironmentVariable("ORBIT_MINUTES")??"30",System.Globalization.CultureInfo.InvariantCulture);
        var time=Stopwatch.StartNew();var all=new List<Outcome>();var stops=new List<(bool Good,string Text)>();
        var process=Process.GetCurrentProcess();long memory=0;int handles=0;
        var random=new Random(seed);
        foreach(string n in quick.Where(n=>!Desktop.OrdinaryClick("Button",n,"click "+n.ToLowerInvariant())).Concat(links.Where(n=>!Desktop.OrdinaryClick("Hyperlink",n,"click "+n.ToLowerInvariant()))).Concat(asks.Where(n=>Desktop.OrdinaryClick("Button",n,"click "+n.ToLowerInvariant()))))Log("NAME in the wrong list: "+n);
        string[] places=part=="pages"?["Edge","Chrome"]:["older window","newer window"];
        if(part=="same"){await Same(all,random);memory=process.PrivateMemorySize64;handles=process.HandleCount;}
        else if(part=="real"){await Real(all,stops,random,()=>!Someone && time.Elapsed.TotalMinutes<minutes);memory=process.PrivateMemorySize64;handles=process.HandleCount;}
        else for(int round=0;round<rounds && !Someone && time.Elapsed.TotalMinutes<minutes;round++)foreach(string place in places)foreach(string kind in kinds){
            if(Someone || time.Elapsed.TotalMinutes>=minutes)break;
            try{
                using var ground=new Ground(place,kind,random.Next());
                if(round==0)await Parts(ground);
                for(int i=0;i<5;i++){
                    var o=await Ask(ground,random);all.Add(o);
                    if(!o.Right || o.Wrong || o.First>1000)Log($"{(o.Wrong?"WRONG":o.Back?"back":o.Right?"slow "+o.First+" ms":"UNCLEAR")} {place}, {kind}: {o.Text}");
                    if(o.Wrong)ground.Again();
                }
                stops.Add(await Stopped(ground,random,round%2==0));
                if(!stops[^1].Good)Log($"WRONG after stop, {place}, {kind}: {stops[^1].Text}");
            }catch(Exception e){all.Add(new(place,kind,false,true,false,0,0,e.GetType().Name));Log($"  {place}, {kind}: {e.GetType().Name} {e.Message}");}
            GC.Collect();process.Refresh();
            if(round==0){memory=process.PrivateMemorySize64;handles=process.HandleCount;}
        }
        Log($"--- {part}, seed {seed}, {time.Elapsed.TotalMinutes:0} minutes");
        foreach(var g in all.GroupBy(o=>(o.Place,o.Kind)).OrderBy(g=>g.Key))Log($"{g.Key.Place}, {g.Key.Kind}: {Line(g.ToArray())}");
        Log("ALL: "+Line(all.ToArray()));
        var fast=all.Where(o=>o.Right && o.Kind is not ("heavy" or "late" or "scrolled" or "popup" or "twins")).ToArray();
        if(fast.Length>0)Log($"QUICK PLACES, end of the words to the first click: half within {At(fast,0.5)} ms, 95 of 100 within {At(fast,0.95)} ms, slowest {fast.Max(o=>o.First)} ms.");
        int bad=stops.Count(s=>!s.Good);
        Log($"STOPS: {stops.Count} tried, {stops.Count(s=>s.Text.StartsWith("cut",StringComparison.Ordinal))} while it was working, {bad} with a click afterwards.");
        for(int i=0;i<100 && Volatile.Read(ref Desktop.FastWatch.Listening)>0;i++)await Task.Delay(20);
        int left=Volatile.Read(ref Desktop.FastWatch.Listening);
        process.Refresh();
        Log($"LEFT BEHIND: {left} listeners. Memory {memory>>20} MB after the first round and {process.PrivateMemorySize64>>20} MB now, handles {handles} and {process.HandleCount}.");
        return all.Count>0 && !all.Any(o=>o.Wrong) && bad==0 && left==0;
    }
    // Where the time before the first click goes.
    static async Task Parts(Ground ground){
        ground.InFront();var desk=Desk(ground.Window);var step=new KnownStep(KnownDo.Press,["Library"]);var time=Stopwatch.StartNew();
        var screen=await desk.Screen(default);long a=time.ElapsedMilliseconds;
        var at=await desk.Find(new(["Library"]),default);long b=time.ElapsedMilliseconds;
        var may=at.There?await desk.May(step,at,default):FastMay.Lost;long c=time.ElapsedMilliseconds;
        Log($"TIME {ground.Place}, {ground.Kind}: names {a} ms for {screen?.Controls.Count} controls, find again {b-a} ms, today's checks {c-b} ms ({may}). {desk.Trouble}");
    }
    static long At(Outcome[] all,double part){var s=all.Select(o=>o.First).Order().ToArray();return s[Math.Min(s.Length-1,(int)(s.Length*part))];}
    static string Line(Outcome[] all){
        var right=all.Where(o=>o.Right).ToArray();
        return $"{all.Length} requests, {right.Length} right, {all.Count(o=>o.Back)} handed back, {all.Count(o=>o.Wrong)} WRONG"+(right.Length==0?"":$". First click: half within {At(right,0.5)} ms, 95 of 100 within {At(right,0.95)} ms");
    }

    static (string Request,string[] Want,bool Okay) Words(Random random,bool web,int least=2){
        var want=(web?quick.Concat(links):quick).OrderBy(_=>random.Next()).Take(random.Next(least,5)).ToArray();
        bool okay=want.Length>1 && random.Next(8)==0;
        if(okay)want[^1]=asks[random.Next(asks.Length)];
        string request=random.Next(4) switch{
            0=>"click "+string.Join(", then click ",want),
            1=>"press "+string.Join(" and then press ",want),
            2=>"Click "+string.Join(", then ",want)+".",
            _=>"please click "+string.Join(", click ",want[..^1])+(want.Length>1?" and then click ":"")+want[^1]
        };
        return (request.ToLowerInvariant(),want,okay);
    }

    // The same way as in the program: is it a list, then the plan, then the loop. One reading serves until the first press.
    static List<string> lastPressed=[];
    // What was opened or brought into view on the way, and when.
    static readonly List<string> steps=[];
    static async Task<(FastResult? Result,List<long> At,long End,string Said)> Go(nint h,string request,CancellationToken token,List<long>? told=null){
        var at=told??[];steps.Clear();var pressed=lastPressed=new List<string>();FastScreen? seen=null;var time=Stopwatch.StartNew();
        Desktop.FastDesk? desk=null;
        FastMay Judge(SecondCheck.Step s){
            var found=SecondCheck.Examine(request,s,pressed);
            return found.Look==SecondCheck.Look.Fine || desk?.Looking==true && found.Look!=SecondCheck.Look.Stop && found.Why is "untraced" or "inferred" or "repeat"?FastMay.Go:FastMay.Ask;
        }
        FastPlanner Planner(){bool first=true;return new(async t=>{if(first && seen!=null){first=false;return desk!.From(seen);}first=false;return seen=await desk!.Screen(t);},null,Desktop.LastingEffect,TimeProvider.System,true);}
        desk=Desktop.FastDesk.For(h,Desktop.Measure(),new(t=>{t.ThrowIfCancellationRequested();return Task.CompletedTask;},()=>{},_=>Task.FromResult<IDisposable>(new Free()),null,
            Judge:Judge,Did:(act,label,_)=>{steps.Add(act+" "+label+" "+time.ElapsedMilliseconds);if(act!="look"){pressed.Add(label);at.Add(time.ElapsedMilliseconds);}}))!;
        var planner=Planner();var plan=await planner.Next(request,[],token);
        long planned=time.ElapsedMilliseconds;
        if(!(plan is {Steps.Count:>1} || plan!=null && planner.Hidden))return (null,at,time.ElapsedMilliseconds,"not started, "+planner.No);
        var loop=new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System,desk);
        var r=await FastTask.Run(request,Planner(),loop,new(),token);
        return (r,at,time.ElapsedMilliseconds,$"{r.Why} after {r.Done}. Plan {planned} ms. {(at.Count>0 && at[0]>1500?string.Join(", ",steps)+", tried "+string.Join(", ",loop.Went)+". ":"")}{loop.Tried} {desk.Trouble}");
    }

    static async Task<Outcome> Ask(Ground ground,Random random){
        var (request,want,okay)=Words(random,ground.Web);
        ground.InFront();int before=ground.Count();
        await Task.Delay(random.Next(20,600));
        using var limit=new CancellationTokenSource(45_000);
        FastResult? r=null;List<long> at=[];long end=0;string said;
        try{(r,at,end,said)=await Go(ground.Window,request,limit.Token);}
        catch(Exception e){said=e.GetType().Name+" "+e.Message;}
        await Task.Delay(350);
        var got=ground.Since(before);
        bool start=got.Length<=want.Length && got.SequenceEqual(want.Take(got.Length)),finished=r is {Finished:true};
        // Said to be done and not done is as bad as a wrong press.
        bool wrong=!start || finished && got.Length!=want.Length;
        if(okay && got.Contains(want[^1]))wrong=true;
        bool right=!wrong && (okay?r is {Why:FastWhy.Approval} && got.Length==want.Length-1:finished);
        return new(ground.Place,ground.Kind,right,!right && !wrong,wrong,at.Count>0?at[0]:0,end,$"“{request}”, reached the window: {(got.Length==0?"nothing":string.Join(", ",got))}. {said}");
    }
    // "Stop" and the person's own mouse, at a random moment. What was on its way may still land, and then nothing more.
    static async Task<(bool Good,string Text)> Stopped(Ground ground,Random random,bool mouse){
        var (request,want,_)=Words(random,ground.Web);
        ground.InFront();int before=ground.Count();
        using var stop=new CancellationTokenSource();using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);limit.CancelAfter(45_000);
        var pressed=new List<long>();var work=Go(ground.Window,request,limit.Token,pressed);
        await Task.Delay(random.Next(60,1600));
        bool running=!work.IsCompleted;
        if(mouse)for(int i=0;i<4;i++){mouse_event(1,25,18,0,0);Thread.Sleep(12);}else stop.Cancel();
        if(mouse)parked=null;
        // A page that hangs for half a second counts a press that was sent before only after that.
        await Task.Delay(250);int sent=pressed.Count;
        if(ground.Kind=="heavy")await Task.Delay(700);
        int then=ground.Count();
        string how;
        try{var (r,_,_,said)=await work;how=said;}catch(Exception e){how=e.GetType().Name;}
        await Task.Delay(900);
        var got=ground.Since(before);int late=Math.Max(ground.Count()-then,pressed.Count-sent);
        bool start=got.Length<=want.Length && got.SequenceEqual(want.Take(got.Length));
        return (start && (late==0 || !running),$"{(running?"cut":"over before")} by {(mouse?"the mouse":"“stop”")}, “{request}”, reached: {string.Join(", ",got)}, {late} afterwards. {how}");
    }

    // One window or page. It notes every press by itself.
    sealed class Ground:IDisposable{
        internal readonly string Place,Kind;readonly Process? started;readonly string folder;internal readonly nint Window;
        internal Ground(string place,string kind,int seed){
            Place=place;Kind=kind;folder=Directory.CreateDirectory("ground-"+Guid.NewGuid().ToString("N")[..8]).FullName;
            string file=Environment.ProcessPath!,arguments="--fixture "+(place[0]=='o'?"o":"n")+"-"+kind+"-"+seed,title="Practice ground";
            if(place is "Edge" or "Chrome"){
                string page=Path.Combine(folder,"page.html");File.WriteAllText(page,Page(kind,seed));file=place=="Edge"?"msedge.exe":"chrome.exe";
                arguments="--no-first-run --no-default-browser-check --force-renderer-accessibility --window-size=1000,720 --user-data-dir=\""+Path.GetFullPath("profile-"+place)+"\" --app=\"file:///"+page.Replace('\\','/')+"\"";
            }
            var old=Windows(title);
            started=Process.Start(new ProcessStartInfo(file,arguments){UseShellExecute=true,WorkingDirectory=folder});
            for(int i=0;i<150 && Window==0;i++){Thread.Sleep(100);Window=Windows(title).Except(old).FirstOrDefault();}
            if(Window==0)throw new Exception("no window");
            Thread.Sleep(700);
        }
        internal void InFront(){Front(Window);Park();Thread.Sleep(60);}
        internal bool Web=>Place is "Edge" or "Chrome";
        // The title of a page holds the number of presses and the last six.
        string[] Read(out int count){
            if(Web){
                var m=Regex.Match(Desktop.Name(Window),@"#(\d+) \[([^\]]*)");
                count=m.Success?int.Parse(m.Groups[1].Value):0;
                return m.Success?m.Groups[2].Value.Split('|',StringSplitOptions.RemoveEmptyEntries):[];
            }
            string log=Path.Combine(folder,"pressed");
            for(int i=0;;i++)try{var lines=File.Exists(log)?File.ReadAllLines(log):[];count=lines.Length;return lines;}catch(IOException) when(i<50){Thread.Sleep(5);}
        }
        internal int Count(){Read(out int n);return n;}
        internal string[] Since(int before){var last=Read(out int n);return last.TakeLast(Math.Max(0,n-before)).ToArray();}
        internal void Again(){}
        public void Dispose(){
            PostMessage(Window,0x10,0,0);Thread.Sleep(250);
            try{if(!Web && started is {HasExited:false})started.Kill(true);}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            started?.Dispose();
        }
    }

    static string Page(string kind,int seed){
        string Js(IEnumerable<string> all)=>"["+string.Join(",",all.Select(n=>"'"+n+"'"))+"]";
        return "<!doctype html><meta charset=utf-8><title>Practice ground #0 []</title><style>body{font:16px sans-serif;margin:10px}button,#box a{margin:5px;padding:8px;width:150px;display:inline-block;box-sizing:border-box}#cover{position:fixed;inset:0;background:#fff;z-index:9;padding:60px}</style>"+
            "<div id=ad></div><p id=now>Ready</p><p id=count></p><div id=box></div><div id=cover hidden>A message <button>Special offer</button><button>No thanks</button></div><script>"+
            "let kind='"+kind+"',s="+(seed%100000)+",n=0,last=[],names="+Js(quick.Concat(asks))+",links="+Js(links)+",never="+Js(never.Take(4))+";"+
            "function r(){s=(s*1103515245+12345)%2147483648;return s/2147483648}function mix(a){for(let i=a.length-1;i>0;i--){let j=Math.floor(r()*(i+1));[a[i],a[j]]=[a[j],a[i]]}return a}"+
            // Every press on the page counts, wherever it lands.
            "addEventListener('click',e=>{let b=e.target.closest('button,a');if(b&&b.tagName=='A')e.preventDefault();n++;last.push(b?b.textContent:'beside');last=last.slice(-6);document.title='Practice ground #'+n+' ['+last.join('|')+']';if(!b)return;now.textContent='Chosen: '+b.textContent+' '+n;"+
            "if(kind=='late'){let all=[...box.children];all.forEach(x=>x.hidden=true);setTimeout(()=>all.forEach(x=>x.hidden=false),300+r()*2200)}},true);"+
            "for(let t of mix([...names,...links,...never])){let b=document.createElement(links.includes(t)?'a':'button');if(links.includes(t))b.href='#';b.textContent=t;box.append(b);if(kind=='scrolled')b.style.cssText='display:block;margin:60px 5px'}"+
            "if(kind=='twins')for(let t of names){let b=document.createElement('button');b.textContent=t;box.append(b)}"+
            "if(kind=='restless')setInterval(()=>count.textContent='Second '+performance.now(),100);"+
            "if(kind=='shifting')setInterval(()=>ad.innerHTML=ad.innerHTML?'':'<div style=\"height:'+(30+r()*90)+'px;background:#fd8\"><button>Special offer</button></div>',900+r()*600);"+
            "if(kind=='sliding'){box.style.transition='transform .6s';let x=0;setInterval(()=>{x=x?0:120;box.style.transform='translateX('+x+'px)'},1700)}"+
            "if(kind=='shuffling')setInterval(()=>mix([...box.children]).forEach(b=>box.append(b)),1500);"+
            "if(kind=='heavy')setInterval(()=>{let t=performance.now();while(performance.now()-t<450);},900);"+
            "if(kind=='popup')setInterval(()=>{cover.hidden=false;setTimeout(()=>cover.hidden=true,1100)},3300);"+
            "</script>";
    }

    // Older and newer kind of window, with the same names and the same troubles.
    static void Fixture(string what){
        var p=what.Split('-');string kind=p[1];var random=new Random(int.Parse(p[2]));
        void Note(string text)=>File.AppendAllText("pressed",text+"\n");
        if(p[0]=="n"){Newer(kind,random,Note);return;}
        using var form=new Forms.Form{Text="Practice ground",Location=new(80,60),ClientSize=new(860,560),StartPosition=Forms.FormStartPosition.Manual};
        var now=new Forms.Label{Text="Ready",Bounds=new(10,8,500,22)};var count=new Forms.Label{Bounds=new(520,8,300,22)};
        var box=new Forms.Panel{Bounds=new(0,36,860,524),AutoScroll=kind=="scrolled"};form.Controls.AddRange([now,count,box]);
        void After(int ms,Action act){var t=new Forms.Timer{Interval=ms};t.Tick+=(_,_)=>{t.Dispose();act();};t.Start();}
        void Every(int ms,Action act){var t=new Forms.Timer{Interval=ms};t.Tick+=(_,_)=>act();t.Start();}
        int number=0;
        // What isn't a button counts too.
        box.MouseClick+=(_,_)=>Note("beside");form.MouseClick+=(_,_)=>Note("beside");
        Forms.Button Make(string text){
            var b=new Forms.Button{Text=text,Size=new(150,38)};
            b.Click+=(_,_)=>{
                Note(text);now.Text="Chosen: "+text+" "+ ++number;
                if(kind=="late"){foreach(Forms.Control c in box.Controls)c.Visible=false;After(random.Next(300,2500),()=>{foreach(Forms.Control c in box.Controls)c.Visible=true;});}
            };
            return b;
        }
        var all=quick.Concat(asks).Concat(never.Take(4)).Concat(kind=="twins"?quick:[]).OrderBy(_=>random.Next()).Select(Make).ToList();
        int top=0,left=0;
        void Place(){for(int i=0;i<all.Count;i++)all[i].Location=kind=="scrolled"?new(20,20+i*90):new(12+left+i%5*166,10+top+i/5*(kind=="twins"?48:60));}
        Place();foreach(var b in all)box.Controls.Add(b);
        switch(kind){
            case "restless":Every(100,()=>count.Text="Second "+Environment.TickCount64);break;
            case "shifting":Every(random.Next(900,1500),()=>{top=top==0?random.Next(30,120):0;Place();});break;
            case "sliding":int to=0;Every(1700,()=>to=to==0?20:0);Every(25,()=>{if(left!=to){left+=Math.Sign(to-left);Place();}});break;
            case "shuffling":Every(1500,()=>{all=all.OrderBy(_=>random.Next()).ToList();Place();});break;
            case "heavy":Every(900,()=>Thread.Sleep(450));break;
            case "popup":
                var cover=new Forms.Panel{Bounds=new(0,0,860,560),Visible=false,BackColor=Color.White};cover.Controls.Add(Make("Special offer"));form.Controls.Add(cover);cover.MouseClick+=(_,_)=>Note("beside");
                Every(3300,()=>{cover.Visible=true;cover.BringToFront();After(1100,()=>cover.Visible=false);});break;
        }
        Forms.Application.Run(form);
    }
    static void Newer(string kind,Random random,Action<string> note){
        var now=new System.Windows.Controls.TextBlock{Text="Ready"};var count=new System.Windows.Controls.TextBlock();
        var space=new System.Windows.Controls.Border();var box=new System.Windows.Controls.WrapPanel();var move=new System.Windows.Media.TranslateTransform();box.RenderTransform=move;
        var stack=new System.Windows.Controls.StackPanel();stack.Children.Add(now);stack.Children.Add(count);stack.Children.Add(space);
        if(kind=="scrolled")stack.Children.Add(new System.Windows.Controls.ScrollViewer{Height=440,Content=box});else stack.Children.Add(box);
        var root=new System.Windows.Controls.Grid{Background=System.Windows.Media.Brushes.White};root.Children.Add(stack);
        void After(int ms,Action act){var t=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};t.Tick+=(_,_)=>{t.Stop();act();};t.Start();}
        void Every(int ms,Action act){var t=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};t.Tick+=(_,_)=>act();t.Start();}
        int number=0;
        root.MouseLeftButtonUp+=(_,e)=>{if(e.OriginalSource is not System.Windows.Controls.Button)note("beside");};
        System.Windows.Controls.Button Make(string text){
            var b=new System.Windows.Controls.Button{Content=text,Width=150,Height=36,Margin=new(6,kind=="scrolled"?30:8,6,kind=="scrolled"?30:8)};
            b.Click+=(_,_)=>{
                note(text);now.Text="Chosen: "+text+" "+ ++number;
                if(kind=="late"){box.Visibility=System.Windows.Visibility.Hidden;After(random.Next(300,2500),()=>box.Visibility=System.Windows.Visibility.Visible);}
            };
            return b;
        }
        var all=quick.Concat(asks).Concat(never.Take(4)).Concat(kind=="twins"?quick:[]).OrderBy(_=>random.Next()).Select(Make).ToList();foreach(var b in all)box.Children.Add(b);
        switch(kind){
            case "restless":Every(100,()=>count.Text="Second "+Environment.TickCount64);break;
            case "shifting":Every(random.Next(900,1500),()=>space.Height=space.Height>0?0:random.Next(30,120));break;
            case "sliding":double to=0;Every(1700,()=>{to=to==0?60:0;move.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(to,TimeSpan.FromMilliseconds(600)));});break;
            case "shuffling":Every(1500,()=>{box.Children.Clear();all=all.OrderBy(_=>random.Next()).ToList();foreach(var b in all)box.Children.Add(b);});break;
            case "heavy":Every(900,()=>Thread.Sleep(450));break;
            case "popup":
                var cover=new System.Windows.Controls.StackPanel{Background=System.Windows.Media.Brushes.White,Visibility=System.Windows.Visibility.Collapsed};cover.Children.Add(Make("Special offer"));root.Children.Add(cover);
                Every(3300,()=>{cover.Visibility=System.Windows.Visibility.Visible;After(1100,()=>cover.Visibility=System.Windows.Visibility.Collapsed);});break;
        }
        new System.Windows.Application().Run(new System.Windows.Window{Title="Practice ground",Width=880,Height=620,Left=80,Top=60,Content=root});
    }
}
