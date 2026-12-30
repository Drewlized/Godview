using System;

namespace DrewOrbit;

// Where The eye looks and when it blinks. A resting eye costs no drawing: the window
// thread asks Due a few times a second, and pictures are drawn only while something moves.
internal sealed class Glance(Func<double> random){
    const float Near=.004f,Worth=.03f;
    const double Closing=.12,Opening=.23;
    double blinkAt=-1,next=-1;
    internal float X {get;private set;}
    internal float Y {get;private set;}
    internal float Blink {get;private set;}
    // Straight at the pointer when it is far away, and less far to the side when it is close.
    internal static (float X,float Y) Toward(double dx,double dy,double width,double height){
        if(!(width>0 && height>0))return default;
        double x=dx/(width*.9),y=-dy/(height*.9),far=Math.Max(1,Math.Sqrt(x*x+y*y));
        return ((float)(x/far),(float)(y/far));
    }
    void Plan(double now)=>next=now+4+4.5*random();
    internal bool Due(double now,(float X,float Y) to){
        if(next<0)Plan(now);
        return now>=next || MathF.Abs(to.X-X)>Worth || MathF.Abs(to.Y-Y)>Worth;
    }
    // Once for each picture. True means that nothing more would change.
    internal bool Step(double now,float dt,(float X,float Y) to){
        float keep=MathF.Exp(-9*dt);
        X=to.X+(X-to.X)*keep;Y=to.Y+(Y-to.Y)*keep;
        if(next<0)Plan(now);
        if(blinkAt<0 && now>=next)blinkAt=now;
        double since=blinkAt<0?-1:now-blinkAt;
        if(since>=Closing+Opening){blinkAt=-1;since=-1;Plan(now);}
        Blink=since<0?0:since<Closing?Smooth(since/Closing):1-Smooth((since-Closing)/Opening);
        return blinkAt<0 && MathF.Abs(to.X-X)<Near && MathF.Abs(to.Y-Y)<Near;
    }
    static float Smooth(double x)=>(float)(x*x*(3-2*x));
}
