using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrewOrbit;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Pixels=System.Drawing.Rectangle;
using Size=System.Drawing.Size;

namespace OrbLoad;

// One opening, drawn for all displays at once as Godview does it: the same sizes, the same number of pictures and the same trial before it.
// It goes into the card's memory instead of windows. The whole film passes while it is measured, so quiet and full moments count alike.
internal sealed unsafe class Film:IDisposable{
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
    readonly Thread thread;readonly ManualResetEventSlim ready=new();
    volatile bool stop;long pictures;double spent,most;
    internal long Pictures=>Volatile.Read(ref pictures);
    internal string? Problem{get;private set;}
    // So heavy that Godview wouldn't play it. Then it isn't played here either.
    internal bool Heavy{get;private set;}
    internal string Chosen{get;private set;}="";
    // How long the card needed for the pictures of all displays, on average and at most.
    internal string Took{get{long n=Math.Max(1,Pictures);return $"{spent/n:0.0} ms a picture, at most {most:0.0}";}}
    internal bool Ready=>ready.IsSet;
    internal Film(Opening opening,IReadOnlyList<Displays.Place> places,bool brief,bool software,double seconds){
        thread=new(()=>{timeBeginPeriod(1);try{Run(opening,places,brief,software,seconds);}catch(Exception e){Problem=e.GetType().Name+": "+e.Message;}finally{timeEndPeriod(1);ready.Set();}}){IsBackground=true};
        thread.Start();
    }
    void Run(Opening o,IReadOnlyList<Displays.Place> places,bool brief,bool software,double seconds){
        var all=places.Select(p=>p.At).ToArray();int main=Math.Max(0,places.ToList().FindIndex(p=>p.Main));int hertz=places[main].Hz>=24?places[main].Hz:60;
        var views=OpeningPath.Views(all,main);var m=all[main];
        using var painter=new OpeningPainter(o,software);var context=painter.Device.ImmediateContext;
        float reach=views.Select((v,i)=>new[]{v.At(0,0),v.At(all[i].W,all[i].H)}.Max(p=>MathF.Sqrt(p.X*p.X+p.Y*p.Y))).Max()*1.4f+1;
        var bar=views[main].At(m.W/2d,90.5*m.Scale);
        var scene=new OpeningPainter.Scene(bar.X,bar.Y,(float)(49*m.Scale*views[main].StepX),reach,all.Length>1,OpeningPath.Side(views,all,main));
        // From here to the pictures it is the same as in OpeningStage.
        double share=OpeningPace.Sharp(m.W,m.H,true),sharpest=share,least=share*.5,cost=0;int lines=OpeningPace.Lines;
        double[] sides=[..all.Select(d=>Math.Pow(Math.Max(d.W,d.H)*OpeningPace.Sharp(d.W,d.H,false)/(Math.Max(m.W,m.H)*share),2)).Where((_,i)=>i!=main)];
        double budget=OpeningPace.Budget(hertz/(double)OpeningPace.Every(hertz,false),sides);
        using(var trial=painter.Make(new(m.W,m.H),views[main],share))painter.Still(trial,o.Hit+.4f,lines,scene,false);
        var clock=Stopwatch.StartNew();
        for(int n=0;n<6 && !brief && clock.ElapsedMilliseconds<450;n++){
            using var trial=painter.Make(new(m.W,m.H),views[main],share);painter.Still(trial,1,lines,scene,false);
            double before=clock.Elapsed.TotalMilliseconds;painter.Still(trial,1,lines,scene,false);cost=clock.Elapsed.TotalMilliseconds-before;
            if(cost<budget)break;
            if(o.Threads && lines>30000)lines=(int)(lines*.68);else if(share>least)share*=.8;else break;
        }
        Chosen=brief?"short version":$"trial {cost:0.0} of {budget:0.0} ms, {lines} threads, {share/sharpest*100:0} % sharp{(cost>budget*4?", GODVIEW WOULD PLAY THE SHORT VERSION":"")}";
        if(cost>budget*4 && !software){Heavy=true;return;}
        // A made-up picture takes the place of the screen. The real one is never copied here.
        if(o.Glass)for(int i=0;i<all.Length;i++){
            var made=new int[all[i].W*all[i].H];for(int n=0;n<made.Length;n++)made[n]=unchecked((int)0xFF000000)|n%251<<16|n/all[i].W%251<<8|(n>>9)%251;
            fixed(int* p=made)painter.Show((nint)p,new(all[i].W,all[i].H),views[i]);
        }
        var kept=new Stack<IDisposable>();
        try{
            var screens=new List<(OpeningPainter.Canvas Canvas,ID3D11RenderTargetView To,bool Main,int Place)>();
            for(int i=0;i<all.Length;i++)if(i==main || !brief){
                var canvas=painter.Make(new(all[i].W,all[i].H),views[i],i==main?share:OpeningPace.Sharp(all[i].W,all[i].H,false)*share/sharpest);kept.Push(canvas);
                var picture=painter.Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm,(uint)all[i].W,(uint)all[i].H,1,1,BindFlags.RenderTarget));kept.Push(picture);
                var to=painter.Device.CreateRenderTargetView(picture);kept.Push(to);screens.Add((canvas,to,i==main,screens.Count(s=>!s.Main)));
            }
            screens.Sort((a,b)=>a.Main.CompareTo(b.Main));
            var done=painter.Device.CreateQuery(new QueryDescription(QueryType.Event));kept.Push(done);
            void Wait(){context.End(done);context.Flush();int answer;while(!context.GetData(done,(nint)(&answer),4,AsyncGetDataFlags.None).Success || answer==0){if(stop)return;Thread.Sleep(0);}}
            int Lines(bool isMain)=>isMain?lines:(int)(lines*OpeningPace.SideLines);
            foreach(var s in screens)painter.Draw(s.Canvas,brief?o.ShortFrom:0,Lines(s.Main),scene,s.To,brief?new(o.Stands,true,0):null);
            Wait();ready.Set();
            // The short version stays with its own two seconds. The others pass a little faster than they play.
            double from=brief?o.ShortFrom:0,length=o.Over-from,step=OpeningPace.Every(hertz,brief)/(double)hertz,next=0;clock.Restart();
            for(int frames=0;!stop;frames++){
                double now=clock.Elapsed.TotalSeconds;float t=(float)(from+now%seconds/seconds*length);
                foreach(var s in screens)if(OpeningPace.Turn(frames,s.Place,s.Main))painter.Draw(s.Canvas,t,Lines(s.Main),scene,s.To,brief?new(o.Stands,false,1):null);
                Wait();double ms=clock.Elapsed.TotalMilliseconds-now*1000;spent+=ms;most=Math.Max(most,ms);if(!software && Pictures>8 && spent/Pictures>budget*4){Heavy=true;return;}Interlocked.Increment(ref pictures);
                // On the beat of the display. A picture that is late isn't made up for.
                next=Math.Max(next+step,now);while(!stop && clock.Elapsed.TotalSeconds<next)Thread.Sleep(1);
            }
        }finally{while(kept.TryPop(out var item))item.Dispose();}
    }
    public void Dispose(){stop=true;thread.Join(5000);}
}

// The light of a menu style, with Godview's own code, over a window in the corner of the main display. It opens and closes without a pause.
internal sealed class MenuFilm:IDisposable{
    readonly MenuOverlay light=new();readonly FrameworkElement root;readonly MenuStyle style;readonly MenuOverlay.Spots spots;readonly BitmapSource picture;
    bool stop;long pictures;internal long Pictures=>pictures;internal int Turns{get;private set;}
    internal MenuFilm(MenuStyle style,Window window,Displays.Place at){
        this.style=style;root=(FrameworkElement)window.Content;var d=at.At;double k=d.Scale;
        nint handle=new WindowInteropHelper(window).Handle;int w=(int)(424*k),h=(int)(552*k);
        Displays.Put(handle,d.X+d.W-w-(int)(12*k),d.Y+d.H-h-(int)(60*k));window.UpdateLayout();
        var a=root.PointToScreen(new());var z=root.PointToScreen(new(root.ActualWidth,root.ActualHeight));var panel=Pixels.FromLTRB((int)a.X,(int)a.Y,(int)z.X,(int)z.Y);
        Pixels Bar(double x,double y,double wide,double high)=>new((int)(d.X+d.W/2d+x*k),(int)(d.Y+y*k),(int)(wide*k),(int)(high*k));
        spots=new(panel,Bar(-100,159,200,36),Bar(-119,14,238,153),Bar(-119,14,238,181));
        var b=new RenderTargetBitmap(panel.Width,panel.Height,96*k,96*k,PixelFormats.Pbgra32);b.Render(root);b.Freeze();picture=b;where=panel;
        light.Drawn=()=>pictures++;Next(OpeningScore.MenuMoment.Open);
    }
    readonly Pixels where;
    void Next(OpeningScore.MenuMoment moment){
        if(stop)return;
        bool open=moment==OpeningScore.MenuMoment.Open;Turns++;
        void Done(){root.Opacity=1;root.OpacityMask=null;root.Dispatcher.BeginInvoke(()=>Next(open?OpeningScore.MenuMoment.Close:OpeningScore.MenuMoment.Open));}
        light.Play(open?new(style,moment,()=>spots,(look,to)=>MenuOverlay.Mask(root,look,to),Done,Take:()=>picture):new(style,moment,()=>spots,null,Done,picture,where));
    }
    public void Dispose(){stop=true;light.Dispose();}
}
