using System.Diagnostics;
namespace DrewOrbit;

// Only production activation logic and synthetic window state. No Windows APIs.
public static partial class Desktop{
    const int Target=101,Original=102,Other=103;
    const uint Pid=81,OwnThread=11;
    static int passed;
    static void Assert(bool ok,string test){
        if(!ok)throw new Exception(test);
        passed++;
    }
    sealed class Fake{
        internal nint Front=Original;
        internal bool Minimized,Hung,Throws,AttachedOnly,PulseWorks,Refuse,FalsePositive,DenyAttach;
        internal uint Process=Pid;
        internal int Activations,Pulses,Restores,Attachments,Detachments,Dispatches,Guards;
        internal Action? OnSet,OnAttach;
        internal bool DetachFails;
        internal readonly HashSet<(uint,uint)> Links=[];
    }
    static Fake f=new();
    static void Reset()=>f=new();
    static nint GetForegroundWindow()=>f.Front;
    static bool IsIconic(nint h)=>h==Target && f.Minimized;
    static bool ShowWindow(nint h,int how){
        if(h!=Target || how!=9)throw new Exception("Unexpected restore");
        f.Restores++;f.Minimized=false;return true;
    }
    static bool SetForegroundWindow(nint h){
        if(h!=Target)throw new Exception("Wrong window");
        f.Activations++;
        f.OnSet?.Invoke();
        if(f.Throws && f.Links.Count>0)throw new InvalidOperationException("fixture failure");
        if(f.FalsePositive)return true;
        if(f.Refuse || f.AttachedOnly && f.Links.Count==0 || f.PulseWorks && f.Pulses==0)return false;
        f.Front=h;
        return true;
    }
    static bool TryFocusPulse(nint h,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(h!=Original)throw new Exception("Wrong pulse source");
        f.Pulses++;

        return f.PulseWorks;
    }
    static uint Check(nint h)=>h==Target?f.Process:throw new Exception("Wrong identity");
    static uint GetWindowThreadProcessId(nint h,out uint pid){
        pid=h==Target?f.Process:82;
        return h==Target?12u:13u;
    }
    static uint FocusThreadId()=>OwnThread;
    static bool SafeFocusSource(nint h)=>!f.Hung && h!=0;
    static bool AttachThreadInput(uint a,uint b,bool join){
        if(join){
            f.Attachments++;
            if(f.DenyAttach)return false;
            if(a!=OwnThread || b!=13 || !f.Links.Add((a,b)))throw new Exception("Unexpected attachment");
            f.OnAttach?.Invoke();
        }else{
            f.Detachments++;
            if(!f.Links.Remove((a,b)))throw new Exception("Detached absent link");
            if(f.DetachFails)return false;
        }
        return true;
    }
    static bool BringWindowToTop(nint h){
        if(f.Throws)throw new InvalidOperationException("fixture failure");
        return h==Target;
    }
    static bool Run(CancellationToken token=default){
        if(!ActivateForeground(Target,Pid,()=>{if(f.Links.Count!=0)throw new Exception("Guard called while attached");f.Guards++;},token))return false;
        if(f.Front!=Target || f.Minimized)throw new Exception("Dispatch without visible foreground");
        f.Dispatches++;
        return true;
    }
    static void Main(){
        Reset();Assert(Run() && f.Dispatches==1 && f.Pulses==0 && f.Attachments==0,"initial success");
        Reset();f.Minimized=true;Assert(Run() && f.Restores==1,"restore before dispatch");
        Reset();f.PulseWorks=true;Assert(Run() && f.Pulses==1 && f.Attachments==0,"pulse succeeds");
        Reset();f.FalsePositive=true;
        var elapsed=Stopwatch.StartNew();
        Assert(!Run() && f.Dispatches==0,"actual foreground wins over successful return value");
        Console.WriteLine($"Refusal elapsed {elapsed.ElapsedMilliseconds}ms");
        Assert(elapsed.ElapsedMilliseconds<=525,"bounded foreground refusal with scheduler tolerance");
        Reset();f.AttachedOnly=true;
        Assert(Run() && f.Attachments>0 && f.Detachments==f.Attachments && f.Links.Count==0,"detach on success");
        Reset();f.AttachedOnly=f.Throws=true;
        try{Run();}catch(InvalidOperationException e)when(e.Message=="fixture failure"){}
        Assert(f.Dispatches==0 && f.Attachments>0 && f.Detachments==f.Attachments && f.Links.Count==0,"detach on exception");
        Reset();f.Refuse=f.Hung=true;
        Assert(!Run() && f.Attachments==0 && f.Dispatches==0,"never attach a hung source");
        Reset();f.Refuse=f.DenyAttach=true;
        Assert(!Run() && f.Links.Count==0 && f.Detachments==0 && f.Dispatches==0,"attachment denied");
        Reset();f.Refuse=true;
        Assert(!Run() && f.Dispatches==0 && f.Links.Count==0,"refusal stops dispatch");
        Reset();using var cancel=new CancellationTokenSource();cancel.Cancel();
        try{Run(cancel.Token);}catch(OperationCanceledException){}
        Assert(f.Activations+f.Dispatches+f.Pulses+f.Attachments==0,"pre-cancelled");
        Reset();using var mid=new CancellationTokenSource();f.OnSet=mid.Cancel;f.Refuse=true;
        try{Run(mid.Token);}catch(OperationCanceledException){}
        Assert(f.Dispatches+f.Pulses+f.Attachments==0,"cancelled before fallback");
        Reset();f.Front=Target;Assert(Run() && f.Activations+f.Pulses+f.Attachments==0,"already foreground");
        Reset();f.Process++;Assert(!Run() && f.Activations+f.Pulses+f.Attachments==0,"wrong process");
        Reset();f.Refuse=true;f.OnSet=()=>f.Front=Other;
        Assert(!Run() && f.Dispatches+f.Pulses+f.Attachments==0,"third window never gets a pulse");
        Reset();f.Hung=f.Refuse=true;
        Assert(!Run() && f.Pulses==0,"never pulse a hung foreground");
        Reset();f.AttachedOnly=f.DetachFails=true;
        Assert(!Run() && f.Dispatches==0 && f.Detachments==1,"detach failure refuses input");
        Reset();f.AttachedOnly=true;using var linked=new CancellationTokenSource();f.OnAttach=linked.Cancel;
        try{Run(linked.Token);}catch(OperationCanceledException){}
        Assert(f.Detachments==1 && f.Links.Count==0 && f.Dispatches==0,"cancel inside attachment");
        Reset();f.AttachedOnly=true;f.OnAttach=()=>f.Process++;
        Assert(!Run() && f.Detachments==1 && f.Dispatches==0 && f.Activations==1,"target changed during attachment");
        Console.WriteLine($"{passed} checks passed.");
    }
}
