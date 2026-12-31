using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using AllDay;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Compiled only into the temporary copy made by AllDay.ps1 -Idle. What the app costs while nobody uses it: in each state the
// exact processor time, how often a thread woke up, how often the window was drawn again, and which clocks did it.
public partial class Popup{
    // Percent of one processor, wake-ups a second and redraws a second that a state may cost at most.
    // The processor draws the orb on GitHub's computers, so the eye's blinking has no limit for that.
    readonly record struct IdleLimit(double Cpu,double Wakes,double Redraws);
    readonly List<string> idleBad=[];
    long idleRedraws;bool idleTaken;
    double idleCycles; // In a millisecond.

    async Task<int> IdleRun(){
        double seconds=Day.Minutes>=1?15:3;
        FollowWindowsMotion.IsChecked=false;Motion.IsChecked=false;SetLook(); // A server has its animations switched off.
        Speak.IsChecked=false;Follow.IsChecked=false;ListeningCue.Enabled=false;
        voice.ResolveDevice=null;brain.SetProfile("Manual","4B");Brain.ReturnAfterMs=0;
        await DayUntil(()=>Apps.CatalogReady,60000);
        await DayTyped("",DayQuestion(),DayAnswered);floating?.Drop();
        var context=typeof(System.Windows.Media.Visual).Assembly.GetType("System.Windows.Media.MediaContext");
        var media=context?.GetMethod("From",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)?.Invoke(null,[Dispatcher]);
        var batch=context?.GetEvent("CommittingBatch",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
        batch?.GetAddMethod(true)?.Invoke(media,[new EventHandler((_,_)=>idleRedraws++)]);
        DayLine("START idle, redraws "+(batch==null?"can't be counted":"are counted")+$", {Environment.ProcessorCount} processors, {Forms.Screen.AllScreens.Length} display(s) {Forms.Screen.PrimaryScreen!.Bounds.Width} x {Forms.Screen.PrimaryScreen.Bounds.Height}");
        await Task.Run(()=>{var w=Stopwatch.StartNew();ulong a=Cycles(GetCurrentThread());while(w.ElapsedMilliseconds<200){}idleCycles=(Cycles(GetCurrentThread())-a)/w.Elapsed.TotalMilliseconds;});

        DayLine("  the orb: "+IdleOrb(SmallOrb));
        void Orbs(int which){design=which;SetLook();}
        void Open(){ShowBar();Reveal(false);}
        var seen=new IdleLimit(1.2,45,1);var unseen=new IdleLimit(.6,50,.5);const double any=double.PositiveInfinity;
        Orbs(OrbLooks.Eye);Open();await IdleState("window open, The eye",seconds,new(any,any,12));
        Orbs(0);await IdleState("window open, Original",seconds,seen);
        ShowPanel();await IdleState("settings open",seconds,null);
        panel?.Leave(true);CloseOptions();
        ShowBar();SetMini(true);await IdleState("small bar, Original",seconds,seen);
        Orbs(OrbLooks.Eye);await IdleState("small bar, The eye",seconds,new(any,any,12));
        Orb.Saving=SmallOrb.Saving=true;await IdleState("small bar, The eye, on battery",seconds,new(any,any,12));Orb.Saving=SmallOrb.Saving=false;
        Dismiss(this,new());await IdleState("hidden",seconds,unseen);
        hidden=DateTime.UtcNow.AddSeconds(-80);await DayUntil(()=>!clock.IsEnabled,4000);await IdleState("hidden for more than 75 seconds",seconds,unseen);
        // The orb moves again. How long until its next picture is there?
        SmallOrb.Showcase=true;
        await IdleBack("hidden",()=>{Dismiss(this,new());return Task.CompletedTask;},()=>{ShowBar();return Task.CompletedTask;});
        SmallOrb.Showcase=false;
        if(!Day.Hidden){
            Process? film=null;
            async Task Begin(){film=Day.OpenFilm();await DayUntil(()=>films.Now.Length>0,8000);await Task.Delay(1500);}
            Task End(){film!.Kill();film.WaitForExit();film.Dispose();film=null;return Task.CompletedTask;}
            await Begin();DayLine($"  full screen seen: {films.Now.Length>0}, bar put away: {putAway.Count>0}");
            await IdleState("small bar behind a full-screen program",seconds,unseen);await End();await Task.Delay(1500);
            SmallOrb.Showcase=true;await IdleBack("behind a full-screen program",Begin,End);SmallOrb.Showcase=false;
            Open();await Task.Delay(1500);await Begin();await IdleState("window open behind a full-screen program",seconds,unseen);await End();
            ShowBar();SetMini(true);await Task.Delay(1500);
            foreach(var (w,h) in new[]{(1920,1080),(1280,720),(1024,768)}){
                bool changed=Resolution(w,h);await Task.Delay(2500);
                if(!changed){DayLine($"  this computer has no {w} x {h}");continue;}
                var at=Forms.Screen.PrimaryScreen!.WorkingArea;GetWindowRect(new System.Windows.Interop.WindowInteropHelper(this).Handle,out var box);
                bool inside=box.L>=at.Left && box.T>=at.Top && box.R<=at.Right && box.B<=at.Bottom,middle=Math.Abs(box.L+box.R-at.Left-at.Right)<=3;
                DayLine($"  {w} x {h}: bar inside {inside}, in the middle {middle}");if(!inside || !middle)idleBad.Add($"the bar after {w} x {h}");
            }
            await IdleState("small bar, after other display sizes",seconds,new(any,any,12));
            SmallOrb.Showcase=true;
            await IdleBack("a locked screen",()=>{LightMessage(0,0x2B1,7,0,ref idleTaken);return Task.CompletedTask;},()=>{LightMessage(0,0x2B1,8,0,ref idleTaken);return Task.CompletedTask;});
            SmallOrb.Showcase=false;
            // Last, because nothing here unlocks the computer.
            SmallOrb.Showcase=true;bool asked=LockWorkStation();await Task.Delay(4000);
            int state=0;SHQueryUserNotificationState(out state);DayLine($"  locking asked {asked}, Windows says {state} (1 is locked or away), told {lockedNow}, screen off {screenOff}, pointer readable {DockArea.GetCursorPos(out _)}, dock clock {dockPoll.IsEnabled} {dockPoll.Interval.TotalMilliseconds}");
            await IdleState("locked, the orb would be moving",seconds,lockedNow?unseen:null);
        }
        foreach(string bad in idleBad)DayLine("OVER "+bad);
        DayLine(idleBad.Count==0?"VERDICT passed":"VERDICT "+idleBad.Count+" over the limit");
        return idleBad.Count==0?0:1;
    }
    async Task IdleBack(string from,Func<Task> leave,Func<Task> come){
        await DayUntil(()=>!SmallOrb.Resting,3000);
        await leave();await Task.Delay(1500);
        long frames=SmallOrb.Frames;bool still=true;await Task.Delay(1000);still=SmallOrb.Frames==frames;
        var w=Stopwatch.StartNew();await come();
        bool back=await DayUntil(()=>SmallOrb.Frames>frames,5000);
        if(!back)DayLine("  the orb: "+IdleOrb(SmallOrb));
        DayLine($"BACK from {from}: {(back?w.ElapsedMilliseconds+" ms":"never")} until the next picture, stood still before: {still}");
        if(!back || !still || w.ElapsedMilliseconds>350)idleBad.Add("back from "+from);
    }
    async Task IdleState(string name,double seconds,IdleLimit? most){
        await Task.Run(Meter.Settle);await Task.Delay(seconds<5?1500:6000);
        long orb=Orb.Frames+SmallOrb.Frames,redraws=idleRedraws;var threads=Wakes();ulong cycles=ProcessCycles();var w=Stopwatch.StartNew();
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        double took=w.Elapsed.TotalSeconds,cpu=(ProcessCycles()-cycles)/idleCycles/took/10;var after=Wakes();
        double wakes=after.Sum(t=>(double)(t.Value-threads.GetValueOrDefault(t.Key)))/took,drawn=(idleRedraws-redraws)/took,pictures=(Orb.Frames+SmallOrb.Frames-orb)/took;
        using var me=Process.GetCurrentProcess();
        DayLine($"IDLE {name,-42} processor {(idleCycles>0?cpu.ToString("0.000"):"?"),6} % of one | {wakes,6:0.0} wake-ups/s | {drawn,5:0.0} redraws/s | {pictures,5:0.0} orb pictures/s | {me.WorkingSet64>>20} MB, private {me.PrivateMemorySize64>>20} MB");
        DayLine("     threads: "+string.Join(", ",after.Select(t=>(Id:t.Key,N:(t.Value-threads.GetValueOrDefault(t.Key))/took)).Where(t=>t.N>=.5).OrderByDescending(t=>t.N).Take(10).Select(t=>$"{IdleThread((uint)t.Id)} {t.N:0.#}/s")));
        DayLine("     timers: "+IdleTimers());
        // Who it was. This costs something itself, so it has a time of its own.
        var who=new Dictionary<string,int>();
        void Started(object? s,DispatcherHookEventArgs e){string n=IdleName(e.Operation);who[n]=who.GetValueOrDefault(n)+1;}
        Dispatcher.Hooks.OperationStarted+=Started;await Task.Delay(TimeSpan.FromSeconds(seconds/3));Dispatcher.Hooks.OperationStarted-=Started;
        DayLine("     "+string.Join(", ",who.OrderByDescending(x=>x.Value).Take(9).Select(x=>$"{x.Key} {x.Value/(seconds/3):0.#}/s")));
        if(most is not {} m)return;
        if(cpu>m.Cpu)idleBad.Add($"{name}: processor {cpu:0.00} %, at most {m.Cpu}");
        if(wakes>m.Wakes)idleBad.Add($"{name}: {wakes:0} wake-ups a second, at most {m.Wakes}");
        if(drawn>m.Redraws)idleBad.Add($"{name}: {drawn:0.0} redraws a second, at most {m.Redraws}");
    }
    static string IdleName(DispatcherOperation operation){
        const BindingFlags any=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        var work=operation.GetType().GetField("_method",any)?.GetValue(operation) as Delegate??typeof(DispatcherOperation).GetField("_method",any)?.GetValue(operation) as Delegate;
        // A timer that is due puts itself in line under a name of its own first.
        if(work?.Method.DeclaringType?.DeclaringType==typeof(DispatcherTimer) || work?.Method.Name.Contains("Restart")==true)return "(a timer gets in line)";
        if(work?.Target is DispatcherTimer timer && typeof(DispatcherTimer).GetField("Tick",any)?.GetValue(timer) is Delegate tick)work=tick;
        return work==null?"?":work.Method.DeclaringType?.Name.Replace("<>c__DisplayClass","")+"."+work.Method.Name;
    }
    // Every timer that .NET waits for: how often, and whose it is.
    static string IdleTimers(){
        const BindingFlags any=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        object? Of(object? from,string name)=>from?.GetType().GetField(name,any)?.GetValue(from);
        var list=new List<string>();
        try{
            var type=typeof(Timer).Assembly.GetType("System.Threading.TimerQueue");
            foreach(var queue in (Array)(type?.GetProperty("Instances",any)?.GetValue(null)??Array.Empty<object>()))lock(queue)
                foreach(string which in new[]{"_shortTimers","_longTimers"})
                    for(var t=Of(queue,which);t!=null;t=Of(t,"_next")){
                        uint period=(uint)(Of(t,"_period")??0u),due=(uint)(Of(t,"_dueTime")??0u);
                        var call=Of(t,"_timerCallback") as Delegate;object? state=Of(t,"_state");
                        // A waiting Task.Delay: name what goes on after it.
                        if(state is Task wait)for(int i=0;i<6 && Of(wait,"m_continuationObject") is {} next;i++){
                            call=(Of(next,"m_action") ?? next) as Delegate??call;
                            if(call?.Target is Task further)wait=further;else break;
                        }
                        list.Add((period is 0 or uint.MaxValue?"once "+due:"every "+period)+" ms "+call?.Method.DeclaringType?.FullName+"."+call?.Method.Name+(call?.Target is {} owner?" ("+owner.GetType().ToString().Split('[').Last()+")":""));
                    }
        }catch(Exception e){return e.GetType().Name+" "+e.Message;}
        return string.Join("; ",list);
    }
    static string IdleOrb(OrbitField orb){
        const BindingFlags any=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        object? Of(object? from,string name)=>from?.GetType().GetField(name,any)?.GetValue(from);
        var gate=Of(orb,"gate");
        return $"{orb.Frames} pictures, visible {orb.IsVisible}, resting {orb.Resting}, "+string.Join(", ",new[]{"failed","paused","away","shown"}.Select(n=>n+" "+Of(gate,n)))+$", sight {Of(orb,"sight")}, renderer {Of(orb,"renderer")!=null}, graphics pause {GraphicsGuard.Paused}, still {orb.Still}, tier {System.Windows.Media.RenderCapability.Tier>>16}";
    }
    // Its name, or else the file in which it began.
    static unsafe string IdleThread(uint id){
        nint t=OpenThread(0x40,false,id);if(t==0)t=OpenThread(0x800,false,id);if(t==0)return "thread "+id;
        try{
            if(GetThreadDescription(t,out nint name)>=0 && Marshal.PtrToStringUni(name) is {Length:>0} said)return said;
            nint start=0;var file=new char[260];
            if(NtQueryInformationThread(t,9,&start,sizeof(nint),0)!=0 || !GetModuleHandleExW(6,start,out nint module))return "thread "+id;
            int n=GetModuleFileNameW(module,file,file.Length);return Path.GetFileName(new string(file,0,n));
        }finally{CloseHandle(t);}
    }
    [DllImport("kernel32.dll")] static extern nint OpenThread(uint access,bool inherit,uint id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll")] static extern int GetThreadDescription(nint thread,out nint name);
    [DllImport("kernel32.dll")] static extern bool GetModuleHandleExW(uint flags,nint address,out nint module);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetModuleFileNameW(nint module,[Out] char[] file,int size);
    [DllImport("ntdll.dll")] static extern unsafe int NtQueryInformationThread(nint thread,int what,void* data,int size,nint needed);
    static ulong Cycles(nint thread)=>QueryThreadCycleTime(thread,out ulong n)?n:0;
    static ulong ProcessCycles()=>QueryProcessCycleTime(-1,out ulong n)?n:0;
    // How often each thread of this program was given a processor.
    static unsafe Dictionary<long,uint> Wakes(){
        var found=new Dictionary<long,uint>();var data=new byte[4<<20];
        fixed(byte* p=data){
            if(NtQuerySystemInformation(5,p,data.Length,out _)!=0)return found;
            for(byte* at=p;;at+=*(uint*)at){
                if(*(long*)(at+80)==Environment.ProcessId)
                    for(int i=0;i<*(int*)(at+4);i++){byte* t=at+256+i*80;found[*(long*)(t+48)]=*(uint*)(t+64);}
                if(*(uint*)at==0)return found;
            }
        }
    }
    static unsafe bool Resolution(int w,int h){
        // DEVMODEW: its size at 68, what is set at 72, width and height at 172 and 176.
        byte* mode=stackalloc byte[220];new Span<byte>(mode,220).Clear();*(short*)(mode+68)=220;
        *(uint*)(mode+72)=0x180000;*(int*)(mode+172)=w;*(int*)(mode+176)=h;
        return ChangeDisplaySettingsW(mode,0)==0;
    }
    [StructLayout(LayoutKind.Sequential)] struct IdleBox{public int L,T,R,B;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out IdleBox box);
    [DllImport("user32.dll")] static extern unsafe int ChangeDisplaySettingsW(byte* mode,uint flags);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("kernel32.dll")] static extern nint GetCurrentThread();
    [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(nint thread,out ulong cycles);
    [DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(nint process,out ulong cycles);
    [DllImport("ntdll.dll")] static extern unsafe int NtQuerySystemInformation(int what,byte* data,int size,out int needed);
}
