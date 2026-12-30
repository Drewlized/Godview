using System;
using System.Windows;
using System.Windows.Media;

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
    static readonly Color Cyan=Color.FromRgb(90,240,255),Blue=Color.FromRgb(80,130,255),Violet=Color.FromRgb(180,120,255),Gold=Color.FromRgb(255,170,80),White=Color.FromRgb(235,253,255);

    internal static double Length(MenuStyle s,OpeningScore.MenuMoment m)=>m switch{
        OpeningScore.MenuMoment.Open=>Opens+(s.Id switch{"line"=>.42,"circle"=>.5,_=>.5}),
        OpeningScore.MenuMoment.Close=>Closes+.2,
        OpeningScore.MenuMoment.Show=>.5,_=>.24};
    internal static MenuLook Look(MenuStyle s,OpeningScore.MenuMoment m,double t,MenuPlace p)=>s.Id switch{
        "line"=>LineLook(m,t,p),"circle"=>CircleLook(m,t,p),_=>WeaveLook(m,t)};
    internal static void Draw(DrawingContext g,MenuStyle s,OpeningScore.MenuMoment m,double t,MenuPlace p){
        switch(s.Id){case "line":Line(g,m,t,p);break;case "circle":Circle(g,m,t,p);break;default:Weave(g,m,t,p);break;}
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
}
