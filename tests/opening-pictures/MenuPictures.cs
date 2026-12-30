using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrewOrbit;
using Moment=DrewOrbit.OpeningScore.MenuMoment;

// The menu styles, moment by moment, around a stand-in for the bar and the menu.
static class MenuPictures{
    // The real sizes: the window in the lower right corner, and the small bar at the top in the middle.
    const int W=1160,H=640;
    static readonly Rect corner=new(W-20,H-20,40,40);
    static readonly MenuPlace fromBar=new(new(W-12-424,H-12-552,424,552),new(230,159,200,36),new(330,90.5),new(211,14,238,181)),fromCorner=fromBar with{Bar=corner,Orb=new(W,H),Whole=corner};
    static Color One=>(Color)ColorConverter.ConvertFromString(tone.One);
    static (string One,string Two) tone=(OrbLooks.Cyan,OrbLooks.Violet);
    static void Menu(DrawingContext g){
        var P=fromBar.Panel;var edge=new SolidColorBrush(Color.FromRgb(51,57,60));var part=new SolidColorBrush(Color.FromRgb(18,21,22));
        g.DrawRoundedRectangle(Brushes.Black,new(edge,1.4),P,26,26);
        g.DrawEllipse(null,new(new SolidColorBrush(One),5),new(P.X+212,P.Y+170),62,62);
        void Say(string text,double y,double size,Color c){var f=new FormattedText(text,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Arial"),size,new SolidColorBrush(c),1);g.DrawText(f,new(P.X+212-f.Width/2,y));}
        Say("How can I help?",P.Y+285,24,Colors.White);Say("Tap the orb or press",P.Y+325,13,Color.FromRgb(150,170,185));
        g.DrawRoundedRectangle(part,null,new(P.X+18,P.Y+430,388,46),23,23);g.DrawRoundedRectangle(part,null,new(P.X+18,P.Y+490,190,42),14,14);g.DrawRoundedRectangle(part,null,new(P.X+216,P.Y+490,190,42),14,14);
    }
    static void Bar(DrawingContext g){
        var p=fromBar;g.DrawEllipse(null,new(new SolidColorBrush(One),4),p.Orb,47,47);g.DrawEllipse(null,new(new SolidColorBrush((Color)ColorConverter.ConvertFromString(tone.Two)),2),p.Orb,39,39);
        g.DrawRoundedRectangle(Brushes.Black,new(new SolidColorBrush(Color.FromRgb(28,32,34)),1),p.Bar,18,18);
        var f=new FormattedText("Tap the orb to talk",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Arial"),13,Brushes.White,1);g.DrawText(f,new(p.Orb.X-f.Width/2,p.Bar.Y+10));
    }
    // What the program takes of the menu or the bar, a little sharper than one to one.
    static BitmapSource Taken(Rect where,Action<DrawingContext> draw){
        var v=new DrawingVisual();using(var g=v.RenderOpen()){g.PushTransform(new TranslateTransform(-where.X,-where.Y));draw(g);g.Pop();}
        var b=new RenderTargetBitmap((int)(where.Width*1.5),(int)(where.Height*1.5),144,144,PixelFormats.Pbgra32);b.Render(v);b.Freeze();return b;
    }
    static readonly Dictionary<(string,bool),MenuDrawing.Pictures> taken=new();
    static byte[] Picture(MenuStyle s,Moment m,double t,MenuPlace place,bool real,out BitmapSource picture){
        bool window=m is Moment.Open or Moment.Close;
        var v=new DrawingVisual();
        using(var g=v.RenderOpen()){
            if(real){
                g.DrawRectangle(new LinearGradientBrush(Color.FromRgb(58,84,110),Color.FromRgb(120,100,116),30),null,new(0,0,W,H));
                // From the bar and back, the bar is what stays.
                if(window && place==fromBar && m==Moment.Close)Bar(g);
                var look=MenuDrawing.Look(s,m,t,place);
                if(MenuDrawing.Moves(s,m)){
                    var where=window?place.Panel:place.Whole;
                    if(!taken.TryGetValue((s.Id,window),out var pictures))taken[(s.Id,window)]=pictures=MenuDrawing.Prepare(s,Taken(where,window?Menu:Bar));
                    MenuDrawing.Pieces(g,s,m,t,place,pictures,where);
                    // Only a window that opens is really there as well.
                    if(m!=Moment.Open)look=new(null,0);
                }
                g.PushOpacity(look.Opacity);if(look.Shape!=null)g.PushClip(look.Shape);
                if(window)Menu(g);else Bar(g);
                if(look.Shape!=null)g.Pop();g.Pop();
            }
            MenuDrawing.Draw(g,s,m,t,place);
        }
        var b=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);b.Render(v);b.Freeze();picture=b;
        var all=new byte[W*H*4];b.CopyPixels(all,W*4,0);return all;
    }
    static void Save(string file,List<BitmapSource[]> rows,double scale){
        double w=rows[0][0].PixelWidth*scale,h=rows[0][0].PixelHeight*scale;var sheet=new DrawingVisual();
        using(var g=sheet.RenderOpen())for(int y=0;y<rows.Count;y++)for(int x=0;x<rows[y].Length;x++)g.DrawImage(rows[y][x],new(x*w,y*h,w-2,h-2));
        var all=new RenderTargetBitmap((int)(w*rows[0].Length),(int)(h*rows.Count),96,96,PixelFormats.Pbgra32);all.Render(sheet);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(all));using var to=File.Create(file);png.Save(to);Console.WriteLine(Path.GetFileName(file)+" drawn");
    }
    internal static void Run(string? save,Action<bool,string> check){
        foreach(var s in Openings.Menus){
            var windows=new List<BitmapSource[]>();var bars=new List<BitmapSource[]>();
            foreach(var (m,place) in new[]{(Moment.Open,fromBar),(Moment.Close,fromBar),(Moment.Open,fromCorner),(Moment.Close,fromCorner),(Moment.Show,fromBar),(Moment.Hide,fromBar)}){
                double length=MenuDrawing.Length(s,m),works=m switch{Moment.Open=>MenuDrawing.Opens,Moment.Close=>MenuDrawing.Closes,Moment.Show=>.3,_=>.13};
                double[] moments=m==Moment.Open?[.03,.08,.13,.19,.26,.4]:m==Moment.Close?[.02,.05,.08,.11,.16,.24]:m==Moment.Show?[.03,.075,.1,.12,.15,.18,.24,.32]:[.015,.035,.055,.08,.11,.14,.17,.21];
                var row=new List<BitmapSource>();double most=0;bool window=m is Moment.Open or Moment.Close;
                foreach(double t in moments){
                    var light=Picture(s,m,t,place,false,out _);most=Math.Max(most,light.Average(x=>(double)x));
                    if(save==null)continue;
                    Picture(s,m,t,place,true,out var seen);row.Add(window?seen:new CroppedBitmap(seen,new(120,0,420,240)));
                }
                if(save!=null)(window?windows:bars).Add([..row]);
                string what=$"{s.Id} {m}{(place==fromCorner?" from the corner":"")}";
                check(most>.05,"there is light: "+what+" "+most);
                double left=Picture(s,m,length,place,false,out _).Average(x=>(double)x);
                check(left<.35,"the light has gone when its window closes: "+what+" "+left);
                var end=MenuDrawing.Look(s,m,works,place);
                check(m is Moment.Open or Moment.Show?end is {Shape:null,Opacity:>.99}:end.Opacity<.01,$"the menu keeps its speed: {what} {end}");
                var start=MenuDrawing.Look(s,m,0,place);
                check(m is Moment.Open or Moment.Show?start.Opacity<.01 || start.Shape is null || start.Shape.Bounds.Width<60 || start.Shape.Bounds.IsEmpty:start.Opacity>.99,$"starts where it was: {what} {start}");
                for(double t=0;t<=length;t+=.01){var look=MenuDrawing.Look(s,m,t,place);check(look.Opacity is >=0 and <=1.001,"a real strength: "+what);}
            }
            if(save==null)continue;
            Save(Path.Combine(save,"window-"+s.Id+".png"),windows,.4);Save(Path.Combine(save,"bar-"+s.Id+".png"),bars,.6);
        }
        Colored(save,check);Tiles(save,check);
    }
    // The light has the colors of the circle that was chosen.
    static void Colored(string? save,Action<bool,string> check){
        var rows=new List<BitmapSource[]>();
        foreach(var two in new[]{("#5FE0EE","#F0B04A"),("#FF86DC","#7D8CFF"),("#FF8FB4","#5FA8FF"),("#FFA07A","#FF6FAE"),("#9AA8FF","#FF7AE0")}){
            tone=two;MenuDrawing.Tones(two.Item1,two.Item2);taken.Clear();var row=new List<BitmapSource>();
            foreach(var s in Openings.Menus){Picture(s,Moment.Open,.13,fromBar,true,out var seen);row.Add(seen);}
            rows.Add([..row]);
        }
        var warm=Picture(Openings.Menus[0],Moment.Open,.13,fromBar,false,out _);
        tone=(OrbLooks.Cyan,OrbLooks.Violet);MenuDrawing.Tones(tone.One,tone.Two);taken.Clear();
        check(!warm.AsSpan().SequenceEqual(Picture(Openings.Menus[0],Moment.Open,.13,fromBar,false,out _)),"the light takes the colors of the circle");
        if(save!=null)Save(Path.Combine(save,"window-colors.png"),rows,.25);
    }
    // The small pictures in the settings.
    static void Tiles(string? save,Action<bool,string> check){
        check(OpeningLooks.Still(Openings.All.Length-1).PixelHeight==OpeningLooks.High,"a picture for every opening");
        var rows=new List<BitmapSource[]>();
        foreach(var all in new[]{OpeningLooks.Starts(),OpeningLooks.Menus()}){
            var row=new List<BitmapSource>();
            foreach(var look in all){
                var tile=(FrameworkElement)look.Picture();tile.Width=132;tile.Height=74;tile.Measure(new(132,74));tile.Arrange(new(0,0,132,74));tile.UpdateLayout();
                var b=new RenderTargetBitmap(264,148,192,192,PixelFormats.Pbgra32);b.Render(tile);b.Freeze();row.Add(b);
                var p=new byte[264*148*4];b.CopyPixels(p,264*4,0);check(p.Average(x=>(double)x)>64.5,"there is a picture for "+look.Name+" "+p.Average(x=>(double)x));
            }
            while(row.Count<11)row.Add(row[0]);
            rows.Add([..row]);
        }
        if(save!=null)Save(Path.Combine(save,"settings-tiles.png"),rows,1);
    }
}
