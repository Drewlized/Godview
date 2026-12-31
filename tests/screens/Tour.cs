using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using F=System.Windows.Forms;
using Point=System.Drawing.Point;

namespace DrewOrbit;

// Opens everything of Godview that one can see, on every display, takes pictures of the real screen and checks places and words.
//   --arrange "2560x1440@150;1024x768@100"   the main display first, the others to its left. Only on a throwaway computer.
//   --reduce / --contrast                    switches Windows' animations off / high contrast on. Only there too.
//   --tour <folder> <name>                   the pictures and report.txt
static class ScreenTour{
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
    [StructLayout(LayoutKind.Sequential)] struct Contrast{public int Size,Flags;public nint Scheme;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SystemParametersInfoW(uint a,uint n,ref Contrast c,uint f);
    [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint a,uint n,nint v,uint f);
    static readonly int[] Steps=[100,125,150,175,200,225,250,300,350,400,450,500];
    static void Say(string s){Console.WriteLine(s);Console.Out.Flush();}

    static List<(string Name,string Text,uint State)> Devices(){
        var all=new List<(string,string,uint)>();var d=new Device{Size=Marshal.SizeOf<Device>()};
        for(uint i=0;EnumDisplayDevicesW(null,i,ref d,0);i++)all.Add((d.Name,d.Text,d.State));return all;
    }
    static bool Has(string name,int w,int h){
        var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>()};for(int i=0;EnumDisplaySettingsExW(name,i,ref m,0);i++)if(m.W==w && m.H==h)return true;return false;
    }
    static Dictionary<string,Header> Sources(){
        var all=new Dictionary<string,Header>();GetDisplayConfigBufferSizes(2,out uint np,out uint nm);var paths=new byte[np*72];var modes=new byte[nm*64];
        if(QueryDisplayConfig(2,ref np,paths,ref nm,modes,0)!=0)return all;
        for(int i=0;i<np;i++){
            var luid=new Luid{Low=BitConverter.ToUInt32(paths,i*72),High=BitConverter.ToInt32(paths,i*72+4)};uint id=BitConverter.ToUInt32(paths,i*72+8);
            var name=new SourceName{H=new(){Type=1,Size=Marshal.SizeOf<SourceName>(),Adapter=luid,Id=id}};DisplayConfigGetDeviceInfo(ref name);all[name.Name]=name.H;
        }
        return all;
    }
    static int Arrange(string wanted){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"){Say("Only for a throwaway GitHub computer.");return 1;}
        var list=wanted.Split(';').Select(p=>Regex.Match(p,@"^(\d+)x(\d+)@(\d+)$")).Select(m=>(W:int.Parse(m.Groups[1].Value),H:int.Parse(m.Groups[2].Value),Percent:int.Parse(m.Groups[3].Value))).ToArray();
        var free=Devices().Where(d=>(d.State&8)==0).Select(d=>d.Name).ToList();foreach(var d in Devices())Say($"{d.Name} {d.Text} {d.State:x}");
        var chosen=new List<string>();
        foreach(var w in list.OrderByDescending(w=>w.W)){var name=free.FirstOrDefault(n=>Has(n,w.W,w.H));if(name==null){Say($"No display can show {w.W}x{w.H}");return 1;}free.Remove(name);chosen.Add(name);}
        var order=list.OrderByDescending(w=>w.W).ToList();int left=0;
        for(int i=0;i<list.Length;i++){
            int at=order.IndexOf(list[i]);order[at]=(-1,-1,-1);string name=chosen[at];if(i>0)left-=list[i].W;
            var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>(),Fields=0x20|0x80000|0x100000,X=left,Y=i==0?0:Math.Max(0,(list[0].H-list[i].H)/2),W=list[i].W,H=list[i].H};
            Say($"{name} {list[i].W}x{list[i].H} at {left}: "+ChangeDisplaySettingsExW(name,ref m,0,i==0?0x10000011u:0x10000001u,0));
        }
        // The others go dark.
        foreach(var n in free){var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>(),Fields=0x20|0x80000|0x100000};ChangeDisplaySettingsExW(n,ref m,0,0x10000001,0);}
        Say("applied: "+Apply(null,0,0,0,0));Thread.Sleep(3000);
        order=list.OrderByDescending(w=>w.W).ToList();var sources=Sources();bool good=true;
        for(int i=0;i<list.Length;i++){
            int at=order.IndexOf(list[i]);order[at]=(-1,-1,-1);
            if(!sources.TryGetValue(chosen[at],out var h)){Say(chosen[at]+" is dark");good=false;continue;}
            var get=new ScaleGet{H=h with{Type=-3,Size=Marshal.SizeOf<ScaleGet>()}};DisplayConfigGetDeviceInfo(ref get);
            var set=new ScaleSet{H=h with{Type=-4,Size=Marshal.SizeOf<ScaleSet>()},Rel=Math.Clamp(Array.IndexOf(Steps,list[i].Percent)+get.Min,get.Min,get.Max)};DisplayConfigSetDeviceInfo(ref set);
        }
        Thread.Sleep(3000);
        foreach(var s in F.Screen.AllScreens)Say($"now: {s.DeviceName} {s.Bounds} work {s.WorkingArea} {LabelSurface.ScaleAt(s.Bounds)*100:0}% primary {s.Primary}");
        if(F.Screen.AllScreens.Length!=list.Length)good=false;
        for(int i=0;i<list.Length;i++)good&=F.Screen.AllScreens.Any(s=>s.Bounds.Width==list[i].W && s.Primary==(i==0) && Math.Abs(LabelSurface.ScaleAt(s.Bounds)*100-list[i].Percent)<1);
        return good?0:1;
    }
    static int Change(string what){
        if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return 1;
        if(what=="--reduce")return SystemParametersInfoW(0x1043,0,(nint)0,3)?0:1;
        if(what=="--moving")return SystemParametersInfoW(0x1043,0,(nint)1,3)?0:1;
        var c=new Contrast{Size=Marshal.SizeOf<Contrast>(),Flags=what=="--contrast"?0x7F:0x7E,Scheme=Marshal.StringToHGlobalUni("High Contrast Black")};bool ok=SystemParametersInfoW(0x43,(uint)c.Size,ref c,3);Thread.Sleep(5000);return ok?0:1;
    }
    [STAThread] static int Main(string[] args){
        F.Application.SetHighDpiMode(F.HighDpiMode.PerMonitorV2);
        if(args.Length>1 && args[0]=="--arrange")return Arrange(args[1]);
        if(args.Length>0 && args[0]!="--tour")return Change(args[0]);
        Folder=args[1];Name=args[2];Directory.CreateDirectory(Folder);
        AppPaths.UseIsolatedLocalDataRoot(Path.Combine(Path.GetTempPath(),"tour-"+Guid.NewGuid().ToString("N")));
        F.Application.EnableVisualStyles();
        var app=new System.Windows.Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.DispatcherUnhandledException+=(_,e)=>{Note("ERROR "+e.Exception);e.Handled=true;};
        app.Startup+=async(_,_)=>{try{await Popup.Tour();}catch(Exception e){Note("ERROR "+e);}finally{Note($"{Shots} pictures, {Found} things to look at");Environment.Exit(0);}};
        // It may never hang the computer.
        new Thread(()=>{Thread.Sleep(TimeSpan.FromMinutes(6));Note("ERROR it took too long");Environment.Exit(9);}){IsBackground=true}.Start();
        app.Run();return 0;
    }

    // ---- pictures and checks
    internal static string Folder="",Name="";internal static int Shots,Found;static readonly HashSet<string> said=new();
    internal static void Note(string s){Say(s);try{File.AppendAllText(Path.Combine(Folder,Name+".txt"),s+"\n");}catch(IOException){}}
    internal static void Look(string what){if(!said.Add(what))return;Found++;Note("LOOK "+what);}
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    delegate bool Each(nint h,nint p);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each e,nint p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box r);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(nint h,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(nint h,uint a);
    [DllImport("user32.dll")] internal static extern bool SetCursorPos(int x,int y);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int a,out int v,int n);
    static List<(nint H,string Title,Rectangle At)> Own(){
        var all=new List<(nint,string,Rectangle)>();
        EnumWindows((h,_)=>{GetWindowThreadProcessId(h,out int id);if(id!=Environment.ProcessId || !IsWindowVisible(h))return true;
            GetWindowRect(h,out var r);var at=Rectangle.FromLTRB(r.L,r.T,r.R,r.B);if(at.Width<8 || at.Height<8)return true;
            if(DwmGetWindowAttribute(h,14,out int hidden,4)==0 && hidden!=0)return true;
            var s=new StringBuilder(200);GetWindowTextW(h,s,200);all.Add((h,s.ToString(),at));return true;},0);
        return all;
    }
    internal static async Task Shot(string scene,F.Screen on,bool inside=true,bool whole=false,int wait=650){
        await Task.Delay(wait);
        var own=Own();foreach(var w in own)SetWindowDisplayAffinity(w.H,0);await Task.Delay(120);
        string label=$"{(on.Primary?"main":"left")} {scene}";
        foreach(var w in own){
            if(w.Title is "Godview menu light" || w.At.Width<=1)continue;
            Note($"  {label}: \"{w.Title}\" {w.At}");
            // Windows stretches a window drawn for another size, and that is what looks blurry.
            uint dpi=GetDpiForWindow(w.H);double wanted=96*LabelSurface.ScaleAt(F.Screen.FromRectangle(w.At).Bounds);
            if(Math.Abs(dpi-wanted)>1)Look($"{label}: \"{w.Title}\" is drawn for {dpi} and shown at {wanted}, so it is blurry");
            if(!inside)continue;
            if(!on.Bounds.IntersectsWith(w.At)){Look($"{label}: \"{w.Title}\" is on another display, {w.At}");continue;}
            if(!on.WorkingArea.Contains(w.At))Look($"{label}: \"{w.Title}\" {w.At} is outside the free part {on.WorkingArea}");
            if(Regex.IsMatch(w.Title,"drew ?orbit|orbit",RegexOptions.IgnoreCase))Look($"{label}: old name in the title \"{w.Title}\"");
        }
        foreach(Window w in System.Windows.Application.Current.Windows)if(w.IsVisible)Words(w,label+" / "+w.Title);
        var mine=own.Where(w=>w.At.IntersectsWith(on.Bounds)).Select(w=>w.At).ToArray();if(mine.Length==0){Look(label+": nothing is seen");return;}
        var area=whole?on.Bounds:mine.Aggregate(Rectangle.Union);if(!whole){area.Inflate(24,24);area.Intersect(on.Bounds);}
        using var b=new Bitmap(area.Width,area.Height);using(var g=Graphics.FromImage(b))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
        b.Save(Path.Combine(Folder,$"{Name}-{label.Replace(' ','-')}.png"),ImageFormat.Png);Shots++;
    }
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint h);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h,uint kind);
    // Words that are laid out but not drawn: looks for light points in the first letters.
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint p);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindowW(string? kind,string? title);
    internal static void Other(){var h=FindWindowW(null,"System Properties");if(h==0)h=FindWindowW("Shell_TrayWnd",null);SetForegroundWindow(h);}
    [DllImport("user32.dll")] static extern void mouse_event(uint f,int x,int y,int d,nint e);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint f,nint e);
    internal static async Task Press(int x,int y,int held=120){SetCursorPos(x,y);await Task.Delay(120);mouse_event(2,0,0,0,0);if(held>0)await Task.Delay(held);mouse_event(4,0,0,0,0);}
    internal static async Task AltTab(){keybd_event(0x12,0,0,0);await Task.Delay(40);keybd_event(9,0,0,0);await Task.Delay(40);keybd_event(9,0,2,0);await Task.Delay(120);keybd_event(0x12,0,2,0);await Task.Delay(500);}
    internal static System.Diagnostics.Process? Start(string name){try{return System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(name){UseShellExecute=true});}catch(Exception e){Note("  "+name+" did not start: "+e.Message);return null;}}
    internal static void Bring(System.Diagnostics.Process? p){try{p?.Refresh();if(p is {HasExited:false} && p.MainWindowHandle!=0)SetForegroundWindow(p.MainWindowHandle);}catch(InvalidOperationException){}}
    internal static void Front(string why){var h=GetForegroundWindow();var b=new StringBuilder(200);GetWindowTextW(h,b,200);GetWindowThreadProcessId(h,out uint p);string who="";try{who=System.Diagnostics.Process.GetProcessById((int)p).ProcessName;}catch{}Note($"  {why} \"{b}\" of {who}");}
    internal static void Ink(FrameworkElement words,string label){
        var a=words.PointToScreen(new(0,0));var z=words.PointToScreen(new(40,18));using var b=new Bitmap((int)(z.X-a.X),(int)(z.Y-a.Y));
        using(var g=Graphics.FromImage(b))g.CopyFromScreen((int)a.X,(int)a.Y,0,0,b.Size);
        int light=0;for(int x=0;x<b.Width;x++)for(int y=0;y<b.Height;y++)if(b.GetPixel(x,y).GetBrightness()>.6)light++;
        if(light<20)Look($"{label}: the first letters are not drawn ({light} light points)");else Note($"  {label}: first letters drawn, {light} light points");
    }
    // Letters that hardly differ from what is behind them. Measured on the screen, so high contrast counts too.
    static void Read(Window w,TextBlock t,string label){
        // Only what is really in view: not scrolled away and not under another window.
        foreach(double y in new[]{1,t.ActualHeight/2,t.ActualHeight-1}){
            var at=t.TransformToAncestor(w).Transform(new(t.ActualWidth/2,y));
            if(VisualTreeHelper.HitTest(w,at)?.VisualHit is not {} hit || hit!=t && !t.IsDescendantOf(hit))return;
            var p=t.PointToScreen(new(t.ActualWidth/2,y));if(GetAncestor(WindowFromPoint(new((int)p.X,(int)p.Y)),2)!=OwnPlaces.Handle(w))return;
        }
        for(DependencyObject? up=t;up!=null;up=VisualTreeHelper.GetParent(up))if(up is UIElement{IsEnabled:false} or UIElement{Opacity:<1})return;
        var a=t.PointToScreen(new(0,0));var z=t.PointToScreen(new(t.ActualWidth,t.ActualHeight));int wide=(int)(z.X-a.X),high=(int)(z.Y-a.Y);if(wide<4 || high<4)return;
        using var b=new Bitmap(wide,high);using(var g=Graphics.FromImage(b))g.CopyFromScreen((int)a.X,(int)a.Y,0,0,b.Size);
        double least=1,most=0;static double Part(byte v){double c=v/255.0;return c<=.03928?c/12.92:Math.Pow((c+.055)/1.055,2.4);}
        for(int x=0;x<wide;x+=wide>200?2:1)for(int y=0;y<high;y++){var c=b.GetPixel(x,y);double l=.2126*Part(c.R)+.7152*Part(c.G)+.0722*Part(c.B);least=Math.Min(least,l);most=Math.Max(most,l);}
        double ratio=(most+.05)/(least+.05);if(ratio<3)Look($"{label}: hard to read, {ratio:0.0} to 1, \"{t.Text}\"");
    }
    static IEnumerable<DependencyObject> Tree(DependencyObject from){
        yield return from;int n=from is Visual?VisualTreeHelper.GetChildrenCount(from):0;for(int i=0;i<n;i++)foreach(var more in Tree(VisualTreeHelper.GetChild(from,i)))yield return more;
    }
    // Words that don't fit, and the old name anywhere.
    static void Words(Window w,string label){
        foreach(var item in Tree(w)){
            if(item is not FrameworkElement e || !e.IsVisible || e.ActualWidth<=0)continue;
            if(e is TextBlock{Text.Length:>1} seen && e.ActualHeight>6)Read(w,seen,label);
            string tip=e.ToolTip as string??"",name=AutomationProperties.GetName(e)??"",text=e is TextBlock t0?t0.Text:"";
            foreach(string s in new[]{tip,name,text})if(Regex.IsMatch(s,@"\borbit\b|drew ?orbit|O R B I T",RegexOptions.IgnoreCase))Look($"{label}: old name \"{s}\"");
            if(item is not TextBlock t || t.Text.Trim().Length==0 || t.Text.All(c=>c>=0xE000 && c<0xF900))continue;
            var clip=LayoutInformation.GetLayoutClip(t);bool cut=clip!=null && (clip.Bounds.Width<t.ActualWidth-1 || clip.Bounds.Height<t.ActualHeight-1);
            if(t.TextTrimming!=TextTrimming.None || cut){
                var f=new FormattedText(t.Text,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(t.FontFamily,t.FontStyle,t.FontWeight,t.FontStretch),t.FontSize,System.Windows.Media.Brushes.Black,VisualTreeHelper.GetDpi(t).PixelsPerDip);
                if(t.TextWrapping!=TextWrapping.NoWrap)f.MaxTextWidth=Math.Max(1,t.ActualWidth);
                if(cut || f.Width>t.ActualWidth+1 || t.TextWrapping!=TextWrapping.NoWrap && f.Height>t.ActualHeight+2)Look($"{label}: cut \"{t.Text}\"{(t.ToolTip is string full && full.Contains(t.Text)?" (whole in its tip)":"")}");
            }
            // Something around it, other than a list one can scroll, may cut it too.
            var r=new Rect(0,0,t.ActualWidth,t.ActualHeight);
            for(DependencyObject? up=VisualTreeHelper.GetParent(t);up is Visual v && up is not ScrollContentPresenter;up=VisualTreeHelper.GetParent(up)){
                if(up is not FrameworkElement p || LayoutInformation.GetLayoutClip(p)==null && !p.ClipToBounds)continue;
                var at=t.TransformToAncestor(v).TransformBounds(r);var room=LayoutInformation.GetLayoutClip(p)?.Bounds??new Rect(0,0,p.ActualWidth,p.ActualHeight);room.Inflate(1.5,1.5);
                if(!room.Contains(at)){Look($"{label}: \"{t.Text}\" goes over the edge of {p.GetType().Name} {p.Name}");break;}
            }
        }
    }
}
public partial class Popup{
    // The scenes. Everything is opened the way a click opens it.
    internal static async Task Tour(){
        SetupBlank();var p=new Popup();p.Opacity=0;p.Show();
        await Task.Delay(6000);ScreenTour.Note("mini "+p.mini+", less motion "+p.ReducedMotion);
        foreach(var on in F.Screen.AllScreens.OrderByDescending(s=>s.Primary)){
            var a=on.WorkingArea;ScreenTour.Note($"== {(on.Primary?"main":"left")} {on.Bounds} work {a} {LabelSurface.ScaleAt(on.Bounds)*100:0}%");
            ScreenTour.SetCursorPos(a.X+a.Width/3,a.Y+a.Height*2/3);await Task.Delay(500);
            await p.Scenes(on);
        }
    }
    static void SetupBlank(){Directory.CreateDirectory(Folder);}
    async Task Scenes(F.Screen on){
        Task Shot(string s,bool inside=true,bool whole=false,int wait=650)=>ScreenTour.Shot(s,on,inside,whole,wait);
        async Task Try(string what,Func<Task> go){try{await go();}catch(Exception e){ScreenTour.Note($"ERROR {what}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()}");}}
        Deactivated+=Away;SetMini(true);ClearCard();await Shot("bar",whole:true);
        await Try("caption",async()=>{Caption("I put the window on the left half of the screen, and the browser is next to it now.");await Shot("bar-caption");await Shot("bar-caption-later",wait:1500);ScreenTour.Ink(PillText,"caption");});
        await Try("card",async()=>{Notice("Voice","Voice isn’t set up yet. It needs the speech models.","Set up voice",()=>{});await Shot("bar-card");ClearCard();});
        await Try("box",async()=>{ShowBox(true);await Shot("bar-typing");ShowBox(false);});
        await Try("news",async()=>{OpenNews(WhatsNew.Latest(WhatsNew.All()).ToArray());await Shot("bar-news");CloseNews();});
        await Try("behind",async()=>{
            // Opened while another program is in front, as by voice. Something else takes the front right away.
            using var a=ScreenTour.Start("notepad.exe");using var b=ScreenTour.Start("charmap.exe");await Task.Delay(1500);
            async Task Opened(string how,Func<Task> leave,bool folds,int slack=700){
                SetMini(true);await Task.Delay(300);ScreenTour.Bring(b);await Task.Delay(100);ScreenTour.Bring(a);await Task.Delay(100);
                Reveal(false);await Task.Delay(60);ScreenTour.Bring(a);await Task.Delay(500);
                bool stayed=!mini,watched=menuWatch?.IsEnabled==true;ScreenTour.Front("before "+how);await leave();await Task.Delay(slack);
                ScreenTour.Note($"  behind, {how}: stayed {stayed}, watched {watched}, folded after {mini}");ScreenTour.Front("after "+how);
                if(!stayed)ScreenTour.Look($"behind, {how}: the menu folded at once");if(!watched)ScreenTour.Look($"behind, {how}: not tried, the menu got the front");
                if(watched && mini!=folds)ScreenTour.Look($"behind, {how}: {(folds?"the menu stays stuck on top":"the menu folded")}");
            }
            var w=on.WorkingArea;int x=w.X+w.Width/4,y=w.Y+w.Height*3/5;
            await Opened("press elsewhere",()=>ScreenTour.Press(x,y),true);
            await Opened("very short tap",()=>ScreenTour.Press(x,y,0),true);
            await Opened("press on the menu",()=>{var at=PointToScreen(new(ActualWidth/2,ActualHeight*.62));return ScreenTour.Press((int)at.X,(int)at.Y);},false);
            ScreenTour.SetCursorPos(x,y);
            await Opened("another program by keyboard",ScreenTour.AltTab,true);
            await Opened("nothing happens",()=>Task.CompletedTask,false,2500);
            await Opened("nobody comes for half a minute",()=>{menuWatched-=30_000;return Task.CompletedTask;},true);
            foreach(var p in new[]{a,b})try{p?.Kill();}catch{}
            SetMini(true);await Task.Delay(300);});
        await NewScenes(on,Shot,Try);
        Reveal(false);await Shot("window",whole:true);if(mini)ScreenTour.Look("the menu folded by itself");
        await Try("answer",async()=>{
            Thread("How many people live in the ten largest cities of the world, and which one grows fastest?","Tokyo is still the largest with about 37 million people, followed by Delhi with about 33 million and Shanghai with about 29 million. Delhi grows fastest.\n\nThe others are Dhaka, São Paulo, Cairo, Mexico City, Beijing, Mumbai and Osaka.");
            await Shot("window-answer",wait:500);ThreadPane.Visibility=Visibility.Collapsed;Home();});
        await Try("options",async()=>{
            Settings(this,new());await Shot("full-settings");General.ScrollToEnd();await Shot("full-settings-end");General.ScrollToHome();
            Switch(1);await Shot("full-voices");Switch(3);await Shot("full-models",wait:1200);ModelsPane.ScrollToEnd();await Shot("full-models-end");Switch(4);await Shot("full-cloud");
            Switch(2);await Shot("full-look");if(Inside(Looks).OfType<ScrollViewer>().FirstOrDefault(v=>v.ScrollableHeight>1) is {} look){look.ScrollToEnd();await Shot("full-look-end");}
            CloseOptions();SetMini(true);});
        await Try("panel",async()=>{
            foreach(string page in PanelPages().Select(x=>x.Name).Prepend("")){
                ShowPanel(page);await Shot("panel"+(page==""?"":"-"+page.Replace(' ','-')),wait:900);
                if(panel is {} open && Inside(open).OfType<ScrollViewer>().FirstOrDefault(v=>v.ScrollableHeight>1) is {} s){s.ScrollToEnd();await Shot("panel-"+page.Replace(' ','-')+"-end",wait:300);}
                panel?.Leave(true);await Task.Delay(150);
            }});
        async Task Other(string name,Func<Window> make){await Try(name,async()=>{var w=make();w.Owner=this;OwnPlaces.Keep(w);w.Show();await Shot(name,wait:1500);
            if(Inside(w).OfType<ScrollViewer>().FirstOrDefault(v=>v.ScrollableHeight>1) is {} s){s.ScrollToEnd();await Shot(name+"-end",wait:300);}w.Close();await Task.Delay(300);});}
        await Other("sound",()=>new AudioSetup(voice));await Other("hands",()=>new Gestures());await Other("memory",()=>new MemoryWindow(Path.Combine(Folder,"tour.bin")));
        await Try("tray",async()=>{var m=tray!.ContextMenuStrip!;m.Show(new Point(on.WorkingArea.Right-4,on.WorkingArea.Bottom-4),F.ToolStripDropDownDirection.AboveLeft);await Shot("tray-menu");m.Close();});
        await Try("waiting",async()=>{var b=new WaitingBoard(_=>{},_=>{}){Beside=()=>[OwnPlaces.Read(panel),mini?null:OwnPlaces.Read(this)]};var now=DateTimeOffset.Now;
            void Fill()=>b.Update([new(Guid.NewGuid(),DelayKind.Timer,"tea",now,now.AddMinutes(4)),new(Guid.NewGuid(),default,"open the weekly report and send me a summary of it",now,now.AddHours(2))],now);
            async Task Free(string over,Window? w){Fill();await Shot("waiting-"+over,inside:on.Primary);if(OwnPlaces.Read(b) is {} x && OwnPlaces.Read(w) is {} y && x.IntersectsWith(y))ScreenTour.Look($"{(on.Primary?"main":"left")} waiting-{over}: the list lies over the window, {x} {y}");}
            Fill();await Shot("waiting",inside:on.Primary);Reveal(false);await Free("window",this);SetMini(true);ShowPanel("");await Free("panel",panel);panel?.Leave(true);b.Close();});
        await Try("arrow",async()=>{var g=GuideOverlay.Create(new(on.WorkingArea.X+on.WorkingArea.Width/2,on.WorkingArea.Y+on.WorkingArea.Height/2,80,30),"The Save button is here");g?.Show();await Shot("arrow");g?.Close();});
        await Try("answers",async()=>{foreach(string look in new[]{"Trail","Ink"}){replyChoice=replyChoice with{Look=look};FloatReply("This is how answers look now.",true);await Shot("reply-"+look,wait:3500);floating?.Drop();await Task.Delay(300);}});
        if(menuLight!=null || !ReducedMotion)await Try("light",async()=>{
            foreach(var style in Openings.Menus){
                openingChoice=openingChoice with{Menu=style.Id};var before=SeeBefore();SetMini(true);Hide();await Task.Delay(500);
                Reveal(false);await Shot("light-"+style.Id,inside:false,wait:60);await Task.Delay(700);
                if(mini)ScreenTour.Look($"{style.Id}: the menu folded by itself after it opened");
                // The other way in: from the bar that is already there.
                SetMini(true);await Task.Delay(900);Reveal(false);await Task.Delay(900);if(mini)ScreenTour.Look($"{style.Id}: the menu folded by itself, opened from the bar, active {IsActive}");
                Dismiss(this,new());await Task.Delay(500);ShowBar();await Task.Delay(300);
            }});
        SetMini(true);Deactivated-=Away;
        void Away(object? o,EventArgs e)=>ScreenTour.Front("the menu lost the front to");
    }
    // How long a window keeps the person waiting: until its first picture, and the longest stop while it moves.
    async Task Smooth(string name,Action open,Func<Task>? then=null){
        var clock=System.Diagnostics.Stopwatch.StartNew();var at=new List<double>();TimeSpan last=default;
        void Tick(object? o,EventArgs e){var t=((RenderingEventArgs)e).RenderingTime;if(t!=last){last=t;at.Add(clock.Elapsed.TotalMilliseconds);}}
        CompositionTarget.Rendering+=Tick;double took;
        try{open();took=clock.Elapsed.TotalMilliseconds;await Task.Delay(750);}finally{CompositionTarget.Rendering-=Tick;}
        double gap=0;for(int i=1;i<at.Count;i++)gap=Math.Max(gap,at[i]-at[i-1]);
        ScreenTour.Note($"  speed {name}: call {took:0} ms, first picture {(at.Count>0?at[0]:-1):0} ms, longest stop {gap:0} ms, {at.Count} pictures");
        if(took>150 || gap>150)ScreenTour.Look($"{name} is slow: call {took:0} ms, longest stop {gap:0} ms");
        if(then!=null)await then();
    }
    async Task NewScenes(F.Screen on,Func<string,bool,bool,int,Task> shoot,Func<string,Func<Task>,Task> Try){
        Task Shot(string s,bool inside=true,int wait=500)=>shoot(s,inside,false,wait);
        const string file="Quarterly budget 2026 with the numbers from the second meeting, final version (3).xlsx";
        async Task Card(string name,string title,string text,string button)=>await Try(name,async()=>{ClearCard();await Task.Delay(120);await Smooth(name,()=>Notice(title,text,button,()=>{}));await Shot(name);
            if(CardScroll.ScrollableHeight>1){ScreenTour.Note($"  {name}: the words scroll, {CardScroll.ScrollableHeight:0} more");CardScroll.ScrollToEnd();await Shot(name+"-end",wait:200);}ClearCard();});
        SetMini(true);
        await Card("card-microphone","Microphone","Your microphone is set too low, so I can’t make out your words.","Turn it up");
        await Card("card-level","","Set your microphone to 85%? It is at 20% in Windows, and other apps hear the change too.","Set it");
        await Card("card-large","","Use the very large AI for hard questions? It needs about 14 GB of disk and most of a 16 GB graphics card, and only answers if it’s on this PC.","Use it");
        await Card("card-long","What did you mean with the second one?",string.Join(" ",Enumerable.Repeat("I found more than one folder with that name, and each of them has files from this week.",7))+" Which one should I open?","Show the folders");
        async Task Question(string name,string q,string text,string button)=>await Try(name,async()=>{
            ClearCard();using var stop=new CancellationTokenSource();Task asked=Task.CompletedTask;
            await Smooth(name,()=>asked=Ask(q,text,button,stop.Token,true));await Shot(name);
            if(CardScroll.ScrollableHeight>1){CardScroll.ScrollToEnd();await Shot(name+"-end",wait:200);}
            await Try(name+" in the menu",async()=>{SetMini(false);await Shot(name+"-menu",wait:700);SetMini(true);await Task.Delay(500);});
            stop.Cancel();try{await asked;}catch(OperationCanceledException){}
            consent=null;ConfirmRow.Visibility=Visibility.Collapsed;State(0);ClearCard();Home();ClearCard();});
        await Question("ask-attach","Attach the budget file to this mail for Alexandra Montgomery-Fitzgerald, please",$"Attach “{file}” to “Re: Re: Numbers for the meeting on Thursday, second try - Alexandra Montgomery-Fitzgerald - Outlook”?","Attach");
        await Question("ask-word","Delete it","Delete “Reports_2026_final_version_with_all_changes_accepted_and_without_the_old_pages_reviewed_twice.docx” from “C:\\Users\\Someone\\Documents\\Reports\\2026\\December”?","Delete");
        // Two at once: a card while the news are open, a card while the text box is open, one card right after another, and the list of timers.
        await Try("two-news",async()=>{OpenNews(WhatsNew.Latest(WhatsNew.All()).ToArray());await Task.Delay(400);await Smooth("card over news",()=>Notice("Microphone","Your microphone is set too low, so I can’t make out your words.","Turn it up",()=>{}));await Shot("two-news");ClearCard();CloseNews();});
        await Try("two-box",async()=>{ShowBox(true);Input.Text="Write to Alexandra that the numbers for Thursday are ready and ask if the second room is free";await Task.Delay(300);await Smooth("card with the text box",()=>Notice("","Use the very large AI for hard questions? It needs about 14 GB of disk and most of a 16 GB graphics card, and only answers if it’s on this PC.","Use it",()=>{}));await Shot("two-box");ClearCard();Input.Clear();ShowBox(false);});
        await Try("two-cards",async()=>{Notice("Microphone","Your microphone is set too low, so I can’t make out your words.","Turn it up",()=>{});await Task.Delay(350);await Smooth("second card",()=>Notice("","Set your microphone to 85%? It is at 20% in Windows, and other apps hear the change too.","Set it",()=>{}));await Shot("two-cards");ClearCard();});
        await Try("two-answer",async()=>{const string talk="Your three meetings today are at ten, at half past one and at four. The one at ten moved to the small room. Alexandra asked for the numbers before it, and the budget file from Tuesday has them on its second page.";
            replyChoice=replyChoice with{Look="Trail"};FloatReply(talk,true);await Task.Delay(900);Notice("Microphone","Your microphone is set too low, so I can’t make out your words.","Turn it up",()=>{});await Shot("two-answer",false,2500);
            if(floating?.Where is {} words && SmallCard.IsVisible){var a=SmallCard.PointToScreen(new(0,0));var z=SmallCard.PointToScreen(new(SmallCard.ActualWidth,SmallCard.ActualHeight));var card=Rectangle.FromLTRB((int)a.X,(int)a.Y,(int)z.X,(int)z.Y);if(card.IntersectsWith(words))ScreenTour.Look($"two-answer: the answer {words} lies over the card {card}");}
            floating?.Drop();ClearCard();await Task.Delay(300);});
        foreach(string look in new[]{"Trail","Ink"})await Try("long-"+look,async()=>{
            replyChoice=replyChoice with{Look=look};string talk=string.Join(" ",Enumerable.Repeat("The river is about 6,650 kilometers long and runs through eleven countries before it reaches the sea near Alexandria.",6));
            await Smooth("long answer "+look,()=>FloatReply(talk,true));ScreenTour.Note($"  long answer {look} at {floating?.Where}");await Shot("long-"+look,false,1500);await Shot("long-"+look+"-later",false,6000);floating?.Drop();await Task.Delay(300);});
        await Try("teach",async()=>{
            var w=on.WorkingArea;double scale=LabelSurface.ScaleAt(on.Bounds);Rectangle At(double x,double y,int wide,int high)=>new((int)(w.X+w.Width*x),(int)(w.Y+w.Height*y),(int)(wide*scale),(int)(high*scale));
            var parts=new Dictionary<int,Rectangle>{[1]=At(.02,.3,90,30),[2]=At(.45,.45,120,34),[3]=At(.9,.35,80,30),[4]=At(.5,.93,100,28),[5]=At(.3,.6,60,26)};
            TeachTarget On(int c)=>new(c,0,0);
            var marks=new TeachMark[]{new("circle",[On(1)],"Click here first to open the list of all styles"),new("arrow",[On(2)],"Then this one"),new("box",[On(3)],"The size of the letters is over here"),new("circle",[On(4)],"And save it at the end"),new("arrow",[On(5),On(2)],"Drag it over there")};
            var shapes=TeachLayout.Arrange(marks,parts,w,w,scale,t=>TeachOverlay.Measure(t,scale),[],"cyan",true);
            ScreenTour.Note($"  teach: {shapes.Length} of {marks.Length} drawn");
            for(int a=0;a<shapes.Length;a++){if(!shapes[a].Plate.IsEmpty && !w.Contains(shapes[a].Plate))ScreenTour.Look($"teach: \"{shapes[a].Caption}\" {shapes[a].Plate} leaves the screen");for(int b=a+1;b<shapes.Length;b++)if(shapes[a].Plate.IntersectsWith(shapes[b].Plate))ScreenTour.Look($"teach: \"{shapes[a].Caption}\" lies over \"{shapes[b].Caption}\"");}
            using var o=new TeachOverlay(shapes,w,scale);await Smooth("drawing",()=>o.Present());await Shot("teach",false,300);o.Close();});
        await Try("area",async()=>{
            var all=F.SystemInformation.VirtualScreen;using var b=new Bitmap(all.Width,all.Height);using(var g=Graphics.FromImage(b))g.CopyFromScreen(all.Location,Point.Empty,all.Size);
            using var stop=new CancellationTokenSource();Task<Rectangle?>? pick=null;await Smooth("picture of a part",()=>pick=AreaPick.Pick(b,all,stop.Token));await shoot("area",false,true,300);stop.Cancel();try{await pick!;}catch(OperationCanceledException){}});
        SetMini(true);ClearCard();replyChoice=replyChoice with{Look="Trail"};
        await Try("speed",async()=>{
            await Smooth("news",()=>OpenNews(WhatsNew.Latest(WhatsNew.All()).ToArray()));CloseNews();await Task.Delay(200);
            await Smooth("text box",()=>ShowBox(true));ShowBox(false);await Task.Delay(200);
            for(int i=0;i<2;i++){await Smooth("menu opens",()=>Reveal(false));await Smooth("menu closes",()=>SetMini(true));}
            for(int i=0;i<2;i++){await Smooth("settings open",()=>ShowPanel(""));if(panel!=null)foreach(string page in new[]{"Voice","Look","Opening","Orb","New abilities","More"})await Smooth("page "+page,()=>panel?.Go(page));await Smooth("settings close",()=>panel?.Leave());}
            foreach(var (name,make) in new (string,Func<Window>)[]{("audio",()=>new AudioSetup(voice)),("hand control",()=>new Gestures()),("memory",()=>new MemoryWindow(Path.Combine(ScreenTour.Folder,"tour.bin")))}){Window? w=null;await Smooth(name,()=>{w=make();w.Owner=this;OwnPlaces.Keep(w);w.Show();});w?.Close();await Task.Delay(200);}});
        SetMini(true);
    }
    static IEnumerable<DependencyObject> Inside(DependencyObject from){
        yield return from;int n=VisualTreeHelper.GetChildrenCount(from);for(int i=0;i<n;i++)foreach(var more in Inside(VisualTreeHelper.GetChild(from,i)))yield return more;
    }
}
