using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop{
    // Windows' own change signals for one window, from just before a step until
    // it has settled. Off unless ORBIT_FAST_HELPER=1. Outside a step there is no
    // hook, thread or timer.
    internal sealed class FastWatch:IDisposable{
        // Listening threads that have not ended yet.
        internal static int Listening;
        internal static readonly bool On=Environment.GetEnvironmentVariable("ORBIT_FAST_HELPER")=="1";
        static FastWatch? current;
        readonly nint window;
        readonly Action<FastChange> tell;
        FastInbox? inbox;
        uint thread;
        int closed;

        internal static FastWatch? Start(nint h){
            if(!On || h==0)return null;
            var inbox=new FastInbox(Bounds(h),TimeProvider.System);
            try{return new(h,inbox.Add){inbox=inbox};}catch(Exception){return null;}
        }
        // Without the switch this is the same pause as before.
        internal static Task Settle(FastWatch? watch,int usual,CancellationToken token)=>
            watch?.inbox==null?Task.Delay(usual,token):FastSettle.Wait(watch.inbox,usual,token);
        // Changed parts of the screen, while the screen index is looking.
        internal static void Seen(IReadOnlyList<Rectangle> places){
            if(Volatile.Read(ref current) is not {} watch)return;
            foreach(var place in places)watch.tell(new(FastSignal.Screen,place));
        }

        // Tell is called on the listening thread.
        internal FastWatch(nint h,Action<FastChange> tell){
            window=h;this.tell=tell;
            GetWindowThreadProcessId(h,out uint pid);
            if(pid==0)throw new InvalidOperationException("The window closed.");
            new Thread(()=>Listen(pid)){IsBackground=true,Name="Fast helper signals"}.Start();
            Volatile.Write(ref current,this);
        }
        public void Dispose(){
            if(Interlocked.Exchange(ref closed,1)!=0)return;
            Interlocked.CompareExchange(ref current,null,this);
            uint id=Interlocked.CompareExchange(ref thread,0u,0u);
            if(id!=0)PostThreadMessage(id,0x12,0,0);
        }

        void Listen(uint pid){
            Interlocked.Increment(ref Listening);
            var hooks=new List<nint>();
            WinEvent call=Heard;
            try{
                PeekMessage(out _,0,0,0,0); // Creates the queue that the quit message needs.
                Interlocked.Exchange(ref thread,GetCurrentThreadId());
                if(Volatile.Read(ref closed)!=0)return;
                // Signals arrive on this thread. Nothing is loaded into another app.
                foreach(var (first,last,process) in new[]{(3u,3u,0u),(6u,7u,pid),(0x8002u,0x800Eu,pid)})
                    if(SetWinEventHook(first,last,0,call,process,0,2) is var hook && hook!=0)hooks.Add(hook);
                while(Volatile.Read(ref closed)==0 && GetMessage(out var message,0,0,0)>0)DispatchMessage(ref message);
            }catch(Exception){
                // Without signals the usual pause applies.
            }finally{
                foreach(var hook in hooks)UnhookWinEvent(hook);
                GC.KeepAlive(call);
                Interlocked.Decrement(ref Listening);
            }
        }
        void Heard(nint hook,uint kind,nint h,int item,int child,uint source,uint time){
            // The mouse pointer (-9) and the text caret (-8) move without changing the window.
            if(Volatile.Read(ref closed)!=0 || h==0 || item is -9 or -8)return;
            var top=GetAncestor(h,2);
            if(kind==3){tell(new(FastSignal.Foreground,default));return;}
            // The same app can have other windows. Its menus and dialogs count.
            if(top!=window && FastDesk.OwnerOf(top)!=window)return;
            bool whole=item==0 && child==0 && h==top && top!=window;
            tell(new(whole && kind==0x8002?FastSignal.Opened:whole && kind==0x8003?FastSignal.Closed:FastSignal.Content,default));
        }

        delegate void WinEvent(nint hook,uint kind,nint h,int item,int child,uint source,uint time);
        [StructLayout(LayoutKind.Sequential)] struct Message{public nint Window;public uint Kind;public nint W,L;public uint Time;public int X,Y;public uint Extra;}
        [DllImport("user32.dll")] static extern nint SetWinEventHook(uint first,uint last,nint module,WinEvent call,uint process,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook);
        [DllImport("user32.dll",EntryPoint="GetMessageW")] static extern int GetMessage(out Message message,nint h,uint first,uint last);
        [DllImport("user32.dll",EntryPoint="PeekMessageW")] static extern bool PeekMessage(out Message message,nint h,uint first,uint last,uint remove);
        [DllImport("user32.dll",EntryPoint="DispatchMessageW")] static extern nint DispatchMessage(ref Message message);
        [DllImport("user32.dll",EntryPoint="PostThreadMessageW")] static extern bool PostThreadMessage(uint thread,uint kind,nint w,nint l);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    }
}
