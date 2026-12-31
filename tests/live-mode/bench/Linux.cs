using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using DrewOrbit;

// Stands in for Windows on a cloud computer: the picture of a virtual display, the sound that display's programs play,
// and a virtual mouse and keyboard. Nothing here reads the page.
sealed unsafe class Screen:ILiveEyes,IMouseWire,ILiveKeys,IDisposable
{
    const string X="libX11.so.6",Test="libXtst.so.6",Shm="libXext.so.6";
    [DllImport(X)] static extern int XInitThreads();
    [DllImport(X)] static extern nint XOpenDisplay(string? name);
    [DllImport(X)] static extern nint XDefaultRootWindow(nint d);
    [DllImport(X)] static extern nint XDefaultVisual(nint d,int s);
    [DllImport(X)] static extern int XQueryPointer(nint d,nint w,out nint root,out nint child,out int rx,out int ry,out int wx,out int wy,out uint mask);
    [DllImport(X)] static extern int XQueryKeymap(nint d,byte* keys);
    [DllImport(X)] static extern int XGetInputFocus(nint d,out nint w,out int revert);
    [DllImport(X)] static extern int XSync(nint d,int discard);
    [DllImport(X)] static extern byte XKeysymToKeycode(nint d,nuint sym);
    [DllImport(Test)] static extern int XTestFakeMotionEvent(nint d,int screen,int x,int y,nuint delay);
    [DllImport(Test)] static extern int XTestFakeButtonEvent(nint d,uint button,int press,nuint delay);
    [DllImport(Test)] static extern int XTestFakeKeyEvent(nint d,uint key,int press,nuint delay);
    [DllImport(Shm)] static extern XImage* XShmCreateImage(nint d,nint visual,uint depth,int format,nint data,ShmInfo* info,uint w,uint h);
    [DllImport(Shm)] static extern int XShmAttach(nint d,ShmInfo* info);
    [DllImport(Shm)] static extern int XShmGetImage(nint d,nint w,XImage* image,int x,int y,nuint planes);
    [DllImport("libc")] static extern int shmget(int key,nuint size,int flags);
    [DllImport("libc")] static extern nint shmat(int id,nint at,int flags);
    [DllImport("libc")] static extern int shmctl(int id,int cmd,nint buf);
    [StructLayout(LayoutKind.Sequential)] struct XImage{public int Width,Height,XOffset,Format;public byte* Data;public int ByteOrder,Unit,BitOrder,Pad,Depth,BytesPerLine;}
    [StructLayout(LayoutKind.Sequential)] struct ShmInfo{public nuint Seg;public int Id;public nint Addr;public int ReadOnly;}

    readonly nint eyes,hands,root;readonly XImage* image;readonly ShmInfo* info;readonly Rectangle page;readonly string controls;readonly nint focus;
    readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(3)};
    readonly object gate=new();
    internal Screen(Rectangle page,string controls){
        this.page=page;this.controls=controls;XInitThreads();
        eyes=XOpenDisplay(null);hands=XOpenDisplay(null);if(eyes==0 || hands==0)throw new("No display.");
        root=XDefaultRootWindow(eyes);
        info=(ShmInfo*)NativeMemory.AllocZeroed((nuint)sizeof(ShmInfo));
        image=XShmCreateImage(eyes,XDefaultVisual(eyes,0),24,2,0,info,(uint)page.Width,(uint)page.Height);
        info->Id=shmget(0,(nuint)(image->BytesPerLine*image->Height),0x200|0x180);
        info->Addr=shmat(info->Id,0,0);image->Data=(byte*)info->Addr;
        XShmAttach(eyes,info);XSync(eyes,0);shmctl(info->Id,0,0);
        focus=Front();
    }
    public long Now=>Environment.TickCount64;
    public bool Look(LiveFrame into){
        into.Size(page.Width,page.Height);into.Origin=page.Location;
        if(XShmGetImage(eyes,root,image,page.X,page.Y,nuint.MaxValue)==0)return false;
        into.At=Now;
        for(int y=0;y<page.Height;y++)new ReadOnlySpan<byte>(image->Data+y*image->BytesPerLine,page.Width*4).CopyTo(into.Pixels.AsSpan(y*page.Width*4));
        return true;
    }
    public IReadOnlyList<LiveControl>? Controls(){
        using var doc=JsonDocument.Parse(http.GetStringAsync(controls).GetAwaiter().GetResult());
        return doc.RootElement.EnumerateArray().Select(c=>new LiveControl(c.GetProperty("kind").GetString()!,c.GetProperty("name").GetString()!,
            new(c.GetProperty("x").GetInt32(),c.GetProperty("y").GetInt32(),c.GetProperty("w").GetInt32(),c.GetProperty("h").GetInt32()),c.GetProperty("enabled").GetBoolean())).ToList();
    }
    (Point At,uint Mask) Pointer(){lock(gate){XQueryPointer(hands,root,out _,out _,out int x,out int y,out _,out _,out uint m);return (new(x,y),m);}}
    public Point? Where()=>Pointer().At;
    public bool Down(bool right)=>(Pointer().Mask&(right?1024u:256u))!=0;
    public bool Others(bool? holding){
        uint own=holding is bool r?(r?1024u:256u):0;
        if((Pointer().Mask&0x1f00&~own)!=0)return true;
        byte* keys=stackalloc byte[32];lock(gate)XQueryKeymap(hands,keys);
        for(int i=0;i<32;i++)if(keys[i]!=0)return true;
        return false;
    }
    public nint Front(){lock(gate){XGetInputFocus(hands,out var w,out _);return w;}}
    internal bool InFront=>Front()==focus;
    public bool Send(Point? to,bool? press,bool right){lock(gate){
        if(to is {} p)XTestFakeMotionEvent(hands,-1,p.X,p.Y,0);
        if(press is bool down)XTestFakeButtonEvent(hands,right?3u:1u,down?1:0,0);
        XSync(hands,0);return true;}}
    // Live mode looks at the place of the mouse itself, so these stay quiet.
    public IDisposable? Listen(Point at)=>null;
    public Point? Taken()=>null;
    public bool Pressed(bool right)=>false;
    public bool Dragging(nint window)=>false;
    public void Cancel(nint window){}
    nint IMouseWire.Under(Point p)=>Front();
    public void Wait(int ms)=>Thread.Sleep(ms);
    public bool Press(char key){
        nuint sym=key switch{'←'=>0xff51,'↑'=>0xff52,'→'=>0xff53,'↓'=>0xff54,_=>char.ToLowerInvariant(key)};
        lock(gate){uint code=XKeysymToKeycode(hands,sym);if(code==0)return false;XTestFakeKeyEvent(hands,code,1,0);XSync(hands,0);Thread.Sleep(12);XTestFakeKeyEvent(hands,code,0,0);XSync(hands,0);}
        return true;
    }
    public bool Reaches(Point at)=>page.Contains(at);
    public bool Outside(Point at)=>!page.Contains(at);
    internal string? Ask(string what){if(asked==null)return null;try{return http.GetStringAsync(asked+what).GetAwaiter().GetResult();}catch(HttpRequestException){return null;}}
    /// <summary>Where react.cjs answers about the keyboard and scrolls. Null for the other tests.</summary>
    internal string? asked;
    LiveControl? ILiveEyes.Focus()=>Ask("focus") is {} f?new(f,"",default):null;
    bool ILiveKeys.Hold(char key,int ms,CancellationToken token){
        lock(gate){uint code=XKeysymToKeycode(hands,key==' '?0x20u:key switch{'↑'=>0xff52u,'↓'=>0xff54u,_=>char.ToLowerInvariant(key)});if(code==0)return false;XTestFakeKeyEvent(hands,code,1,0);XSync(hands,0);token.WaitHandle.WaitOne(ms);XTestFakeKeyEvent(hands,code,0,0);XSync(hands,0);}
        return true;
    }
    public bool? Writing()=>false;
    // Asks anew for everything, which takes at least as long as Windows' own question for one spot.
    public IReadOnlyList<LiveControl>? Under(Point at)=>Controls()?.Where(c=>c.Place.Contains(at.X-page.X,at.Y-page.Y)).ToList();
    public void Dispose()=>http.Dispose();
}
/// <summary>The sound the virtual computer plays, from its own output and not from a microphone.</summary>
sealed class Speakers:ILiveEars,IDisposable
{
    readonly Process record;readonly Queue<float> waiting=new();readonly object gate=new();long at;
    internal Speakers(string source){
        record=Process.Start(new ProcessStartInfo("parec",["-d",source,"--format=s16le","--rate=16000","--channels=1","--latency-msec=20"]){RedirectStandardOutput=true})!;
        new Thread(()=>{var b=new byte[640];int n,had=0;var s=record.StandardOutput.BaseStream;
            while((n=s.Read(b,had,b.Length-had))>0){had+=n;if(had<b.Length)continue;had=0;
                lock(gate){for(int i=0;i<b.Length;i+=2)waiting.Enqueue(BitConverter.ToInt16(b,i)/32768f);at=Environment.TickCount64;}}}){IsBackground=true}.Start();
    }
    public int Hear(float[] into,out long when){lock(gate){int n=0;while(n<into.Length && waiting.Count>0)into[n++]=waiting.Dequeue();when=at-waiting.Count/16;return n;}}
    public void Dispose(){try{record.Kill();}catch{}}
}
