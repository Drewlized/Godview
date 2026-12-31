using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>
/// The picture and the controls of the test's own window, with the same calls as live mode's LiveWindowEyes. Two of live mode's rules are left
/// out: that the window must be in front, so that this test never takes the front, and those for other people's windows, because it only watches its own.
/// </summary>
sealed unsafe class OwnWindowEyes:ILiveEyes,IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Rect{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] struct DibHeader{public int Size,Width,Height;public short Planes,Bits;public int Compression,ImageSize,X,Y,Used,Important;}
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int attribute,out Rect value,int length);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h,uint how);
    [DllImport("gdi32.dll",CharSet=CharSet.Unicode)] static extern nint CreateDC(string driver,string? device,string? port,nint mode);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint o);
    [DllImport("gdi32.dll")] static extern bool BitBlt(nint to,int x,int y,int w,int h,nint from,int sx,int sy,uint how);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc,DibHeader* header,uint use,out byte* bits,nint section,uint offset);
    readonly nint window,screen,memory;nint picture,before;byte* bits;Size size;
    readonly AutomationElement root;readonly CacheRequest cache=new();readonly Condition wanted;
    internal readonly List<double> Looks=new(),Lists=new(),Asks=new();

    internal OwnWindowEyes(nint window){
        this.window=window;screen=CreateDC("DISPLAY",null,null,0);memory=CreateCompatibleDC(screen);root=AutomationElement.FromHandle(window);
        foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.IsEnabledProperty})cache.Add(p);
        cache.AutomationElementMode=AutomationElementMode.None;
        wanted=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
            new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text)));
    }
    static void Time(List<double> into,long from){lock(into)into.Add(System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds);}
    Rectangle? Area()=>DwmGetWindowAttribute(window,9,out var r,Marshal.SizeOf<Rect>())==0 && r.Right>r.Left && r.Bottom>r.Top?Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom):null;
    public bool Look(LiveFrame into){
        long t=System.Diagnostics.Stopwatch.GetTimestamp();
        if(Area() is not {} area || size!=area.Size && !Resize(area.Size))return false;
        if(!BitBlt(memory,0,0,area.Width,area.Height,screen,area.X,area.Y,0x00CC0020))return false; // SRCCOPY
        GdiFlush();
        into.Size(area.Width,area.Height);into.Origin=area.Location;into.At=Environment.TickCount64;
        new ReadOnlySpan<byte>(bits,area.Width*area.Height*4).CopyTo(into.Pixels);
        Time(Looks,t);return Area()==area;
    }
    bool Resize(Size to){
        Drop();var header=new DibHeader{Size=40,Width=to.Width,Height=-to.Height,Planes=1,Bits=32};
        picture=CreateDIBSection(memory,&header,0,out bits,0,0);if(picture==0)return false;
        before=SelectObject(memory,picture);size=to;return true;
    }
    void Drop(){if(picture==0)return;SelectObject(memory,before);DeleteObject(picture);picture=0;size=default;}
    public IReadOnlyList<LiveControl>? Controls(){
        long t=System.Diagnostics.Stopwatch.GetTimestamp();
        if(Area() is not {} area)return null;
        var list=new List<LiveControl>();
        using(cache.Activate())
            foreach(AutomationElement e in root.FindAll(TreeScope.Descendants,wanted)){
                var c=e.Cached;var p=c.BoundingRectangle;if(p.IsEmpty)continue;
                var place=new Rectangle((int)p.X,(int)p.Y,(int)p.Width,(int)p.Height);place.Offset(-area.X,-area.Y);
                list.Add(new(c.ControlType.ProgrammaticName.Replace("ControlType.",""),c.Name??"",place,c.IsEnabled));
            }
        Time(Lists,t);return Area()==area?list:null;
    }
    public bool Reaches(Point at)=>GetAncestor(WindowFromPoint(at),2)==window;
    public bool Outside(Point at)=>!Reaches(at);
    public bool? Writing()=>false;
    public IReadOnlyList<LiveControl>? Under(Point at){
        long t=System.Diagnostics.Stopwatch.GetTimestamp();
        try{
            var list=new List<LiveControl>();var e=AutomationElement.FromPoint(new(at.X,at.Y));
            for(int i=0;i<14 && e!=null;i++,e=TreeWalker.ControlViewWalker.GetParent(e)){
                var c=e.Current;if(c.ControlType==ControlType.Window)break;
                list.Add(new(c.ControlType.ProgrammaticName.Replace("ControlType.",""),c.Name??"",default,c.IsEnabled));
            }
            Time(Asks,t);return list;
        }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or TimeoutException){return null;}
    }
    public void Dispose(){Drop();DeleteDC(memory);DeleteDC(screen);}
}

/// <summary>A mouse that exists only in this program. Its presses go to the test's window as a line of text, so the person's own mouse never moves.</summary>
sealed class PretendMouse(nint window,Action<Point> pressed,Action<Point> clicked):IMouseWire
{
    readonly object gate=new();Point at=new(-30000,-30000);bool down;Point from;
    internal void Start(Point p){lock(gate)at=p;}
    public Point? Where(){lock(gate)return at;}
    public bool Down(bool right){lock(gate)return down && !right;}
    public bool Others(bool? holding)=>false;
    public nint Front()=>window;
    public bool Send(Point? to,bool? press,bool right){
        lock(gate){
            if(to is {} p)at=p;
            if(press==true){down=true;from=at;pressed(at);}
            if(press==false && down){down=false;if(at==from)clicked(at);}
        }
        return true;
    }
    public void Wait(int ms)=>Thread.Sleep(ms);
    public long Now=>Environment.TickCount64;
    public IDisposable? Listen(Point p)=>null;
    public nint Under(Point p)=>window;
    public void Cancel(nint w){}
    public Point? Taken()=>null;
    public bool Pressed(bool right)=>false;
    public bool Dragging(nint w)=>false;
}

/// <summary>How busy the processor and the graphics card are, from the same counters that Task Manager shows.</summary>
sealed class Load:IDisposable
{
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source,nint user,out nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint query,string path,nint user,out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhGetFormattedCounterArrayW(nint counter,uint format,ref uint bytes,out uint count,nint items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);
    readonly nint query,counter;long idle,all;TimeSpan own;readonly System.Diagnostics.Process me=System.Diagnostics.Process.GetCurrentProcess();readonly System.Diagnostics.Stopwatch watch=new();
    internal string? NoGraphics;
    internal Load(){
        uint r=PdhOpenQueryW(null,0,out query);if(r==0)r=PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",0,out counter);
        if(r!=0)NoGraphics="0x"+r.ToString("x8");
    }
    internal void Begin(){
        me.Refresh();own=me.TotalProcessorTime;GetSystemTimes(out idle,out long k,out long u);all=k+u;watch.Restart();
        if(NoGraphics==null)PdhCollectQueryData(query);
    }
    /// <summary>In percent: this program of one processor core, everything on the PC of all cores, and the busiest part of the graphics card for everything on the PC.</summary>
    internal (double Own,double Whole,double? Card) End(){
        double ms=watch.ElapsedMilliseconds;me.Refresh();GetSystemTimes(out long i,out long k,out long u);
        return ((me.TotalProcessorTime-own).TotalMilliseconds/ms*100,100.0*(1-(double)(i-idle)/Math.Max(1,k+u-all)),NoGraphics==null?Card():null);
    }
    double? Card(){
        if(PdhCollectQueryData(query)!=0)return null;
        uint bytes=0;const uint asDouble=0x200;PdhGetFormattedCounterArrayW(counter,asDouble,ref bytes,out _,0);
        if(bytes==0)return null;
        nint at=Marshal.AllocHGlobal((int)bytes);
        try{
            if(PdhGetFormattedCounterArrayW(counter,asDouble,ref bytes,out uint n,at)!=0)return null;
            // One line for each program and part of the card. The parts work beside each other, so the busiest one counts, as in Task Manager.
            var parts=new Dictionary<string,double>();
            for(int i=0;i<n;i++){
                // A pointer to the name, a state, and the value.
                string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(at,i*24))??"";int state=Marshal.ReadInt32(at,i*24+8);if(state is not (0 or 1))continue;
                int luid=name.IndexOf("luid_",StringComparison.Ordinal);string part=luid<0?name:name[luid..];
                parts[part]=parts.GetValueOrDefault(part)+BitConverter.Int64BitsToDouble(Marshal.ReadInt64(at,i*24+16));
            }
            double most=0;foreach(double v in parts.Values)most=Math.Max(most,v);return most;
        }finally{Marshal.FreeHGlobal(at);}
    }
    public void Dispose(){if(query!=0)PdhCloseQuery(query);}
}
