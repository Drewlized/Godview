using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>The picture and the controls of one window that is in front, for live mode.</summary>
    internal sealed unsafe partial class LiveWindowEyes:IWindowEyes
    {
        [DllImport("gdi32.dll",CharSet=CharSet.Unicode)] static extern nint CreateDC(string driver,string? device,string? port,nint mode);
        [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o);
        [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint o);
        [DllImport("gdi32.dll")] static extern bool BitBlt(nint to,int x,int y,int w,int h,nint from,int sx,int sy,uint how);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc,DibHeader* header,uint use,out byte* bits,nint section,uint offset);
        [StructLayout(LayoutKind.Sequential)] struct DibHeader{public int Size,Width,Height;public short Planes,Bits;public int Compression,ImageSize,X,Y,Used,Important;}

        readonly PageMark? page;readonly nint window,screen,memory;readonly uint pid;readonly IDisposable own;
        nint picture,before;byte* bits;Size size;
        long checkedAt=long.MinValue/2;Rectangle seen;Rectangle[] covers=[];string title="";
        /// <summary>The page itself. The browser's own buttons and tabs aren't part of what the person agreed to, so they are never listed.</summary>
        volatile AutomationElement? content;readonly bool browser;
        readonly AutomationElement root;readonly CacheRequest cache=new();readonly Condition wanted;

        internal LiveWindowEyes(nint window){
            this.window=window;pid=Check(window);
            root=AutomationElement.FromHandle(window);page=ShownPage(window);browser=Browser(window);if(browser)content=PagePart(window);
            if(SeeThrough(window))throw new InvalidOperationException("That window is see-through, so I can’t watch it safely.");
            // Covers all displays. Unlike GetDC, it may be given back on another thread than the one that asked for it.
            screen=CreateDC("DISPLAY",null,null,0);memory=CreateCompatibleDC(screen);
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.IsEnabledProperty})cache.Add(p);
            cache.AutomationElementMode=AutomationElementMode.None;
            var kinds=new[]{ControlType.Button,ControlType.SplitButton,ControlType.Hyperlink,ControlType.Image,ControlType.ListItem,ControlType.CheckBox,ControlType.RadioButton,ControlType.TabItem,ControlType.MenuItem,ControlType.Text};
            wanted=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new PropertyCondition(AutomationElement.IsPasswordProperty,false),
                new OrCondition(kinds.Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).ToArray()));
            // GODVIEW's own arrows and numbers stay out of the pictures for the whole time.
            own=OwnOverlay.LeaveOut();
        }
        /// <summary>Whether the window may be pictured now, and where it is. Asked before every picture, however it is taken.</summary>
        internal bool Allowed(out Rectangle at){
            at=default;long now=Environment.TickCount64;
            if(OnOtherPage || GetForegroundWindow()!=window || Area() is not {} area)return false;
            if(area.Width<16 || area.Height<16 || (long)area.Width*area.Height>48_000_000)return false;
            // Whether the window became a private one, and what lies on top, is checked ten times a second.
            string name=Name(window);
            if(area!=seen || name!=title || now-checkedAt>100){title=name;
                try{if(Check(window)!=pid)return false;}catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){return false;}
                // Unknown for a moment when another window closes during the check.
                var above=Operator.Covers(window,area)??Operator.Covers(window,area)??Operator.Covers(window,area);
                if(above==null)return false;
                covers=above;seen=area;checkedAt=now;
            }
            at=area;return true;
        }
        /// <summary>Whether it is still in front and in the same place after the picture was taken.</summary>
        internal bool Still(Rectangle area)=>GetForegroundWindow()==window && Area()==area;
        /// <summary>The places where other windows lie on top, as of the last question.</summary>
        internal IReadOnlyList<Rectangle> Covers=>covers;
        public bool Look(LiveFrame into){
            if(!Allowed(out var area))return false;
            if(size!=area.Size && !Resize(area.Size))return false;
            if(!BitBlt(memory,0,0,area.Width,area.Height,screen,area.X,area.Y,0x00CC0020))return false; // SRCCOPY
            GdiFlush();
            into.Size(area.Width,area.Height);into.Origin=area.Location;into.At=Environment.TickCount64;
            new ReadOnlySpan<byte>(bits,area.Width*area.Height*4).CopyTo(into.Pixels);
            // Another window's pixels are never part of the picture.
            foreach(var c in covers){
                int x=c.X-area.X,y=c.Y-area.Y;
                for(int line=y;line<y+c.Height;line++)into.Pixels.AsSpan((line*area.Width+x)*4,c.Width*4).Clear();
            }
            return Still(area);
        }
        /// <summary>What is drawn of the window. Windows adds invisible borders around it, and other windows show through there.</summary>
        Rectangle? Area(){
            if(IsIconic(window) || !GetWindowRect(window,out var r))return null;
            if(DwmFrame(window,9,out var drawn,Marshal.SizeOf<Rect>())==0 && drawn.Right>drawn.Left && drawn.Bottom>drawn.Top)r=drawn;
            return Rectangle.Intersect(Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom),System.Windows.Forms.SystemInformation.VirtualScreen);
        }
        bool Resize(Size to){
            Drop();
            var header=new DibHeader{Size=40,Width=to.Width,Height=-to.Height,Planes=1,Bits=32}; // Upside down for Windows, so the first line is the top one.
            picture=CreateDIBSection(memory,&header,0,out bits,0,0);
            if(picture==0)return false;
            before=SelectObject(memory,picture);size=to;return true;
        }
        void Drop(){if(picture==0)return;SelectObject(memory,before);DeleteObject(picture);picture=0;size=default;}
        public IReadOnlyList<LiveControl>? Controls(){
            if(Area() is not {} area)return null;
            SamePage();
            var from=browser?content:root;
            if(from==null)return null;
            var list=new List<LiveControl>();
            using(cache.Activate())
                foreach(AutomationElement e in from.FindAll(TreeScope.Descendants,wanted)){
                    var c=e.Cached;var p=c.BoundingRectangle;
                    if(p.IsEmpty || p.Width<2 || p.Height<2)continue;
                    var place=new Rectangle((int)p.X,(int)p.Y,(int)p.Width,(int)p.Height);
                    if(!area.Contains(place.X+place.Width/2,place.Y+place.Height/2))continue;
                    place.Offset(-area.X,-area.Y);
                    list.Add(new(c.ControlType.ProgrammaticName.Replace("ControlType.",""),c.Name??"",place,c.IsEnabled));
                    if(list.Count>=1500)break;
                }
            // The window moved during the read, so the places are wrong. The next read has the right ones.
            return Area()==area?list:null;
        }
        public bool Reaches(Point at)=>TopAt(at)==window;
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")] static extern nint AskPart(nint h,uint message,nint a,nint b,uint how,uint ms,out nint answer);
        public bool Outside(Point at){
            bool shown=false;foreach(var s in System.Windows.Forms.Screen.AllScreens)shown|=s.Bounds.Contains(at);
            if(!shown)return false;
            if(TopAt(at)!=window)return true;
            // The window itself says what is there. 2 is the title bar and 10 to 18 are the edges. Its buttons in the corner have other numbers.
            if(AskPart(window,0x84,0,(at.Y<<16)|(at.X&0xffff),2,120,out nint part)==0)return false;
            return part is 2 or >=10 and <=18;
        }
        public bool? Writing(){
            try{
                var e=AutomationElement.FocusedElement;if(e==null)return null;
                var c=e.Current;
                if(c.IsPassword || c.ControlType==ControlType.Edit)return true;
                if(e.TryGetCurrentPattern(ValuePattern.Pattern,out object value)){
                    // A slider or a list has a value too, but no letters go into it. A page that is only shown says that it can't be changed.
                    if(!((ValuePattern)value).Current.IsReadOnly)return !e.TryGetCurrentPattern(RangeValuePattern.Pattern,out _);
                    return false;
                }
                // Word and the like: a document without that.
                return c.ControlType==ControlType.Document;
            }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or TimeoutException){return null;}
        }
        public IReadOnlyList<LiveControl>? Under(Point at){
            // A window that hangs may never answer. The question then ends on its own.
            bool Look(out IReadOnlyList<LiveControl>? there)=>InTime.Ask(window,400,()=>{
                try{
                    var list=new List<LiveControl>();
                    var e=AutomationElement.FromPoint(new(at.X,at.Y));
                    for(int i=0;i<14 && e!=null;i++,e=TreeWalker.ControlViewWalker.GetParent(e)){
                        var c=e.Current;
                        if(c.ProcessId!=0 && i==0 && c.NativeWindowHandle!=0 && GetAncestor(c.NativeWindowHandle,2)!=window)return null;
                        if(c.ControlType==ControlType.Document)break;
                        // The top of the window without a page on the way: this is the browser's own part.
                        if(c.ControlType==ControlType.Window){if(browser)return null;break;}
                        list.Add(new(c.IsPassword?"Password":c.ControlType.ProgrammaticName.Replace("ControlType.",""),c.Name??"",default,c.IsEnabled));
                    }
                    return list;
                }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or TimeoutException){return null;}
            },out there);
            try{return Look(out var there)?there:null;}catch(AggregateException){return null;}
        }
        // Browsers and many apps draw without a surface of Windows' own. That alone lets nothing through. Transparency and holes do.
        static bool SeeThrough(nint h)=>WindowShape(h,out _)==3 || (NativeStyle(h,-20)&0x80000)!=0 &&
            (!GetLayeredWindowAttributes(h,out _,out byte alpha,out uint how) || (how&1)!=0 || (how&2)!=0 && alpha<255);
        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(nint h,out uint key,out byte alpha,out uint how);
        /// <summary>The person agreed to one page. Another tab in the same window is another place.</summary>
        void SamePage(){
            // Once in a while is enough, because it takes as long as reading a part of the list.
            if(page==null || OnOtherPage || Environment.TickCount64-pageAt<400)return;
            pageAt=Environment.TickCount64;
            var part=PagePart(window);PageMark? now=null;
            try{if(part!=null)now=MarkPage(part);}catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
            if(now!=null)content=part;
            if(now!=null && now.Document!=page.Document && !Roams)OnOtherPage=true;
        }
        long pageAt;
        internal volatile bool OnOtherPage;
        public void Dispose(){own.Dispose();Drop();DeleteDC(memory);DeleteDC(screen);}
    }
    /// <summary>Single keys for live mode: letters, digits, signs and arrows that need no Shift. Nothing else can be pressed through this.</summary>
    internal static ILiveKeys LiveKeys()=>new LiveKeyboard();
    sealed class LiveKeyboard:ILiveKeys
    {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern short VkKeyScanExW(char key,nint layout);
        [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint code,uint kind,nint layout);
        [DllImport("user32.dll")] static extern nint GetKeyboardLayout(uint thread);
        public bool Press(char key)=>KeyLabels.Allowed(key) && Down(key,12,default);
        // The space bar only comes this way, because the game's rules are asked first.
        public bool Hold(char key,int ms,CancellationToken token)=>(key==' ' || KeyLabels.Allowed(key)) && Down(key,ms,token);
        static bool Down(char key,int ms,CancellationToken token){
            nint layout=GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(),out _));
            int vk=key switch{' '=>32,'←'=>37,'↑'=>38,'→'=>39,'↓'=>40,_=>VkKeyScanExW(char.ToLowerInvariant(key),layout)};
            if(vk is <=0 or >255)return false; // Not on this keyboard, or only with Shift or Alt.
            ushort scan=(ushort)MapVirtualKeyEx((uint)vk,0,layout);int more=vk is >=37 and <=40?1:0;
            Send(Key(vk,more,scan));
            try{token.WaitHandle.WaitOne(ms);}finally{
                Send(Key(vk,more|2,scan));
                // Windows notices the release a moment later. Until then it would look like the person's own key.
                for(int i=0;i<20 && GetAsyncKeyState(vk)<0;i++)Thread.Sleep(2);
            }
            return true;
        }
    }
    internal static Rectangle LiveArea(nint window)=>Bounds(window);
    /// <summary>Which page a browser shows. Null for other programs.</summary>
    internal static string? LivePage(nint window)=>ShownPage(window)?.Document;
    static AutomationElement? PagePart(nint window){
        try{return WebPage(window);}catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
    }
    // A browser prepares its list only when somebody asks for it the first time. Give it a moment.
    static PageMark? ShownPage(nint window){
        if(!Browser(window))return null;
        for(long end=Environment.TickCount64+2500;;Thread.Sleep(120))
            {var page=CurrentPage(window);if(page!=null || Environment.TickCount64>end)return page;}
    }
    internal static IMouseWire LiveMouse()=>new WindowsMouse(null);
    /// <summary>The program that plays the window's sound. Store apps live inside a frame of Windows' own.</summary>
    internal static uint ProcessNumber(nint window){
        GetWindowThreadProcessId(window,out uint pid);
        for(nint child=0;(child=FindWindowEx(window,child,"Windows.UI.Core.CoreWindow",null))!=0;)
            if(GetWindowThreadProcessId(child,out uint inner)!=0 && inner!=pid)return inner;
        return pid;
    }
}

/// <summary>
/// The sound that one program plays, with its helper processes and nobody else. Not a microphone, and never GODVIEW's own voice.
/// Needs Windows 11, or Windows 10 from build 20348. Other sound on the PC isn't recorded, and nothing is kept.
/// </summary>
internal sealed class ProgramSound:ILiveEars,IDisposable
{
    const int Rate=48000,Third=3;
    static readonly float[] Filter=LowPass();
    readonly IAudioClient client;readonly IAudioCaptureClient capture;readonly Thread reader;
    readonly Queue<float> waiting=new();readonly object gate=new();readonly AutoResetEvent more=new(false);
    readonly float[] past=new float[Filter.Length];int place,phase;
    volatile bool ended;long at,fed;
    internal Exception? Failed {get;private set;}

    internal ProgramSound(uint process){
        // Windows answers on a thread of its own, so this may not run on the window's thread.
        client=Activate(process);
        nint format=Marshal.AllocHGlobal(18);
        try{
            // 16 bit, two channels, 48,000 a second. Windows converts whatever the program plays.
            Marshal.WriteInt16(format,0,1);Marshal.WriteInt16(format,2,2);Marshal.WriteInt32(format,4,Rate);Marshal.WriteInt32(format,8,Rate*4);
            Marshal.WriteInt16(format,12,4);Marshal.WriteInt16(format,14,16);Marshal.WriteInt16(format,16,0);
            const int Loopback=0x00020000,Events=0x00040000,Convert=unchecked((int)0x80000000);
            Check(client.Initialize(0,Loopback|Events|Convert,2_000_000,0,format,0));
        }finally{Marshal.FreeHGlobal(format);}
        var id=typeof(IAudioCaptureClient).GUID;
        Check(client.GetService(ref id,out object service));capture=(IAudioCaptureClient)service;
        Check(client.SetEventHandle(more.SafeWaitHandle.DangerousGetHandle()));
        Check(client.Start());
        fed=at=Environment.TickCount64;
        reader=new(Read){IsBackground=true,Priority=ThreadPriority.AboveNormal,Name="Program sound"};reader.Start();
    }
    /// <summary>Throws when the sound was lost. Going on without it could miss a "stop".</summary>
    public int Hear(float[] into,out long when){
        if(Failed!=null)throw new InvalidOperationException("The sound was lost.",Failed);
        lock(gate){
            int n=Math.Min(into.Length,waiting.Count);
            for(int i=0;i<n;i++)into[i]=waiting.Dequeue();
            when=at-waiting.Count/16;return n;
        }
    }
    void Read(){
        try{
            while(!ended){
                bool any=false;
                while(!ended){
                    Check(capture.GetNextPacketSize(out uint size));if(size==0)break;
                    Check(capture.GetBuffer(out nint data,out uint frames,out uint flags,out _,out _));
                    try{Take(data,(int)frames,(flags&2)!=0);}finally{capture.ReleaseBuffer(frames);}
                    any=true;
                }
                long now=Environment.TickCount64;
                // A program that plays nothing may send nothing. The end of a sentence is only heard in the quiet after it.
                if(any)fed=now;
                else if(now-fed>150){
                    int quiet=(int)Math.Min(now-fed,1000)*16;
                    lock(gate){for(int i=0;i<quiet;i++)waiting.Enqueue(0);at=now;Trim();}
                    fed=now;
                }
                more.WaitOne(20);
            }
        }catch(Exception e) when(e is COMException or InvalidComObjectException){Failed=e;}
    }
    unsafe void Take(nint data,int frames,bool silent){
        short* s=(short*)data;
        lock(gate){
            for(int i=0;i<frames;i++){
                past[place]=silent?0:(s[2*i]+s[2*i+1])/65536f;place=(place+1)%past.Length;
                if(++phase<Third)continue;
                phase=0;float sum=0;
                for(int k=0,p=place;k<Filter.Length;k++){sum+=past[p]*Filter[k];if(++p==past.Length)p=0;}
                waiting.Enqueue(sum);
            }
            at=Environment.TickCount64;Trim();
        }
    }
    void Trim(){while(waiting.Count>16000*10)waiting.Dequeue();}
    // Keeps what is below 7,500 a second, so that a third of the samples is enough.
    static float[] LowPass(){
        const int n=63;var f=new double[n];double all=0;
        for(int i=0;i<n;i++){
            double x=i-(n-1)/2.0,c=7500.0/Rate*2;
            f[i]=(x==0?c:Math.Sin(Math.PI*c*x)/(Math.PI*x))*(.54-.46*Math.Cos(2*Math.PI*i/(n-1)));all+=f[i];
        }
        return f.Select(v=>(float)(v/all)).ToArray();
    }
    public void Dispose(){
        ended=true;
        if(reader.Join(1000)){client.Stop();more.Dispose();Marshal.FinalReleaseComObject(capture);Marshal.FinalReleaseComObject(client);}
    }
    // Always the same kind of error. An older Windows answers with several.
    static void Check(int result){if(result<0)throw new COMException($"Windows couldn’t give me that program’s sound (0x{result:X8}).",result);}

    static unsafe IAudioClient Activate(uint process){
        // The kind (one program's sound), the program, and "with its helper processes".
        int* wish=stackalloc int[3]{1,(int)process,0};
        var parameters=new Blob{Kind=65,Size=12,Data=(nint)wish};
        var done=new Completed();var id=typeof(IAudioClient).GUID;
        Check(ActivateAudioInterfaceAsync(@"VAD\Process_Loopback",ref id,ref parameters,done,out var operation));
        // The parameters live on this stack, so wait for the answer either way.
        if(!done.Wait.WaitOne(5000))throw new COMException("Windows didn’t open the program’s sound.");
        Check(operation.GetActivateResult(out int result,out object? opened));
        Check(result);
        return (IAudioClient)opened!;
    }
    [StructLayout(LayoutKind.Sequential)] struct Blob{public short Kind,A,B,C;public int Size;public nint Data;}
    [DllImport("mmdevapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int ActivateAudioInterfaceAsync(string device,ref Guid id,ref Blob parameters,IActivateAudioInterfaceCompletionHandler done,out IActivateAudioInterfaceAsyncOperation operation);
    [ComVisible(true)]
    sealed class Completed:IActivateAudioInterfaceCompletionHandler,IAgileObject{
        internal readonly ManualResetEvent Wait=new(false);
        public int ActivateCompleted(IActivateAudioInterfaceAsyncOperation operation){Wait.Set();return 0;}
    }
}
[ComImport,Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAgileObject{}
[ComImport,Guid("41D949AB-9862-444A-80F6-C261334DA5EB"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IActivateAudioInterfaceCompletionHandler{[PreserveSig] int ActivateCompleted(IActivateAudioInterfaceAsyncOperation operation);}
[ComImport,Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IActivateAudioInterfaceAsyncOperation{[PreserveSig] int GetActivateResult(out int result,[MarshalAs(UnmanagedType.IUnknown)] out object? opened);}
[ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient{
    [PreserveSig] int Initialize(int mode,int flags,long buffer,long period,nint format,nint session);
    [PreserveSig] int GetBufferSize(out uint frames);
    [PreserveSig] int GetStreamLatency(out long latency);
    [PreserveSig] int GetCurrentPadding(out uint frames);
    [PreserveSig] int IsFormatSupported(int mode,nint format,out nint closest);
    [PreserveSig] int GetMixFormat(out nint format);
    [PreserveSig] int GetDevicePeriod(out long normal,out long least);
    [PreserveSig] int Start();
    [PreserveSig] int Stop();
    [PreserveSig] int Reset();
    [PreserveSig] int SetEventHandle(nint handle);
    [PreserveSig] int GetService(ref Guid id,[MarshalAs(UnmanagedType.IUnknown)] out object service);
}
[ComImport,Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioCaptureClient{
    [PreserveSig] int GetBuffer(out nint data,out uint frames,out uint flags,out ulong position,out ulong time);
    [PreserveSig] int ReleaseBuffer(uint frames);
    [PreserveSig] int GetNextPacketSize(out uint frames);
}
