using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Moment=DrewOrbit.OpeningScore.MenuMoment;

namespace DrewOrbit;

/// <summary>The openings and menu styles as looks for the settings, each with a small picture.</summary>
internal static class OpeningLooks
{
    /// <summary>One picture of each opening, below each other in the order of the list. Made with tests/opening-pictures --tiles.</summary>
    internal const int Wide=264,High=148;
    static readonly Lazy<BitmapSource> strip=new(()=>{
        using var file=typeof(OpeningLooks).Assembly.GetManifestResourceStream("openings.jpg")!;
        var b=BitmapFrame.Create(file,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);b.Freeze();return b;
    });
    internal static BitmapSource Still(int at){var b=new CroppedBitmap(strip.Value,new(0,at*High,Wide,High));b.Freeze();return b;}

    internal static LookPick[] Starts()=>[..Openings.Offered.Select(o=>new LookPick(o.Id,o.Title,o.Says,()=>new StartTile(Array.IndexOf(Openings.All,o)))),
        new(Openings.Mix,"A different one each time","Never the same one twice in a row",()=>new StartTile(-1)),new(Openings.None,"None","Godview just starts",()=>new StartTile(-2))];
    internal static LookPick[] Menus()=>[..Openings.OfferedMenus.Select(m=>new LookPick(m.Id,m.Title,m.Says,()=>new MenuTile(m))),
        new(Openings.Mix,"A different one each time","Never the same one twice in a row",()=>new MenuTile(null,true)),new(Openings.None,"None","The window just opens",()=>new MenuTile(null))];

    /// <summary>A still picture of an opening. -1 shows some of them, and -2 only the small bar.</summary>
    sealed class StartTile(int which):FrameworkElement{
        protected override void OnRender(DrawingContext g){
            var all=new Rect(RenderSize);g.DrawRectangle(Brushes.Black,null,all);
            void Fill(BitmapSource b,Rect r){double k=Math.Max(r.Width/Wide,r.Height/High);g.PushClip(new RectangleGeometry(r));g.DrawImage(b,new(r.X+(r.Width-Wide*k)/2,r.Y+(r.Height-High*k)/2,Wide*k,High*k));g.Pop();}
            if(which>=0)Fill(Still(which),all);
            else if(which==-1)for(int i=0;i<4;i++)Fill(Still(i*2%Openings.All.Length),new(i%2*all.Width/2,i/2*all.Height/2,all.Width/2,all.Height/2));
            else MenuTile.Bar(g,new(all.Width/2-24,all.Height/2+10,48,9),new(all.Width/2,all.Height/2-6),11);
        }
    }
}

/// <summary>A small window that opens in one menu style. It stands still until it is told to move.</summary>
internal sealed class MenuTile(MenuStyle? style,bool mix=false):FrameworkElement
{
    // The drawing is three times as large as its tile.
    const double W=396,H=222;
    internal static readonly MenuPlace Place=new(new(196,18,172,186),new(38,150,104,24),new(90,100),new(38,52,104,122));
    static ImageSource? window;
    MenuDrawing.Pictures? pictures;MenuStyle? drawn;
    long began;bool moving;
    internal static void Move(object tile,bool on){if(tile is MenuTile t)t.Run(on);}
    void Run(bool on){
        if(moving==on)return;
        moving=on;began=Environment.TickCount64;
        if(on){CompositionTarget.Rendering+=Frame;Unloaded+=Gone;}else{CompositionTarget.Rendering-=Frame;Unloaded-=Gone;}
        InvalidateVisual();
    }
    void Gone(object s,RoutedEventArgs e)=>Run(false);
    void Frame(object? s,EventArgs e)=>InvalidateVisual();
    internal static void Bar(DrawingContext g,Rect bar,Point orb,double r){
        var edge=new Pen(new SolidColorBrush(Color.FromRgb(70,78,84)),bar.Height/14);
        g.DrawEllipse(Brushes.Black,new(new SolidColorBrush((Color)ColorConverter.ConvertFromString(LookChoices.Accent().One)),r/9),orb,r,r);
        g.DrawRoundedRectangle(Brushes.Black,edge,bar,bar.Height/2,bar.Height/2);
    }
    static void Window(DrawingContext g){
        var P=Place.Panel;g.DrawRoundedRectangle(Brushes.Black,new(new SolidColorBrush(Color.FromRgb(70,78,84)),2),P,26,26);
        var part=new SolidColorBrush(Color.FromRgb(40,46,50));
        g.DrawEllipse(null,new(new SolidColorBrush((Color)ColorConverter.ConvertFromString(LookChoices.Accent().One)),3),new(P.X+P.Width/2,P.Y+58),24,24);
        g.DrawRoundedRectangle(part,null,new(P.X+44,P.Y+100,P.Width-88,9),4,4);g.DrawRoundedRectangle(part,null,new(P.X+18,P.Bottom-48,P.Width-36,28),14,14);
    }
    static ImageSource Taken(){
        if(window!=null)return window;
        var v=new DrawingVisual();using(var g=v.RenderOpen()){g.PushTransform(new TranslateTransform(-Place.Panel.X,-Place.Panel.Y));Window(g);g.Pop();}
        var b=new RenderTargetBitmap((int)Place.Panel.Width,(int)Place.Panel.Height,96,96,PixelFormats.Pbgra32);b.Render(v);b.Freeze();return window=b;
    }
    protected override void OnRender(DrawingContext g){
        double k=Math.Max(ActualWidth/W,ActualHeight/H);if(k<=0)return;
        double t=moving?(Environment.TickCount64-began)/1000d:-1;
        // Opens, stays, closes and stays away for a moment. A mix takes the next one each time.
        const double Turn=2.3,Leaves=1.5;var now=style;
        if(mix){var all=Openings.Menus;now=all[t<0?5:(int)(t/Turn)%all.Length];}
        if(t>=0)t%=Turn;
        g.PushClip(new RectangleGeometry(new(RenderSize)));g.PushTransform(new MatrixTransform(k,0,0,k,(ActualWidth-W*k)/2,(ActualHeight-H*k)/2));
        g.DrawRectangle(new LinearGradientBrush(Color.FromRgb(20,27,33),Color.FromRgb(34,30,42),30),null,new(-W,-H,3*W,3*H));
        Bar(g,Place.Bar,Place.Orb,34);
        var moment=t<Leaves?Moment.Open:Moment.Close;double at=t<0?.13:t<Leaves?t:t-Leaves;
        MenuLook look=now==null?new(null,at<=0 || t>=Leaves?0:1):at>=MenuDrawing.Length(now,moment)?new(null,moment==Moment.Open?1:0):MenuDrawing.Look(now,moment,at,Place);
        if(now!=null && MenuDrawing.Moves(now,moment)){
            if(drawn!=now){pictures=MenuDrawing.Prepare(now,Taken());drawn=now;}
            MenuDrawing.Pieces(g,now,moment,at,Place,pictures!,Place.Panel);if(moment==Moment.Close)look=new(null,0);
        }
        g.PushOpacity(look.Opacity);if(look.Shape!=null)g.PushClip(look.Shape);
        Window(g);
        if(look.Shape!=null)g.Pop();g.Pop();
        if(now!=null && at<MenuDrawing.Length(now,moment))MenuDrawing.Draw(g,now,moment,at,Place);
        g.Pop();g.Pop();
    }
}
