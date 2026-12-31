using System;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// The movement of one reply as a function of time. Positions are pixels from the
// top left corner of the text's plate. Nothing here draws or knows about Windows.
internal sealed class ReplyMotion{
    // Plate: what is filled now. Wiped: the part, from 0 to 1, that is gone again.
    // Core: width of the light center. Neck: how strong the link between plate and
    // circle still is.
    internal readonly record struct Frame(RectangleF Plate,PointF Circle,double Radius,double Wiped,double Neck,double Core);
    readonly ReplyText.Row[] rows;
    readonly double[] starts,lengths;
    readonly int[] letters,before;
    readonly double em,radius,pad,top,row,widest;
    readonly int settled;
    internal readonly ReplyLook Look;
    internal readonly double Written,Leaves,Ends;
    internal double Radius=>radius;
    internal double Em=>em;

    // settled: letters that were already there before the reply grew.
    internal ReplyMotion(ReplyText.Row[] rows,double scale,ReplyLook look,double speed,bool still=false,int settled=0){
        this.rows=rows;this.settled=settled;Still=still;Look=look;
        em=ReplyStyle.Font*scale;radius=look.Circle*em/2;pad=Math.Round(look.Side*em);top=Math.Round(look.Top*em);row=ReplyStyle.RowHeight(em);
        widest=rows.Max(r=>r.Width);
        letters=rows.Select(r=>ReplyText.Letters(r.Text)).ToArray();
        before=letters.Select((_,i)=>letters.Take(i).Sum()).ToArray();
        starts=new double[rows.Length];lengths=new double[rows.Length];
        double at=still?0:look.Appear;
        for(int i=0;i<rows.Length;i++){
            if(i>0 && !still)at+=look.Turn;
            starts[i]=at;lengths[i]=still?0:letters[i]*1000/speed;at+=lengths[i];
        }
        Written=at;
        Leaves=at+Math.Max(ReplyText.Hold(letters.Sum(),at),still?0:Resting+look.Rest+look.Shrink);
        Ends=Leaves+(still?0:look.Wipe);
    }
    internal bool Still{get;}
    // From the last letter until the circle is at rest.
    double Resting=>Look.Slides?Look.Leave+Look.Settle:Look.Fade;
    internal int Letters=>letters.Sum();
    internal SizeF Size=>new((float)(widest+2*pad),(float)(row*rows.Length+2*top));
    // Space that the circle needs outside the plate.
    internal double Room=>Look.Slides?ReplyStyle.Gap*em*(1+2*ReplyStyle.Overshoot)+radius*2.4:ReplyStyle.Ahead*em+radius*1.3;
    internal PointF Text(int line)=>new((float)pad,(float)(top+row*line));
    double Level(double line)=>top+row*(line+.5);

    internal int LettersAt(double t){
        double n=0;
        for(int i=0;i<rows.Length;i++)n+=lengths[i]<=0?(t>=starts[i]?letters[i]:0):letters[i]*Math.Clamp((t-starts[i])/lengths[i],0,1);
        return (int)Math.Floor(n+1e-6);
    }
    internal double TimeOf(int count){
        for(int i=0;i<rows.Length;i++){
            if(count<=letters[i])return starts[i]+(letters[i]==0?0:lengths[i]*count/letters[i]);
            count-=letters[i];
        }
        return Written;
    }
    // 0 is not there yet, 1 is fully there. part runs from 0 to 1 along the line.
    internal double Ink(int line,double part,double t){
        if(Still)return t<Leaves?1:0;
        if(before[line]+part*letters[line]<settled)return 1;
        return Out((t-starts[line]-part*lengths[line])/Look.Fade);
    }
    // The first line that is still being written, or the number of lines.
    internal int Unwritten(double t){
        int i=0;while(i<rows.Length && Ink(i,1,t)>=.996)i++;
        return i;
    }
    internal static double Ease(double x){x=Math.Clamp(x,0,1);return x<.5?4*x*x*x:1-Math.Pow(2-2*x,3)/2;}
    internal static double Out(double x){x=1-Math.Clamp(x,0,1);return 1-x*x;}
    static double Lerp(double a,double b,double t)=>a+(b-a)*t;

    // Where the circle is. Also asked for moments just past, for its tail.
    internal PointF Dot(double t){
        int line=0;while(line+1<rows.Length && t>=starts[line]+lengths[line])line++;
        if(line>0 && t<starts[line]){
            double u=Ease(1-(starts[line]-t)/Look.Turn);
            return new((float)Lerp(pad+rows[line-1].Width+Lead(rows[line-1].Width),pad,u),(float)Level(line-1+u));
        }
        double front=lengths[line]<=0?rows[line].Width:rows[line].Width*Math.Clamp((t-starts[line])/lengths[line],0,1);
        double x=pad+front+Lead(front);
        if(Look.Slides && t>Written)x+=(2*pad+widest+ReplyStyle.Gap*em+radius*1.2-x)*Spring(t-Written);
        return new((float)x,(float)Level(line));
    }
    // From 0 to 1 with one swing past it.
    double Spring(double ms){
        if(ms<Look.Leave)return Math.Sin(Math.Max(0,ms)/Look.Leave*Math.PI/2);
        double u=(ms-Look.Leave)/Look.Settle;
        return u>=1?1:1+ReplyStyle.Overshoot*Math.Sin(u*Math.PI*2)*Math.Pow(1-u,2);
    }
    double Lead(double front)=>ReplyStyle.Ahead*em*Math.Min(1,front/(.6*em));

    internal Frame At(double t){
        var full=Size;var dot=Dot(t);
        double wiped=Still?(t<Leaves?0:1):Ease((t-Leaves)/Look.Wipe);
        if(Still)return new(new(0,0,full.Width,full.Height),dot,0,wiped,0,0);
        double grown=Out(t/Look.Appear)*(1-Ease((t-Written-Resting-Look.Rest)/Look.Shrink));
        int line=0;while(line+1<rows.Length && t>=starts[line]+lengths[line])line++;
        double level=line;
        if(line>0 && t<starts[line])level=line-1+Ease(1-(starts[line]-t)/Look.Turn);
        // Finished lines keep their full side margin.
        double done=rows.Take(line).Select(r=>r.Width+2*pad).DefaultIfEmpty(0).Max();
        double front=lengths[line]<=0?rows[line].Width:rows[line].Width*Math.Clamp((t-starts[line])/lengths[line],0,1);
        if(line>0 && t<starts[line])front=0;
        double width=Math.Max(done,pad+front+Lead(front)+(Look.Slides?.8*em:0)),height=row*(level+1)+2*top;
        width=Lerp(width,full.Width,Out((t-Written)/Look.Leave));
        double after=t-Written,neck=!Look.Slides || after<=0 || after>=Look.Leave?0:1-after/Look.Leave;
        double open=Out(t/Look.Appear),tall=(row+2*top)*open;
        return new(t<Look.Appear?new((float)(pad*(1-open)),(float)((row+2*top-tall)/2),(float)(width*open),(float)tall):
            new(0,0,(float)width,(float)height),dot,t>=Leaves?0:radius*grown,wiped,neck,
            Look.Slides?em*Lerp(Lerp(Look.Core,Look.Open,Out(t/Look.Appear)),0,Ease(after/Look.Leave)):Look.Core*em);
    }
    // The circle is gone and the text stands still.
    internal double Quiet=>Still?0:Written+Resting+Look.Rest+Look.Shrink;
    // Nothing changes until this time, so the timer can sleep.
    internal double NextChange(double t){
        if(Still)return t<Leaves?Leaves:Ends;
        double rests=Written+Math.Max(Resting,Look.Fade)+Look.Tail*ReplyStyle.TailStep+20,shrinks=Written+Resting+Look.Rest;
        return t<rests?t:t<shrinks?shrinks:t<shrinks+Look.Shrink?t:t<Leaves?Leaves:t;
    }
}
