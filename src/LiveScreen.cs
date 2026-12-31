using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// GODVIEW's live view of the window in front. Windows tells which places changed, and when the window stands still
// again its words are read ahead. A request then finds them ready (DetailReader). It only looks: nothing here presses,
// types, saves or sends anything, and no caller gets a target from it. Off unless ORBIT_LIVE_SCREEN=1.
internal static class LiveScreen{
    internal static readonly bool On=Environment.GetEnvironmentVariable("ORBIT_LIVE_SCREEN")=="1";
    static int running;
    // Numbers only, for the measurement on a PC.
    internal static long Changes,Reads,Parts;
    internal static Action<double,int>? Finished{get;set;} // How long after the last change the words were ready, and how many parts were new.

    internal static void Start(Func<bool> wanted,CancellationToken token){
        new Thread(()=>{
            bool mine=false;
            try{
                // The one before may need a moment to end, when the microphone goes off and on again.
                while(!(mine=Interlocked.Exchange(ref running,1)==0))if(token.WaitHandle.WaitOne(100))return;
                Desktop.WatchFront(wanted,token);
            }
            catch(Exception e){Trace.WriteLine("Live screen ended: "+e.GetType().Name);}
            finally{if(mine){DetailReader.ForgetAhead();Volatile.Write(ref running,0);}}
        }){IsBackground=true,Name="Live screen",Priority=ThreadPriority.BelowNormal}.Start();
    }
}

public static partial class Desktop{
    static readonly BoundedReader secretFields=new();

    // Away, a full-screen program, a game or a presentation: hands off the display.
    static bool LeaveAlone()=>GraphicsGuard.Paused || OpeningStage.Hindered(false)!=null;

    internal static void WatchFront(Func<bool> wanted,CancellationToken token){
        const int Pause=500,Retry=5000;
        var still=new Stillness();var places=new List<Rectangle>();
        ScreenFeed? feed=null;Task? reading=null;Rectangle display=default;bool look=true,viewable=false;
        nint window=0;Rectangle area=default;
        long changes=0,retryAt=0,restUntil=0,asked=0;bool allowed=false;
        bool Stop(int ms)=>token.WaitHandle.WaitOne(ms);
        void Drop(){feed?.Dispose();feed=null;}
        try{
            while(!token.IsCancellationRequested){
                long now=Environment.TickCount64;
                JustHappened.Mine.Fade(now);
                if(now-asked>=Pause){asked=now;allowed=wanted() && !LeaveAlone();look=true;}
                if(!allowed){
                    Drop();DetailReader.ForgetAhead();JustHappened.Mine.Forget();window=0;Interlocked.Increment(ref changes);
                    if(Stop(Pause))return;
                    continue;
                }
                var front=GetForegroundWindow();
                // What costs more is asked twice a second, and at once for another window.
                if(look || front!=window)viewable=front!=0 && Viewable(front);
                var at=viewable && !IsIconic(front)?Bounds(front):default;
                if(at.IsEmpty){window=0;JustHappened.Mine.Left(now);Interlocked.Increment(ref changes);if(Stop(Pause))return;continue;}
                if(front!=window){
                    JustHappened.Mine.Left(now);
                    // A message box may be gone again before the rest is over.
                    if(JustHappened.Mine.On)Interlocked.Exchange(ref restUntil,0);
                }
                if(front!=window || at!=area){window=front;area=at;look=true;Interlocked.Increment(ref changes);still.Fresh(now);}
                if(look || feed==null)display=Monitors().OrderByDescending(m=>{var r=Rectangle.Intersect(m.Bounds,at);return (long)r.Width*r.Height;}).First().Bounds;
                look=false;
                if(feed!=null && feed.Display!=display)Drop();
                if(feed==null){
                    if(now<retryAt){if(Stop(Pause))return;continue;}
                    // Refused while Windows asks for permission, at the lock screen or by a driver. Tried again later.
                    try{feed=ScreenFeed.Open(display);still.Fresh(now);}
                    catch(Exception e) when(e is SharpGen.Runtime.SharpGenException or COMException or InvalidOperationException){retryAt=now+Retry;continue;}
                }
                bool busy=reading is {IsCompleted:false} || now<restUntil;
                var seen=feed.Wait(busy?100:still.Rest(now,Pause),places,out _);
                now=Environment.TickCount64;
                if(seen==ScreenFeed.Now.Lost){Drop();retryAt=now+Pause;Interlocked.Increment(ref changes);continue;}
                var here=places.Select(p=>{p.Offset(display.Location);return Rectangle.Intersect(p,at);}).Where(p=>!p.IsEmpty).Select(p=>{p.Offset(-at.X,-at.Y);return p;}).ToList();
                var turn=still.Turn(seen!=ScreenFeed.Now.Still,here,at.Size,now,busy);
                // A blinking cursor or a video beside it doesn't end a reading.
                if(turn.News){LiveScreen.Changes++;Interlocked.Increment(ref changes);}
                if(!turn.Read){if(turn.Pause>0 && Stop(turn.Pause))return;continue;}
                long version=Interlocked.Read(ref changes);
                bool Same()=>Interlocked.Read(ref changes)==version && !token.IsCancellationRequested && wanted(); // "Look away" counts at once.
                var started=Stopwatch.StartNew();
                reading=Task.Run(()=>ReadFront(front,Same,token),CancellationToken.None);
                // Rests three times as long as the reading took, so it never fills more than a quarter of one processor.
                // With the last 30 seconds on, another window that came meanwhile, such as a message box, doesn't wait for it.
                _=reading.ContinueWith(_=>{if(!JustHappened.Mine.On || GetForegroundWindow()==front)Interlocked.Exchange(ref restUntil,Environment.TickCount64+Math.Min(3000,3*started.ElapsedMilliseconds));},TaskScheduler.Default);
            }
        }finally{Drop();JustHappened.Mine.Forget();}
    }

    static async Task ReadFront(nint h,Func<bool> same,CancellationToken token){
        try{
            var clock=Stopwatch.StartNew();
            if(await MayBePrivate(h,token).ConfigureAwait(false) || await ShowsSecret(h,token).ConfigureAwait(false) || !same())return;
            // The same picture that a request takes, down to the last pixel. Another one would not be found again.
            var view=CaptureMoment(h,true);
            // Another page can have come between the look and the picture. Then this picture is thrown away unread.
            if(!same() || await MayBePrivate(h,token).ConfigureAwait(false) || await ShowsSecret(h,token).ConfigureAwait(false) || !same())return;
            using var bytes=new System.IO.MemoryStream(Convert.FromBase64String(view.Image));
            using var picture=new Bitmap(bytes);
            int parts=await DetailReader.Ahead(picture,same,token).ConfigureAwait(false);
            LiveScreen.Reads++;LiveScreen.Parts+=parts;
            LiveScreen.Finished?.Invoke(clock.Elapsed.TotalMilliseconds,parts);
            if(JustHappened.Mine.On && same())await NoteFront(h,same,token).ConfigureAwait(false);
        }catch(Exception e) when(e is not OutOfMemoryException){
            if(!token.IsCancellationRequested)Trace.WriteLine("Live screen read: "+e.GetType().Name);
        }
    }
    // A window with a password box, also one that shows its password, is not read ahead. Neither is one that gives no answer, or whose
    // page has no controls yet.
    static async Task<bool> ShowsSecret(nint h,CancellationToken token)=>
        await secretFields.TryRead(stop=>ShowsPassword(h,stop)?"yes":"no",TimeSpan.FromMilliseconds(900),token).ConfigureAwait(false)!="no";
}
