using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using F=System.Windows.Forms;

namespace DrewOrbit;

// Real windows on real displays with different scaling. The app's own code reads, points, clicks and moves.
//   --arrange n only on a throwaway computer: sets the display to 1920x1080 with n% scaling
//   --window    the made-up program that is used as the target
//   --look      changes nothing and shows nothing: reads the displays of this PC, for a PC that is in use
//   --hidden    for a PC that is in use: reads the places and scaling of the displays (no picture of them, unless --pictures), then moves and presses made-up windows on a desktop nobody sees
//   (nothing)   everything
internal static class ManyDisplays{
    static int passed,failed;
    static void Say(string line){Console.WriteLine(line);Console.Out.Flush();}
    static bool Check(bool ok,string what){if(ok)passed++;else failed++;Say((ok?"PASS ":"FAIL ")+what);return ok;}

    // ---- what Windows itself says, read apart from the app
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Mode{
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;public ushort Spec,Driver,Size,Extra;public uint Fields;
        public int X,Y;public uint Orientation,Fixed;public short Color,Duplex,YRes,TT,Collate;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Form;public ushort Log;public uint Bits;public int W,H;public uint Flags,Hz,a,b,c,d,e,f,g,h;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Device{public int Size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Text;public uint State;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string? n,uint i,ref Device d,uint f);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettingsExW(string n,int i,ref Mode m,uint f);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string? n,ref Mode m,nint h,uint f,nint p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="ChangeDisplaySettingsExW")] static extern int Apply(string? n,nint m,nint h,uint f,nint p);
    [StructLayout(LayoutKind.Sequential)] struct Luid{public uint Low;public int High;}
    [StructLayout(LayoutKind.Sequential)] struct Header{public int Type,Size;public Luid Adapter;public uint Id;}
    [StructLayout(LayoutKind.Sequential)] struct ScaleGet{public Header H;public int Min,Now,Max;}
    [StructLayout(LayoutKind.Sequential)] struct ScaleSet{public Header H;public int Rel;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct SourceName{public Header H;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;}
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f,out uint p,out uint m);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f,ref uint p,byte[] paths,ref uint m,byte[] modes,nint z);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref ScaleGet g);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceName g);
    [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo(ref ScaleSet g);
    static readonly int[] Steps=[100,125,150,175,200,225,250,300,350,400,450,500];
    sealed record Real(string Name,Rectangle Box,bool Primary,int Percent,Header Source);
    static List<Real> Displays(){
        // Scaling, from the display settings and not from a window or a monitor handle.
        var scale=new Dictionary<string,(int,Header)>();
        GetDisplayConfigBufferSizes(2,out uint np,out uint nm);var paths=new byte[np*72];var modes=new byte[nm*64];
        int bad=QueryDisplayConfig(2,ref np,paths,ref nm,modes,0);if(bad!=0)throw new Exception("QueryDisplayConfig "+bad);
        for(int i=0;i<np;i++){
            var luid=new Luid{Low=BitConverter.ToUInt32(paths,i*72),High=BitConverter.ToInt32(paths,i*72+4)};uint id=BitConverter.ToUInt32(paths,i*72+8);
            var name=new SourceName{H=new(){Type=1,Size=Marshal.SizeOf<SourceName>(),Adapter=luid,Id=id}};DisplayConfigGetDeviceInfo(ref name);
            var get=new ScaleGet{H=new(){Type=-3,Size=Marshal.SizeOf<ScaleGet>(),Adapter=luid,Id=id}};
            int percent=DisplayConfigGetDeviceInfo(ref get)==0 && -get.Min+get.Now is >=0 and <12 and var at?Steps[at]:0;
            scale[name.Name]=(percent,get.H);
        }
        var list=new List<Real>();var d=new Device{Size=Marshal.SizeOf<Device>()};
        for(uint i=0;EnumDisplayDevicesW(null,i,ref d,0);i++){
            if((d.State&1)==0)continue;
            var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>()};if(!EnumDisplaySettingsExW(d.Name,-1,ref m,0))continue;
            var (p,source)=scale.GetValueOrDefault(d.Name);list.Add(new(d.Name,new(m.X,m.Y,m.W,m.H),(d.State&4)!=0,p,source));
        }
        return list;
    }

    static int Arrange(int percent){
        // One display is enough here: its size and its scaling change between the rounds.
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"){Say("Only for a throwaway GitHub computer.");return 1;}
        var main=Displays().First(d=>d.Primary);Say($"before: {main.Name} {main.Box} {main.Percent}%");
        var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>(),Fields=0x80000|0x100000,W=1920,H=1080};
        if(main.Box.Size!=new Size(1920,1080))Say("1920x1080: "+ChangeDisplaySettingsExW(main.Name,ref m,0,0,0));
        Thread.Sleep(1500);main=Displays().First(d=>d.Primary);
        var get=new ScaleGet{H=main.Source};DisplayConfigGetDeviceInfo(ref get);
        var set=new ScaleSet{H=main.Source with{Type=-4,Size=Marshal.SizeOf<ScaleSet>()},Rel=Math.Clamp(Array.IndexOf(Steps,percent)+get.Min,get.Min,get.Max)};
        Say($"{percent}%: {DisplayConfigSetDeviceInfo(ref set)}");
        Thread.Sleep(2500);main=Displays().First(d=>d.Primary);Say($"after: {main.Name} {main.Box} {main.Percent}%");
        return main.Percent==percent?0:1;
    }

    // ---- the made-up program
    [DllImport("user32.dll")] static extern nint SetThreadDpiAwarenessContext(nint c);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint z,int x,int y,int w,int t,uint f);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box r);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    internal static Rectangle Edges(nint h)=>GetWindowRect(h,out var r)?Rectangle.FromLTRB(r.L,r.T,r.R,r.B):Rectangle.Empty;
    static readonly Color[] Corners=[Color.Red,Color.Lime,Color.Blue,Color.Yellow];
    sealed class Target:F.Form{
        internal string Heard="";internal readonly F.Button Press;
        internal Target(string title){
            AutoScaleMode=F.AutoScaleMode.Dpi;Text=title;StartPosition=F.FormStartPosition.Manual;BackColor=Color.FromArgb(120,60,160);MinimumSize=new(300,220);
            var press=new F.Button{Text="Weekly report",AccessibleName="Weekly report",Size=new(150,40),Location=new(70,70),BackColor=Color.White};
            press.Click+=(_,_)=>Heard+="button;";Controls.Add(press);Press=press;
            MouseDown+=(_,_)=>{
                var old=SetThreadDpiAwarenessContext(-4);GetCursorPos(out var p);SetThreadDpiAwarenessContext(old);Heard+=$"at {p.X} {p.Y};";
            };
            Resize+=(_,_)=>Invalidate();
        }
        protected override void OnPaint(F.PaintEventArgs e){
            int s=DeviceDpi*36/96,w=ClientSize.Width,h=ClientSize.Height;
            var at=new Point[]{new(0,0),new(w-s,0),new(0,h-s),new(w-s,h-s)};
            for(int i=0;i<4;i++)using(var b=new SolidBrush(Corners[i]))e.Graphics.FillRectangle(b,at[i].X,at[i].Y,s,s);
        }
    }
    static void Window(){
        // Its own screen numbers must be the physical ones, whatever the window's own kind is.
        var kinds=new Dictionary<string,(nint Context,Target Form)>();
        foreach(var (kind,context) in new[]{("aware",-4),("system",-2),("unaware",-1)}){
            var old=SetThreadDpiAwarenessContext(context);var f=new Target("Garden "+kind);_=f.Handle;kinds[kind]=(context,f);SetThreadDpiAwarenessContext(old);
        }
        var ui=SynchronizationContext.Current??new F.WindowsFormsSynchronizationContext();
        new Thread(()=>{
            while(Console.ReadLine() is {} line){
                string answer="";
                ui.Send(_=>{
                    var a=line.Split(' ');var (context,f)=kinds[a[1]];
                    if(a[0]=="show"){
                        foreach(var k in kinds.Values)if(k.Form!=f)k.Form.Hide();
                        var old=SetThreadDpiAwarenessContext(context);f.Show();SetThreadDpiAwarenessContext(old);
                        var n=a[2..].Select(int.Parse).ToArray();
                        // Twice: the first move can change the size when the scaling changes.
                        for(int i=0;i<2;i++){SetWindowPos(f.Handle,-1,n[0],n[1],n[2],n[3],0x40);F.Application.DoEvents();}
                        SetWindowPos(f.Handle,-2,0,0,0,0,0x43);f.Activate();f.Heard="";answer=f.Handle.ToString();
                    }else if(a[0]=="heard")answer="."+f.Heard;
                    // Where the button really is, in the window's own units, and how many of them make an inch.
                    else if(a[0]=="button")answer=$"{f.Press.Left} {f.Press.Top} {f.Press.Width} {f.Press.Height} {f.DeviceDpi}";
                    else if(a[0]=="hide"){f.Hide();answer="ok";}
                },null);
                Console.WriteLine(answer);Console.Out.Flush();
            }
            Environment.Exit(0);
        }){IsBackground=true}.Start();
        F.Application.Run();
    }
    sealed class Child:IDisposable{
        readonly Process p=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--window"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!;
        internal string Ask(string line){p.StandardInput.WriteLine(line);var t=p.StandardOutput.ReadLineAsync();return t.Wait(8000) && t.Result!=null?t.Result:throw new Exception("No answer to "+line);}
        public void Dispose(){try{p.StandardInput.Close();if(!p.WaitForExit(2000))p.Kill();}catch(InvalidOperationException){}p.Dispose();}
    }

    // Keeps this program's own windows working while something else runs.
    static T Wait<T>(Task<T> job,int limit=20000){
        var clock=Stopwatch.StartNew();while(!job.IsCompleted && clock.ElapsedMilliseconds<limit){F.Application.DoEvents();Thread.Sleep(4);}
        return job.IsCompleted?job.GetAwaiter().GetResult():throw new TimeoutException();
    }
    static T Off<T>(Func<T> job)=>Wait(Task.Run(job));
    static void Rest(int ms){var c=Stopwatch.StartNew();while(c.ElapsedMilliseconds<ms){F.Application.DoEvents();Thread.Sleep(5);}}
    static Bitmap Picture(string text)=>new(new MemoryStream(Convert.FromBase64String(text)));
    static bool Near(Color a,Color b)=>Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)<150;
    // The middle of each colored corner, given the outside of the client area in the picture.
    static string Missing(Bitmap b,RectangleF client,float unit){
        float s=18*unit;PointF[] at=[new(client.Left+s,client.Top+s),new(client.Right-s,client.Top+s),new(client.Left+s,client.Bottom-s),new(client.Right-s,client.Bottom-s)];
        string[] names=["top left","top right","bottom left","bottom right"];
        return string.Join(", ",Enumerable.Range(0,4).Where(i=>{int x=(int)at[i].X,y=(int)at[i].Y;return x<0 || y<0 || x>=b.Width || y>=b.Height || !Near(b.GetPixel(x,y),Corners[i]);}).Select(i=>names[i]));
    }
    [DllImport("user32.dll")] static extern bool GetClientRect(nint h,out Box r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(nint h,ref Point p);
    static Rectangle Client(nint h){GetClientRect(h,out var r);var p=new Point();ClientToScreen(h,ref p);return new(p,new(r.R,r.B));}

    static void Look(){
        var real=Displays();var seen=Desktop.ReplyScreens();
        Check(real.Count==seen.Length,$"the app sees every display ({seen.Length} of {real.Count})");
        foreach(var d in real){
            var s=seen.FirstOrDefault(x=>x.Device==d.Name);string at=$"{d.Box.Width}x{d.Box.Height} at {d.Box.X},{d.Box.Y}, {d.Percent}%";
            Check(s!=null && s.Bounds==d.Box,$"{at}: the app has the same place and real size ({s?.Bounds})");
            Check(s!=null && Math.Abs(s.Scale*100-d.Percent)<1,$"{at}: the app has the same scaling ({s?.Scale*100:0}%)");
            if(s==null || noPictures)continue;
            var (image,_)=Wait(Desktop.FullView("read display "+s.Number,0,default));using var b=Picture(image);
            Check(b.Size==d.Box.Size,$"{at}: a picture of it has every pixel ({b.Width}x{b.Height})");
        }
        if(real.Count>1 && !noPictures){
            var (image,info)=Wait(Desktop.FullView("read all my screens",0,default));using var b=Picture(image);
            Check(real.Count>6 || info.Split("desktop origin").Length-1==real.Count,$"one picture has all {real.Count} displays");
        }
    }

    // ---- a desktop of its own, so that nothing shows and the keyboard and mouse stay with the person
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup{public int Size;public string? A,Desktop,Title;public int X,Y,W,H,Cols,Rows,Fill,Flags;public short Show,Bytes;public nint Extra,In,Out,Err;}
    [StructLayout(LayoutKind.Sequential)] struct Started{public nint Process,Thread;public int Pid,Tid;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateDesktopW(string name,nint device,nint mode,uint flags,uint access,nint security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(nint h);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcessW(string exe,StringBuilder line,nint a,nint b,bool inherit,uint flags,nint env,string? dir,ref Startup s,out Started p);
    static bool unseen,noPictures;
    static int Hidden(){
        string log=Path.Combine(Path.GetTempPath(),"many-displays-"+Guid.NewGuid().ToString("N")+".txt"),name="ManyDisplays"+Guid.NewGuid().ToString("N");
        nint desk=CreateDesktopW(name,0,0,0,0x1ff,0);if(desk==0){Say("Windows gave no hidden desktop.");return 1;}
        try{
            var s=new Startup{Size=Marshal.SizeOf<Startup>(),Desktop=name};string exe=Environment.ProcessPath!;
            if(!CreateProcessW(exe,new StringBuilder($"\"{exe}\" --unseen \"{log}\""),0,0,false,0x08000000,0,null,ref s,out var p)){Say("The hidden part did not start.");return 1;}
            using var run=Process.GetProcessById(p.Pid);if(!run.WaitForExit(240000)){run.Kill(true);Say("The hidden part took too long and was ended.");}
            string text=File.Exists(log)?File.ReadAllText(log):"";Say(text);return text.Contains("\nPASS ") && !text.Contains("\nFAIL")?0:1;
        }finally{CloseDesktop(desk);try{File.Delete(log);}catch(IOException){}}
    }
    static void All(){
        if(!unseen)Look();
        using var child=new Child();var screens=Desktop.ReplyScreens();
        string Of(Desktop.ReplyScreen s)=>$"{s.Scale*100:0}% at {s.Bounds.X},{s.Bounds.Y}";
        nint Show(string kind,Rectangle r){nint h=nint.Parse(child.Ask($"show {kind} {r.X} {r.Y} {r.Width} {r.Height}"));Rest(350);return h;}
        Rectangle Spot(Desktop.ReplyScreen s)=>new(s.Work.X+(int)(60*s.Scale),s.Work.Y+(int)(50*s.Scale),(int)(560*s.Scale),(int)(420*s.Scale));
        foreach(var s in screens)foreach(string kind in new[]{"aware","system","unaware"}){
            string at=$"{Of(s)}, a program that is {kind switch{"aware"=>"made for scaling","system"=>"half made for scaling",_=>"not made for scaling"}}";
            try{
                nint h=Show(kind,Spot(s));var client=Client(h);float unit=client.Width/(float)Math.Max(1,(Edges(h).Width/(float)s.Scale));
                unit=(float)s.Scale;
                Check(s.Bounds.Contains(client),$"{at}: the window is there ({client})");
                if(!unseen)using(var b=Picture(Wait(Desktop.FullView("read display "+s.Number,h,default)).image)){string gone=Missing(b,new(client.X-s.Bounds.X,client.Y-s.Bounds.Y,client.Width,client.Height),unit);Check(gone=="",$"{at}: seen at the right place in the picture of the display {(gone==""?"":"- not "+gone)}");}
                using(var b=Picture(Off(()=>Operator.Capture(h)))){
                    var edges=Edges(h);float f=b.Width/(float)edges.Width;
                    string gone=Missing(b,new((client.X-edges.X)*f,(client.Y-edges.Y)*f,client.Width*f,client.Height*f),unit*f);
                    Check(gone=="",$"{at}: the picture of the window alone is whole ({b.Width}x{b.Height} of {edges.Width}x{edges.Height}) {(gone==""?"":"- not "+gone)}");
                    if(gone!="" && Environment.GetEnvironmentVariable("SHOW")!=null)Say("  colors along the middle: "+string.Join(" ",Enumerable.Range(0,10).Select(i=>b.GetPixel(b.Width*i/10+2,b.Height*i/10+2).Name)));
                }
                // A named button, found and pressed the usual way.
                string how=Off(()=>{
                    var plan=Operator.Next(null!,"click weekly report",h,[],default).GetAwaiter().GetResult();if(plan.Action!="click")return plan.Action+" "+plan.Value;
                    Desktop.Describe(h,"click",plan.Value,0,0);Desktop.Execute(h,"click",plan.Value,0,0,default,true,expectedView:plan.View);return "";});
                Rest(250);string heard=child.Ask("heard "+kind);Check(how=="" && heard==".button;",$"{at}: “click weekly report” presses it once {(heard==".button;" && how==""?"":"- "+how+" "+heard)}");
                if(unseen)continue;
                // A place in a picture, as the vision model gives it: thousandths of the window. Three spots on the button.
                child.Ask($"show {kind} {Spot(s).X} {Spot(s).Y} {Spot(s).Width} {Spot(s).Height}");Rest(250);client=Client(h);
                var own=child.Ask("button "+kind).Split(' ').Select(double.Parse).ToArray();double real=kind=="unaware"?s.Scale:s.Scale*96/own[4];
                foreach(var (x,y) in new[]{(.1,.2),(.5,.5),(.9,.8)}.Select(q=>((own[0]+own[2]*q.Item1)*real,(own[1]+own[3]*q.Item2)*real))){
                    var e=Edges(h);int px=(int)Math.Round((client.X-e.X+x)*1000/e.Width),py=(int)Math.Round((client.Y-e.Y+y)*1000/e.Height);string before=child.Ask("heard "+kind);
                    how=Off(()=>{Desktop.Inspect(h);string id=Desktop.GroundPoint(h,px,py,"click weekly report");if(id=="")return "no control there";Desktop.Execute(h,"click",id,0,0,default,true);return "";});
                    Rest(250);heard=child.Ask("heard "+kind)[before.Length..];
                    Check(heard=="button;",$"{at}: a click at {px},{py} of the picture presses the button there {(heard=="button;"?"":"- "+how+" "+heard)}");
                }
            }catch(Exception e){Check(false,$"{at}: {e.GetType().Name} {e.Message}");}
        }
        child.Ask("hide aware");child.Ask("hide system");child.Ask("hide unaware");

        // Moving a window from each display to each other one, by number.
        foreach(string kind in new[]{"aware","unaware"})foreach(var from in screens)foreach(var to in screens.Where(t=>t!=from)){
            string at=$"{kind}, {Of(from)} to {Of(to)}";
            try{
                // Large, so that a window that grows with the scaling would not fit.
                var big=new Rectangle(from.Work.X+from.Work.Width/20,from.Work.Y+from.Work.Height/20,from.Work.Width*8/10,from.Work.Height*8/10);
                nint h=Show(kind,big);var before=Edges(h);string said=Off(()=>Desktop.Place(h,"move it to display "+to.Number,default));Rest(300);var now=Edges(h);
                var room=to.Work;room.Inflate(12,12);
                Check(said=="Moved to display "+to.Number+".","moved: "+at+" - "+said);
                Check(room.Contains(now),$"all of it is on the display: {at} - {now.Width}x{now.Height} at {now.X},{now.Y} in {to.Work.Width}x{to.Work.Height} at {to.Work.X},{to.Work.Y}");
                double grown=now.Width/to.Scale/(before.Width/from.Scale);bool limited=now.Width>=to.Work.Width*.9;
                Check(limited || grown is >.85 and <1.18,$"it looks as large as before: {at} - {grown:0.00}");
            }catch(Exception e){Check(false,$"{at}: {e.GetType().Name} {e.Message}");}
        }
        child.Ask("hide aware");child.Ask("hide unaware");

        if(unseen)return;
        // Godview's own drawings: the arrow, a label, the marking arrow, the caption and the floating answer.
        using var arrow=new OrbitPointer();
        foreach(var s in screens){
            string at=Of(s);var want=new Point(s.Work.X+s.Work.Width/3,s.Work.Y+s.Work.Height/3);
            try{
                arrow.Track(want,true);Rest(60);var a=Edges(arrow.Handle);
                Check(Math.Abs(a.X+2*s.Scale-want.X)<=1 && Math.Abs(a.Y+2*s.Scale-want.Y)<=1 && Math.Abs(a.Width-23*s.Scale)<=1.5,$"{at}: the arrow's tip is on the spot, and it is as large as elsewhere ({a})");
            }catch(Exception e){Check(false,$"{at}: arrow {e.GetType().Name} {e.Message}");}
            try{
                using var guide=GuideOverlay.Create(new Rectangle(want,new(120,30)),"Weekly report")!;guide.Show();Rest(120);var g=Edges(guide.Handle);
                Check(s.Bounds.Contains(g),$"{at}: the marking arrow stays on this display ({g})");
                double tall=g.Height/s.Scale;Say($"     {at}: the marking arrow's frame looks {g.Width/s.Scale:0}x{tall:0}");guide.Close();
            }catch(Exception e){Check(false,$"{at}: marking arrow {e.GetType().Name} {e.Message}");}
            try{
                nint h=Show("aware",Spot(s));using var words=new FollowCaption();words.Present("Opening the weekly report",1,h);Rest(120);var c=Edges(words.Handle);
                Check(s.Work.Contains(c) && Math.Abs(c.X+c.Width/2-(s.Work.X+s.Work.Width/2))<=2,$"{at}: the caption is low in the middle of the display you work on ({c})");
                Say($"     {at}: the caption looks {c.Width/s.Scale:0}x{c.Height/s.Scale:0}");child.Ask("hide aware");
            }catch(Exception e){Check(false,$"{at}: caption {e.GetType().Name} {e.Message}");}
            try{
                using var reply=new FloatingReply(()=>true);
                bool up=reply.Show("The weekly report is ready. It has four pages and one table.",new(s.Work,s.Scale,null,[],[],want),true);Rest(500);var r=reply.Where??Rectangle.Empty;
                Check(up && s.Work.Contains(r),$"{at}: the floating answer is on this display ({r}), and looks {r.Width/s.Scale:0}x{r.Height/s.Scale:0}");reply.Drop();
            }catch(Exception e){Check(false,$"{at}: floating answer {e.GetType().Name} {e.Message}");}
        }
    }
    [STAThread] static int Main(string[] args){
        if(args.Contains("--window")){Window();return 0;}
        if(args.Contains("--hidden")){noPictures=!args.Contains("--pictures");F.Application.EnableVisualStyles();Desktop.Pace=PointerPace.Fast;AppPaths.UseIsolatedLocalDataRoot(Path.Combine(Path.GetTempPath(),"many-displays-none"));Look();int seen=failed;Say($"{passed} checks of the displays, {failed} failed. Now the hidden part.");return Hidden()+seen;}
        if(args.Contains("--unseen")){unseen=true;Console.SetOut(new StreamWriter(args[^1]){AutoFlush=true});}
        if(args.Contains("--arrange"))return Arrange(int.Parse(args[^1]));
        F.Application.EnableVisualStyles();SynchronizationContext.SetSynchronizationContext(null);
        AppPaths.UseIsolatedLocalDataRoot(Path.Combine(Path.GetTempPath(),"many-displays-"+Guid.NewGuid().ToString("N")));
        Desktop.Pace=PointerPace.Fast;
        try{if(args.Contains("--look"))Look();else All();}catch(Exception e){Check(false,"stopped: "+e);}
        Say($"{(failed==0?"PASS":"FAILED")} {passed} checks on {F.Screen.AllScreens.Length} displays, {failed} failed");
        return failed==0?0:1;
    }
}
