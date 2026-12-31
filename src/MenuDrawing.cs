using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Moment=DrewOrbit.OpeningScore.MenuMoment;

namespace DrewOrbit;

/// <summary>Where everything is, in the measure of the drawing.</summary>
/// <param name="Bar">The strip under the circle of the small bar.</param>
/// <param name="Orb">The middle of that circle.</param>
/// <param name="Whole">The circle and the strip together.</param>
internal readonly record struct MenuPlace(Rect Panel,Rect Bar,Point Orb,Rect Whole);
/// <summary>How much of the real menu or bar shows at a moment. A null shape shows all of it.</summary>
internal readonly record struct MenuLook(Geometry? Shape,double Opacity=1);

/// <summary>The light around the menu while it opens and closes. Each style is only a function of time in seconds. The
/// menu itself takes .2 seconds to open and .12 to close. What stays longer is light, and it never takes a click.</summary>
internal static class MenuDrawing
{
    internal const double Opens=.2,Closes=.12,Corner=26;
    /// <summary>The usual gap between the small bar and the edge of the screen.</summary>
    internal const double Gap=14;
    static readonly Color White=Color.FromRgb(235,253,255);
    static Color Cyan,Blue,Violet,Gold,Pink;
    static MenuDrawing()=>Tones(OrbLooks.Cyan,OrbLooks.Violet);
    /// <summary>The light has the two colors of the circle. The normal circle keeps the first colors of each style.</summary>
    internal static void Tones(string one,string two){
        if(one==OrbLooks.Cyan && two==OrbLooks.Violet){
            (Cyan,Blue,Violet,Gold,Pink)=(Color.FromRgb(90,240,255),Color.FromRgb(80,130,255),Color.FromRgb(180,120,255),Color.FromRgb(255,170,80),Color.FromRgb(255,70,190));return;
        }
        Cyan=(Color)ColorConverter.ConvertFromString(one);Violet=Pink=(Color)ColorConverter.ConvertFromString(two);Blue=Mix(Cyan,Violet,.55);Gold=Mix(Violet,White,.35);
    }

    internal static double Length(MenuStyle s,OpeningScore.MenuMoment m)=>m switch{
        OpeningScore.MenuMoment.Open=>Opens+(s.Id switch{"line"=>.42,"glitch"=>.42,"tiles"=>.46,"liquid" or "bolt"=>.6,_=>.5}),
        OpeningScore.MenuMoment.Close=>Closes+.2,
        OpeningScore.MenuMoment.Show=>.5,_=>.24};
    internal static MenuLook Look(MenuStyle s,OpeningScore.MenuMoment m,double t,MenuPlace p)=>s.Id switch{
        "line"=>LineLook(m,t,p),"circle"=>CircleLook(m,t,p),
        "glitch"=>GlitchLook(m,t,p),"liquid"=>LiquidLook(m,t,p),"star"=>StarLook(m,t,p),"tiles"=>TilesLook(m,t,p),"bolt"=>BoltLook(m,t),_=>WeaveLook(m,t)};
    internal static void Draw(DrawingContext g,MenuStyle s,OpeningScore.MenuMoment m,double t,MenuPlace p){
        switch(s.Id){
            case "line":Line(g,m,t,p);break;case "circle":Circle(g,m,t,p);break;case "glitch":Glitch(g,m,t,p);break;
            case "liquid":Liquid(g,m,t,p);break;case "star":StarGate(g,m,t,p);break;case "tiles":TileLight(g,m,t,p);break;case "bolt":Bolt(g,m,t,p);break;default:Weave(g,m,t,p);break;}
    }

    /// <summary>Draws a few moments that nobody sees, so the first real ones don't wait for the program's own code to be made ready.</summary>
    internal static void Rehearse(MenuStyle s){
        var place=new MenuPlace(new(300,200,424,552),new(20,159,200,36),new(120,90),new(0,14,238,181));
        var small=BitmapSource.Create(8,8,96,96,PixelFormats.Pbgra32,null,new byte[8*8*4],8*4);var pictures=Moves(s,OpeningScore.MenuMoment.Open)?Prepare(s,small):null;
        foreach(var m in new[]{OpeningScore.MenuMoment.Open,OpeningScore.MenuMoment.Close,OpeningScore.MenuMoment.Show,OpeningScore.MenuMoment.Hide}){
            var picture=new DrawingVisual();using var g=picture.RenderOpen();
            foreach(double t in new[]{.03,.1,.18,.3}){Look(s,m,t,place);if(pictures!=null && Moves(s,m))Pieces(g,s,m,t,place,pictures,place.Panel);Draw(g,s,m,t,place);}
        }
    }

    // --- Small tools
    static double In(double x,double a=0,double b=1)=>Math.Clamp(x,a,b);
    static double Out(double x)=>1-Math.Pow(1-In(x),3);
    static double Soft(double x){x=In(x);return x*x*(3-2*x);}
    static double Mix(double a,double b,double t)=>a+(b-a)*t;
    static Color Mix(Color a,Color b,double t)=>Color.FromRgb((byte)Mix(a.R,b.R,t),(byte)Mix(a.G,b.G,t),(byte)Mix(a.B,b.B,t));
    static double Back(double x){x=In(x);const double k=1.4;return 1+(k+1)*Math.Pow(x-1,3)+k*Math.Pow(x-1,2);}
    static double Some(int i){double x=Math.Sin(i*127.1+3.7)*43758.5453;return x-Math.Floor(x);}
    static Color Clear(Color c,double a)=>Color.FromArgb((byte)(In(a)*255),c.R,c.G,c.B);
    static Brush Ink(Color c,double a){var b=new SolidColorBrush(Clear(c,a));b.Freeze();return b;}
    static Pen Stroke(Color c,double a,double w){var p=new Pen(Ink(c,a),w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};p.Freeze();return p;}
    static LinearGradientBrush Fade(Point a,Point b,params (Color C,double A,double At)[] stops){
        var brush=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=a,EndPoint=b};foreach(var s in stops)brush.GradientStops.Add(new(Clear(s.C,s.A),s.At));brush.Freeze();return brush;
    }
    static void Glow(DrawingContext g,Point p,double r,Color c,double a){
        if(a<=.004 || r<=0)return;
        var b=new RadialGradientBrush{GradientStops=[new(Clear(c,a),0),new(Clear(c,a*.32),.35),new(Clear(c,0),1)]};b.Freeze();g.DrawEllipse(b,null,p,r,r);
    }
    static void Lit(DrawingContext g,Geometry shape,Color c,double a,double w=1.5){
        if(a<=.01)return;
        g.DrawGeometry(null,Stroke(c,a*.07,14),shape);g.DrawGeometry(null,Stroke(c,a*.18,6),shape);g.DrawGeometry(null,Stroke(Mix(c,White,.5),a,w),shape);
    }
    static Geometry Box(Rect r,double corner,double grow=0){
        if(r.Width+2*grow<1 || r.Height+2*grow<1)return Geometry.Empty;
        r.Inflate(grow,grow);return new RectangleGeometry(r,corner+grow,corner+grow);
    }
    static void Streak(DrawingContext g,Point p,double l,Color c,double a){
        if(a<=.01 || l<=1)return;
        g.DrawRectangle(Fade(new(p.X-l,p.Y),new(p.X+l,p.Y),(c,0,0),(White,a,.5),(c,0,1)),null,new(p.X-l,p.Y-.8,l*2,1.6));Glow(g,p,l*.35,c,a*.35);
    }
    static void Star(DrawingContext g,Point p,double s,double a){
        if(a<=.01 || s<=.5)return;
        var shape=new StreamGeometry();using(var d=shape.Open()){d.BeginFigure(new(p.X,p.Y-s),true,true);foreach(var (x,y) in new[]{(s,0d),(0,s),(-s,0),(0,-s)})d.QuadraticBezierTo(p,new(p.X+x,p.Y+y),false,false);}
        g.DrawGeometry(Ink(White,a),null,shape);Glow(g,p,s*1.7,Cyan,a*.5);
    }
    static Point Curve(Point a,Point b,Point c,Point d,double u){double k=1-u;return new(k*k*k*a.X+3*k*k*u*b.X+3*k*u*u*c.X+u*u*u*d.X,k*k*k*a.Y+3*k*k*u*b.Y+3*k*u*u*c.Y+u*u*u*d.Y);}
    static Point Middle(Rect r)=>new(r.X+r.Width/2,r.Y+r.Height/2);
    // Everything except the menu itself.
    static void Outside(DrawingContext g,Rect panel,Action draw){
        g.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new(-20000,-20000,60000,60000)),Box(panel,Corner)));draw();g.Pop();
    }
    static readonly MenuLook All=new(null);
    static Geometry Part(Rect r,double from,double to)=>new RectangleGeometry(new(r.X+r.Width*In(from),r.Y-1,Math.Max(0,r.Width*(In(to)-In(from))),r.Height+2));

    // --- Light line: a blade of light slides the menu out behind it.
    static MenuLook LineLook(OpeningScore.MenuMoment m,double t,MenuPlace p){
        switch(m){
            case OpeningScore.MenuMoment.Open:{double e=Out(t/Opens);return e>=1?All:new(Part(p.Panel,1-e,1));}
            case OpeningScore.MenuMoment.Close:{double e=Soft(t/Closes);return e>=1?new(null,0):new(Part(p.Panel,e,1));}
            case OpeningScore.MenuMoment.Show:{
                double b=In(Back((t-.07)/.15));if(t<=.06)return new(null,0);
                double h=p.Whole.Height*b;return b>=1?All:new(new RectangleGeometry(new(p.Whole.X,Middle(p.Whole).Y-h/2,p.Whole.Width,h)));}
            default:{double e=Soft(t/.1);if(t>.1)return new(null,0);double h=p.Whole.Height*(1-e*.97);return new(new RectangleGeometry(new(p.Whole.X,Middle(p.Whole).Y-h/2,p.Whole.Width,h)));}
        }
    }
    static void Blade(DrawingContext g,double x,double top,double bottom,double f,(double W,double A)[] widths){
        foreach(var (w,a) in widths){
            double left=w>20?w*.3:w/2,all=w>20?w:w;
            g.DrawRectangle(Fade(new(x,top),new(x,bottom),(Cyan,0,0),(Cyan,a*f,.12),(White,a*f,.5),(Violet,a*f,.88),(Violet,0,1)),null,new(x-left,top,all,Math.Max(0,bottom-top)));
        }
    }
    static void Line(DrawingContext g,OpeningScore.MenuMoment m,double t,MenuPlace p){
        var P=p.Panel;var B=p.Bar;
        switch(m){
            case OpeningScore.MenuMoment.Open:{
                double e=Out(t/Opens),x=P.X+P.Width*(1-e),f=t<Opens?1:Math.Exp(-(t-Opens)*11);
                if(t<.22){
                    // From the button of the bar to the edge of the menu.
                    var from=new Point(B.Right-15,Middle(B).Y);var to=new Point(P.Right,Mix(from.Y,P.Y,In(t/.06)));var d=new PathGeometry([new PathFigure(from,[new BezierSegment(new(from.X+60,from.Y+60),new(P.Right,P.Y-120),to,true)],false)]);
                    Lit(g,d,Cyan,(1-t/.22)*.8);
                }
                Blade(g,x,P.Y-26*f,P.Bottom+26*f,f,[(90,.035),(44,.07),(18,.16),(7,.4),(2.4,1)]);
                Streak(g,new(x,P.Y+P.Height*.42),150,Cyan,f*.9);
                for(int i=0;i<46;i++){
                    double born=Some(i)*Opens,a=t-born;if(a<0 || a>.34)continue;
                    double sx=P.X+P.Width*(1-Out(born/Opens)),y=P.Y+Some(i+50)*P.Height,v=40+Some(i+90)*150,left=1-a/.34;
                    g.DrawRectangle(Ink(Mix(Mix(Cyan,Violet,Some(i+50)),White,.4),left*.9),null,new(sx-v*a*1.2,y+Math.Sin(i+a*9)*4,3+v*.06*left,1.2));
                }
                Lit(g,Box(P,Corner),Cyan,e>=1?f*.55:0);break;}
            case OpeningScore.MenuMoment.Close:{
                double x=P.X+P.Width*Soft(t/Closes),f=t<Closes?1:In(1-(t-Closes)/.1),mid=Middle(P).Y,h=(P.Height/2+20)*(t<Closes?1:f*f*f);
                Blade(g,x,mid-h,mid+h,f,[(40,.06),(14,.2),(2.4,1)]);if(t>Closes)Streak(g,new(x-20,mid),90*f,Cyan,f);break;}
            case OpeningScore.MenuMoment.Show:{
                double f=Math.Exp(-Math.Max(0,t-.16)*12);Streak(g,Middle(p.Whole),p.Whole.Width*.62*Out(t/.09)*(1+.5*(1-f)),Cyan,f);Lit(g,Box(B,18),Cyan,t>.1?f*.8:0);break;}
            default:{double f=In(1-(t-.08)/.12);Streak(g,Middle(p.Whole),p.Whole.Width*.6*f,Cyan,In(t*14)*f);break;}
        }
    }

    // --- The circle: Godview's circle flies to the menu's place and bursts open.
    static Point Flight(MenuPlace p,double u){
        var a=p.Orb;var z=new Point(p.Panel.X+p.Panel.Width*.5,p.Panel.Y+p.Panel.Height*.36);var m=new Point(Mix(a.X,z.X,.72),a.Y+Math.Min(20,p.Panel.Height*.04));double k=1-u;
        return new(k*k*a.X+2*k*u*m.X+u*u*z.X,k*k*a.Y+2*k*u*m.Y+u*u*z.Y);
    }
    static double Reach(MenuPlace p,Point z)=>Math.Sqrt(Math.Pow(Math.Max(z.X-p.Panel.X,p.Panel.Right-z.X),2)+Math.Pow(Math.Max(z.Y-p.Panel.Y,p.Panel.Bottom-z.Y),2))+4;
    static double Far(MenuPlace p)=>Math.Max(p.Whole.Width,p.Whole.Height);
    static MenuLook CircleLook(OpeningScore.MenuMoment m,double t,MenuPlace p){
        const double T=.085;var z=Flight(p,1);double far=Reach(p,z);
        switch(m){
            case OpeningScore.MenuMoment.Open:{if(t>=Opens)return All;double r=far*Out((t-T+.01)/(Opens-T));return new(new EllipseGeometry(z,r,r));}
            case OpeningScore.MenuMoment.Close:{double r=far*(1-Soft(t/Closes));return t>=Closes?new(null,0):new(new EllipseGeometry(z,r,r));}
            case OpeningScore.MenuMoment.Show:{if(t<=.05)return new(null,0);double e=Out((t-.05)/.17),r=20+Far(p)*e;return e>=1?All:new(new EllipseGeometry(p.Orb,r,r));}
            default:{if(t>.11)return new(null,0);double r=Mix(Far(p),10,Soft(t/.11));return new(new EllipseGeometry(p.Orb,r,r));}
        }
    }
    static void Dot(DrawingContext g,Point p,double s){
        if(s<=.02)return;
        Glow(g,p,46*s,Cyan,.55);g.DrawEllipse(Brushes.Black,null,p,11*s,11*s);g.DrawEllipse(null,Stroke(Colors.White,1,4*s),p,8*s,8*s);
    }
    static void Tail(DrawingContext g,MenuPlace p,double u0,double u1,double a){
        if(a<=.01)return;
        double way=(new Point(p.Panel.X,p.Panel.Y)-p.Orb).Length;int n=Math.Clamp((int)(way/7),8,160);
        for(int i=0;i<=n;i++){double v=i/(double)n,r=8*Math.Pow(v,.7)+.4;g.DrawEllipse(Ink(Mix(Mix(Violet,Cyan,v),White,v*.6),a*v*.75),null,Flight(p,Mix(u0,u1,v)),r,r);}
    }
    static void Ring(DrawingContext g,Point p,double r,Color c,double a,double w=1.5){if(r>0)Lit(g,new EllipseGeometry(p,r,r),c,a,w);}
    static void Circle(DrawingContext g,OpeningScore.MenuMoment m,double t,MenuPlace p){
        const double T=.085;var P=p.Panel;var z=Flight(p,1);double far=Reach(p,z);
        switch(m){
            case OpeningScore.MenuMoment.Open:{
                double u=In(t/T),at=u*(.4+.6*u),f=Math.Exp(-Math.Max(0,t-T)*13);
                void Trail()=>Tail(g,p,In(u*u-.62+Math.Max(0,t-T)*3),at,t<T?1:f);
                if(t<T)Trail();else Outside(g,P,Trail);
                if(t<T+.02)Dot(g,Flight(p,at),1+.5*u);
                if(t>T-.01){
                    g.PushClip(Box(P,Corner));
                    for(int i=0;i<3;i++){double since=t-T-i*.03,r=far*Out(since/(.17+i*.09));if(r>=1)Ring(g,z,r,new[]{Cyan,Violet,Blue}[i],Math.Exp(-Math.Max(0,since)*(9-i*1.5))*new[]{1,.55,.35}[i],2);}
                    g.Pop();
                    double q=t-T,s=In(1-q/.4);Glow(g,z,170,Cyan,.7*Math.Exp(-q*16));
                    if(s>.01)for(int i=0;i<34;i++){double a=Some(i)*Math.Tau,l=Out(q/.4)*(70+Some(i+9)*190);var (dy,dx)=Math.SinCos(a);var e=new Point(z.X+dx*l,z.Y+dy*l*.9);g.DrawLine(Stroke(Mix(i%7!=0?Cyan:Gold,White,.4),s,1.4),e,new(e.X-dx*14*s,e.Y-dy*14*s));}
                }
                Lit(g,Box(P,Corner),Cyan,t>.15?Math.Exp(-(t-.15)*9)*.8:0);Glow(g,p.Orb,60,Cyan,In(1-t/.3)*.8);break;}
            case OpeningScore.MenuMoment.Close:{
                double r=Math.Max(1,far*(1-Soft(t/Closes)));g.PushClip(Box(P,Corner));Ring(g,z,r,Cyan,t<Closes?.4+.6*Soft(t/Closes):0,2);g.Pop();
                if(t>Closes-.03){double u=1-Soft((t-Closes+.03)/.13);Tail(g,p,Math.Min(1,u+.5*Math.Sin(u*Math.PI)),u,In(1-(t-Closes-.06)/.14));if(u>.01)Dot(g,Flight(p,u),.9+.5*u);}
                double q=t-Closes-.1;if(q>0){Glow(g,p.Orb,60,Cyan,In(1-q/.1));Ring(g,p.Orb,40+q*200,Cyan,In(1-q/.1)*.8);}break;}
            case OpeningScore.MenuMoment.Show:{
                if(t<.075)Dot(g,p.Orb,Back(t/.1)*1.6);
                double q=t-.05;if(q>0){Ring(g,p.Orb,20+Out(q/.35)*70,Cyan,In(1-q/.35)*.9);Lit(g,Box(p.Bar,18),Cyan,t>.17?In(1-(t-.17)/.25)*.6:0);}break;}
            default:{if(t>.1)Dot(g,p.Orb,In(1-(t-.11)/.09)*1.4);break;}
        }
    }

    // --- Threads: fine threads from the bar weave the menu together.
    static MenuLook WeaveLook(OpeningScore.MenuMoment m,double t)=>m switch{
        OpeningScore.MenuMoment.Open=>new(null,t>=Opens?1:Soft((t-.05)/.13)),
        OpeningScore.MenuMoment.Close=>new(null,1-Soft(t/Closes)),
        OpeningScore.MenuMoment.Show=>new(null,Soft((t-.06)/.12)),
        _=>new(null,1-Soft(t/.12))};
    static Point Around(Rect r,double v){
        v=(v%1+1)%1;double s=v*2*(r.Width+r.Height);
        if(s<r.Width)return new(r.X+s,r.Y);s-=r.Width;if(s<r.Height)return new(r.Right,r.Y+s);s-=r.Height;if(s<r.Width)return new(r.Right-s,r.Bottom);return new(r.X,r.Bottom-(s-r.Width));
    }
    static void Threads(DrawingContext g,MenuPlace p,double h0,double h1,double strength){
        if(strength<=.01)return;
        var P=p.Panel;var from=p.Orb;
        for(int i=0;i<34;i++){
            var end=Around(P,i/34d+.01);double j=Some(i)-.5,dx=end.X-from.X;
            var a=new Point(from.X+dx*.08+j*110,Mix(from.Y,end.Y,.55)+Some(i+7)*50);var b=new Point(Mix(from.X,end.X,.8)+j*170,Mix(from.Y,end.Y,.62)+(Some(i+3)-.5)*90);
            double late=Some(i+20)*.22,u1=In(h1*(1+late)),u0=In(h0*(1+late));if(u1<=u0)continue;
            var c=Mix(i%3==1?Blue:Cyan,Violet,In((end.Y-P.Y)/P.Height*1.1-.1));
            var shape=new StreamGeometry();using(var d=shape.Open()){d.BeginFigure(Curve(from,a,b,end,u0),false,false);for(int k=1;k<=22;k++)d.LineTo(Curve(from,a,b,end,Mix(u0,u1,k/22d)),true,true);}
            shape.Freeze();g.DrawGeometry(null,Stroke(c,strength*.12,4),shape);g.DrawGeometry(null,Stroke(Mix(c,White,.35),strength*.85,1.1),shape);
            if(u1<1)Glow(g,Curve(from,a,b,end,u1),9,c,strength);
        }
    }
    static void Weave(DrawingContext g,OpeningScore.MenuMoment m,double t,MenuPlace p){
        var P=p.Panel;var B=p.Bar;
        switch(m){
            case OpeningScore.MenuMoment.Open:{
                double h=Out(t/.13),f=Math.Exp(-Math.Max(0,t-.14)*7);
                if(t<.07)Threads(g,p,0,h,f);else Outside(g,P,()=>Threads(g,p,In((t-.1)/.34),h,f));
                // The edge grows from eight places at once.
                double k=In((t-.05)/.12),a=Math.Exp(-Math.Max(0,t-.2)*6);
                if(k>=1)Lit(g,Box(P,Corner),Cyan,a);
                else if(k>0){
                    var edge=new StreamGeometry();using(var d=edge.Open())for(int i=0;i<8;i++){double c=(i+.5)/8,w=k/16;d.BeginFigure(Around(P,c-w),false,false);for(int n=1;n<=10;n++)d.LineTo(Around(P,c-w+2*w*n/10),true,true);}
                    Lit(g,edge,Cyan,a);
                }
                double s=t-.13;if(s>0)Star(g,new(P.Right-6,P.Y+6),34*Back(s/.09)*Math.Exp(-s*3.4),In(1-s/.38));break;}
            case OpeningScore.MenuMoment.Close:{
                double e=Soft(t/Closes);Lit(g,Box(P,Corner,-e*8),Violet,(1-e)*.9);Outside(g,P,()=>Threads(g,p,0,1-Soft((t-.03)/.2),In(t*22)*In(1-(t-.1)/.16)));break;}
            case OpeningScore.MenuMoment.Show:{
                double h=Out(t/.12);var c=Middle(p.Whole);
                for(int i=0;i<16;i++){
                    int s=(i&1)!=0?1:-1;double y=c.Y+(Some(i)-.5)*p.Whole.Height*.7,ex=c.X+s*Some(i+5)*p.Whole.Width*.45,sx=ex+s*(110+Some(i+2)*160),f=In(1-(t-.1)/.22),x1=Mix(sx,ex,h),x0=Mix(sx,ex,In(h-.55));
                    if(f<=.01 || Math.Abs(x1-x0)<1)continue;
                    var q=i%3!=0?Cyan:Violet;var pen=new Pen(Fade(new(x0,y),new(x1,y),(q,0,0),(Mix(q,White,.5),f,1)),1.3);pen.Freeze();
                    g.DrawGeometry(null,pen,new PathGeometry([new PathFigure(new(x0,y),[new QuadraticBezierSegment(new((x0+x1)/2,y+(Some(i+8)-.5)*30),new(x1,y),true)],false)]));
                }
                Lit(g,Box(B,18),Cyan,In(t*9)*In(1-(t-.15)/.3));double z=t-.12;if(z>0)Star(g,new(B.X+12,B.Y+4),20*Back(z/.08)*Math.Exp(-z*4),In(1-z/.3));break;}
            default:Lit(g,Box(B,18,Soft(t/.12)*10),Violet,Math.Sin(In(t/.2)*Math.PI)*.7);break;
        }
    }

    // --- Styles that show the menu in pieces draw a picture of it, taken once.
    /// <summary>The picture itself draws all of these moments, instead of being cut by the look.</summary>
    internal static bool Moves(MenuStyle s,Moment m)=>s.Id=="glitch" && m!=Moment.Show;
    /// <param name="Cool">Only its bright parts, in cyan. With Warm it makes the split colors.</param>
    internal sealed record Pictures(ImageSource All,ImageSource? Cool=null,ImageSource? Warm=null);
    internal static Pictures Prepare(MenuStyle s,ImageSource all)=>s.Id=="glitch" && all is BitmapSource b?new(all,Tint(b,Cyan),Tint(b,Pink)):new(all);
    static BitmapSource Tint(BitmapSource from,Color tone){
        int red=tone.R,green=tone.G,blue=tone.B;
        var b=from.Format==PixelFormats.Pbgra32?from:new FormatConvertedBitmap(from,PixelFormats.Pbgra32,null,0);
        int w=b.PixelWidth,h=b.PixelHeight;var all=new byte[w*h*4];b.CopyPixels(all,w*4,0);
        for(int i=0;i<all.Length;i+=4){int v=Math.Max(0,Math.Max(all[i],Math.Max(all[i+1],all[i+2]))-40)*255/215;all[i]=(byte)(v*blue/255);all[i+1]=(byte)(v*green/255);all[i+2]=(byte)(v*red/255);all[i+3]=(byte)v;}
        var tinted=BitmapSource.Create(w,h,b.DpiX,b.DpiY,PixelFormats.Pbgra32,null,all,w*4);tinted.Freeze();return tinted;
    }
    /// <param name="where">Where the picture was taken.</param>
    internal static void Pieces(DrawingContext g,MenuStyle s,Moment m,double t,MenuPlace p,Pictures pictures,Rect where){
        GlitchPieces(g,m,t,where,pictures);
    }
    static Geometry Track(IReadOnlyList<Point> points,bool closed=false){
        var shape=new StreamGeometry{FillRule=FillRule.Nonzero};
        if(points.Count>1)using(var d=shape.Open()){d.BeginFigure(points[0],closed,closed);for(int i=1;i<points.Count;i++)d.LineTo(points[i],true,true);}
        shape.Freeze();return shape;
    }
    static Point Mix(Point a,Point b,double t)=>new(Mix(a.X,b.X,t),Mix(a.Y,b.Y,t));
    static void Line(DrawingContext g,Point a,Point b,Color c,double strength,double w=1.5)=>Lit(g,Track([a,b]),c,strength,w);

    // --- Glitch: slices jump around in split colors and snap into place.
    // While the pieces fly in, the real menu is too faint to see, but Windows already gives it the clicks.
    static MenuLook PiecesLook(Moment m,double t)=>new(null,m switch{Moment.Open=>t>=Opens?1:.008,Moment.Close=>t>=Closes?0:1,_=>t>=.12?0:1});
    const int Slices=11;
    static readonly double[] cuts=Cuts();
    static double[] Cuts(){var r=new double[Slices+1];for(int i=0;i<Slices;i++)r[i+1]=r[i]+.4+Some(i+31);return [..r.Select(v=>v/r[Slices])];}
    // How broken it is, the share of slices that are there, and which jump we are in.
    static (double Broken,double Seen,int Jump)? Broken(Moment m,double t)=>m switch{
        Moment.Open when t<Opens=>(Math.Pow(1-t/Opens,.8),In(.25+t/.12),(int)(t*42)),
        // Once more for a moment, over the menu that already works.
        Moment.Open when t is >.29 and <.335=>(.22,1,(int)(t*42)),
        Moment.Close when t<Closes=>(.25+.75*t/Closes,1.02-Soft(t/Closes)*.8,(int)(t*50)+40),_=>null};
    static bool Slice(int i,double broken,double seen,int jump,out double x,out bool far){
        far=Some(i*3+jump*17)>.55;x=(Some(i+jump*13)-.5)*230*broken*(far?1:.25);return Some(i*7+2)<seen;
    }
    static void GlitchPieces(DrawingContext g,Moment m,double t,Rect P,Pictures pictures){
        if(m==Moment.Hide){
            int q=(int)(t*50)+9;double a=In(t/.12);if(t>=.12 || Some(q)<a*.5)return;
            g.PushClip(new RectangleGeometry(new(P.X-60,P.Y+Some(q)*60*a,P.Width+120,Math.Max(1,P.Height*(1-(Some(q)+Some(q+9))*.35*a)))));
            g.DrawImage(pictures.All,new(P.X+(Some(q+4)-.5)*60*a,P.Y,P.Width,P.Height));g.Pop();return;
        }
        if(Broken(m,t) is not var (broken,seen,jump))return;
        for(int i=0;i<Slices;i++){
            if(!Slice(i,broken,seen,jump,out double x,out _))continue;
            g.PushClip(new RectangleGeometry(new(P.X+x,P.Y+cuts[i]*P.Height,P.Width,(cuts[i+1]-cuts[i])*P.Height)));g.DrawImage(pictures.All,new(P.X+x,P.Y,P.Width,P.Height));g.Pop();
        }
        for(int k=0;k<2;k++){
            if((k==0?pictures.Cool:pictures.Warm) is not {} ghost)continue;
            double s=(k!=0?1:-1)*(3+13*broken)*(Some(jump+k*5)+.4);
            g.PushOpacity(In(broken*1.7)*seen*.75);g.DrawImage(ghost,new(P.X+s,P.Y+(Some(jump*3+k)-.5)*6*broken,P.Width,P.Height));g.Pop();
        }
    }
    static MenuLook GlitchLook(Moment m,double t,MenuPlace p){
        if(m!=Moment.Show)return PiecesLook(m,t);
        if(t>=.17)return All;
        int q=(int)(t*42);double a=1-t/.17;var W=p.Whole;
        return new(new RectangleGeometry(new(W.X-4+Some(q+4)*40*a,W.Y-4+Some(q)*60*a,W.Width+8,Math.Max(1,(W.Height+8)*(1-(Some(q)+Some(q+9))*.35*a)))),t<=.001?0:Some(q+3)>.3?1:.15);
    }
    static void Bits(DrawingContext g,double count,int jump,Rect r,double wide,double high,double strength,params Color[] tones){
        for(int i=0;i<count;i++)g.DrawRectangle(Ink(tones[i%tones.Length],strength*Some(i+jump*9)),null,new(Math.Round(r.X+Some(i*2+jump*7)*r.Width),Math.Round(r.Y+Some(i*5+jump*3)*r.Height),8+Some(i+jump*5)*wide,2+Some(i+jump)*high));
    }
    static void Glitch(DrawingContext g,Moment m,double t,MenuPlace p){
        var P=p.Panel;var W=p.Whole;
        if(Broken(m,t) is var (broken,seen,jump)){
            for(int i=0;i<Slices;i++){
                if(!Slice(i,broken,seen,jump,out double x,out bool far))continue;
                double y=P.Y+cuts[i]*P.Height,h=(cuts[i+1]-cuts[i])*P.Height,s=12*broken+Math.Abs(x)*.12;
                g.DrawRectangle(Ink(Cyan,.75*broken),null,new(P.X+x-s,y,s,h));g.DrawRectangle(Ink(Pink,.75*broken),null,new(P.Right+x,y,s,h));
                if(!far)continue;
                g.DrawRectangle(Ink((i&1)!=0?Cyan:Pink,.16*broken),null,new(P.X+x,y,P.Width,h));g.DrawRectangle(Ink(White,.8*broken),null,new(P.X+x-s*2,y,P.Width+s*4,1.2));
            }
            Bits(g,16*broken,jump,new(P.X-60,P.Y-10,P.Width+80,P.Height+20),70,9,.55,Cyan,Pink,White,Violet);
        }
        switch(m){
            case Moment.Open:{
                int q=(int)(t*42);
                if(t<.07)for(int i=0;i<9;i++){double u=(i+Some(i+q))/9;var a=Mix(p.Orb,new(P.X+P.Width*.5,P.Y+P.Height*.4),u);g.DrawRectangle(Ink((i&1)!=0?Cyan:Pink,.8),null,new(Math.Round(a.X+(Some(i+q*3)-.5)*90),Math.Round(a.Y),20+Some(i*q+1)*80,3+Some(i)*5));}
                double f=t<Opens?0:Math.Exp(-(t-Opens)*16);
                if(f>.01){
                    g.PushClip(Box(P,Corner));g.DrawRectangle(Ink(White,f*.28),null,P);g.DrawRectangle(Ink(Cyan,f*.7),null,new(P.X,P.Y+P.Height*In((t-Opens)/.16),P.Width,3));g.Pop();
                }
                Lit(g,Box(P,Corner),Cyan,t<Opens?0:Math.Exp(-(t-Opens)*8));break;}
            case Moment.Close:{
                int q=(int)(t*50)+40;double f=t<Closes?0:In(1-(t-Closes)/.1);
                if(f>.01)for(int i=0;i<10;i++)g.DrawRectangle(Ink((i&1)!=0?Cyan:Violet,f*.7),null,new(P.X+Some(i+q)*P.Width*.8,P.Y+Some(i*3+q)*P.Height,(20+Some(i)*110)*f,2));break;}
            case Moment.Show:
                Bits(g,14*In(1-t/.17),(int)(t*42),new(W.X-30,W.Y+20,W.Width+20,W.Height-20),60,6,.8,Cyan,Pink,White);Lit(g,Box(p.Bar,18),Cyan,t>.17?Math.Exp(-(t-.17)*9)*.8:0);break;
            default:{double f=In(1-(t-.1)/.1);Bits(g,9*f,(int)(t*50)+9,new(W.X,W.Y+20,W.Width*.8,W.Height-20),50,1,.8*f,Cyan,Pink);break;}
        }
    }

    // --- Liquid: a drop falls from the bar, splashes and spreads.
    const double Falls=.08;
    static Point Splash(Rect P)=>new(P.X+P.Width*.52,P.Y+P.Height*.34);
    static Geometry Smooth(Point[] r){
        var shape=new StreamGeometry{FillRule=FillRule.Nonzero};
        using(var d=shape.Open()){d.BeginFigure(Mix(r[0],r[1],.5),true,true);for(int i=1;i<=r.Length;i++)d.QuadraticBezierTo(r[i%r.Length],Mix(r[i%r.Length],r[(i+1)%r.Length],.5),true,true);}
        shape.Freeze();return shape;
    }
    // A round drop at e = 0 and the menu at e = 1.
    static Geometry Blob(Rect P,double e,double wobble,double t){
        var z=Splash(P);var r=new Point[96];
        for(int i=0;i<r.Length;i++){
            double a=i/(double)r.Length*Math.Tau,x=Math.Cos(a),y=Math.Sin(a),far=Math.Min((x>0?P.Right-z.X:z.X-P.X)/Math.Max(Math.Abs(x),1e-4),(y>0?P.Bottom-z.Y:z.Y-P.Y)/Math.Max(Math.Abs(y),1e-4));
            foreach(var c in new Point[]{new(P.X+Corner,P.Y+Corner),new(P.Right-Corner,P.Y+Corner),new(P.X+Corner,P.Bottom-Corner),new(P.Right-Corner,P.Bottom-Corner)}){
                double X=z.X+x*far,Y=z.Y+y*far;if((X-c.X)*(c.X-z.X)<=0 || (Y-c.Y)*(c.Y-z.Y)<=0)continue;
                double dx=c.X-z.X,dy=c.Y-z.Y,b=x*dx+y*dy,q=b*b-(dx*dx+dy*dy-Corner*Corner);if(q>0)far=Math.Min(far,b+Math.Sqrt(q));
            }
            double k=In(e*(1+.17*Math.Sin(3*a+1.2)*(1-e)+.1*Math.Sin(5*a+4)*(1-e))),to=Math.Max(1,Mix(17,far,k)+wobble*(Math.Sin(3*a+t*26)*.6+Math.Sin(5*a-t*31+1)*.4));
            r[i]=new(z.X+x*to,z.Y+y*to);
        }
        return Smooth(r);
    }
    static void Rim(DrawingContext g,Geometry shape,Rect r,double a){
        if(a<.01)return;
        foreach(var (w,k) in new[]{(12d,.14),(5,.3),(2,1)}){var pen=new Pen(Fade(r.TopLeft,r.BottomRight,(White,a*k,0),(Cyan,a*k,.35),(Blue,a*k,.7),(Violet,a*k,1)),w);pen.Freeze();g.DrawGeometry(null,pen,shape);}
    }
    static void Water(DrawingContext g,Geometry shape,double a=1)=>g.DrawGeometry(Ink(Colors.Black,a*.92),null,shape);
    static void Bead(DrawingContext g,Point p,double r,Color c,double a,double w=1.2){if(r>.1 && a>.01){var e=new EllipseGeometry(p,r,r);Water(g,e,a*.9);Lit(g,e,c,a,w);}}
    // Points the way it moves, with a tail behind it.
    static void Drop(DrawingContext g,Point at,double r,Vector way,double tail){
        double A=Math.Atan2(way.Y,way.X);var (S,C)=Math.SinCos(A);Point P(double u,double v)=>new(at.X+u*C-v*S,at.Y+u*S+v*C);
        var shape=new StreamGeometry();using(var d=shape.Open()){
            d.BeginFigure(P(r,0),true,true);d.BezierTo(P(r,r*.62),P(r*.5,r),P(0,r),true,true);d.BezierTo(P(-r*.8,r),P(-r*tail*.6,r*.18),P(-r*tail,0),true,true);
            d.BezierTo(P(-r*tail*.6,-r*.18),P(-r*.8,-r),P(0,-r),true,true);d.BezierTo(P(r*.5,-r),P(r,-r*.62),P(r,0),true,true);}
        shape.Freeze();Water(g,shape);Rim(g,shape,new(at.X-r,at.Y-r,2*r,2*r),1);Glow(g,new(at.X-r*.35,at.Y-r*.4),r*.8,White,.8);
    }
    // The water between the bar's circle and the drop, thinner until it tears.
    static void Neck(DrawingContext g,Point a,Point b,double r,double k){
        var way=b-a;if(way.Length<4)return;way.Normalize();var side=new Vector(way.Y,-way.X);double w=22*(1-k*.6),thin=Math.Max(.8,9*(1-k*1.1));var m=Mix(a,b,.5);
        var shape=new StreamGeometry();using(var d=shape.Open()){
            d.BeginFigure(a+side*w,true,true);d.QuadraticBezierTo(a+way*w*.8+side*thin,m+side*thin,true,true);d.QuadraticBezierTo(b-way*r+side*thin,b+side*r*.85,true,true);d.LineTo(b-side*r*.85,true,true);
            d.QuadraticBezierTo(b-way*r-side*thin,m-side*thin,true,true);d.QuadraticBezierTo(a+way*w*.8-side*thin,a-side*w,true,true);d.QuadraticBezierTo(a-way*w*1.4,a+side*w,true,true);}
        shape.Freeze();Water(g,shape);Rim(g,shape,new(a.X-w,a.Y,2*w,Math.Max(1,Math.Abs(b.Y-a.Y))),.8);
    }
    static (double E,double Wobble) Spread(double t)=>t<Falls?(0,0):(1-Math.Pow(1-In((t-Falls)/(Opens-Falls)),2.2),26*Math.Exp(-(t-Falls)*9)*In((t-Falls)*22));
    // The bar: a drop hangs from the edge of the screen, falls, and swells up into the strip and its circle.
    const double Hangs=.05,Lands=.09,Settles=.22,Gathers=.1;
    static double Rise(double t)=>1-Math.Pow(1-In((t-Lands)/(Settles-Lands)),2.4);
    // One outline for both: a round strip, and over it a hill that takes in the circle. e = 0 is a drop, e = 1 is all of it.
    static Geometry Swell(MenuPlace p,double e,double t){
        var B=p.Bar;var z=Middle(B);double loose=(1-e)*In(e*9),half=Mix(9,B.Width/2+2,Out(e*1.5)),thick=Mix(9,B.Height/2+1.5,In(e*2)),top=p.Whole.Y-6,bulge=Mix(12,p.Whole.Width/2-6,e*e);
        double high=Math.Max(0,(z.Y-top)*In(Back(e)*1.02)-thick);var r=new List<Point>();
        double Wave(double v)=>loose*(Math.Sin(v*.062+t*34)*13+Math.Sin(v*.027-t*47)*11);
        // Over the top from left to right. The hill has steep sides, so nothing of the circle is cut off for long.
        for(int i=0;i<=48;i++){
            double x=Mix(-half,half,i/48d),edge=Math.Min(1,(half-Math.Abs(x))/thick),round=Math.Sqrt(1-(1-edge)*(1-edge)),hill=Math.Exp(-Math.Pow(Math.Abs(x)/bulge,2+2*e));
            r.Add(new(z.X+x,z.Y-thick*round-high*hill+Wave(x)*(.45+hill)));
        }
        for(int i=1;i<48;i++){
            double x=Mix(half,-half,i/48d),edge=Math.Min(1,(half-Math.Abs(x))/thick),round=Math.Sqrt(1-(1-edge)*(1-edge));
            r.Add(new(z.X+x,z.Y+thick*round+Wave(x+90)*.35));
        }
        return Smooth([..r]);
    }
    // Water that hangs from the edge of the screen and reaches down to a drop.
    static void Hanging(DrawingContext g,Point from,double wide,Point drop,double r,double thin){
        double way=drop.Y-from.Y;if(way<1)return;
        var shape=new StreamGeometry();using(var d=shape.Open()){
            d.BeginFigure(new(from.X-wide,from.Y),true,true);d.BezierTo(new(from.X-wide*.4,from.Y+2),new(from.X-thin,from.Y+way*.25),new(from.X-thin,from.Y+way*.5),true,true);
            d.QuadraticBezierTo(new(drop.X-thin,drop.Y-r),new(drop.X-r,drop.Y),true,true);d.BezierTo(new(drop.X-r,drop.Y+r*1.33),new(drop.X+r,drop.Y+r*1.33),new(drop.X+r,drop.Y),true,true);
            d.QuadraticBezierTo(new(drop.X+thin,drop.Y-r),new(from.X+thin,from.Y+way*.5),true,true);d.BezierTo(new(from.X+thin,from.Y+way*.25),new(from.X+wide*.4,from.Y+2),new(from.X+wide,from.Y),true,true);}
        shape.Freeze();Water(g,shape);Rim(g,shape,new(from.X-wide*.5,from.Y,wide,way+r),1);Glow(g,new(drop.X-r*.35,drop.Y-r*.3),r*.9,White,.8);
    }
    static void Ripples(DrawingContext g,Point z,double q,double wide){
        for(int i=0;i<2;i++){double k=(q-i*.07)/(.27+i*.05);if(k is >0 and <1)Lit(g,new EllipseGeometry(z,wide*(.25+.75*Out(k)),wide*(.05+.17*Out(k))),i==0?Cyan:Violet,(1-k)*(.95-.25*i),2);}
    }
    static void BarFills(DrawingContext g,double t,MenuPlace p){
        var z=Middle(p.Bar);var edge=new Point(p.Orb.X,p.Whole.Y-Gap);double lower=edge.Y+46;
        if(t<Hangs){double u=Soft(t/Hangs);Hanging(g,edge,16+30*u,new(edge.X,Mix(edge.Y+3,lower,u)),5+5*u,Mix(14,2.6,u));Glow(g,edge,60,Cyan,.6*u);return;}
        if(t<Lands){
            double u=(t-Hangs)/(Lands-Hangs),y=Mix(lower,z.Y,u*u);
            // What stays behind at the edge draws back.
            Hanging(g,edge,46*(1-u*.7),new(edge.X,edge.Y+30*(1-u)),3.5*(1-u)+.5,1.6);Bead(g,new(edge.X,Mix(lower,y,.35)),2.6,Cyan,.9);
            Drop(g,new(edge.X,y),10,new(0,1),2.4+2.2*u);return;
        }
        double q=t-Lands,e=Rise(t);
        if(e<1){var shape=Swell(p,e,t);Water(g,shape,.75*Math.Pow(1-e,1.5));Rim(g,shape,p.Whole,In((1-e)*3));}
        Ripples(g,new(z.X,z.Y+4),q,p.Bar.Width*.95);Glow(g,z,90,Cyan,.8*Math.Exp(-q*16));
        // Droplets jump up in a crown and fall back in, each with its own small ring.
        for(int i=0;i<9;i++){
            double s=(i&1)!=0?1:-1,air=.17+Some(i+5)*.13,k=q/air,x=z.X+s*(12+Some(i)*p.Bar.Width*.42)*(.35+.65*Math.Min(1,k)),r=1.8+Some(i+3)*3.2;
            if(k<1)Bead(g,new(x,z.Y-10-(48+Some(i+8)*78)*4*k*(1-k)),r,i%3!=0?Cyan:Violet,1,1.3);
            else{double f=(q-air)/.11;if(f<1)Lit(g,new EllipseGeometry(new(x,z.Y-p.Bar.Height/2+1),4+16*f,1+4*f),i%3!=0?Cyan:Violet,(1-f)*.8,1.2);}
        }
        Lit(g,Box(p.Bar,18,1),Cyan,In(q*14)*Math.Exp(-Math.Max(0,t-Settles)*11));
    }
    static void BarDrains(DrawingContext g,double t,MenuPlace p){
        var z=Middle(p.Bar);var edge=new Point(p.Orb.X,p.Whole.Y-Gap);
        if(t<Gathers){double e=1-Soft(t/Gathers);var shape=Swell(p,e,t);Water(g,shape,.7*(1-e));Rim(g,shape,p.Whole,In(t*30));return;}
        // The edge of the screen reaches down for the drop and pulls it up.
        double u=In((t-Gathers)/.105),y=Mix(z.Y,edge.Y+2,u*u*(1.5-.5*u));
        if(u<1){
            if(u>.3)Hanging(g,edge,14+26*Soft((u-.3)/.4),new(edge.X,Math.Max(edge.Y+2,Mix(edge.Y,y,In((u-.3)/.45)))),Mix(3,9,In((u-.3)/.45)),1.8);
            if(u<.75)Drop(g,new(edge.X,y),10*(1-.25*u),new(0,-1),2+3*u);
            double q=t-Gathers;Lit(g,new EllipseGeometry(new(z.X,z.Y+4),14+q*420,3+q*80),Cyan,(1-u)*.7,1.4);
        }
        double f=In((t-.19)/.015)*In(1-(t-.205)/.035);Streak(g,edge,90*f,Cyan,f);
    }
    static MenuLook LiquidLook(Moment m,double t,MenuPlace p){
        switch(m){
            case Moment.Open:{if(t<Falls)return new(null,0);if(t>=Opens)return All;var (e,w)=Spread(t);return new(Blob(p.Panel,e,w,t));}
            case Moment.Close:return t<=0?All:t>=Closes?new(null,0):new(Blob(p.Panel,1-Soft(t/Closes),16*Math.Sin(t/Closes*Math.PI),t));
            case Moment.Show:return t<Lands?new(null,0):t>=Settles?All:new(Swell(p,Rise(t),t));
            default:return t<=0?All:t>=Gathers?new(null,0):new(Swell(p,1-Soft(t/Gathers),t));
        }
    }
    static void Liquid(DrawingContext g,Moment m,double t,MenuPlace p){
        var P=p.Panel;var z=Splash(P);var o=p.Orb;
        switch(m){
            case Moment.Open:{
                if(t<Falls){
                    double u=t/Falls,v=u*u,r=9+8*u;var at=Mix(o,z,v);
                    if(v<.42)Neck(g,o,at,r,v/.42);else for(int i=0;i<4;i++)Bead(g,Mix(o,z,.12+.09*i+v*.25*i*.4),3.6-i*.6,Cyan,.8,1);
                    Drop(g,at,r,z-o,1.5+3*u);break;
                }
                var (e,w)=Spread(t);var shape=Blob(P,e,w,t);double q=t-Falls;
                Outside(g,P,()=>{Water(g,shape,In(w/2)*In(w/8));Rim(g,shape,P,In(w/5));});
                g.PushClip(Box(P,Corner));Rim(g,shape,P,In(w/4));
                for(int i=0;i<3;i++){double k=(q-i*.045)/(.34+i*.08);if(k is >0 and <1)Lit(g,new EllipseGeometry(z,Out(k)*P.Width*.85,Out(k)*P.Width*.62),new[]{Cyan,Blue,Violet}[i],(1-k)*new[]{.7,.45,.3}[i],2);}
                g.Pop();Glow(g,z,150,Cyan,.7*Math.Exp(-q*18));
                if(q<.45)for(int i=0;i<15;i++){
                    double a=-Math.PI*(.04+.92*Some(i+60)),v=420+Some(i)*620;var at=new Point(z.X+Math.Cos(a)*v*q*1.3,z.Y+Math.Sin(a)*v*q+1500*q*q);
                    if(!shape.FillContains(at))Bead(g,at,(2+Some(i+4)*5)*In(1-q/.45),i%3!=0?Cyan:Violet,In(1-q/.4),1.3);
                }
                Lit(g,Box(P,Corner),Cyan,t>.24?Math.Exp(-(t-.24)*7)*.6:0);break;}
            case Moment.Close:{
                if(t<Closes){if(t>0){var shape=Blob(P,1-Soft(t/Closes),16*Math.Sin(t/Closes*Math.PI),t);g.PushClip(Box(P,Corner,1));Rim(g,shape,P,.9);g.Pop();}break;}
                double q=(t-Closes)/.1,u=Out(q);
                if(q<1)Drop(g,Mix(z,o,u),17*(1-.5*u),o-z,4-2*u);else{double f=In(1-(q-1)/.8);Ring(g,o,14+40*(1-f),Cyan,f);Glow(g,o,50,Cyan,f*.8);}break;}
            case Moment.Show:BarFills(g,t,p);break;
            default:BarDrains(g,t,p);break;
        }
    }

    // --- Star gate: the star of the logo lights up, turns and opens.
    // Its reach, how full its sides are (.52 hollow, 1 straight) and how far it is turned.
    static Geometry Gate(Point z,double reach,double full,double turn){
        var r=new Point[96];var (S,C)=Math.SinCos(turn);
        for(int i=0;i<r.Length;i++){var (y,x)=Math.SinCos(i/(double)r.Length*Math.Tau);double k=reach/Math.Pow(Math.Pow(Math.Abs(x),full)+Math.Pow(Math.Abs(y),full),1/full);r[i]=new(z.X+(x*C-y*S)*k,z.Y+(x*S+y*C)*k);}
        return Track(r,true);
    }
    static void Rays(DrawingContext g,Point z,double wide,double high,double a){
        if(a<=.01)return;
        foreach(var way in new Vector[]{new(wide,0),new(0,high)}){
            if(way.Length<1)continue;
            foreach(var (w,k) in new[]{(1.6,1d),(6,.25)}){
                var brush=Fade(z-way,z+way,(Violet,0,0),(Cyan,a*k*.5,.3),(White,a*k,.5),(Cyan,a*k*.5,.7),(Violet,0,1));
                g.DrawRectangle(brush,null,way.X>0?new(z.X-wide,z.Y-w/2,wide*2,w):new(z.X-w/2,z.Y-high,w,high*2));
            }
        }
    }
    static (double Reach,double Full,double Turn,double Open) Gate(MenuPlace p,Moment m,double t){
        double half=Math.Sqrt(p.Panel.Width*p.Panel.Width+p.Panel.Height*p.Panel.Height)/2*1.75;
        switch(m){
            case Moment.Open:{double u=In((t-.05)/(Opens-.05)),e=u*u*(1.6-.6*u);return(Mix(46*Out(t/.05),half,e),Mix(.52,1.05,u*u),-(1-Out(t/.17))*Math.PI/2,u);}
            case Moment.Close:{double e=Soft(t/Closes);return(Mix(half,30,e),Mix(1.05,.52,Out(e)),e*Math.PI/2,1-e);}
            case Moment.Show:{double u=In((t-.05)/.14),e=u*u*(1.7-.7*u);return(Mix(30*Out(t/.05),330,e),Mix(.52,1,u),-(1-Out(t/.16))*Math.PI/2,u);}
            default:{double e=Soft(t/.12);return(Mix(330,10,e),Mix(1,.52,Out(e)),e*Math.PI/2,1-e);}
        }
    }
    static MenuLook StarLook(Moment m,double t,MenuPlace p){
        if(m switch{Moment.Open=>t<.05,Moment.Show=>t<=.05,Moment.Close=>t>=Closes,_=>t>=.12})return new(null,0);
        var (reach,full,turn,open)=Gate(p,m,t);
        return open>=1?All:new(Gate(m is Moment.Open or Moment.Close?Middle(p.Panel):p.Orb,reach,full,turn));
    }
    static void StarGate(DrawingContext g,Moment m,double t,MenuPlace p){
        var P=p.Panel;var z=Middle(P);var o=p.Orb;var (reach,full,turn,open)=Gate(p,m,t);
        // The rays end before the edge of the light's window.
        double wide=P.Width/2+110,high=P.Height/2+110;
        switch(m){
            case Moment.Open:{
                double f=t<Opens?1:Math.Exp(-(t-Opens)*9),i0=Out(t/.05);
                if(t<Opens){
                    if(t>=.05)g.PushClip(Box(P,Corner));
                    var shape=Gate(z,reach,full,turn);g.DrawGeometry(Ink(White,t<.05?1:Math.Pow(1-open,2.2)),null,shape);
                    if(t>=.05){for(int k=1;k<4;k++)Lit(g,Gate(z,reach*(1-k*.17),full,turn-k*.1),new[]{Cyan,Blue,Violet}[k-1],(1-open)*.6/k,1.6);Lit(g,shape,Cyan,1-.4*open,2.6);g.Pop();}
                }
                double grow=Out(t/.12);Rays(g,z,Math.Min(wide,Mix(120,520,grow)),Math.Min(high,Mix(120,430,grow)),f*In(t*40));Glow(g,z,200,Cyan,.7*Math.Exp(-Math.Abs(t-.05)*11));
                if(t<.12)Line(g,Mix(o,z,In(In(i0-.7)*2)),Mix(o,z,i0),Cyan,1-t/.12);
                double q=t-.05;if(q>0)for(int i=0;i<30;i++){double k=In(1-q/(.3+Some(i+3)*.25)),l=Out(q/.5)*(90+Some(i+9)*230);var (dy,dx)=Math.SinCos(Some(i)*Math.Tau);if(k>0)Star(g,new(z.X+dx*l,z.Y+dy*l),(3+Some(i+5)*7)*k,k*.8);}
                Lit(g,Box(P,Corner),Cyan,t>.17?Math.Exp(-(t-.17)*7)*.8:0);break;}
            case Moment.Close:{
                double e=1-open,f=In(1-(t-Closes)/.15),k=t<Closes?e:f;
                if(t<Closes){var shape=Gate(z,reach,full,turn);g.PushClip(Box(P,Corner));g.DrawGeometry(Ink(White,e*e*.9),null,shape);Lit(g,shape,Cyan,.9*In(t*40),2.4);g.Pop();}else Star(g,z,34*f,f);
                Rays(g,z,Math.Min(wide,320*k),Math.Min(high,260*k),k);break;}
            case Moment.Show:{
                if(open<1){
                    var shape=Gate(o,reach,full,turn);if(t>.05)g.PushClip(Seen(p));
                    g.DrawGeometry(Ink(White,1-open),null,shape);Lit(g,shape,Cyan,1-open*.5,2);if(t>.05)g.Pop();
                }
                Rays(g,o,170,120,Math.Exp(-Math.Max(0,t-.08)*9)*In(t*30));Lit(g,Box(p.Bar,18),Cyan,t>.15?Math.Exp(-(t-.15)*8)*.8:0);break;}
            default:{double f=In(1-(t-.12)/.1);if(t>.08)Star(g,o,30*f,f*In((t-.08)*30));break;}
        }
    }
    // Where the small bar has something to see: the circle and the strip.
    static Geometry Seen(MenuPlace p)=>new GeometryGroup{FillRule=FillRule.Nonzero,Children=[new EllipseGeometry(p.Orb,Math.Min(50,p.Whole.Height/2),Math.Min(50,p.Whole.Height/2)),new RectangleGeometry(p.Bar,18,18)]};

    // --- Tiles: small tiles flip over in a wave behind a line of light.
    const int Across=8,Down=10;const double Flip=.095;
    static double Wave(int i,int j)=>(i/(Across-1d)*.42+j/(Down-1d)*.58)*(Opens-Flip-.008)+Some(i*11+j)*.008;
    // How far each tile is: 0 is not there, .5 stands on its side, 1 is flat.
    static (Rect Area,int Across,int Down,Func<int,int,double> Turn) Tiles(Moment m,double t,MenuPlace p)=>m switch{
        Moment.Open=>(p.Panel,Across,Down,(i,j)=>In((t-Wave(i,j))/Flip)),
        Moment.Close=>(p.Panel,Across,Down,(i,j)=>1-In((t-(1-(i/(Across-1d)*.42+j/(Down-1d)*.58))*(Closes-.07))/.07)),
        Moment.Show=>(p.Whole,7,5,(i,j)=>In((t-i/7d*.1-j*.008)/.11)),
        _=>(p.Whole,7,5,(i,j)=>1-In((t-(6-i)/7d*.06)/.08))};
    static Point[] Tile(Rect P,int i,int j,int across,int down,double turn){
        double w=P.Width/across,h=P.Height/down,x=P.X+(i+.5)*w,y=P.Y+(j+.5)*h,z=Math.Sin(turn*Math.PI)*.2,a=w/2*Math.Abs(Math.Cos(turn*Math.PI))+.3,b=h/2+.3;
        return [new(x-a,y-b*(1+z)),new(x+a,y-b*(1-z)),new(x+a,y+b*(1-z)),new(x-a,y+b*(1+z))];
    }
    static MenuLook TilesLook(Moment m,double t,MenuPlace p){
        if(m switch{Moment.Open=>t>=Opens,Moment.Show=>t>=.24,_=>t<=0})return All;
        if(m switch{Moment.Close=>t>=Closes,Moment.Hide=>t>=.13,_=>false})return new(null,0);
        var (area,across,down,turn)=Tiles(m,t,p);var shape=new StreamGeometry{FillRule=FillRule.Nonzero};int count=0;
        using(var d=shape.Open())for(int j=0;j<down;j++)for(int i=0;i<across;i++){
            double f=turn(i,j);if(f<=.5)continue;
            var q=Tile(area,i,j,across,down,f);d.BeginFigure(q[0],true,true);for(int k=1;k<4;k++)d.LineTo(q[k],false,false);count++;
        }
        shape.Freeze();return count==0?new(null,0):new(shape);
    }
    static void TileLight(DrawingContext g,Moment m,double t,MenuPlace p){
        var P=p.Panel;var B=p.Bar;var o=p.Orb;var (area,across,down,turn)=Tiles(m,t,p);bool small=m is Moment.Show or Moment.Hide;
        if(small)g.PushClip(Seen(p));
        for(int j=0;j<down;j++)for(int i=0;i<across;i++){
            double f=turn(i,j);if(f is <=0 or >=1)continue;
            var c=Mix(Cyan,Violet,(i/(double)across+j/(double)down)/2);double s=Math.Sin(f*Math.PI);
            var fill=f<=.5?Ink(Mix(Mix(c,Color.FromRgb(6,14,28),.62),White,s*.75),In(f*5)):Ink(Mix(c,White,.4),s*.75);
            var edge=new Pen(Ink(Mix(c,White,.4),.95*In(f*6)*(f>.5?.35+.65*s:1)),1.2);edge.Freeze();g.DrawGeometry(fill,edge,Track(Tile(area,i,j,across,down,f),true));
        }
        if(small)g.Pop();
        switch(m){
            case Moment.Open:{
                void Sweep(double u,double a,double w){
                    Point At(double v)=>new(P.X+P.Width*(u-v*.58)/.42,P.Y+P.Height*v);var line=Track([At(-.1),At(1.1)]);
                    g.DrawGeometry(null,Stroke(Cyan,a*.1,46),line);Lit(g,line,Cyan,a,w);
                }
                double u=t/(Opens-.02)*1.12-.06,late=(t-.27)/.2;
                if(u<1.2){g.PushClip(Box(P,Corner,24));Sweep(u,1,2.4);g.Pop();}
                else if(late is >0 and <1){g.PushClip(Box(P,Corner));Sweep(late*1.1,.35*(1-late),1.2);g.Pop();}
                if(t<.13)for(int i=0;i<14;i++){
                    double v=t/.075-Some(i)*.35;if(v is <=0 or >=1)continue;
                    double x=Mix(o.X,P.X+Some(i+4)*P.Width*.6,v),y=Mix(o.Y,P.Y+Some(i+8)*P.Height*.3,v*v),k=4+7*v,w=k*Math.Abs(Math.Cos(v*6+i));
                    g.DrawRectangle(null,Stroke(Mix(i%3!=0?Cyan:Violet,White,.4),.9,1.4),new(x-w,y-k,2*w,2*k));
                }
                g.PushClip(Box(P,Corner));
                for(int j=0;j<Down;j++)for(int i=0;i<Across;i++){
                    double q=t-Wave(i,j)-Flip,a=Math.Exp(-q*16)*.5;if(q is <=0 or >.3 || a<.02)continue;
                    g.DrawRectangle(null,Stroke(Mix(Cyan,Violet,(i/(double)Across+j/(double)Down)/2),a,1),new(P.X+i*P.Width/Across,P.Y+j*P.Height/Down,P.Width/Across,P.Height/Down));
                }
                g.Pop();Lit(g,Box(P,Corner),Cyan,t>.19?Math.Exp(-(t-.19)*7)*.7:0);break;}
            case Moment.Close:Glow(g,o,56,Cyan,In((t-.1)*14)*In(1-(t-.18)/.1)*.8);break;
            case Moment.Show:{
                double x=p.Whole.X-10+(p.Whole.Width+20)*t/.17;if(t<.17)Line(g,new(x+16,p.Whole.Y+16),new(x-10,p.Whole.Bottom+8),Cyan,1,2);
                Lit(g,Box(B,18),Cyan,t>.2?Math.Exp(-(t-.2)*9)*.8:0);break;}
        }
    }

    // --- Lightning: a bolt from the bar runs around the edge and switches the menu on.
    const double Strikes=.045,Runs=.105;
    static Point[] Zig(Point a,Point b,int n,double w,int q){
        var side=b-a;double l=Math.Max(1,side.Length);side=new(-side.Y/l,side.X/l);var r=new Point[n+1];
        for(int i=0;i<=n;i++){double v=i/(double)n,k=((Some(i*3+q*7)-.5)*1.1+(Some(i/3+q*5)-.5)*1.3)*w*Math.Sin(v*Math.PI);r[i]=Mix(a,b,v)+side*k;}
        return r;
    }
    static void Arc(DrawingContext g,IReadOnlyList<Point> r,Color c,double a,double w=2){
        if(a<=.01 || r.Count<2)return;
        var shape=Track(r);foreach(var (k,f,q) in new[]{(22d,.06,c),(9,.2,c),(w*1.8,.7,c),(w,1,White)}){var pen=new Pen(Ink(q,a*f),k){LineJoin=PenLineJoin.Bevel};pen.Freeze();g.DrawGeometry(null,pen,shape);}
    }
    // A piece of the edge from share u to v, both ways round from the top left corner, trembling by w.
    static void Edge(DrawingContext g,Rect P,double corner,double u,double v,double w,int q,double a){
        if(a<=.01)return;
        double all=P.Width+P.Height;
        Point Round(double x,double y){
            double cx=In(x,P.X+corner,P.Right-corner),cy=In(y,P.Y+corner,P.Bottom-corner);var d=new Vector(x-cx,y-cy);
            return d.X!=0 && d.Y!=0 && d.Length>corner?new Point(cx,cy)+d*(corner/d.Length):new(x,y);
        }
        for(int k=0;k<2;k++){
            int n=Math.Max(2,(int)Math.Ceiling((v-u)*all/11));var r=new Point[n+1];
            for(int i=0;i<=n;i++){
                double s=Mix(u,v,i/(double)n)*all;
                var at=k==1?s<P.Width?Round(P.X+s,P.Y):Round(P.Right,P.Y+s-P.Width):s<P.Height?Round(P.X,P.Y+s):Round(P.X+s-P.Height,P.Bottom);
                r[i]=new(at.X+(Some(i*2+q*9+k)-.5)*w,at.Y+(Some(i*2+1+q*9+k)-.5)*w);
            }
            Arc(g,r,k==1?Cyan:Violet,a,1.8);if(v<1)Glow(g,r[n],56,Mix(Cyan,White,.35),a*.8);
        }
    }
    static MenuLook BoltLook(Moment m,double t){
        switch(m){
            case Moment.Open:return t<Strikes?new(null,0):t>=Strikes+Runs?All:new(null,.12+.35*Some((int)(t*48)+2)*In((t-Strikes)/Runs));
            case Moment.Close:{double e=Soft(t/Closes);return t>=Closes?new(null,0):new(null,Some((int)(t*50)+70)<e*.6?.2:1-e*.6);}
            case Moment.Show:return t<.05?new(null,0):t<.12?new(null,Some((int)(t*48))>.45?1:.25):All;
            default:return t>=.1?new(null,0):new(null,Some((int)(t*50)+30)<t/.1*.7?.15:1);
        }
    }
    static void Bolt(DrawingContext g,Moment m,double t,MenuPlace p){
        var P=p.Panel;var o=p.Orb;var z=new Point(P.X+6,P.Y+6);
        switch(m){
            case Moment.Open:{
                int q=(int)(t*48);double u=In(t/Strikes),f=t<Strikes?1:Math.Exp(-(t-Strikes)*13),k=t-Strikes-Runs;
                // The rows of the menu come on one after the other, like lamps.
                if(t>=Strikes && t<.42){
                    g.PushClip(Box(P,Corner));
                    for(int i=0;i<6;i++){
                        double since=t-(Strikes+Runs+new[]{0,.04,.015,.05,.03,.045}[i]);var row=new Rect(P.X,P.Y+i*P.Height/6,P.Width,P.Height/6);
                        if(since<0)g.DrawRectangle(Ink(Color.FromRgb(3,6,12),k<0?.12:.8),null,row);
                        else{double light=since<.02?1:since<.035?.25:since<.055?1:In(1-(since-.055)/.2);if(light>.01)g.DrawRectangle(Fade(row.TopLeft,row.TopRight,(Cyan,light*.2,0),(White,light*.13,.5),(Violet,light*.14,1)),null,row);}
                    }
                    g.Pop();
                }
                if(f>.02){
                    var b=Mix(o,z,u);var r=Zig(o,b,16,70*In(u*1.2),q);Arc(g,r,Cyan,f*(Some(q+4)*.4+.7),2.6);double way=Math.Atan2(b.Y-o.Y,b.X-o.X);
                    for(int i=0;i<4;i++){double A=way+((i&1)!=0?1:-1)*(.5+Some(i+q)*.7),l=(60+Some(i*3+q)*130)*u;var s=r[3+i*3];Arc(g,Zig(s,new(s.X+Math.Cos(A)*l,s.Y+Math.Sin(A)*l),6,24,q+i),(i&1)!=0?Violet:Cyan,f*.55,1.2);}
                    Glow(g,b,130,Cyan,f);
                }
                if(t>=Strikes)Glow(g,z,240,White,.55*Math.Exp(-(t-Strikes)*20));
                if(t>Strikes)Edge(g,P,Corner,0,In((t-Strikes)/Runs),k>0?1.5:9,q,k>0?Math.Exp(-k*5.5):1);
                if(k<=0)break;
                var h=new Point(P.Right-8,P.Bottom-8);Glow(g,h,190,White,.7*Math.Exp(-k*18));
                g.DrawGeometry(Ink(Mix(Cyan,White,.6),.6*Math.Exp(-k*24)),null,Box(P,Corner));
                for(int i=0;i<26;i++){
                    double A=Some(i)*Math.Tau,v=120+Some(i+7)*380,d=In(1-k/(.2+Some(i+2)*.25));if(d<=0)continue;
                    var s=(i&1)!=0?h:z;var e=new Point(s.X+Math.Cos(A)*v*k,s.Y+Math.Sin(A)*v*k+520*k*k);
                    g.DrawLine(Stroke(Mix(i%4!=0?Cyan:Gold,White,.5),d,1.5),e,new(e.X-Math.Cos(A)*12*d,e.Y-(Math.Sin(A)*v+1040*k)*.03*d));
                }
                // Small arcs crawl along the edge for a moment longer.
                if(k<.42)for(int i=0;i<3;i++)if(Some(q+i*3)<.75){double s=Some((int)(t*22)*5+i)*.9;Edge(g,P,Corner,s,s+.05,16,q+i,In(1-k/.42)*.56);}
                break;}
            case Moment.Close:{
                int q=(int)(t*50)+70;if(t<Closes)Edge(g,P,Corner,0,Math.Max(.02,1-Soft(t/Closes)),7,q,.9);
                double f=In((t-.06)*30)*In(1-(t-.17)/.1);if(f>0){Arc(g,Zig(z,o,14,46,q),Cyan,f);Glow(g,o,70,Cyan,f);}break;}
            case Moment.Show:{
                int q=(int)(t*48);const double T=.05;double f=t<T?1:Math.Exp(-(t-T)*14),k=t-T;var from=new Point(o.X+70,p.Whole.Y-50);var to=new Point(o.X-10,o.Y-40);
                if(f>.03)Arc(g,Zig(from,Mix(from,to,In(t/T)),9,30,q),Cyan,f,2.2);
                if(k<=0)break;
                Glow(g,to,90,White,.7*Math.Exp(-k*20));double left=Math.Exp(-Math.Max(0,k-.08)*8);
                var ring=new Point[31];for(int i=0;i<ring.Length;i++){double A=-Math.PI/2-.2+i/30d*In(k/.08)*Math.Tau,r=52+(Some(i+q)-.5)*(k<.12?6:1.5);ring[i]=new(o.X+Math.Cos(A)*r,o.Y+Math.Sin(A)*r);}
                Arc(g,ring,Violet,left*.8,1.5);if(k>.03)Edge(g,p.Bar,18,0,In((k-.03)/.08),k<.14?5:1.5,q,left);break;}
            default:{
                int q=(int)(t*50)+30;double f=In(t*20)*In(1-(t-.1)/.11);if(f>0){Arc(g,Zig(new(o.X-10,o.Y-20),new(o.X+70,p.Whole.Y-50),9,28,q),Cyan,f,1.8);Glow(g,o,60,Cyan,f*.7);}break;}
        }
    }
}
