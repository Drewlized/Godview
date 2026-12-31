using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// How the circle begins. It grows where the first letter will be and comes from
// nowhere else. When the reply is about something on the screen, it begins beside the
// words, draws an arrow to the thing and a ring around it, and goes back to write.
// Screen pixels. Only positions and times. Nothing here draws.
internal sealed class ReplyTrip{
    internal readonly record struct Dot(PointF At,double Size,double Angle,double Stretch);
    readonly record struct Leg(double Start,double Time,Func<double,PointF> Way,double Length);
    readonly List<Leg> legs=[];
    readonly double born;
    double arrowAt=double.MaxValue,ringAt=double.MaxValue;
    readonly ReplyLook look;
    internal readonly PointF[] Arrow=[],Ring=[];
    internal readonly PointF[][] Head=[];
    internal double Ends{get;}
    // "Where is …" asks for a place. The arrow answers that, and nothing is drawn around the thing.
    internal static bool ArrowAlone(string q)=>System.Text.RegularExpressions.Regex.IsMatch(q,@"(?i)\bwhere(?:s|[’']s)?\b");
    // Everything beside the words is drawn.
    internal bool Drawn(double t)=>(Ring.Length==0 || RingPart(t)>=1) && (Arrow.Length==0 || HeadPart(t)>=1);

    // fresh: the circle is not on the screen yet, so it grows first.
    internal ReplyTrip(Point to,ReplyLook look,double em,bool fresh,Rectangle? ring,(Point Tail,Point Tip)? arrow){
        this.look=look;born=fresh?look.Appear:0;
        double t=born;PointF at=to;
        void Travel(PointF goal,double part){
            double d=Distance(at,goal);if(d<2)return;
            // A short way takes less time.
            double time=look.Travel*part*Math.Min(1,.35+d/(28*em));
            var start=at;legs.Add(new(t,time,p=>Bend(start,goal,look.Arc,p),d));t+=time;at=goal;
        }
        void Follow(PointF[] way,double time){legs.Add(new(t,time,p=>Along(way,p),0));t+=time;at=way[^1];}
        if(arrow is {} a){
            Arrow=Curve(a.Tail,a.Tip);
            var tip=Arrow[^1];var before=Along(Arrow,.94);double angle=Math.Atan2(tip.Y-before.Y,tip.X-before.X);
            PointF Side(double turn)=>new((float)(tip.X-.55*em*Math.Cos(angle+turn)),(float)(tip.Y-.55*em*Math.Sin(angle+turn)));
            Head=[[Side(-.55),tip,Side(.55)]];
            at=Arrow[0];arrowAt=t;Follow(Arrow,look.Arrow);
        }
        if(ring is {} r){
            Ring=Loop(r);
            if(arrow==null)at=Ring[0];else Travel(Ring[0],.4);
            ringAt=t;Follow(Ring,look.Ring);
        }
        Travel(to,ring==null?1:.6);
        if(legs.Count==0)legs.Add(new(t,1,_=>to,0));
        Ends=t;
    }
    internal double ArrowPart(double t)=>arrowAt==double.MaxValue?0:ReplyMotion.Ease((t-arrowAt)/look.Arrow);
    internal double HeadPart(double t)=>arrowAt==double.MaxValue?0:Math.Clamp((t-arrowAt-look.Arrow)/80,0,1);
    internal double RingPart(double t)=>ringAt==double.MaxValue?0:ReplyMotion.Ease((t-ringAt)/look.Ring);
    internal Dot At(double t){
        double size=born<=0?1:ReplyMotion.Out(t/born);
        var leg=legs.LastOrDefault(l=>l.Start<=t);
        if(leg.Way==null)return new(legs[0].Way(0),size,0,0);
        double p=Math.Clamp((t-leg.Start)/leg.Time,0,1);
        var at=leg.Way(ReplyMotion.Ease(p));
        if(leg.Length==0)return new(at,1,0,0);
        var was=leg.Way(ReplyMotion.Ease(Math.Max(0,p-.03)));
        // It gets a little longer in the direction it moves.
        return new(at,1,Math.Atan2(at.Y-was.Y,at.X-was.X),Math.Min(.45,Math.Sin(p*Math.PI)*leg.Length/900));
    }
    internal static double Distance(PointF a,PointF b)=>Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2));
    internal static PointF Bend(PointF from,PointF to,double arc,double q){
        double dx=to.X-from.X,dy=to.Y-from.Y,d=Math.Max(1,Distance(from,to)),b=4*q*(1-q)*Math.Min(arc*d,120)*(dx<0?-1:1);
        return new((float)(from.X+dx*q+dy/d*b),(float)(from.Y+dy*q-dx/d*b));
    }
    static PointF[] Curve(PointF a,PointF b){
        double dx=b.X-a.X,dy=b.Y-a.Y;
        PointF one=new((float)(a.X+dx*.5+dy*.12),(float)(a.Y+dy*.5-dx*.12)),two=new((float)(a.X+dx*.5-dy*.09),(float)(a.Y+dy*.5+dx*.09));
        return Enumerable.Range(0,33).Select(i=>{double t=i/32d,u=1-t;
            return new PointF((float)(u*u*u*a.X+3*u*u*t*one.X+3*u*t*t*two.X+t*t*t*b.X),(float)(u*u*u*a.Y+3*u*u*t*one.Y+3*u*t*t*two.Y+t*t*t*b.Y));}).ToArray();
    }
    // Drawn as a hand would: a little uneven, and it ends just past its start.
    static PointF[] Loop(Rectangle r){
        double cx=r.Left+r.Width/2d,cy=r.Top+r.Height/2d;
        return Enumerable.Range(0,65).Select(i=>{double a=Math.PI+i/64d*(Math.PI*2+.22),w=1+.035*Math.Sin(a*1.5);
            return new PointF((float)(cx+Math.Cos(a)*r.Width/2*w),(float)(cy+Math.Sin(a)*r.Height/2*w));}).ToArray();
    }
    internal static PointF Along(PointF[] way,double part){
        double left=Math.Clamp(part,0,1)*Length(way);
        for(int i=1;i<way.Length;i++){
            double d=Distance(way[i-1],way[i]);
            if(d>=left && d>0)return new((float)(way[i-1].X+(way[i].X-way[i-1].X)*left/d),(float)(way[i-1].Y+(way[i].Y-way[i-1].Y)*left/d));
            left-=d;
        }
        return way[^1];
    }
    static double Length(PointF[] way){double n=0;for(int i=1;i<way.Length;i++)n+=Distance(way[i-1],way[i]);return n;}
    // The first part of a line, for drawing it bit by bit.
    internal static PointF[] Upto(PointF[] way,double part){
        if(part<=0 || way.Length<2)return [];
        if(part>=1)return way;
        double left=part*Length(way);var some=new List<PointF>{way[0]};
        for(int i=1;i<way.Length;i++){
            double d=Distance(way[i-1],way[i]);
            if(d>=left)break;
            some.Add(way[i]);left-=d;
        }
        some.Add(Along(way,part));return [..some];
    }
}
