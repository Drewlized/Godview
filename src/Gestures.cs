using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace DrewOrbit;

internal record HandFrame(long Time, double Aspect, Point[] Points)
{
    public static HandFrame Parse(string line)
    {
        using var json = JsonDocument.Parse(line);
        var obj = json.RootElement;
        double aspect = obj[1].GetDouble();
        var pts = obj[2].EnumerateArray().Select(p => new Point(p[0].GetDouble(),p[1].GetDouble())).ToArray();
        if (pts.Length is not (0 or 21) || !(aspect is >0.1 and <10) ||
            pts.Any(p => !(p.X is >= -1 and <= 2 && p.Y is >= -1 and <= 2))) throw new InvalidDataException();
        return new(obj[0].GetInt64(), aspect, pts);
    }
}

internal record Motion(string State, Point? Move = null, bool Click = false, int Scroll = 0, double Hold = 0);

// Pure state machine shared by the local preview and active control. It has no OS access.
internal sealed class GestureFilter
{
    long last, pointed, pinched, clicked = -2000, scrolled, lastPoint;
    double? scrollY;
    Point? cursor;
    bool ready;

    internal static Point Direction(Point p,bool x,bool y)=>new(x?1-p.X:p.X,y?1-p.Y:p.Y);
    public static Rect Zone(double span) => new(.5-span/2, .39-span*.41, span, span*.82);
    public void Reset()
    {
        last = pointed = pinched = lastPoint = 0;
        cursor = null;
        scrollY = null;
        ready = false;
    }

    public Motion Step(HandFrame frame, double reach)
    {
        var p = frame.Points;
        long t = frame.Time;
        if (p.Length != 21) { Reset(); return new("Show one hand"); }
        if (t <= last || t - last > 220) Reset();
        long dt = Math.Clamp(t-last, 10, 90);
        last = t;
        double D(int a, int b) => new Vector((p[a].X-p[b].X)*frame.Aspect, p[a].Y-p[b].Y).Length;
        double palm = Math.Max(D(0,9), D(5,17));
        if (palm < .095 || p[8].X is <0 or >1 || p[8].Y is <0 or >1)
        { Reset(); return new("Center your hand"); }
        bool Up(int i) => D(0,i) > D(0,i-2) + palm*.17 && D(i,i-3) > palm*.48;
        bool index = Up(8), middle = Up(12), other = Up(16) || Up(20);
        double gap = D(4,8)/palm;
        if (!other && index && middle && gap > .5)
        {
            pinched = pointed = 0; ready = false; cursor = null;
            double y = (p[8].Y+p[12].Y)/2;
            scrollY ??= y;
            double distance = scrollY.Value-y;
            if (Math.Abs(distance) > .042 && t-scrolled >= 100)
            {
                scrollY = y; scrolled = t;
                return new(distance > 0 ? "Scroll up" : "Scroll down", Scroll: Math.Sign(distance));
            }
            return new("Two fingers · scroll");
        }
        scrollY = null;
        if (other || middle) { Reset(); return new("Resting · point to move"); }
        if (ready && gap < (pinched==0?.36:.45) && (pinched != 0 || t-lastPoint < 450))
        {
            if (pinched == 0) pinched = t;
            double held = (t-pinched)/230d;
            if (held < 1) return new("Hold pinch", Hold: held);
            clicked = t; ready = false; pointed = pinched = 0;
            return new("Click · separate fingers", Click: true, Hold: 1);
        }
        pinched = 0;
        if (!index || gap < .43)
        {
            if (!ready || t-lastPoint >= 450) { ready = false; pointed = 0; }
            return new("Extend index finger");
        }
        var zone = Zone(reach);
        var target = new Point(Math.Clamp((p[8].X-zone.X)/zone.Width,0,1),Math.Clamp((p[8].Y-zone.Y)/zone.Height,0,1));
        if (cursor is Point prior && (target-prior).Length > .38) { Reset(); return new("Reacquiring hand"); }
        cursor ??= target;
        if (pointed == 0) pointed = t;
        lastPoint = t;
        var delta = target-cursor.Value;
        if (delta.Length > .0038)
            cursor += delta * (1-Math.Exp(-dt * Math.Clamp(.006 + .22*delta.Length,.006,.048)));
        if (t-pointed < 90) return new("Steady your hand");
        ready = t-pointed > 260 && t-clicked > 560;
        return new(ready ? "Pointing · pinch ready" : "Pointing", Move: cursor);
    }
}

public sealed class Gestures : Window
{
    static SolidColorBrush Ink(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    static readonly Brush Aqua = Ink("#78E6F5"), White = Ink("#F3FAFF"), Soft = Ink("#A6B9CA"),
        Amber = Ink("#FFCA82"), Dark = Ink("#080D15"), PanelFill = Ink("#111E2B");
    const int Hotkey = 0x4A9;
    readonly ComboBox devices = new(){Width=276,Height=34,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(9,3,6,3)};
    readonly Button power = ButtonOf("Enable camera",true), arm = ButtonOf("Start control",false);
    readonly Slider reach = new(){Minimum=.42,Maximum=.84,Value=.64,Width=165,VerticalAlignment=VerticalAlignment.Center};
    readonly TextBlock status = Label("Camera off",15,White), indicator = Label("OFFLINE",11,Soft);
    readonly TextBlock hint = Label("Preview first. Mouse control stays off until you start it.",13,Soft);
    readonly HandView display = new(){Height=210};
    readonly CheckBox flipX=new(){Content="Reverse X",Foreground=White,IsChecked=false,Margin=new Thickness(0,5,16,2)}, flipY=new(){Content="Reverse Y",Foreground=White,IsChecked=false,Margin=new Thickness(0,5,16,2)},drag=new(){Content="Pinch to drag",Foreground=White,Margin=new Thickness(0,5,0,2)};
    readonly ComboBox monitor=new(){Width=245,Height=30};
    GestureDisplay[] panels=[];
    string? selectedDisplay;
    bool updatingDisplays;
    long nextLayoutCheck;
    static readonly string DirectionFile=Path.Combine(AppPaths.LocalDataRoot,"Drew Orbit","hand-direction.json");
    static GestureDisplay[] ReadDisplays()=>GestureDisplayLayout.Order(System.Windows.Forms.Screen.AllScreens
        .Select(s=>new GestureDisplay(s.DeviceName,s.Bounds,s.Primary)).ToArray());
    void RefreshDisplays()
    {
        updatingDisplays=true;
        try{
            panels=ReadDisplays();
            if(selectedDisplay==null)selectedDisplay=panels.FirstOrDefault(p=>p.Primary)?.Device;
            monitor.ItemsSource=panels.Select(s=>s.Device.Split('\\').Last()+"   "+s.Bounds.Width+" × "+s.Bounds.Height+(s.Primary?"   Main":"")).ToArray();
            monitor.SelectedIndex=GestureDisplayLayout.Find(panels,selectedDisplay);
        }finally{updatingDisplays=false;}
    }
    void SaveDirections()
    {
        try{File.WriteAllText(DirectionFile,JsonSerializer.Serialize(new GesturePreferences(flipX.IsChecked==true,flipY.IsChecked==true,selectedDisplay)));}catch{}
    }
    bool heldDown;
    Point? pinchOrigin,dragOffset;
    Point? eased;
    void DropDrag(){
        if(heldDown)SendInput(1,[new Mouse(4)],40);
        heldDown=false;pinchOrigin=dragOffset=eased=null;
    }
    readonly GestureFilter filter = new();
    readonly DispatcherTimer timer = new(){Interval=TimeSpan.FromMilliseconds(20)};
    Process? worker;
    HandFrame? pending;
    long started, lastFrame;
    bool registered, active;
    IntPtr hwnd;
    HwndSource? source;
    NativePoint? sent;

    static TextBlock Label(string text,double size,Brush color) => new()
    {
        Text=text,Foreground=color,FontSize=size,VerticalAlignment=VerticalAlignment.Center,
        TextWrapping=TextWrapping.Wrap,FontFamily=new FontFamily("Segoe UI")
    };

    static Button ButtonOf(string text,bool accent)
    {
        var b = new Button {Content=text,Foreground=accent?Dark:White,Background=accent?Aqua:PanelFill,
            FontSize=14,FontWeight=FontWeights.SemiBold,Height=40,Width=201,Cursor=Cursors.Hand,
            BorderThickness=new Thickness(0),Padding=new Thickness(10,3,10,3)};
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(BackgroundProperty));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        border.AppendChild(content); template.VisualTree=border; b.Template=template;
        void Visual() => b.Opacity=!b.IsEnabled?.4:b.IsMouseOver?.82:1;
        b.MouseEnter+=(_,_)=>Visual(); b.MouseLeave+=(_,_)=>Visual(); b.IsEnabledChanged+=(_,_)=>Visual();
        return b;
    }

    public Gestures()
    {
        Title="Godview  ·  Hand control";
        Background=Dark; Foreground=White; WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=480; Height=Math.Min(795,SystemParameters.WorkArea.Height-12);
        ResizeMode=ResizeMode.CanMinimize; ShowInTaskbar=true; Topmost=false;
        var stack = new StackPanel {Margin=new Thickness(23,18,23,18)};
        Content = new ScrollViewer { Content=stack, VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        void Row(FrameworkElement left,FrameworkElement right,double above)
        {
            var row=new DockPanel{Margin=new Thickness(0,above,0,0)};
            DockPanel.SetDock(right,Dock.Right); row.Children.Add(right); row.Children.Add(left); stack.Children.Add(row);
        }
        Row(Label("O R B I T     /     H A N D   C O N T R O L",11,Aqua),indicator,0);
        var title = Label("Hand control",27,White); title.FontWeight=FontWeights.SemiBold;
        title.Margin=new Thickness(0,6,0,0); stack.Children.Add(title);
        Row(Label("Camera",14,Soft),devices,13);
        stack.Children.Add(new Border{Background=PanelFill,CornerRadius=new CornerRadius(14),
            Margin=new Thickness(0,14,0,0),Child=display});
        Row(status,Label("LOCAL ONLY",10,Aqua),9);
        hint.Margin=new Thickness(0,4,0,0); hint.MinHeight=35; stack.Children.Add(hint);
        Row(Label("Hand travel   ·   small to large",13,Soft),reach,6);
        reach.ToolTip="The dotted rectangle maps to the selected display. Move left for less hand travel.";
        var axes=new StackPanel{Orientation=Orientation.Horizontal};axes.Children.Add(flipX);axes.Children.Add(flipY);axes.Children.Add(drag);stack.Children.Add(axes);
        bool migrated=false;
        try{
            string json=File.ReadAllText(DirectionFile);
            using var document=JsonDocument.Parse(json);
            if(document.RootElement.ValueKind==JsonValueKind.Array){
                var a=JsonSerializer.Deserialize<int[]>(json);
                var legacy=System.Windows.Forms.Screen.AllScreens.OrderBy(s=>s.Bounds.Left).ToArray();
                if(a?.Length==3){flipX.IsChecked=a[0]==1;flipY.IsChecked=a[1]==1;if(a[2]>=0 && a[2]<legacy.Length){selectedDisplay=legacy[a[2]].DeviceName;migrated=true;}}
            }else if(JsonSerializer.Deserialize<GesturePreferences>(json) is {} p){
                flipX.IsChecked=p.FlipX;flipY.IsChecked=p.FlipY;selectedDisplay=p.Display;
            }
        }catch{}
        RefreshDisplays();
        if(migrated)SaveDirections();
        void Adjust(){
            DropDrag();filter.Reset();sent=null;
            if(active)SetControl(false);
            SaveDirections();
        }
        monitor.SelectionChanged+=(_,_)=>{
            if(updatingDisplays || monitor.SelectedIndex<0 || monitor.SelectedIndex>=panels.Length)return;
            selectedDisplay=panels[monitor.SelectedIndex].Device;Adjust();
        };foreach(var option in new[]{flipX,flipY,drag})option.Click+=(_,_)=>Adjust();
        Row(Label("Display",13,Soft),monitor,6);
        var help=Label("Point with one finger. Pinch briefly to click. In drag mode, hold the pinch to move and release to drop. Use two fingers to scroll. Toggle X or Y if motion is reversed.",13,Soft);
        help.Margin=new Thickness(0,11,0,0); stack.Children.Add(help);
        Row(power,arm,15);
        Row(Label("Stop immediately",13,Soft),Label("Ctrl  +  Alt  +  K",13,Amber),12);
        arm.IsEnabled=false;
        power.Click+=(_,_)=> { if(worker==null) Start(); else Stop("Camera off"); };
        arm.Click+=(_,_)=>SetControl(!active);
        reach.ValueChanged+=(_,_)=>{display.Span=reach.Value;display.InvalidateVisual(); filter.Reset();sent=null;};
        timer.Tick+=(_,_)=>Tick();
        SourceInitialized+=(_,_)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            source=HwndSource.FromHwnd(hwnd); source?.AddHook(Hook);
            int dark=1; DwmSetWindowAttribute(hwnd,20,ref dark,4);
        };
        Loaded+=(_,_)=>{
            var names=DeviceNames();
            if (names.Count==0) names.AddRange(["Camera 1","Camera 2","Camera 3","Camera 4"]);
            devices.ItemsSource=names; devices.SelectedIndex=0;
        };
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){if(worker!=null)Stop("Camera off");else Close();e.Handled=true;}};
        Closing+=(_,_)=>Stop("Camera off");
        Closed+=(_,_)=>source?.RemoveHook(Hook);
    }

    IntPtr Hook(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled)
    {
        if(msg==0x0312 && wp.ToInt32()==Hotkey) { Stop("Stopped by shortcut"); handled=true; }
        return IntPtr.Zero;
    }

    void SetControl(bool enabled)
    {
        bool displayChanged=false;
        if(enabled && (!GestureDisplayLayout.Same(panels,ReadDisplays()) || GestureDisplayLayout.Find(panels,selectedDisplay)<0)){
            RefreshDisplays();enabled=false;displayChanged=true;
        }
        DropDrag();active=enabled && registered && worker!=null && lastFrame>0;
        sent=null; filter.Reset(); pending=null;
        arm.Content=active?"Pause control":"Start control";
        indicator.Text=active?"CONTROL ON":"PREVIEW";
        indicator.Foreground=active?Amber:Aqua;
        hint.Text=active?"Selected display active. Minimize this window to work. "+Edition.CameraLabel+" turns off the camera.":"Preview only. Place your fingertip inside the dotted area and adjust hand travel.";
        if(displayChanged)hint.Text="Choose an available display before starting control.";
    }

    void Start()
    {
        try
        {
            if (devices.SelectedIndex < 0) return;
            registered=RegisterHotKey(hwnd,Hotkey,0x4003,Edition.CameraKey);
            if(!registered) { Stop("Shortcut unavailable",Edition.CameraLabel+" is in use. Free it before enabling the camera."); return; }
            string dir=Path.Combine(AppContext.BaseDirectory,"camera");
            var info=new ProcessStartInfo(Path.Combine(dir,@"runtime\python.exe"))
            {
                WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            info.ArgumentList.Add("-B");info.ArgumentList.Add("-u");
            info.ArgumentList.Add(Path.Combine(dir,"tracker.py"));info.ArgumentList.Add(devices.SelectedIndex.ToString());
            worker=Process.Start(info) ?? throw new IOException();
            worker.BeginErrorReadLine();
            devices.IsEnabled=false; power.Content="Stop camera"; power.Background=Amber;
            started=Environment.TickCount64; lastFrame=0;
            SetControl(false); status.Text="Starting camera…";
            timer.Start(); _=ReadFrames(worker);
        }
        catch(Exception) { Stop("Couldn’t start camera","Check the camera folder and Windows camera privacy settings."); }
    }

    async Task ReadFrames(Process proc)
    {
        string reason="Camera disconnected";
        try
        {
            while(await proc.StandardOutput.ReadLineAsync().ConfigureAwait(false) is string line)
            {
                if(line=="unavailable"){reason="Camera unavailable";break;}
                if(line=="disconnected")break;
                var frame=HandFrame.Parse(line);
                if(!ReferenceEquals(Volatile.Read(ref worker),proc)) return;
                Interlocked.Exchange(ref pending,frame);
            }
        }
        catch(Exception) { reason="Tracking stopped"; }
        if(!Dispatcher.HasShutdownStarted) _=Dispatcher.BeginInvoke(new Action(()=>{
            if(ReferenceEquals(worker,proc)) Stop(reason,"Try another camera, close other camera apps or check Windows camera permissions.");
        }));
    }

    void Stop(string text,string? explanation=null)
    {
        DropDrag();active=false; timer.Stop();
        var old=Interlocked.Exchange(ref worker,null);
        if(registered){UnregisterHotKey(hwnd,Hotkey);registered=false;}
        if(old!=null)
        {
            try{old.StandardInput.Close();}catch(Exception){}
            try{if(!old.HasExited)old.Kill();}catch(Exception){}
            old.Dispose();
        }
        filter.Reset(); sent=null; pending=null; lastFrame=0;
        devices.IsEnabled=true; power.Content="Enable camera"; power.Background=Aqua; arm.Content="Start control"; arm.IsEnabled=false;
        indicator.Text="OFFLINE"; indicator.Foreground=Soft; status.Text=text;
        hint.Text=explanation??"Preview first. Mouse control stays off until you start it.";
        display.Frame=null;display.InvalidateVisual();
    }

    void Tick()
    {
        var frame=Interlocked.Exchange(ref pending,null);
        long now=Environment.TickCount64;
        if(active || now>=nextLayoutCheck){
            nextLayoutCheck=now+500;
            if(!GestureDisplayLayout.Same(panels,ReadDisplays())){
                SetControl(false);RefreshDisplays();
                status.Text="Display layout changed";
                hint.Text="Control paused. Review the display selection before starting again.";
                return;
            }
        }
        if(frame==null || frame.Time<started || now-frame.Time>230)
        {
            if(lastFrame!=0 && now-lastFrame>250) { DropDrag();filter.Reset();sent=null;display.Frame=null;display.InvalidateVisual();status.Text="Waiting for camera"; }
            if((lastFrame==0 && now-started>15000) || (lastFrame!=0 && now-lastFrame>3000))
                Stop("Camera timed out","The camera stopped sending frames. Try a different device.");
            return;
        }
        lastFrame=frame.Time; arm.IsEnabled=true;
        frame=frame with{Points=frame.Points.Select(p=>GestureFilter.Direction(p,flipX.IsChecked==true,flipY.IsChecked==true)).ToArray()};
        var motion=filter.Step(frame,reach.Value);
        status.Text=motion.State; display.Frame=frame;display.Hold=motion.Hold;display.InvalidateVisual();
        if(!active || frame.Points.Length==0){DropDrag();sent=null;return;}
        if(new[]{1,2,4,16,17,18,91,92}.Any(k=>(k!=1||!heldDown)&&GetAsyncKeyState(k)<0)){DropDrag();sent=null;filter.Reset();return;}
        int displayIndex=GestureDisplayLayout.Find(panels,selectedDisplay);
        if(displayIndex<0){SetControl(false);return;}
        var bounds=panels[displayIndex].Bounds;
        if(heldDown && pinchOrigin is Point start && dragOffset is Point origin){
            var pts=frame.Points;
            double D(int a,int b)=>new Vector((pts[a].X-pts[b].X)*frame.Aspect,pts[a].Y-pts[b].Y).Length;
            if(D(4,8)>.50*Math.Max(D(0,9),D(5,17)) || (pts[8]-start).Length>.65){DropDrag();filter.Reset();sent=null;return;}
            var z=GestureFilter.Zone(reach.Value);
            motion=new("Dragging",Move:new Point(Math.Clamp(origin.X+(pts[8].X-start.X)/z.Width,0,1),Math.Clamp(origin.Y+(pts[8].Y-start.Y)/z.Height,0,1)));
            status.Text="Dragging · release to drop";
        }
        if(motion.Move is Point p)
        {
            if(eased is Point prev)p=prev+(p-prev)*Math.Clamp(.38+(p-prev).Length*5,.38,.94);
            eased=p;
            int x=bounds.Left+(int)Math.Round(p.X*(bounds.Width-1)), y=bounds.Top+(int)Math.Round(p.Y*(bounds.Height-1));
            if(SetCursorPos(x,y)) sent=new NativePoint{X=x,Y=y}; else sent=null;
        }
        if(motion.Click && sent is NativePoint pos && GetCursorPos(out var actual) && Math.Abs(actual.X-pos.X)<8 && Math.Abs(actual.Y-pos.Y)<8)
        {
            if(drag.IsChecked==true && eased!=null){
                if(SendInput(1,[new Mouse(2)],40)==1){heldDown=true;pinchOrigin=frame.Points[8];dragOffset=eased;}
                return;
            }
            Mouse[] pair=[new(2),new(4)];
            if(SendInput(2,pair,40)!=2) Stop("Click blocked");
            sent=null;
        }
        if(motion.Scroll!=0 && SendInput(1,[new Mouse(0x800,motion.Scroll*120)],40)!=1) Stop("Scroll blocked");
    }

    sealed class HandView : FrameworkElement
    {
        public HandFrame? Frame;
        public double Span=.64, Hold;
        static readonly int[][] Bones=[[0,1,2,3,4],[0,5,6,7,8],[5,9,10,11,12],[9,13,14,15,16],[13,17,18,19,20],[17,0]];
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),13,13));
            for(double x=12;x<w;x+=17) for(double y=11;y<h;y+=17) dc.DrawEllipse(Dot,null,new Point(x,y),.9,.9);
            var zone=GestureFilter.Zone(Span);
            double aspect=Frame?.Aspect??1.6;
            double width=Math.Min(w,h*aspect),height=width/aspect;
            Point Map(Point p)=>new((w-width)/2+p.X*width,(h-height)/2+p.Y*height);
            var region=new Rect(Map(zone.TopLeft),Map(zone.BottomRight));
            dc.DrawRoundedRectangle(null,new Pen(Guide,1.25){DashStyle=DashStyles.Dash},region,9,9);
            if(Frame?.Points is {Length:21} hand)
            {
                foreach(var path in Bones)
                    for(int i=1;i<path.Length;i++)dc.DrawLine(Link,Map(hand[path[i-1]]),Map(hand[path[i]]));
                foreach(var p in hand)dc.DrawEllipse(Aqua,null,Map(p),2.5,2.5);
                var tip=Map(hand[8]);
                dc.DrawEllipse(null,new Pen(Hold>0?Amber:Aqua,2),tip,9+Hold*9,9+Hold*9);
                dc.DrawEllipse(White,null,tip,4,4);
            }
            else
            {
                var center = new Point(w/2,region.Y+region.Height/2);
                dc.DrawEllipse(null,Link,center,22,22);dc.DrawEllipse(Guide,null,center,7,7);
                dc.DrawEllipse(null,new Pen(Guide,1),center,30,30);
            }
            dc.Pop();
        }
        static readonly Brush Dot=Ink("#304155"), Guide=Ink("#487B8D");
        static readonly Pen Link=new(Ink("#69C7D8"),2);
    }

    // DirectShow enumeration reads friendly names without opening a capture stream.
    static List<string> DeviceNames()
    {
        List<string> names=[];
        IDevices? devices=null; IEnumMoniker? list=null;
        try
        {
            devices=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("62BE5D10-60EB-11D0-BD3B-00A0C911CE86"))!)!;
            var video=new Guid("860BB310-5D01-11D0-BD3B-00A0C911CE86");
            if(devices.CreateClassEnumerator(ref video,out list,0)!=0 || list==null)return names;
            var next=new IMoniker[1];
            while(names.Count<128 && list.Next(1,next,IntPtr.Zero)==0)
            {
                object? storage=null;
                try
                {
                    var id=typeof(IBag).GUID;next[0].BindToStorage(null!,null!,ref id,out storage);
                    ((IBag)storage).Read("FriendlyName",out object name,IntPtr.Zero);
                    names.Add($"{names.Count+1}  ·  {name}");
                }
                catch(Exception){names.Add($"Camera {names.Count+1}");}
                finally{if(storage!=null)Marshal.ReleaseComObject(storage);Marshal.ReleaseComObject(next[0]);}
            }
        }
        catch(Exception){}
        finally{if(list!=null)Marshal.ReleaseComObject(list);if(devices!=null)Marshal.ReleaseComObject(devices);}
        return names;
    }
    [ComImport,Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices{[PreserveSig]int CreateClassEnumerator(ref Guid cls,out IEnumMoniker list,uint flags);}
    [ComImport,Guid("55272A00-42CB-11CE-8135-00AA004BB851"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBag{void Read([MarshalAs(UnmanagedType.LPWStr)]string property,[MarshalAs(UnmanagedType.Struct)]out object value,IntPtr error);}
    [StructLayout(LayoutKind.Sequential)] struct NativePoint{public int X,Y;}
    [StructLayout(LayoutKind.Explicit,Size=40)] struct Mouse(int flags,int data=0)
    {
        [FieldOffset(16)]public int Data=data;
        [FieldOffset(20)]public int Flags=flags;
    }
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")]static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")]static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")]static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern uint SendInput(uint count,Mouse[] inputs,int size);
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int size);
}

