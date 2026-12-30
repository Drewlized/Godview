using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrewOrbit;
using Moment=DrewOrbit.OpeningScore.MenuMoment;

// The three menu styles, moment by moment, around a stand-in for the bar and the menu.
static class MenuPictures{
    const int W=960,H=640;
    static readonly MenuPlace place=new(new(536,120,404,500),new(300,150,200,36),new(400,80),new(281,4,238,182));
    static void Menu(DrawingContext g){
        g.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(8,13,21)),new(new SolidColorBrush(Color.FromRgb(52,72,89)),1.4),place.Panel,26,26);
        for(int i=0;i<6;i++)g.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(17,30,46)),null,new(place.Panel.X+20,place.Panel.Y+70+i*66,place.Panel.Width-40,54),10,10);
    }
    static void Bar(DrawingContext g){
        g.DrawEllipse(new SolidColorBrush(Color.FromRgb(13,42,70)),new(new SolidColorBrush(Color.FromRgb(90,220,255)),2),place.Orb,49,49);
        g.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(12,20,34)),new(new SolidColorBrush(Color.FromRgb(83,105,126)),1),place.Bar,18,18);
    }
    static byte[] Picture(MenuStyle s,Moment m,double t,bool real,out BitmapSource picture){
        var v=new DrawingVisual();
        using(var g=v.RenderOpen()){
            if(real){
                g.DrawRectangle(new LinearGradientBrush(Color.FromRgb(58,84,110),Color.FromRgb(120,100,116),30),null,new(0,0,W,H));
                var look=MenuDrawing.Look(s,m,t,place);
                g.PushOpacity(look.Opacity);if(look.Shape!=null)g.PushClip(look.Shape);
                if(m is Moment.Open or Moment.Close)Menu(g);else Bar(g);
                if(look.Shape!=null)g.Pop();g.Pop();
            }
            MenuDrawing.Draw(g,s,m,t,place);
        }
        var b=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);b.Render(v);b.Freeze();picture=b;
        var all=new byte[W*H*4];b.CopyPixels(all,W*4,0);return all;
    }
    internal static void Run(string? save,Action<bool,string> check){
        foreach(var s in Openings.Menus){
            var rows=new List<BitmapSource[]>();
            foreach(var m in Enum.GetValues<Moment>()){
                double length=MenuDrawing.Length(s,m),works=m switch{Moment.Open=>MenuDrawing.Opens,Moment.Close=>MenuDrawing.Closes,Moment.Show=>.3,_=>.13};
                double[] moments=m==Moment.Open?[.03,.08,.13,.19,.26,.4]:m==Moment.Close?[.02,.05,.08,.11,.16,.24]:m==Moment.Show?[.03,.08,.12,.17,.25,.4]:[.02,.05,.08,.11,.15,.2];
                var row=new List<BitmapSource>();double most=0;
                foreach(double t in moments){var light=Picture(s,m,t,false,out _);most=Math.Max(most,light.Average(x=>(double)x));Picture(s,m,t,true,out var seen);row.Add(seen);}
                rows.Add([..row]);
                string what=$"{s.Id} {m}";
                check(most>.05,"there is light: "+what+" "+most);
                check(Picture(s,m,length,false,out _).Average(x=>(double)x)<.35,"the light has gone when its window closes: "+what+" "+Picture(s,m,length,false,out _).Average(x=>(double)x));
                var end=MenuDrawing.Look(s,m,works,place);
                check(m is Moment.Open or Moment.Show?end is {Shape:null,Opacity:>.99}:end.Opacity<.01,$"the menu keeps its speed: {what} {end}");
                var start=MenuDrawing.Look(s,m,0,place);
                check(m is Moment.Open or Moment.Show?start.Opacity<.01 || start.Shape is null || start.Shape.Bounds.Width<60 || start.Shape.Bounds.IsEmpty:start.Opacity>.99,$"starts where it was: {what} {start}");
                for(double t=0;t<=length;t+=.01){var look=MenuDrawing.Look(s,m,t,place);check(look.Opacity is >=0 and <=1.001,"a real strength: "+what);}
            }
            if(save==null)continue;
            var sheet=new DrawingVisual();
            using(var g=sheet.RenderOpen())for(int y=0;y<rows.Count;y++)for(int x=0;x<rows[y].Length;x++)g.DrawImage(rows[y][x],new(x*W/3d,y*H/3d,W/3d,H/3d));
            var all=new RenderTargetBitmap(W*2,H*4/3,96,96,PixelFormats.Pbgra32);all.Render(sheet);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(all));using var file=File.Create(Path.Combine(save,"menu-"+s.Id+".png"));png.Save(file);
            Console.WriteLine("menu "+s.Id+" drawn");
        }
    }
}
