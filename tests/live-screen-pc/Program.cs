// A silent measurement for a real PC, about a minute: where the time goes between "the screen changed" and "GODVIEW
// knows what is there". One small window of its own. No sound, no keys, no mouse, no AI model, no network, no picture
// is saved. It reads only words that it made up itself. The result holds only numbers and the names of the cards.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DrewOrbit;

namespace DrewOrbit{
    static class VideoGoal{internal static string Clean(string s)=>System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant(),@"[^\w ]+","").Trim();}
}
static class Program{
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool PrintWindow(nint h,nint dc,uint how);
    static readonly List<string> lines=[];
    static void Say(string line){lock(lines)lines.Add(line);Console.WriteLine(line);}
    static void Save()=>File.WriteAllLines("result.txt",lines);
    static string Stats(IEnumerable<double> all){
        var v=all.Order().ToArray();
        return v.Length==0?"nothing measured":$"middle {v[v.Length/2]:0.0} ms, 9 of 10 within {v[Math.Min(v.Length-1,(int)(v.Length*.9))]:0.0} ms, longest {v[^1]:0.0} ms ({v.Length} times)";
    }
    static readonly CancellationTokenSource stop=new();

    // Stays in front of the other windows, but never takes the keyboard.
    sealed class Own:Form{
        internal string Line="Ready";internal int Box=-1;
        internal Own(){
            Text="GODVIEW speed test (Esc stops)";FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;
            StartPosition=FormStartPosition.Manual;ClientSize=new(620,360);
            var area=Screen.PrimaryScreen!.WorkingArea;Location=new(area.Right-Width-20,area.Bottom-Height-20);
        }
        protected override bool ShowWithoutActivation=>true;
        protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000;return p;}}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(Color.White);
            using var font=new Font("Segoe UI",11);
            e.Graphics.DrawString("A short, silent speed test. It ends by itself.",font,Brushes.Black,20,20);
            e.Graphics.DrawString(Line,font,Brushes.Black,20,60);
            if(Box>=0)e.Graphics.FillRectangle(Brushes.Gray,20+Box%400,150,120,90);
        }
    }

    [STAThread]
    static int Main(){
        ApplicationConfiguration.Initialize();
        if(SHQueryUserNotificationState(out int state)==0 && state is 1 or 2 or 3 or 4){Say("NOT STARTED: the PC is locked, or something fills the screen.");Save();return 2;}
        using var form=new Own();int code=1;
        stop.CancelAfter(TimeSpan.FromSeconds(100));
        var esc=new System.Windows.Forms.Timer{Interval=30};esc.Tick+=(_,_)=>{if((GetAsyncKeyState(27)&0x8000)!=0)stop.Cancel();};esc.Start();
        form.FormClosing+=(_,_)=>stop.Cancel();
        form.Shown+=(_,_)=>new Thread(()=>{
            try{Measure(form).GetAwaiter().GetResult();Say("DONE");code=0;}
            catch(OperationCanceledException){Say("STOPPED before the end.");}
            catch(Exception e){Say($"FAILED {e.GetType().Name} {e.HResult:x8} {e.Message}");}
            Save();
            try{form.BeginInvoke(form.Close);}catch(InvalidOperationException){}
        }){IsBackground=true}.Start();
        Application.Run(form);
        return code;
    }

    static async Task Measure(Own form){
        var token=stop.Token;
        Say($"Windows {Environment.OSVersion.Version}, {Environment.ProcessorCount} processors");
        // ---- 1. Does Windows give the live view of each display?
        foreach(var s in Screen.AllScreens){
            var c=Stopwatch.StartNew();
            try{using var f=ScreenFeed.Open(s.Bounds);Say($"DISPLAY {s.Bounds.Width} x {s.Bounds.Height}: live view opened in {c.Elapsed.TotalMilliseconds:0} ms");}
            catch(Exception e) when(e is not OutOfMemoryException){Say($"DISPLAY {s.Bounds.Width} x {s.Bounds.Height}: REFUSED {e.GetType().Name} {e.HResult:x8}");}
        }
        Rectangle home=default,at=default;
        form.Invoke(()=>{home=Screen.FromControl(form).Bounds;at=form.Bounds;});
        Rectangle[] Mine(List<Rectangle> places)=>places.Select(p=>{p.Offset(home.Location);return Rectangle.Intersect(p,at);}).Where(p=>!p.IsEmpty).ToArray();
        var places=new List<Rectangle>();
        void Paint(Action change)=>form.Invoke(()=>{change();form.Invalidate();form.Update();});

        // ---- 2. From a change on the screen until GODVIEW is told
        ScreenFeed? view=null;
        try{view=ScreenFeed.Open(home);}catch(Exception e) when(e is not OutOfMemoryException){Say("LIVE VIEW not measured, Windows refused it here.");}
        if(view!=null)using(var feed=view){
            var told=new List<double>();var age=new List<double>();int missed=0;
            for(int i=0;i<40;i++){
                token.ThrowIfCancellationRequested();
                for(var calm=Stopwatch.StartNew();calm.ElapsedMilliseconds<60;)feed.Wait(10,places,out _);
                long begun=Stopwatch.GetTimestamp();Paint(()=>form.Line="Change number "+i);
                bool seen=false;
                for(var w=Stopwatch.StartNew();!seen && w.ElapsedMilliseconds<500;)
                    if(feed.Wait(100,places,out long shown)==ScreenFeed.Now.Changed && Mine(places).Length>0){
                        seen=true;told.Add(Stopwatch.GetElapsedTime(begun).TotalMilliseconds);age.Add(Stopwatch.GetElapsedTime(shown).TotalMilliseconds);
                    }
                if(!seen)missed++;
            }
            Say("TOLD from painting to knowing that something changed: "+Stats(told)+$", missed {missed}");
            Say("TOLD from Windows showing it to knowing: "+Stats(age));

            // ---- 3. What watching costs
            foreach(bool moving in new[]{false,true}){
                var me=Process.GetCurrentProcess();int woke=0,news=0,elsewhere=0,mouse=0;bool go=true;
                var mover=moving?Task.Run(()=>{for(int b=0;go && !token.IsCancellationRequested;b+=4){Paint(()=>form.Box=b);Thread.Sleep(16);}}):Task.CompletedTask;
                // The painting is counted alone first, so that it can be taken off.
                double alone=0;
                if(moving){me.Refresh();var a=me.TotalProcessorTime;await Task.Delay(4000,token);me.Refresh();alone=(me.TotalProcessorTime-a).TotalMilliseconds/4000;}
                me.Refresh();var before=me.TotalProcessorTime;var still=new Stillness();still.Fresh(Environment.TickCount64);
                var clock=Stopwatch.StartNew();
                while(clock.ElapsedMilliseconds<6000){
                    token.ThrowIfCancellationRequested();
                    var seen=feed.Wait(still.Rest(Environment.TickCount64,500),places,out _);woke++;
                    var here=Mine(places).Select(p=>{p.Offset(-at.X,-at.Y);return p;}).ToArray();
                    if(here.Length>0)news++;else if(seen==ScreenFeed.Now.Changed)elsewhere++;else if(seen==ScreenFeed.Now.Pointer)mouse++;
                    var turn=still.Turn(seen!=ScreenFeed.Now.Still,here,at.Size,Environment.TickCount64,false);
                    if(turn.Pause>0)Thread.Sleep(turn.Pause);
                }
                me.Refresh();double used=(me.TotalProcessorTime-before).TotalMilliseconds/clock.Elapsed.TotalMilliseconds;
                go=false;await mover;
                Say($"COST watching {(moving?"a moving box":"a still window")}: {Math.Max(0,used-alone)*100:0.0}% of one processor, woke {woke/clock.Elapsed.TotalSeconds:0.0} times a second, {news} changes in the window, {elsewhere} elsewhere, {mouse} of the mouse");
            }
            Paint(()=>form.Box=-1);
        }

        // ---- 4. Taking the picture that is read, from this small window
        var take=new List<double>();
        for(int i=0;i<15;i++){
            token.ThrowIfCancellationRequested();var c=Stopwatch.StartNew();
            using var b=new Bitmap(at.Width,at.Height,PixelFormat.Format24bppRgb);
            using(var g=Graphics.FromImage(b)){var dc=g.GetHdc();try{PrintWindow(form.Handle0(),dc,2);}finally{g.ReleaseHdc(dc);}}
            using var again=Round(b);take.Add(c.Elapsed.TotalMilliseconds);
        }
        Say($"PICTURE of {at.Width} x {at.Height}: "+Stats(take));

        // ---- 5. Reading the words: asked now, and read ahead. Made-up pages, only in memory.
        foreach(var size in new[]{new Size(1280,800),new Size(2560,1440),new Size(1440,3440)}){
            using var drawn=Page(size,-1);var c=Stopwatch.StartNew();using var page=Round(drawn);
            Say($"PAGE {size.Width} x {size.Height}: packing and unpacking the picture {c.Elapsed.TotalMilliseconds:0} ms");
            var now=new List<double>();var ready=new List<double>();var first=new List<double>();string? plain=null;bool same=true;
            for(int i=0;i<4;i++){
                token.ThrowIfCancellationRequested();DetailReader.ForgetAhead();
                c.Restart();var a=await DetailReader.Read(page,"open target",token);if(i>0)now.Add(c.Elapsed.TotalMilliseconds);
                plain??=Text(a);same&=plain==Text(a);
                c.Restart();await DetailReader.Ahead(page,()=>true,token);if(i>0)first.Add(c.Elapsed.TotalMilliseconds);
                c.Restart();var b=await DetailReader.Read(page,"open target",token);ready.Add(c.Elapsed.TotalMilliseconds);
                same&=plain==Text(b);
            }
            Say("  asked now:    "+Stats(now));
            Say("  read ahead:   "+Stats(ready)+(same?", the same answer every time":", ANSWERS DIFFER"));
            Say("  reading ahead takes "+Stats(first));
            using var other=Page(size,3);using var next=Round(other);
            c.Restart();int parts=await DetailReader.Ahead(next,()=>true,token);
            Say($"  one line changed: {parts} parts read again, {c.Elapsed.TotalMilliseconds:0} ms");
            var single=new Rectangle(0,size.Height/2,Math.Min(900,size.Width),64);using var strip=next.Clone(single,PixelFormat.Format24bppRgb);
            var small=new List<double>();for(int i=0;i<6;i++){c.Restart();await DetailReader.Read(strip,"",token);if(i>0)small.Add(c.Elapsed.TotalMilliseconds);}
            Say("  only that line by itself: "+Stats(small));
        }
        DetailReader.ForgetAhead();
    }
    static string Text(DetailReader.Result r)=>r.Text+"|"+r.X+"|"+r.Y;
    static nint Handle0(this Form form)=>(nint)form.Invoke(()=>form.Handle);
    // The way the app hands a picture on.
    static Bitmap Round(Bitmap b){
        using var stream=new MemoryStream();b.Save(stream,ImageFormat.Jpeg);
        return new Bitmap(new MemoryStream(Convert.FromBase64String(Convert.ToBase64String(stream.GetBuffer(),0,(int)stream.Length))));
    }
    static readonly string[] words="Library Settings Report Weekly Budget Invoice Shared Folder Meeting Notes Draft Review Export Import Travel Photos Music Garden Kitchen Holiday Project Status Pending Closed".Split(' ');
    static Bitmap Page(Size size,int changed){
        var luck=new Random(size.Width*31+size.Height);var b=new Bitmap(size.Width,size.Height,PixelFormat.Format24bppRgb);
        using var g=Graphics.FromImage(b);g.Clear(Color.White);g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var font=new Font("Segoe UI",15,GraphicsUnit.Pixel);
        int line=0;
        for(int y=20;y<size.Height-30;y+=34,line++)for(int x=20;x<size.Width-230;x+=250){
            string text=string.Join(" ",Enumerable.Range(0,3).Select(_=>words[luck.Next(words.Length)]));
            if(line==9 && x==20)text="Open target";
            if(line==changed && x==20)text="Something new here";
            g.DrawString(text,font,Brushes.Black,x,y);
        }
        return b;
    }
}
