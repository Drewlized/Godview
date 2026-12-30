using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using DrewOrbit;
using Pixels=System.Drawing.Rectangle;

// Grows and shrinks a stand-in for Godview's window on the real screen, and looks at every picture for the old content at the
// new place. The bar is magenta and the window is green. In the real program each comes in behind the light.
static class QuietCheck{
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    sealed record Seen(double At,int Old,int New);
    static readonly Color Bar=Color.FromRgb(255,0,255),Panel=Color.FromRgb(0,255,0);
    const int Rounds=12;
    internal static void Run(string? save,Action<bool,string> check){
        Exception? wrong=null;
        var thread=new Thread(()=>{try{Look(save,check);}catch(Exception e){wrong=e;}});
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
        check(thread.Join(TimeSpan.FromMinutes(2)) && wrong==null,"growing and shrinking: looked at"+(wrong==null?"":": "+wrong));
    }
    static void Pump(double seconds){
        var frame=new DispatcherFrame();var t=new DispatcherTimer(DispatcherPriority.Send){Interval=TimeSpan.FromSeconds(seconds)};
        t.Tick+=(_,_)=>{t.Stop();frame.Continue=false;};t.Start();Dispatcher.PushFrame(frame);
    }
    static void Look(string? save,Action<bool,string> check){
        var area=System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        // The same kind of window as Godview's: clear, and layered.
        var art=new Border{Background=new SolidColorBrush(Bar),CornerRadius=new(18)};
        var root=new Grid{Children={art}};
        var window=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=null,ResizeMode=ResizeMode.NoResize,Topmost=true,ShowInTaskbar=false,Title="Godview check",Content=root,Left=20,Top=20,Width=200,Height=36};
        window.Show();window.Activate();var handle=new WindowInteropHelper(window).Handle;double k=VisualTreeHelper.GetDpi(window).DpiScaleX;
        using var quiet=new QuietChange(handle);
        // Both places overlap, as they can on a small display.
        void Size(bool small){
            window.Height=small?36:420;window.Width=small?200:360;window.Left=small?20:60;window.Top=small?20:40;
            art.Background=new SolidColorBrush(small?Bar:Panel);
        }
        Pixels Place(bool small)=>new((int)((small?20:60)*k),(int)((small?20:40)*k),(int)((small?200:360)*k),(int)((small?36:420)*k));
        var watched=Pixels.Intersect(new(0,0,(int)(460*k),(int)(490*k)),area);
        // The size and place change one after the other, so the old content must be looked for everywhere but at its own old place.
        List<Seen> Change(bool small,string how,out bool front){
            var seen=new List<Seen>();bool on=true;var clock=Stopwatch.StartNew();double changed=double.MaxValue;
            uint old=small?0xFF00FF00:0xFFFF00FF,now=small?0xFFFF00FF:0xFF00FF00;var was=Place(!small);
            using var ready=new ManualResetEventSlim();
            var eye=new Thread(()=>{
                using var shot=new System.Drawing.Bitmap(watched.Width,watched.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);using var g=System.Drawing.Graphics.FromImage(shot);var line=new int[watched.Width];
                while(Volatile.Read(ref on)){
                    if(DwmFlush()!=0)Thread.Sleep(5);
                    double at=clock.Elapsed.TotalMilliseconds;g.CopyFromScreen(watched.Location,System.Drawing.Point.Empty,watched.Size);
                    int o=0,n=0;var data=shot.LockBits(new(0,0,shot.Width,shot.Height),ImageLockMode.ReadOnly,shot.PixelFormat);
                    for(int y=0;y<shot.Height;y+=3){
                        Marshal.Copy(data.Scan0+y*data.Stride,line,0,line.Length);
                        for(int x=0;x<line.Length;x+=3){uint c=(uint)line[x]|0xFF000000;if(c==now)n++;else if(c==old && !was.Contains(x+watched.X,y+watched.Y))o++;}
                    }
                    shot.UnlockBits(data);seen.Add(new(at,o,n));ready.Set();
                }
            });
            eye.Start();ready.Wait(2000);Pump(.05);
            changed=clock.Elapsed.TotalMilliseconds;
            if(how=="cloak")quiet.Begin();
            Size(small);
            Pump(.35);front=GetForegroundWindow()==handle;Volatile.Write(ref on,false);eye.Join();
            return seen.Where(s=>s.At>=changed-1).Select(s=>s with{At=s.At-changed}).ToList();
        }
        foreach(var how in new[]{"plain","cloak"}){
            int bad=0,most=0,away=0,looked=0;var first=new List<double>();bool whole=true;
            for(int n=0;n<Rounds;n++){
                bool small=(n&1)!=0;var seen=Change(small,how,out bool front);
                int o=seen.Count(s=>s.Old>4);if(o>0)bad++;most=Math.Max(most,o);looked+=seen.Count;if(!front)away++;
                if(seen.FirstOrDefault(s=>s.New>60) is {} f)first.Add(f.At);
                whole&=seen.Count>0 && seen[^1] is {Old:0,New:>60};
            }
            first.Sort();
            Console.WriteLine($"growing and shrinking, {how}: old content at the new place in {bad} of {Rounds} changes, at most {most} pictures; {looked} pictures looked at; new content after {(first.Count==0?-1:first[first.Count/2]):0} ms (middle), {(first.Count==0?-1:first[^1]):0} ms (longest); not in front {away} times");
            check(whole,$"growing and shrinking, {how}: the new content is there afterwards");
            check(looked>Rounds*4,$"growing and shrinking, {how}: enough pictures looked at: {looked}");
            if(how=="cloak"){check(bad==0,$"growing and shrinking: the old content never shows at the new place: {bad} of {Rounds}");check(away==0,$"growing and shrinking: the window stays in front: {away}");}
        }
        // Hidden with one look and shown again with the other.
        foreach(var how in new[]{"plain","cloak"}){
            int away=0;
            for(int n=0;n<4;n++){
                window.Hide();Pump(.08);Size((n&1)!=0);if(how=="cloak")quiet.Begin();window.Show();window.Activate();
                Pump(.3);if(GetForegroundWindow()!=handle)away++;
            }
            Console.WriteLine($"shown again, {how}: not in front {away} of 4 times");
            if(how=="cloak")check(away==0,$"shown again: it has the keyboard: {away}");
        }
        if(save!=null){using var last=new System.Drawing.Bitmap(watched.Width,watched.Height);using(var g=System.Drawing.Graphics.FromImage(last))g.CopyFromScreen(watched.Location,System.Drawing.Point.Empty,watched.Size);last.Save(Path.Combine(save,"window-again.png"));}
        window.Close();Pump(.05);
    }
}
