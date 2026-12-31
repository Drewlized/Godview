using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

/// <summary>
/// Watches a simple running game: one figure stays in its place, and things come towards it along the ground. It says when to jump.
/// It knows no game. It finds what travels sideways at a steady speed, then the still figure in its way, and works out from its own
/// jumps how long one takes. It needs a background of one color behind them. Pure code.
/// </summary>
internal sealed class RunnerWatcher
{
    internal sealed record Run(int Left,int Right){internal int Width=>Right-Left+1;}
    sealed class Track{internal double At,Speed;internal long Seen,First;internal double From;internal int Hits,Wide;internal bool Done;internal readonly List<(long T,double X)> Path=[];}
    sealed class Spot{internal Rectangle Box;internal long First,Seen;internal double From;internal int Hits,High;internal readonly List<(long T,double X,int Y,int H)> Path=[];}
    const int B=SmallView.Block;
    SmallView? before;readonly List<Spot> spots=[];readonly List<Track> tracks=[];readonly List<(Run Run,int Times)> still=[];
    Rectangle lane;int way;Run? figure;bool flying,lifted;int rest;long pressedAt=-1,movedAt=-1,laneAt=-1;double rise=290;int learned,lost;
    /// <summary>When something last came along.</summary>
    internal long MovedAt=>movedAt;
    internal bool Ready=>figure!=null;
    internal string State=>$"lane {lane}, way {way}, figure {(figure==null?"unknown":figure.Left+"-"+figure.Right)}, rise {rise:0}, "+string.Join(" ",tracks.Select(t=>$"{t.At:0}@{t.Speed:0.00}x{t.Wide}"));
    internal void Pressed(long now){pressedAt=now;flying=true;lifted=false;}

    /// <summary>True when the key has to be pressed now.</summary>
    /// <param name="slow">How long a press takes to arrive, in milliseconds.</param>
    internal bool Look(LiveFrame f,int slow=12){
        // Without a figure after a while, the strip was the wrong one. Not sooner, because each new strip begins the count again.
        if(lane.IsEmpty || figure==null && f.At-laneAt>1200 || f.At-movedAt>2500)Search(f);
        if(lane.IsEmpty)return false;
        if(lane.Right>f.Width || lane.Bottom>f.Height){Forget();return false;}
        var runs=Runs(f);
        if(runs==null){if(++lost>90)Forget();return false;}
        lost=0;
        Still(runs,f.At);Follow(runs,f.At);
        // No game sends that many things at once. This is a pattern in the ground.
        if(tracks.Count(t=>t.Hits>=6 && Math.Sign(t.Speed)==way && Math.Abs(t.Speed)>=.06)>6){Forget();return false;}
        if(figure is not {} me)return false;
        Learn(f,me);
        if(flying)return false; // In the air a second press does nothing.
        foreach(var t in tracks){
            // Only what is in this very picture. Where something was before says nothing.
            if(t.Done || t.Seen!=f.At || t.Hits<4 || Math.Sign(t.Speed)!=way || Math.Abs(t.Speed)<.06)continue;
            // The side that arrives first, and the side of the figure it arrives at.
            double gap=way<0?t.At-me.Right:me.Left-t.At,speed=Math.Abs(t.Speed);
            if(gap<-me.Width/2.0){t.Done=true;continue;}
            double until=gap/speed-(slow+8),over=(t.Wide+me.Width)/speed;
            // The middle of the jump belongs over the middle of the thing. But never so late that the figure is still on the ground.
            double lead=Math.Clamp(rise-over/2,Math.Min(130,rise*.5),rise);
            if(until>lead)continue;
            // What comes right behind it is jumped over as well.
            foreach(var o in tracks)if(!o.Done && (way<0?o.At-t.At:t.At-o.At) is var behind && behind>=-2 && behind<speed*rise*.45)o.Done=true;
            t.Done=true;return true;
        }
        return false;
    }
    void Forget(){slim=null;slimmer=0;lane=default;figure=null;way=0;tracks.Clear();still.Clear();spots.Clear();lost=0;before=null;}

    // --- Something that travels sideways, found in a small copy of the whole window.
    void Search(LiveFrame f){
        var now=new SmallView(f);var last=before;before=now;
        if(last==null || last.Width!=now.Width || last.Height!=now.Height)return;
        var seen=Moved(last,now);
        foreach(var box in seen){
            var near=spots.Where(s=>s.Seen<f.At && Math.Abs(s.Box.Y+s.Box.Height/2-box.Y-box.Height/2)<=3 && Math.Abs(s.Box.X+s.Box.Width/2-box.X-box.Width/2)<=14).MinBy(s=>Math.Abs(s.Box.X-box.X));
            if(near==null){near=new(){First=f.At,From=Mid(box)};spots.Add(near);}
            near.Box=box;near.Seen=f.At;near.Hits++;near.High=Math.Max(near.High,box.Height);near.Path.Add((f.At,Mid(box),box.Y,box.Height));
            if(near.Path.Count>12)near.Path.RemoveAt(0);
        }
        spots.RemoveAll(s=>f.At-s.Seen>140);
        // The highest one. Clouds, stars and the stones in the ground travel too, and they are flat.
        foreach(var s in spots.Where(s=>s.Path.Count>=6 && s.High>=4).OrderByDescending(s=>s.Path.OrderBy(p=>p.H).ElementAt(s.Path.Count/2).H).ThenByDescending(s=>s.Box.Bottom)){
            double speed=Slope(s.Path.Select(p=>(p.T,p.X)).ToList(),out double off);
            double went=s.Path[^1].X-s.Path[0].X;
            if(Math.Abs(went)<6 || Math.Abs(speed)*B<.06 || off>1.6)continue;
            var ys=s.Path.OrderBy(p=>p.H).ElementAt(s.Path.Count/2);
            var found=Rectangle.Intersect(new(0,ys.Y*B-2,f.Width,ys.H*B+4),new(0,0,f.Width,f.Height));
            if(found.Height<18)continue;
            // Once the figure is known, a new lane has to be at its height.
            lane=found;way=Math.Sign(speed);tracks.Clear();still.Clear();figure=null;spots.Clear();before=null;movedAt=laneAt=f.At;return;
        }
        static double Mid(Rectangle r)=>r.X+r.Width/2.0;
    }
    // Neighbouring squares that changed, joined to boxes. A wide flat strip is the ground.
    static List<Rectangle> Moved(SmallView a,SmallView b){
        int w=a.Width,h=a.Height;var on=new bool[w*h];
        for(int i=0,o=0;i<on.Length;i++,o+=3)on[i]=Math.Abs(a.Pixels[o]-b.Pixels[o])>=26 || Math.Abs(a.Pixels[o+1]-b.Pixels[o+1])>=26 || Math.Abs(a.Pixels[o+2]-b.Pixels[o+2])>=26;
        // Rows that change nearly everywhere at once are ground or a scrolling pattern.
        for(int y=0;y<h;y++){int n=0;for(int x=0;x<w;x++)if(on[y*w+x])n++;if(n>w/5)for(int x=0;x<w;x++)on[y*w+x]=false;}
        var boxes=new List<Rectangle>();var stack=new Stack<int>();
        for(int i=0;i<on.Length && boxes.Count<80;i++){
            if(!on[i])continue;
            int left=w,right=0,top=h,bottom=0,n=0;on[i]=false;stack.Push(i);
            while(stack.Count>0){
                int p=stack.Pop(),x=p%w,y=p/w;n++;left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                for(int dy=-2;dy<=2;dy++)for(int dx=-3;dx<=3;dx++){int nx=x+dx,ny=y+dy;if(nx<0 || ny<0 || nx>=w || ny>=h || !on[ny*w+nx])continue;on[ny*w+nx]=false;stack.Push(ny*w+nx);}
            }
            if(n>=3 && right-left<60 && bottom-top<50)boxes.Add(Rectangle.FromLTRB(left,top,right+1,bottom+1));
        }
        return boxes;
    }
    static double Slope(List<(long T,double X)> path,out double off){
        double n=path.Count,t0=path[0].T,mt=path.Average(p=>p.T-t0),mx=path.Average(p=>p.X),a=0,b=0;
        foreach(var p in path){a+=(p.T-t0-mt)*(p.X-mx);b+=(p.T-t0-mt)*(p.T-t0-mt);}
        double k=b==0?0:a/b;off=Math.Sqrt(path.Average(p=>Math.Pow(p.X-mx-k*(p.T-t0-mt),2)));
        return k;
    }

    // --- The strip they come along, column by column.
    int ground;(int R,int G,int B) back;
    /// <summary>Everything in the strip that isn't background, from left to right. Null when the background has no single color.</summary>
    List<Run>? Runs(LiveFrame f){
        int top=lane.Top,high=lane.Height,w=f.Width;
        // The color that most of the strip has. Night and day change it, so it is asked anew each time.
        var counts=new Dictionary<int,int>();
        for(int y=top;y<top+high;y+=3)for(int x=0;x<w;x+=5){int o=(y*w+x)*4,k=f.Pixels[o]>>3|(f.Pixels[o+1]>>3)<<5|(f.Pixels[o+2]>>3)<<10;counts[k]=counts.GetValueOrDefault(k)+1;}
        // The page around the game can have another color. Around the last thing that came is the game.
        int mid=tracks.Count>0?(int)tracks[^1].At:figure?.Right??w/2;
        var inside=new Dictionary<int,int>();int from=Math.Max(0,mid-220),to=Math.Min(w,mid+220);
        if(tracks.Count>0 || figure!=null){for(int y=top;y<top+high;y+=2)for(int x=from;x<to;x+=3){int o=(y*w+x)*4,k=f.Pixels[o]>>3|(f.Pixels[o+1]>>3)<<5|(f.Pixels[o+2]>>3)<<10;inside[k]=inside.GetValueOrDefault(k)+1;}counts=inside;}
        var most=counts.MaxBy(c=>c.Value);
        if(most.Value*100<counts.Values.Sum()*35)return null;
        back=((most.Key>>10&31)*8+4,(most.Key>>5&31)*8+4,(most.Key&31)*8+4);
        bool Other(int o)=>Math.Abs(f.Pixels[o]-back.B)>30 || Math.Abs(f.Pixels[o+1]-back.G)>30 || Math.Abs(f.Pixels[o+2]-back.R)>30;
        // The ground is a line through nearly everything.
        var rows=new bool[high];ground=0;int kept=0;
        for(int y=0;y<high;y++){int n=0,all=0;for(int x=from;x<to;x+=2){all++;if(Other(((top+y)*w+x)*4))n++;}rows[y]=n*100>all*55;if(rows[y])ground++;else kept++;}
        if(kept<8)return null;
        int least=Math.Max(4,kept/5);var runs=new List<Run>();int begin=-1,end=-1;
        for(int x=0;x<w;x++){
            int n=0;for(int y=0;y<high && n<least;y++)if(!rows[y] && Other(((top+y)*w+x)*4))n++;
            if(n>=least){if(begin<0)begin=x;end=x;}
            else if(begin>=0 && x-end>7){runs.Add(new(begin,end));begin=-1;}
        }
        if(begin>=0)runs.Add(new(begin,end));
        return runs;
    }
    Run? slim;int slimmer;
    void Still(List<Run> runs,long now){
        if(figure is {} known){
            // Something stood close to it when it was found. Without that it is smaller, and the jump would come too early.
            var alone=runs.FirstOrDefault(r=>r.Left>=known.Left-4 && r.Right<=known.Right+4 && r.Width>=8);
            if(alone==null || alone.Width>=known.Width-4){slimmer=0;slim=null;}
            else{slim=slim==null?alone:new(Math.Min(slim.Left,alone.Left),Math.Max(slim.Right,alone.Right));if(++slimmer>=10){if(slim.Width<known.Width-4)figure=slim;slimmer=0;slim=null;}}
            return;
        }
        for(int i=still.Count-1;i>=0;i--){
            var (old,times)=still[i];
            var same=runs.FirstOrDefault(r=>Math.Abs(r.Left-old.Left)<=7 && Math.Abs(r.Right-old.Right)<=9);
            // Always measured from where it was at first. Something slow would pass as standing still otherwise.
            if(same==null)still.RemoveAt(i);else still[i]=(old,times+1);
        }
        foreach(var r in runs)if(r.Width is >=8 and <=220 && !still.Any(s=>Math.Abs(s.Run.Left-r.Left)<=5))still.Add((r,1));
        var come=tracks.Where(t=>t.Hits>=4 && Math.Sign(t.Speed)==way && Math.Abs(t.Speed)>=.06).ToList();
        if(come.Count==0)return;
        double at=way<0?come.Min(t=>t.At):come.Max(t=>t.At);
        var ahead=still.Where(s=>s.Times>=9 && (way<0?s.Run.Right<at:s.Run.Left>at)).ToList();
        if(ahead.Count>0)figure=(way<0?ahead.MaxBy(s=>s.Run.Right):ahead.MinBy(s=>s.Run.Left)).Run;
    }
    void Follow(List<Run> runs,long now){
        var free=runs.Where(r=>figure is not {} me || r.Right<me.Left-3 || r.Left>me.Right+3).ToList();
        foreach(var t in tracks.ToList()){
            double hope=t.At+t.Speed*(now-t.Seen);
            var hit=free.Where(r=>Math.Abs(Front(r)-hope)<=(t.Hits<3?26:14)+Math.Abs(t.Speed)*Math.Max(0,now-t.Seen-20)*.3).MinBy(r=>Math.Abs(Front(r)-hope));
            if(hit==null){if(now-t.Seen>280)tracks.Remove(t);continue;}
            free.Remove(hit);t.At=Front(hit);t.Seen=now;t.Hits++;t.Wide=Math.Max(t.Wide,hit.Width);
            t.Path.Add((now,t.At));if(t.Path.Count>16)t.Path.RemoveAt(0);
            if(t.Path.Count>=3 && t.Path[^1].T>t.Path[0].T)t.Speed=Slope(t.Path,out _);
            if(Math.Abs(t.Speed)<.03 && t.Hits>=10)tracks.Remove(t); // It stands still.
            else if(Math.Sign(t.Speed)==way && Math.Abs(t.Speed)>=.06 && t.Hits>=4)movedAt=now;
        }
        double usual=tracks.Where(t=>t.Hits>=4).Select(t=>t.Speed).DefaultIfEmpty(0).Average();
        foreach(var r in free)if(r.Width<=260 && !still.Any(s=>s.Times>=9 && Math.Abs(s.Run.Left-r.Left)<=5))
            tracks.Add(new(){At=Front(r),From=Front(r),First=now,Seen=now,Hits=1,Wide=r.Width,Speed=usual,Path={(now,Front(r))}});
        double Front(Run r)=>way<0?r.Left:r.Right;
    }
    // How long a jump takes: from the key until the head is back where it was.
    int Head(LiveFrame f,Run me){
        int w=f.Width,from=Math.Max(0,lane.Top-lane.Height*4),rows=0,least=Math.Max(3,me.Width/8);
        for(int y=from;y<lane.Bottom;y++){
            int n=0;for(int x=me.Left;x<=me.Right && x<w;x+=2){int o=(y*w+x)*4;if(Math.Abs(f.Pixels[o]-back.B)>30 || Math.Abs(f.Pixels[o+1]-back.G)>30 || Math.Abs(f.Pixels[o+2]-back.R)>30)n++;}
            // A cloud is mostly a thin line. The figure is solid.
            if(n<least)rows=0;else if(++rows==4)return y;
        }
        return lane.Bottom;
    }
    void Learn(LiveFrame f,Run me){
        int head=Head(f,me);
        if(!flying){if(pressedAt<0 || f.At-pressedAt>1200 || head>=rest-2)rest=head;return;}
        long since=f.At-pressedAt;
        if(head<rest-8)lifted=true;
        else if(lifted && head>=rest-3){
            flying=false;
            if(since is >=240 and <=1300){double half=since/2.0;rise=learned==0?half:rise*.6+half*.4;learned++;}
        }
        // The key did nothing, or something hides the figure.
        if(since>(lifted?Math.Max(1100,rise*3):400))flying=false;
    }
}
