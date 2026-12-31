using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace DrewOrbit;

// Counts the keys, clicks and touches of the person while GODVIEW types a dictation. The time of the last input
// can't tell whose it was. Raw input can: what GODVIEW sends has no device and carries its own mark.
// It only counts. Which key it was is looked at once, to leave out Shift and the like, and is never kept.
internal sealed class DictationKeys:IDisposable
{
    internal const uint Mark=0x60D51E;
    readonly Thread thread;readonly ManualResetEventSlim ready=new();
    uint id;volatile bool heard;int count;
    // Windows keeps one listener for the whole program. One that ends late must not switch off the one after it.
    static readonly object one=new();static DictationKeys? newest;
    /// <summary>How often the person did something so far.</summary>
    internal int Count{get{Clicks();return Volatile.Read(ref count);}}
    /// <summary>False when a newer one took over. From then on this one hears nothing.</summary>
    internal bool Hears=>heard && newest==this;
    DictationKeys()=>thread=new(Run){IsBackground=true,Priority=ThreadPriority.AboveNormal,Name="Keys of the person"};
    /// <summary>Null when Windows doesn't let it listen. On a busy PC it may begin to hear only a moment later.</summary>
    internal static DictationKeys? Start(){
        var k=new DictationKeys();foreach(int b in buttons)GetAsyncKeyState(b); // Clicks from before don't count.
        k.thread.Start();
        if(!k.ready.Wait(1500) || k.heard)return k;
        k.Dispose();return null;
    }
    static readonly int[] buttons=[1,2,4,5,6];
    int down;
    void Clicks(){
        lock(ready){
            int now=0;bool since=false;
            foreach(int b in buttons){short s=GetAsyncKeyState(b);if(s<0)now|=1<<b;since|=(s&1)!=0;}
            if(since || (now&~down)!=0)Interlocked.Increment(ref count);
            down=now;
        }
    }
    void Run(){
        id=GetCurrentThreadId();
        var window=new Window(this);nint timer=0;
        try{
            window.CreateHandle(new(){Caption="Godview dictation",Parent=-3}); // Never on the screen.
            int size=Marshal.SizeOf<RawDevice>();
            lock(one){
            heard=RegisterRawInputDevices([new(){Page=1,Usage=6,Flags=0x100,Target=window.Handle}],1,size);
            // A finger and a pen. Not every PC has them.
            foreach(ushort usage in new ushort[]{4,2})RegisterRawInputDevices([new(){Page=13,Usage=usage,Flags=0x100,Target=window.Handle}],1,size);
            if(heard)newest=this;
            }
            timer=SetTimer(window.Handle,1,15,0);
            ready.Set();
            while(heard && GetMessage(out var m,0,0,0)>0)DispatchMessage(ref m);
        }
        catch(Exception e){System.Diagnostics.Debug.WriteLine(e);heard=false;}
        finally{
            ready.Set();
            lock(one)if(newest==this){newest=null;foreach(var (page,usage) in new (ushort,ushort)[]{(1,6),(13,4),(13,2)})RegisterRawInputDevices([new(){Page=page,Usage=usage,Flags=1}],1,Marshal.SizeOf<RawDevice>());}
            try{if(timer!=0)KillTimer(window.Handle,1);window.DestroyHandle();}catch(Exception e){System.Diagnostics.Debug.WriteLine(e);}
        }
    }
    void Hear(nint input){
        var data=new byte[96];int size=data.Length;
        int got=GetRawInputData(input,0x10000003,data,ref size,24);
        // A finger's report can be longer than this. That it came is enough.
        if(got<0){Interlocked.Increment(ref count);return;}
        if(got>=40 && BitConverter.ToInt32(data,0)==1){
            bool up=(BitConverter.ToUInt16(data,26)&1)!=0;int key=BitConverter.ToUInt16(data,30);
            if(up || key is 16 or 17 or 18 or 20 or 91 or 92 or 144 or 145 or 255 or (>=160 and <=165))return;
            if(BitConverter.ToInt64(data,8)==0 && BitConverter.ToUInt32(data,36)==Mark)return;
        }
        Interlocked.Increment(ref count);
    }
    public void Dispose(){
        if(id!=0)PostThreadMessage(id,0x12,0,0);
        thread.Join(300);
    }
    sealed class Window(DictationKeys keys):System.Windows.Forms.NativeWindow
    {
        protected override void WndProc(ref System.Windows.Forms.Message m){
            if(m.Msg==0xFF)keys.Hear(m.LParam);else if(m.Msg==0x113)keys.Clicks();
            base.WndProc(ref m);
        }
    }
    [StructLayout(LayoutKind.Sequential)] struct RawDevice{public ushort Page,Usage;public uint Flags;public nint Target;}
    [StructLayout(LayoutKind.Sequential)] struct ThreadMessage{public nint Window;public uint Id;public nint A,B;public uint Time;public int X,Y;public uint More;}
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RawDevice[] devices,int count,int size);
    [DllImport("user32.dll")] static extern int GetRawInputData(nint input,uint command,byte[] data,ref int size,int header);
    [DllImport("user32.dll")] static extern int GetMessage(out ThreadMessage m,nint h,uint first,uint last);
    [DllImport("user32.dll")] static extern nint DispatchMessage(ref ThreadMessage m);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread,uint message,nint a,nint b);
    [DllImport("user32.dll")] static extern nint SetTimer(nint h,nint id,uint every,nint call);
    [DllImport("user32.dll")] static extern bool KillTimer(nint h,nint id);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
}
