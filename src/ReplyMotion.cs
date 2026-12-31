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
        double at=still?0:look.Appear+look.Opens;
        for(int i=0;i<rows.Length;i++){
            if(i>0 && !still)at+=look.Turn;
            starts[i]=at;lengths[i]=still?0:letters[i]*1000/speed;at+=lengths[i];
        }
        Written=at;
        Leaves=at+Math.Max(ReplyText.Hold(letters.Sum(),at),still?0:Resting+look.Rest+look.Shrink);
        Ends=Leaves+(still?0:look.Wipe);
    }
    internal bool Still{get;}
    // The first letter comes now.
    internal double Begins=>starts[0];
    // From the last letter until the circle is at rest.
    double Resting=>Look.Slides?Look.Leave+Look.Settle:Look.Fade;
    internal int Letters=>letters.Sum();
    internal SizeF Size=>new((float)(widest+2*pad),(float)(row*rows.Length+2*top));
    // Space that the circle needs outside the plate.
    internal double Room=>Look.Slides?(ReplyStyle.Gap+ReplyStyle.Overshoot)*em+radius*2.4:ReplyStyle.Ahead*em+radius*1.3;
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
        if(Look.Slides && t<starts[0])x=Lerp(Look.RingOut*em/2,pad,Plated(t));
        if(Look.Slides && t>Written){
            double rest=2*pad+widest+ReplyStyle.Gap*em+radius,far=rest+ReplyStyle.Overshoot*em,part=Math.Min(1,(t-Written)/Resting);
            x=part<ReplyStyle.Farthest?Lerp(x,far,Out(part/ReplyStyle.Farthest)):Lerp(far,rest,Ease((part-ReplyStyle.Farthest)/(1-ReplyStyle.Farthest)));
        }
        return new((float)x,(float)Level(line));
    }
    // The ring opens first. Then the plate grows out of it.
    double Opened(double t)=>Out((t-Look.Appear)/(.8*Look.Opens));
    double Plated(double t)=>Math.Clamp((t-Look.Appear-.8*Look.Opens)/(.2*Look.Opens),0,1);
    double Lead(double front)=>ReplyStyle.Ahead*em*Math.Min(1,front/(.6*em));

    internal Frame At(double t){
        var full=Size;var dot=Dot(t);
        double wiped=Still?(t<Leaves?0:1):Ease((t-Leaves)/Look.Wipe);
        if(Still)return new(new(0,0,full.Width,full.Height),dot,0,wiped,0,0);
        double grown=Out(t/Look.Appear)*(1-Ease((t-Written-Resting-Look.Rest)/Look.Shrink));
        int line=0;while(line+1<rows.Length && t>=starts[line]+lengths[line])line++;
        if(Look.Slides)return Sliding(t,dot,grown,line,wiped);
        double level=line;
        if(line>0 && t<starts[line])level=line-1+Ease(1-(starts[line]-t)/Look.Turn);
        // Finished lines keep their full side margin.
        double done=rows.Take(line).Select(r=>r.Width+2*pad).DefaultIfEmpty(0).Max();
        double front=lengths[line]<=0?rows[line].Width:rows[line].Width*Math.Clamp((t-starts[line])/lengths[line],0,1);
        if(line>0 && t<starts[line])front=0;
        double width=Math.Max(done,pad+front+Lead(front)),height=row*(level+1)+2*top;
        width=Lerp(width,full.Width,Out((t-Written)/Look.Leave));
        double open=Out(t/Look.Appear),tall=(row+2*top)*open;
        return new(t<Look.Appear?new((float)(pad*(1-open)),(float)((row+2*top-tall)/2),(float)(width*open),(float)tall):
            new(0,0,(float)width,(float)height),dot,t>=Leaves?0:radius*grown,wiped,0,Look.Core*em);
    }
    Frame Sliding(double t,PointF dot,double grown,int line,double wiped){
        var full=Size;double line1=row+2*top,after=t-Written;
        double widest=Look.RingOut/Look.Circle,size=t<starts[0]?Lerp(1,widest,Opened(t)):Lerp(widest,ReplyStyle.Written,Math.Clamp((t-starts[0])/Math.Max(1,Written-starts[0]),0,1));
        double open=Opened(t),away=after<=0?0:Math.Clamp((dot.X-full.Width+radius*.6)/(radius*1.7),0,1);
        if(after>0){size=Lerp(size,1,away);open=1-away;}
        // One line high and as wide as it is written. From the second line on it has its full width.
        double hop=line>0 && t<starts[line]?Ease(1-(starts[line]-t)/Look.Turn):1,level=line-1+hop;
        double front(int i)=>Math.Min(full.Width,pad+rows[i].Width+(ReplyStyle.Ahead+Look.Corner)*em);
        double width=line==0?Math.Min(full.Width,dot.X+Look.Corner*em):line==1?Lerp(front(0),full.Width,hop):full.Width;
        if(after>0)width=full.Width;
        double tall=t<starts[0]?Lerp(Look.RingOut*em,line1,Plated(t)):line1+row*level;
        var plate=t<Look.Appear+.8*Look.Opens?new RectangleF((float)dot.X,(float)(line1/2),0,0):new(0,(float)(t<starts[0]?(line1-tall)/2:0),(float)width,(float)tall);
        double neck=after<=0 || after>=Look.Leave || dot.X<=full.Width-radius?0:1-after/Look.Leave;
        return new(plate,dot,t>=Leaves?0:radius*size*grown,wiped,neck,Look.Open*em*open);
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
