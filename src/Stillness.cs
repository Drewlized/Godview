using System;
using System.Collections.Generic;
using System.Drawing;

namespace DrewOrbit;

// Says when a window that Windows reports changes for is worth reading: something changed, and then it stood still.
// A video or a blinking cursor changes in every second. That alone must not keep the rest of the window unread.
// Only places and times are held, never a picture. Called by one thread.
internal sealed class Stillness{
    internal const int Quiet=150,NoiseEnds=1200,Tile=64,Blinks=2,SmallNoise=4;
    const int RestlessSeconds=4;
    readonly Dictionary<Point,byte> seconds=new(); // One bit for each recent second in which this tile changed.
    long second=long.MinValue,calm=long.MinValue/2,noise=long.MinValue/2;
    bool unread,restless;
    int blinks,noisy;

    // Another window, or the same one in another place or size: everything is new.
    internal void Fresh(long now){seconds.Clear();second=now/1000;calm=now;unread=true;restless=false;blinks=0;}

    // Places in the window itself, from its own upper left corner.
    // True when it is more than what changes all the time.
    internal bool Changed(IReadOnlyList<Rectangle> places,Size window,long now){
        Advance(now);
        var touched=new HashSet<Point>();
        foreach(var place in places){
            var r=Rectangle.Intersect(place,new(Point.Empty,window));
            if(r.IsEmpty)continue;
            for(int y=r.Top/Tile;y<=(r.Bottom-1)/Tile;y++)for(int x=r.Left/Tile;x<=(r.Right-1)/Tile;x++)touched.Add(new(x,y));
        }
        if(touched.Count==0)return false;
        bool news=false;int moving=0;
        const int mask=(1<<RestlessSeconds)-1;
        foreach(var tile in touched){
            byte seen=seconds.GetValueOrDefault(tile);
            // The second that runs now may have only just begun, so the complete ones decide.
            if((seen>>1&mask)==mask)moving++;else news=true;
            seconds[tile]=(byte)(seen|1);
        }
        if(news){calm=now;unread=true;blinks=0;}
        else{noise=now;noisy=moving;restless=true;}
        return news;
    }
    void Advance(long now){
        long at=now/1000,passed=at-second;
        if(passed==0)return;
        second=at;
        if(passed<0 || passed>=8){seconds.Clear();return;}
        foreach(var tile in new List<Point>(seconds.Keys)){
            byte left=(byte)(seconds[tile]<<(int)passed);
            if(left==0)seconds.Remove(tile);else seconds[tile]=left;
        }
    }

    // True once for each change that has ended. The caller reads the window then.
    internal bool Ready(long now){
        if(unread){
            if(now-calm<Quiet)return false;
            unread=false;return true;
        }
        if(!restless)return false;
        // What never stood still stands still now, such as a video on pause.
        if(now-noise>=NoiseEnds){restless=false;return true;}
        // A blinking cursor gives two pictures by turns. Both are worth knowing, a third isn't.
        if(noisy<=SmallNoise && blinks<Blinks && now-noise is >=Quiet and <NoiseEnds){blinks++;restless=false;return true;}
        return false;
    }
    // One turn of the watcher: whether something new came, whether to read now, and how long to look away before asking
    // Windows again. Windows collects meanwhile, so nothing is missed. Elsewhere on a display something moves almost
    // always, and so does the mouse. Neither may wake the watcher all the time, and neither may keep a window unread.
    internal const int AfterNews=50,AfterOther=120;
    internal (bool News,bool Read,int Pause) Turn(bool woken,IReadOnlyList<Rectangle> here,Size window,long now,bool busy){
        bool news=here.Count>0 && Changed(here,window,now);
        return (news,!busy && Ready(now),!woken?0:news?AfterNews:AfterOther);
    }
    // How long the caller may sleep. Without a change nothing has to be looked at.
    internal int Rest(long now,int most){
        if(unread)return (int)Math.Clamp(calm+Quiet-now,1,most);
        if(restless)return (int)Math.Clamp(noise+(noisy<=SmallNoise && blinks<Blinks?Quiet:NoiseEnds)-now,20,most);
        return most;
    }
}
