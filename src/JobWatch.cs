using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;

namespace DrewOrbit;

// Exists only between "watch me" and "done". Mouse buttons come from Windows as messages, so a
// press is never missed or delayed. No keyboard messages are asked for. The few keys in JobKeys
// are sampled, and not while something private is in front.
internal sealed class JobWatch:IDisposable{
    [StructLayout(LayoutKind.Sequential)] struct RawDevice{public ushort Page,Usage;public uint Flags;public IntPtr Target;}
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterRawInputDevices(RawDevice[] devices,uint count,uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr input,uint command,byte[] data,ref uint size,uint header);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    const int RawInput=0x00FF,PollMs=180,PageMs=700;

    readonly record struct Event(string Kind,Point At,long Time,int Turn);
    readonly ConcurrentQueue<Event> events=new();
    readonly AutoResetEvent bell=new(false);
    readonly CancellationTokenSource stop=new();
    readonly object gate=new();
    readonly JobRecorder recorder=new();
    readonly JobFiles files=new(new WindowsFiles(),DateTime.UtcNow);
    readonly IExplorer shell=new ExplorerShell();
    long filed;
    readonly HwndSource source;
    readonly Action changed;
    readonly bool swapped=GetSystemMetrics(23)!=0;
    volatile bool looking=true;
    // Counts each "look away" and back. What was seen or clicked in an earlier turn is dropped.
    volatile int turn;
    bool disposed;

    internal static JobWatch Make(Action changed)=>new(changed);
    JobWatch(Action changed){
        this.changed=changed;
        source=new(new HwndSourceParameters("Godview show once"){ParentWindow=new IntPtr(-3),WindowStyle=0,Width=0,Height=0}); // Message only.
        source.AddHook(Hook);
        // Generic desktop page, mouse. Also while another app is in front.
        if(!RegisterRawInputDevices([new(){Page=1,Usage=2,Flags=0x100,Target=source.Handle}],1,(uint)Marshal.SizeOf<RawDevice>())){
            source.Dispose();throw new InvalidOperationException("Windows didn’t let me watch the mouse, so I can’t learn a job now.");
        }
        new Thread(Read){IsBackground=true,Name="Show once"}.Start();
        new Thread(Keys){IsBackground=true,Name="Show once keys"}.Start();
    }

    T Ask<T>(Func<JobRecorder,T> ask){lock(gate)return ask(recorder);}
    internal int Count=>Ask(r=>r.Count);
    internal string State=>Ask(r=>r.State);
    internal bool Looking=>Ask(r=>r.Watching);
    internal bool Full=>Ask(r=>r.Full);
    internal void Away(bool on){lock(gate){turn++;files.Forget();Tell(r=>r.Away(on));}changed();}
    void Tell(int since,Action<JobRecorder> tell){lock(gate)if(since==turn)Tell(tell);}
    void Tell(Action<JobRecorder> tell){lock(gate){if(!stop.IsCancellationRequested){tell(recorder);looking=recorder.Watching;}}}

    IntPtr Hook(IntPtr h,int message,IntPtr w,IntPtr l,ref bool handled){
        if(message!=RawInput || stop.IsCancellationRequested)return IntPtr.Zero;
        var data=new byte[64];uint size=(uint)data.Length;
        // 24 bytes of header, then the mouse: its button flags are 4 bytes further on.
        if(GetRawInputData(l,0x10000003,data,ref size,24)==uint.MaxValue || size<32 || BitConverter.ToInt32(data,0)!=0)return IntPtr.Zero;
        int buttons=BitConverter.ToUInt16(data,28);
        if((buttons&0x0F)==0 || !GetCursorPos(out var p))return IntPtr.Zero;
        void Add(int flag,string kind){if((buttons&flag)!=0)events.Enqueue(new(kind,p,Environment.TickCount64,turn));}
        Add(1,swapped?"right down":"down");Add(2,swapped?"right up":"up");Add(4,swapped?"down":"right down");Add(8,swapped?"up":"right up");
        bell.Set();
        return IntPtr.Zero;
    }
    void Keys(){
        string? prior=JobKeys.Down(k=>GetAsyncKeyState(k)<0);
        while(!stop.Token.WaitHandle.WaitOne(15)){
            if(!looking){prior="";continue;}
            GetWindowThreadProcessId(GetForegroundWindow(),out uint pid);
            if(pid==(uint)Environment.ProcessId){prior="";continue;} // Answers typed to Godview.
            string? now=JobKeys.Down(k=>GetAsyncKeyState(k)<0);
            if(now!=null && now!=prior && prior!=""){events.Enqueue(new("key "+now,default,Environment.TickCount64,turn));bell.Set();}
            prior=now;
        }
    }

    // --- The reading thread. Another app can be slow to answer, and nothing else waits for it.
    readonly Dictionary<(IntPtr,uint),bool> privates=new();
    readonly Dictionary<(IntPtr,uint),long> unsure=new();
    (IntPtr Window,string Address,long Time) page;
    long pageEvery=PageMs;
    (IntPtr Window,Point At,SeenPress? Seen,Func<bool?>? On)? hover;
    (IntPtr Window,SeenPress? Seen,long Time) focus;
    Point resting;

    void Read(){
        (Event Down,IntPtr Window,(string,string) App,SeenPress? Seen,Func<bool?>? On)? down=null;
        (Point At,long Time) last=(default,long.MinValue/2);
        (IntPtr Window,SeenPress Row)? once=null; // The row that was pressed last.
        long polled=0;
        while(!stop.IsCancellationRequested){
            bell.WaitOne(60);
            while(events.TryDequeue(out var e) && !stop.IsCancellationRequested){
                try{
                    if(e.Turn!=turn){down=null;continue;}
                    if(e.Kind.StartsWith("key ",StringComparison.Ordinal)){Key(e);continue;}
                    if(e.Kind.EndsWith("down",StringComparison.Ordinal)){
                        down=null;
                        var (h,own,desk)=Desktop.JobWindowAt(e.At);
                        if(own)continue;
                        if(desk && e.Kind=="down"){
                            if(e.Time-last.Time<=GetDoubleClickTime() && Near(e.At,last.At) && Desktop.JobIcon(e.At) is {Length:>0} icon && !JobRules.PrivateName(icon))
                                Tell(e.Turn,r=>r.Ask("open “"+icon+"” from the desktop"));
                            last=(e.At,e.Time);continue;
                        }
                        if(h==0 || Enter(h) is not {} app)continue;
                        SeenPress? seen=null;Func<bool?>? on=null;
                        try{(seen,on)=Desktop.JobPress(h,e.At,app);}catch(Exception ex) when(Desktop.JobGone(ex)){}
                        // A press can close a menu before it is read. What was under the resting pointer just before is better then.
                        if((seen==null || Environment.TickCount64-e.Time>150) && hover is {} h0 && h0.Window==h && Near(h0.At,e.At) && h0.Seen!=null)(seen,on)=(h0.Seen,h0.On);
                        // The first press of a double click can already have opened it, or be read late. Both are on the same row.
                        if(e.Kind=="down" && once is {} row1 && row1.Window==h && e.Time-last.Time<=GetDoubleClickTime() && Near(e.At,last.At))(seen,on)=(row1.Row,null);
                        down=(e,h,app,seen,on);
                        // A file that is dragged away has to be known before it leaves.
                        if(app.App=="explorer" && seen is {Role:"ListItem" or "DataItem"})filed=0;
                        continue;
                    }
                    if(down is not {} d || d.Down.Turn!=turn || (d.Down.Kind=="down")!=(e.Kind=="up"))continue;
                    down=null;hover=null;
                    var kind=!Near(d.Down.At,e.At,12)?PressKind.Drag:d.Down.Kind!="down"?PressKind.Right:
                        d.Down.Time-last.Time<=GetDoubleClickTime() && Near(d.Down.At,last.At)?PressKind.Double:PressKind.Left;
                    last=kind==PressKind.Left?(d.Down.At,d.Down.Time):(default,long.MinValue/2);
                    var press=d.Seen;
                    once=kind==PressKind.Left && press is {Role:"ListItem" or "DataItem" or "TreeItem"}?(d.Window,press):null;
                    if(press is {Role:"MenuItem"} && d.On!=null)press=press with{On=d.On()};
                    else if(press is {Role:"CheckBox" or "Button"} && d.On!=null){stop.Token.WaitHandle.WaitOne(200);press=press with{On=d.On()};}
                    Tell(e.Turn,r=>r.Press(press,kind,d.Down.Time));changed();
                    if(d.App.Item1=="explorer"){
                        filed=0;
                        if(kind==PressKind.Double && press is {Role:"ListItem" or "DataItem"} row){Files(d.Window);filed=0;Tell(e.Turn,r=>{if(files.Opened(row.Name) is {} open)r.File(open,Environment.TickCount64);});}
                    }
                    page=default; // It may have led to another page.
                }catch(Exception ex) when(Desktop.JobGone(ex)){}
                catch(OperationCanceledException){return;}
            }
            if(Environment.TickCount64-polled<PollMs)continue;
            polled=Environment.TickCount64;
            try{Poll();}
            catch(Exception ex) when(Desktop.JobGone(ex)){}
            catch(OperationCanceledException){return;}
        }
    }
    static bool Near(Point a,Point b,int most=4)=>Math.Abs((long)a.X-b.X)<=most && Math.Abs((long)a.Y-b.Y)<=most;

    // Decides about a window before anything in it is read. Null: nothing in it may be read.
    (string App,string Name)? Enter(IntPtr h){
        if(Desktop.JobAppOf(h) is not {} app)return null;
        var place=JobPlace.Open;
        if(!Desktop.JobAllowed(h))place=JobPlace.Protected;
        else if(Private(h))place=JobPlace.Private;
        else if(Desktop.Browser(h)){
            if(page.Window!=h || Environment.TickCount64-page.Time>pageEvery){
                long from=Environment.TickCount64;
                string raw=Desktop.JobAddress(h);
                page=(h,raw,Environment.TickCount64);
                pageEvery=Math.Clamp((page.Time-from)*6,PageMs,5000); // A heavy page is asked less often.
            }
            if(JobRules.PrivatePage(page.Address))place=JobPlace.Private;
        }
        // A window that is just closing can't be asked any more. It is gone, not private.
        if(place!=JobPlace.Open && !IsWindowVisible(h))return null;
        bool was=looking;
        Tell(r=>{
            r.Front(app.App,app.Name,place);
            if(place==JobPlace.Open && page.Window==h)r.Page(app.App,JobRules.Address(page.Address),Environment.TickCount64,JobRules.Mark(page.Address));
        });
        if(was!=looking)changed();
        return looking?app:null;
    }
    // What happened to the files that were selected in File Explorer.
    void Files(IntPtr h){
        bool folder=Desktop.FolderWindow(h);
        if(Environment.TickCount64-filed<350 || !folder && !files.Any)return;
        filed=Environment.TickCount64;int since=turn;
        string[] chosen=[];
        if(folder)try{chosen=DirectTurns.Sta(()=>shell.Views().FirstOrDefault(v=>v.Window==h)?.Selected??[]).WaitAsync(TimeSpan.FromSeconds(3),stop.Token).GetAwaiter().GetResult();}
            catch(Exception ex) when(Desktop.JobGone(ex) || ex is InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or UnauthorizedAccessException){}
        lock(gate)if(since==turn && looking && !stop.IsCancellationRequested)foreach(var did in files.See(chosen))recorder.File(did,Environment.TickCount64);
    }
    bool Private(IntPtr h){
        GetWindowThreadProcessId(h,out uint pid);
        var key=(h,pid);
        // A window never changes between normal and private. No clear answer is asked again.
        if(privates.TryGetValue(key,out bool known))return known;
        if(unsure.TryGetValue(key,out long at) && Environment.TickCount64-at<3000)return true;
        if(Desktop.JobPrivateWindow(h,stop.Token) is not {} found){privates[key]=false;return false;}
        if(!found)privates[key]=false;else unsure[key]=Environment.TickCount64;
        return found;
    }
    void Poll(){
        var h=GetForegroundWindow();
        GetWindowThreadProcessId(h,out uint pid);
        if(pid==(uint)Environment.ProcessId)return;
        if(Enter(h) is not {} app){hover=null;focus=default;Tell(r=>r.Field(null));return;}
        int count=Count,since=turn;
        Files(h);
        var (field,where)=Desktop.JobFocus(h,app);
        long seenAt=Environment.TickCount64;
        focus=(h,where,Environment.TickCount64);
        Tell(since,r=>r.Field(field,seenAt));
        if(Count!=count)changed();
        if(!GetCursorPos(out var p))return;
        // Only a pointer that has come to rest, and once for each place.
        if(p!=resting){resting=p;hover=null;return;}
        if(hover!=null)return;
        var (under,own,_)=Desktop.JobWindowAt(p);
        if(own || under!=h)return;
        var (seen,on)=Desktop.JobPress(h,p,app);
        hover=(h,p,seen,on);
    }
    void Key(Event e){
        var h=GetForegroundWindow();
        if(Enter(h) is not {} app)return;
        var where=focus.Window==h && e.Time-focus.Time<500?focus.Seen:Desktop.JobFocus(h,app).Focus;
        Tell(e.Turn,r=>r.Key(e.Kind[4..],where,e.Time));changed();
    }

    // Stops at once. A read that is still waiting for another app can't add anything any more.
    internal JobRecorder.Draft Finish(){
        lock(gate){
            if(looking)foreach(var did in files.Check())recorder.File(did);
            var draft=recorder.Finish();
            Dispose();
            return draft;
        }
    }
    public void Dispose(){
        lock(gate){
            if(disposed)return;
            disposed=true;looking=false;stop.Cancel();
        }
        bell.Set();
        RegisterRawInputDevices([new(){Page=1,Usage=2,Flags=1,Target=IntPtr.Zero}],1,(uint)Marshal.SizeOf<RawDevice>());
        source.RemoveHook(Hook);source.Dispose();
        while(events.TryDequeue(out _)){}
    }
}
