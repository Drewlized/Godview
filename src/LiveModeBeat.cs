using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;

namespace DrewOrbit;

/// <summary>Presses one key and lets it go. Only for keys that the window itself labels, see <see cref="KeyLabels"/>.</summary>
internal interface ILiveKeys
{
    /// <summary>False when the key can't be pressed on its own, for example because it needs Shift.</summary>
    bool Press(char key);
    /// <summary>The same, held down for a moment. Some games jump higher then. It is let go at once when somebody says stop.</summary>
    bool Hold(char key,int ms,CancellationToken token)=>Press(key);
}

/// <summary>Finds keys that a window draws with one letter, digit, sign or arrow on each. Pure code.</summary>
internal static class KeyLabels
{
    internal sealed record Label(char Key,Rectangle Place);
    // Nothing that sends, deletes, leaves or combines can be pressed. Space isn't here either, because no label shows it as one sign.
    internal static bool Allowed(char key)=>key is >='A' and <='Z' or >='0' and <='9' or ';' or ',' or '.' or '/' or '\'' or '[' or ']' or '-' or '=' or '←' or '↑' or '→' or '↓';
    /// <summary>At least three different labels, none of them twice. Otherwise nothing, because then it isn't clear what they are.</summary>
    internal static IReadOnlyList<Label> Find(IReadOnlyList<LiveControl> items){
        var all=items.Where(i=>i.Enabled && i.Name.Trim().Length==1).Select(i=>new Label(char.ToUpperInvariant(i.Name.Trim()[0]),i.Place)).Where(l=>Allowed(l.Key))
            .DistinctBy(l=>(l.Key,(l.Place.X+l.Place.Width/2)/6,(l.Place.Y+l.Place.Height/2)/6)).ToList();
        // A lone "5" elsewhere on the page is not a key. Keys stand close to the row that has the most of them.
        var row=all.Select(l=>all.Where(o=>Math.Abs(Middle(o)-Middle(l))<=4).ToList()).MaxBy(r=>r.Count);
        if(row==null || row.Count<3)return [];
        int y=Middle(row[0]),left=row.Min(l=>l.Place.Left),right=row.Max(l=>l.Place.Right),step=(right-left)/Math.Max(1,row.Count-1);
        var near=all.Where(l=>Math.Abs(Middle(l)-y)<=step*2 && l.Place.Right>=left-step && l.Place.Left<=right+step).ToList();
        return near.Select(l=>l.Key).Distinct().Count()==near.Count?near.OrderBy(l=>l.Place.X).ToList():[];
        static int Middle(Label l)=>l.Place.Y+l.Place.Height/2;
    }
}

/// <summary>
/// Watches marks that travel down to a row of labelled keys and says when each one arrives. It works out from the picture
/// alone where the keys begin, how fast the marks travel, and whose marks they are: when a key lights up by itself, that
/// color belongs to somebody else. Lines across all keys ask for what the other one played last, in the same order.
/// </summary>
internal sealed class BeatWatcher(Action<string>? note=null)
{
    const int Bright=80,Shortest=9,Late=70,Sure=3;
    /// <summary>How long before the arrival a press is sent, for the way through the screen and the keyboard.</summary>
    internal int Lead=30;
    sealed class Lane(KeyLabels.Label key){
        internal readonly KeyLabels.Label Key=key;internal readonly int X=key.Place.X+key.Place.Width/2;
        internal float[] Floor=[];internal readonly List<Mark> Marks=[];
        internal (double B,double G,double R) Rest=(-1,0,0);internal long LitAt=long.MinValue/2,OddSince=-1,PressedAt=long.MinValue/2;internal bool Lit;
    }
    internal sealed class Mark{
        internal readonly List<(long At,double Y)> Path=[];internal (int B,int G,int R) Color;internal long Due=-1,Seen;internal bool Done,Told;internal double From;
        internal double Speed; // Pixels a millisecond, 0 until it is known.
    }
    sealed class Owner((int B,int G,int R) color){internal (int B,int G,int R) Color=color;internal int Mine,Theirs;}
    Lane[] lanes=[];int[] acrossX=[];float[][] acrossFloor=[];readonly List<Mark> lines=[];
    readonly List<Owner> owners=[];readonly List<(int Lane,long At,double Way)> heard=[];double way,firstWay;int echoed;bool played;
    long lookedAt,gapAt=long.MinValue/2;int line=-1,top,width,height;double speed;
    internal bool Ready=>line>0;
    internal int Line=>line;
    /// <summary>When something last travelled towards the keys.</summary>
    internal long MovedAt {get;private set;}=long.MinValue/2;
    internal IReadOnlyList<int> Heard=>heard.Select(h=>h.Lane).ToList();

    internal void Keys(IReadOnlyList<KeyLabels.Label> now){
        if(now.Count==0)return; // Between two rounds. The colors stay known.
        if(now.Count==lanes.Length && now.Zip(lanes).All(p=>p.First.Key==p.Second.Key.Key && Math.Abs(p.First.Place.X-p.Second.Key.Place.X)<=2 && Math.Abs(p.First.Place.Y-p.Second.Key.Place.Y)<=2))return;
        lanes=now.Select(k=>new Lane(k)).ToArray();line=-1;lines.Clear();heard.Clear();echoed=0;played=false;
        int left=lanes[0].X,right=lanes[^1].X,n=24;
        acrossX=Enumerable.Range(0,n).Select(i=>left+(right-left)*i/(n-1)).ToArray();
        note?.Invoke("keys "+string.Join(" ",now.Select(k=>k.Key)));
    }
    static (int B,int G,int R) At(LiveFrame f,int x,int y){int o=(y*f.Width+x)*4;return (f.Pixels[o],f.Pixels[o+1],f.Pixels[o+2]);}
    static int Light(LiveFrame f,int x,int y){var (b,g,r)=At(f,x,y);return Math.Max(b,Math.Max(g,r));}
    static int Apart((int B,int G,int R) a,(int B,int G,int R) b)=>Math.Abs(a.B-b.B)+Math.Abs(a.G-b.G)+Math.Abs(a.R-b.R);

    /// <summary>The upper edge of the keys: from every label up to where its surface ends. Most of them must agree.</summary>
    int KeyTop(LiveFrame f){
        var tops=new List<int>();
        foreach(var lane in lanes){
            int y=lane.Key.Place.Top-3;
            if(lane.X<4 || lane.X>=f.Width-4 || y>=f.Height || y<8)continue;
            int least=Math.Max(8,y-f.Height/3);var last=At(f,lane.X,y);
            for(;y>least;y--){var c=At(f,lane.X,y-2);if(Apart(c,last)>90)break;last=At(f,lane.X,y);}
            if(y>least)tops.Add(y);
        }
        var best=tops.Select(t=>tops.Where(o=>Math.Abs(o-t)<=3).ToList()).MaxBy(g=>g.Count);
        return best!=null && best.Count>=3 && best.Count*2>=lanes.Length?(int)best.Average():-1;
    }
    /// <summary>Takes the next picture. Returns the places in the row of keys that have to be pressed now.</summary>
    internal List<KeyLabels.Label> Look(LiveFrame f){
        var press=new List<KeyLabels.Label>();
        if(lanes.Length==0)return press;
        if(width!=f.Width || height!=f.Height){width=f.Width;height=f.Height;line=-1;}
        if(line<0){
            line=KeyTop(f);if(line<0)return press;
            top=Math.Max(0,line-f.Height*6/10);
            foreach(var l in lanes){l.Floor=Start(l.X,true);l.Marks.Clear();l.Rest=(-1,0,0);}
            acrossFloor=acrossX.Select(x=>Start(x,false)).ToArray();
            note?.Invoke($"keys begin at {line}");
            return press;
            float[] Start(int x,bool three)=>Enumerable.Range(top,line-top).Select(y=>(float)(three?Three(x,y):Light(f,x,y))).ToArray();
        }
        long at=f.At;int count=line-top;
        if(at-lookedAt>45){gapAt=at;if(speed>0)note?.Invoke($"no picture for {at-lookedAt} ms");}
        way+=speed*Math.Min(50,at-lookedAt); // How far everything has travelled so far. It is the same way at any pace.
        lookedAt=at;
        foreach(var lane in lanes)SeeKey(f,lane,at);
        // Marks above each key
        foreach(var lane in lanes){
            var found=new List<(double Y,(int,int,int) Color)>();int run=0;
            for(int i=0;i<=count;i++){
                bool on=false;
                if(i<count){float v=Three(lane.X,top+i);on=v-lane.Floor[i]>Bright;lane.Floor[i]=Math.Min(v,lane.Floor[i]+.12f);}
                if(on){run++;continue;}
                // The part right above the keys shows sparks and glow, so an edge there isn't used.
                if(run>=Shortest && i<count-5)found.Add((top+i,Mean(lane.X,top+i-Math.Min(run,12),Math.Min(run,12)-2)));
                run=0;
            }
            Follow(lane.Marks,found,at);
        }
        // Lines across all keys
        {
            var found=new List<(double,(int,int,int))>();int run=0;Span<float> more=stackalloc float[acrossX.Length];
            for(int i=0;i<=count;i++){
                bool on=false;
                if(i<count){
                    for(int k=0;k<acrossX.Length;k++){float v=Light(f,acrossX[k],top+i);more[k]=v-acrossFloor[k][i];acrossFloor[k][i]=Math.Min(v,acrossFloor[k][i]+.12f);}
                    more.Sort();on=more[acrossX.Length/4]>42;
                }
                if(on){run++;continue;}
                if(run is >0 and <Shortest && i<count-5)found.Add((top+i-run/2.0,(0,0,0)));
                run=0;
            }
            Follow(lines,found,at);
        }
        var known=lanes.SelectMany(l=>l.Marks).Concat(lines).Where(m=>m.Speed>0 && at-m.Seen<60).Select(m=>m.Speed).Order().ToList();
        if(known.Count>0){speed=known[known.Count/2];MovedAt=at;}
        foreach(var m in lines){
            if(!Arrives(m))continue;
            m.Done=true;
            if(at-m.Due>120)continue;
            if(Next(way+speed*(m.Due-at)) is int n)Press(lanes[n]);
            else note?.Invoke("a line, but nothing left to repeat");
        }
        foreach(var lane in lanes)foreach(var m in lane.Marks){
            if(!Arrives(m))continue;
            var who=owners.Where(o=>Apart(o.Color,m.Color)<110).MinBy(o=>Apart(o.Color,m.Color));
            if(who==null)owners.Add(who=new(m.Color));
            if(who.Theirs>=Sure && who.Theirs>who.Mine){
                if(at<m.Due+Late)continue;
                m.Done=true;
                // The same key again while it was still lit: the light doesn't show that, the mark does.
                if(!played && Math.Abs(lane.LitAt-m.Due)>90 && heard.Count>0 && !heard.Any(h=>lanes[h.Lane]==lane && Math.Abs(h.At-m.Due)<=90)){
                    int n=heard.FindIndex(h=>h.At>m.Due);heard.Insert(n<0?heard.Count:n,(Array.IndexOf(lanes,lane),m.Due,way-speed*(at-m.Due)));
                }
                continue;
            }
            if(who.Mine>=Sure && who.Mine>who.Theirs){m.Done=true;if(at-m.Due<=120)Press(lane);continue;}
            // Not sure yet whose color this is. Wait a moment longer: somebody else's key lights up without me.
            if(lane.LitAt>=m.Due-60){who.Theirs++;m.Done=true;note?.Invoke($"{lane.Key.Key} played by itself");continue;}
            if(at<m.Due+Late+(at-gapAt<200?50:0))continue;
            who.Mine++;m.Done=true;if(at-m.Due<=160)Press(lane);
        }
        return press;

        // Which key the next line asks for. The distances between the lines are those of the phrase, so a line that was
        // missed doesn't shift all the others. When they don't fit, it simply takes the next key.
        int? Next(double here){
            if(echoed>=heard.Count)return null;
            if(echoed==0)firstWay=here;
            else{
                double gone=here-firstWay;double Off(int k)=>Math.Abs(heard[k].Way-heard[0].Way-gone);
                int best=echoed;for(int k=echoed+1;k<heard.Count;k++)if(Off(k)<Off(best))best=k;
                if(Off(echoed)>20 && Off(best)*2<Off(echoed)){note?.Invoke($"missed {best-echoed} of the lines");echoed=best;}
            }
            return heard[echoed++].Lane;
        }
        // It came from further up, and was seen until it was almost there.
        bool Arrives(Mark m)=>!m.Done && m.Due>=0 && at>=m.Due-Lead && m.Path.Count>0 && m.Path[^1].Y-m.From>=40 && m.Path[^1].Y>=line-Math.Max(24,.09*height);
        // The same key twice in a moment is one mark that was seen as two.
        void Press(Lane lane){if(at-lane.PressedAt<80)return;lane.PressedAt=at;played=true;press.Add(lane.Key);}
        float Three(int x,int y)=>Math.Min(Light(f,x,y),Math.Min(Light(f,Math.Max(0,x-9),y),Light(f,Math.Min(f.Width-1,x+9),y)));
        (int,int,int) Mean(int x,int y,int n){int b=0,g=0,r=0;n=Math.Max(1,n);for(int i=0;i<n;i++){var c=At(f,x,y+i);b+=c.B;g+=c.G;r+=c.R;}return (b/n,g/n,r/n);}
    }
    void SeeKey(LiveFrame f,Lane lane,long at){
        // Just above the label, inside the key.
        double b=0,g=0,r=0;int n=0,y0=lane.Key.Place.Top-4;
        for(int y=y0-6;y<=y0;y+=2)for(int x=lane.X-6;x<=lane.X+6;x+=3)if(x>=0 && x<f.Width && y>line && y<f.Height){var c=At(f,x,y);b+=c.B;g+=c.G;r+=c.R;n++;}
        if(n==0)return;
        b/=n;g/=n;r/=n;
        if(lane.Rest.B<0){lane.Rest=(b,g,r);return;}
        double far=Math.Abs(b-lane.Rest.B)+Math.Abs(g-lane.Rest.G)+Math.Abs(r-lane.Rest.R);
        if(far<50){lane.Rest=(lane.Rest.B*.95+b*.05,lane.Rest.G*.95+g*.05,lane.Rest.R*.95+r*.05);lane.Lit=false;lane.OddSince=-1;return;}
        if(lane.OddSince<0)lane.OddSince=at;
        // It stays like this, so this is how it looks now.
        if(at-lane.OddSince>1500){lane.Rest=(b,g,r);lane.Lit=false;lane.OddSince=-1;return;}
        if(lane.Lit)return;
        lane.Lit=true;
        if(at-lane.PressedAt<260)return; // That was me.
        // After a pause, or after my turn, it is a new phrase.
        if(played || heard.Count>0 && at-heard[^1].At>5000){heard.Clear();echoed=0;played=false;}
        // Many keys at once: the whole page changed, for example at the start of a round. Nobody played that.
        if(heard.Count(h=>at-h.At<150)>=3){heard.RemoveAll(h=>at-h.At<150);foreach(var l in lanes){l.Rest=(-1,0,0);l.Lit=false;l.OddSince=-1;l.LitAt=long.MinValue/2;}return;}
        lane.LitAt=at;
        if(heard.Count<200)heard.Add((Array.IndexOf(lanes,lane),at,way));
    }
    void Follow(List<Mark> marks,List<(double Y,(int,int,int) Color)> found,long at){
        foreach(var m in marks){
            if(m.Path.Count==0 || found.Count==0)continue;
            var (t,y)=m.Path[^1];double v=m.Speed>0?m.Speed:speed,guess=y+v*(at-t),reach=Math.Max(6,line/90.0)+(m.Speed>0?0:.4*(at-t));
            // A slow computer can let the marks wait for a moment, so it may also be less far than expected.
            // It has reached the edge, where nothing can be seen any more. What is there now is the next one.
            if(guess>line-5)continue;
            int best=-1;for(int i=0;i<found.Count;i++)if(found[i].Y>=Math.Min(y-3,guess-reach) && found[i].Y<=guess+reach && (best<0 || Math.Abs(found[i].Y-guess)<Math.Abs(found[best].Y-guess)))best=i;
            if(best<0)continue;
            // The page itself stood still for a moment. What was before it says nothing about the pace.
            if(m.Speed>0 && at-t>30 && found[best].Y<guess-4)m.Path.Clear();
            m.Path.Add((at,found[best].Y));m.Color=found[best].Color;m.Seen=at;found.RemoveAt(best);
            // The pace can change on the way, so only the last moments count.
            m.Path.RemoveAll(p=>at-p.At>200);
            if(m.Speed>0 && (m.Path.Count<5 || at-m.Path[0].At<60)){m.Due=at+(long)((line-m.Path[^1].Y)/m.Speed);continue;}
            if(m.Path.Count<5 || at-m.Path[0].At<60)continue;
            double mt=m.Path.Average(p=>(double)p.At),my=m.Path.Average(p=>p.Y),over=m.Path.Sum(p=>(p.At-mt)*(p.At-mt));
            double slope=over==0?0:m.Path.Sum(p=>(p.At-mt)*(p.Y-my))/over;
            // Standing still or rising: a sign, a number or a spark, not a mark on its way.
            if(slope<.03){m.Speed=0;m.Due=-1;continue;}
            m.Speed=slope;m.Due=at+(long)((line-(my+slope*(at-mt)))/slope);
        }
        foreach(var m in marks)if(!m.Done && m.Due>=0 && at>m.Due+200 && m.Seen>0 && !m.Told){m.Told=true;note?.Invoke($"let one pass: from {m.From-line:0}, last {m.Path[^1].Y-line:0} seen {m.Due-m.Seen} before, {m.Path.Count} looks, pace {m.Speed:0.000}");}
        marks.RemoveAll(m=>m.Due<0?at-m.Seen>120:at>Math.Max(m.Due+250,m.Done?m.Seen+100:m.Due+250) || at-m.Seen>120 && m.Due-m.Seen>250);
        foreach(var (y,color) in found){var m=new Mark{Color=color,Seen=at,From=y};m.Path.Add((at,y));marks.Add(m);}
    }
}

internal sealed partial class LiveLoop
{
    readonly ILiveKeys? keys;
    /// <summary>One key that the window shows, if everything is still as it should be. A press that would come too late is left out.</summary>
    bool Key(char key,CancellationToken token){
        Guard(token);
        if(keys==null || hold?.Invoke()==true)return false;
        if(!KeyLabels.Allowed(key))throw new InputTakeoverException("That key isn’t one I press in live mode, so I stopped.",StopReason.Other);
        // Letters go to where the cursor is, not to where the window shows its keys.
        var there=cursor;
        if(there.Writes==true)throw new InputTakeoverException("The cursor is in a text field, so the letters would land there. I stopped.",StopReason.Other);
        if(there.Writes==null || Now-there.At>400){note?.Invoke("no key, because I don’t know where it would go");return false;}
        if(!keys.Press(key))throw new InputTakeoverException($"Windows can’t press “{key}” on its own, so I stopped.",StopReason.Other);
        Acted();presses++;useful=Now;note?.Invoke("key "+key);return true;
    }
    /// <summary>Plays along: presses each key when its mark arrives.</summary>
    sealed class BeatSkill(LiveLoop loop):LiveSkill(loop)
    {
        readonly BeatWatcher watcher=new(loop.note){Lead=loop.plan.Keys?30:60}; // The mouse needs a moment to get there.
        Listed? last;
        internal override void See(LiveFrame frame,CancellationToken token){
            var now=Loop.listed;
            if(!ReferenceEquals(now,last)){last=now;watcher.Keys(KeyLabels.Find(now.Items));}
            var due=watcher.Look(frame);
            if(watcher.MovedAt==frame.At)Loop.useful=Loop.Now;
            foreach(var k in due)if(Loop.plan.Keys)Loop.Key(k.Key,token);else Loop.Click(k.Place,k.Key.ToString(),token,sign:true);
        }
    }
}
