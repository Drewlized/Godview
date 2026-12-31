using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DrewOrbit;
using Moment=DrewOrbit.OpeningScore.MenuMoment;
using Pixels=System.Drawing.Rectangle;

// Opens and closes a stand-in for Godview's window on the real screen in every style, with the program's own light, and
// measures what one would feel: when it is there, how even the pictures are, and how long a click or a word has to wait.
static class MenuSpeed{
    static void Pump(double seconds){
        var frame=new DispatcherFrame();var t=new DispatcherTimer(DispatcherPriority.Send){Interval=TimeSpan.FromSeconds(seconds)};
        t.Tick+=(_,_)=>{t.Stop();frame.Continue=false;};t.Start();Dispatcher.PushFrame(frame);
    }
    sealed record Run1(double Call,double First,double Done,int Pictures,double Gap,double Wait,double Usual,double Work);
    internal static void Run(Action<bool,string> check){
        Exception? wrong=null;var thread=new Thread(()=>{try{Look(check);}catch(Exception e){wrong=e;}});
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();check(wrong==null,"menus on the screen: "+wrong);
    }
    static void Look(Action<bool,string> check){
        var area=System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;Console.WriteLine($"Screen {area.Width}x{area.Height}, drawing tier {RenderCapability.Tier>>16}");
        // Something in it that has to be drawn, about as much as the real one.
        var rows=new StackPanel{Margin=new(20)};for(int i=0;i<12;i++)rows.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(18,21,22)),CornerRadius=new(14),Margin=new(0,4,0,4),Padding=new(10),Child=new TextBlock{Text="How can I help? "+i,Foreground=Brushes.White,FontSize=14}});
        var root=new Border{Background=Brushes.Black,BorderBrush=Brushes.DimGray,BorderThickness=new(1.4),CornerRadius=new(26),Child=rows};
        var window=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=null,ResizeMode=ResizeMode.NoResize,Topmost=true,ShowInTaskbar=false,Title="Godview check",Content=root,Width=424,Height=552,Left=0,Top=0};
        window.Show();double k=VisualTreeHelper.GetDpi(window).DpiScaleX;window.Left=area.Right/k-436;window.Top=area.Bottom/k-564;Pump(.5);
        Pixels On(FrameworkElement e){var a=e.PointToScreen(new());var z=e.PointToScreen(new(e.ActualWidth,e.ActualHeight));return Pixels.FromLTRB((int)a.X,(int)a.Y,(int)z.X,(int)z.Y);}
        var here=On(root);Pixels At(double x,double y,double w,double h)=>new((int)(area.X+area.Width/2d+x*k),(int)(area.Y+y*k),(int)(w*k),(int)(h*k));
        var spots=new MenuOverlay.Spots(here,At(-100,159,200,36),At(-119,14,238,153),At(-119,14,238,181));
        // The same as on a display of 2560x1440, where the bar is far away and the light has a large window.
        var far=new MenuOverlay.Spots(here,Off(944,669,200,36),Off(963,814,238,153),Off(963,814,238,181));Pixels Off(double x,double y,double w,double h)=>new(here.X-(int)(x*k),here.Y-(int)(y*k),(int)(w*k),(int)(h*k));
        BitmapSource Take(){var b=new RenderTargetBitmap(here.Width,here.Height,96*k,96*k,PixelFormats.Pbgra32);b.Render(root);b.Freeze();return b;}
        void Whole(){root.OpacityMask=null;root.Opacity=1;}
        using var light=new MenuOverlay();
        Run1 Once(MenuStyle? style,Moment m,bool large=false,bool orbs=true){
            double first=0,gap=0,last=0,done=0,call=0;int pictures=0;bool ended=false;var clock=Stopwatch.StartNew();
            var waits=new List<double>();bool on=true;
            void Picture(object? s,EventArgs e){double now=clock.Elapsed.TotalMilliseconds;if(ended)return;pictures++;if(pictures==1)first=now;else gap=Math.Max(gap,now-last);last=now;}
            // Like a click or the end of a sentence: work for the window that comes from outside at any moment.
            var knock=new Thread(()=>{while(Volatile.Read(ref on)){double from=clock.Elapsed.TotalMilliseconds;window.Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>{double w=clock.Elapsed.TotalMilliseconds-from;if(!ended)waits.Add(w);});Thread.Sleep(5);}});
            using var me=Process.GetCurrentProcess();var used=me.TotalProcessorTime;
            clock.Restart();// The orb asks for pictures all the time, so something does here too. When the window goes, its orb rests.
            EventHandler orb=(_,_)=>{};if(style==null)CompositionTarget.Rendering+=Picture;else{light.Drawn=()=>Picture(null,EventArgs.Empty);if(orbs)CompositionTarget.Rendering+=orb;}knock.Start();
            if(style!=null){
                Action after=()=>{done=clock.Elapsed.TotalMilliseconds;ended=true;Whole();};
                if(m is Moment.Open or Moment.Show)light.Play(new(style,m,()=>large?far:spots,m==Moment.Open?(l,to)=>MenuOverlay.Mask(root,l,to):(_,_)=>{},after,Take:()=>{double seen=root.Opacity;try{Whole();return Take();}finally{root.Opacity=seen;}}));
                else{var picture=Take();light.Play(new(style,m,()=>large?far:spots,null,after,picture,here));}
                call=clock.Elapsed.TotalMilliseconds;
            }
            var limit=Stopwatch.StartNew();while(!ended && limit.Elapsed.TotalSeconds<(style==null?.6:1.5))Pump(.03);
            ended=true;Volatile.Write(ref on,false);CompositionTarget.Rendering-=Picture;CompositionTarget.Rendering-=orb;light.Drawn=null;knock.Join();me.Refresh();double work=(me.TotalProcessorTime-used).TotalMilliseconds;Pump(.12);
            waits.Sort();return new(call,first,done,pictures,gap,waits.Count==0?0:waits[^1],waits.Count==0?0:waits[waits.Count/2],work);
        }
        var rehearse=Stopwatch.StartNew();foreach(var s in Openings.Menus){rehearse.Restart();MenuDrawing.Rehearse(s);Console.WriteLine($"rehearsing {s.Id}: {rehearse.Elapsed.TotalMilliseconds:0} ms");}
        Once(null,Moment.Open);var calm=Once(null,Moment.Open);
        Console.WriteLine($"nothing moves: {calm.Pictures} pictures in 0.6 s, longest gap {calm.Gap:0} ms, a click waits {calm.Usual:0.0} ms, at most {calm.Wait:0} ms, {calm.Work:0} ms of work");
        foreach(var s in Openings.Menus)foreach(var m in Enum.GetValues<Moment>()){
            var cold=Once(s,m);var runs=Enumerable.Range(0,5).Select(_=>Once(s,m)).ToArray();double Middle(Func<Run1,double> f)=>runs.Select(f).Order().ElementAt(2);
            double length=MenuDrawing.Length(s,m)*1000;
            Console.WriteLine($"{s.Id,-7}{m,-6} call {Middle(r=>r.Call),4:0.0} ms, first picture {Middle(r=>r.First),3:0}, over {Middle(r=>r.Done),4:0} of {length:0}, {Middle(r=>r.Pictures),3:0} pictures, gap {Middle(r=>r.Gap),3:0} (worst {runs.Max(r=>r.Gap):0}), click waits {Middle(r=>r.Usual),4:0.0}, at most {Middle(r=>r.Wait),3:0} (worst {runs.Max(r=>r.Wait):0}), work {Middle(r=>r.Work),4:0} ms | first time: call {cold.Call:0}, gap {cold.Gap:0}, wait {cold.Wait:0}");
            check(runs.All(r=>r.Done>0),$"{s.Id} {m}: it always ends");
            check(root.Opacity==1 && root.OpacityMask==null,$"{s.Id} {m}: the window is whole afterwards");
        }
        foreach(var s in Openings.Menus)foreach(var m in new[]{Moment.Open,Moment.Close}){
            Once(s,m,true);var runs=Enumerable.Range(0,5).Select(_=>Once(s,m,true)).ToArray();double Middle(Func<Run1,double> f)=>runs.Select(f).Order().ElementAt(2);
            Console.WriteLine($"large, {s.Id,-7}{m,-6} call {Middle(r=>r.Call),4:0.0} ms, over {Middle(r=>r.Done),4:0} of {MenuDrawing.Length(s,m)*1000:0}, {Middle(r=>r.Pictures),3:0} pictures, gap {Middle(r=>r.Gap),3:0} (worst {runs.Max(r=>r.Gap):0}), click waits at most {Middle(r=>r.Wait),3:0} (worst {runs.Max(r=>r.Wait):0}), work {Middle(r=>r.Work),4:0} ms");
        }
        // The window or the bar goes for good, and its orb with it. Or the window becomes the bar, and the orb goes on.
        foreach(var m in new[]{Moment.Close,Moment.Hide})foreach(bool orbs in new[]{false,true}){
            var all=Openings.Menus.SelectMany(s=>Enumerable.Range(0,6).Select(_=>Once(s,m,false,orbs))).ToArray();var w=all.Select(x=>x.Wait).Order().ToArray();
            Console.WriteLine($"{m}, the orb {(orbs?"goes on":"rests")}: longest click wait of {w.Length} closings: middle {w[w.Length/2]:0}, 9 of 10 under {w[w.Length*9/10]:0}, worst {w[^1]:0} ms; longest gap {all.Max(x=>x.Gap):0}");
        }
        window.Close();
    }
}
