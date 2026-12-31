using System;
using System.Threading;

namespace DrewOrbit;

internal enum CardNeed{None,Soon,Now}

// Decides when Godview's model leaves the graphics card for another program, such as a game,
// and when it may return. It gets the free memory of the whole card, whoever uses it.
internal sealed class CardRoom(TimeProvider clock){
    // Under Low a game is about to run out. Under Least there is no time to be polite.
    internal const int LowMiB=1536,LeastMiB=640,SpareMiB=3072,GrewMiB=384,MarginMiB=256;
    static readonly TimeSpan Quiet=TimeSpan.FromSeconds(60),Sure=TimeSpan.FromSeconds(4),Empty=TimeSpan.FromSeconds(15),Settle=TimeSpan.FromSeconds(8),Calm=TimeSpan.FromMinutes(20);
    // A game that loads takes memory steadily. At this pace it is only a question of when, so the model leaves before the card is full.
    const int FastMiB=128,GrownMiB=1024;
    const double AheadSeconds=1,HurrySeconds=.5;
    static readonly TimeSpan Watch=TimeSpan.FromSeconds(10);
    readonly object gate=new();
    (int Free,DateTimeOffset At)? last;
    int falls;
    DateTimeOffset fellAt;
    /// <summary>The memory is going right now, so the next look should come sooner.</summary>
    internal bool Falling{get{lock(gate)return !aside && clock.GetUtcNow()-fellAt<Watch;}}
    // The model's own part can't be larger than its files and the usual reserve for what it works with.
    // Below that it was somebody else, even while the model was still settling in.
    int Floor()=>before is int had?(int)Math.Max(0,had-(bytes>>20)-SpareMiB):0;
    int? usual,before;
    int low,moves;
    long bytes;
    bool aside;
    DateTimeOffset placedAt,leftAt,backAt;
    DateTimeOffset? roomSince;
    internal bool Aside{get{lock(gate)return aside;}}

    // The engine has loaded a model onto the card. Free is what the card had right before that.
    internal void Placed(long size,int? free){lock(gate){bytes=size;before=free;usual=null;low=0;last=null;falls=0;fellAt=default;placedAt=clock.GetUtcNow();}}

    internal CardNeed Look(int? free){
        lock(gate){
            // Unknown never moves anything.
            if(aside || free is not int now){low=0;falls=0;last=null;return CardNeed.None;}
            double pace=Pace(now);
            // What is left with the model in place. Only a fall below that is somebody else's doing.
            if(usual==null || clock.GetUtcNow()-placedAt<Settle)usual=Math.Max(Floor(),Math.Min(usual??now,now));
            // A model that rests gives its memory back, so what is usual then is higher.
            else if(now>usual)usual=now;
            if(usual-now<GrewMiB){low=0;return CardNeed.None;}
            if(now<LeastMiB)return CardNeed.Now;
            low=now<LowMiB?low+1:0;
            if(falls>=2 && usual-now>=GrownMiB){
                if(now-pace*HurrySeconds<LeastMiB)return CardNeed.Now;
                if(now-pace*AheadSeconds<LowMiB)return CardNeed.Soon;
            }
            return low>=2?CardNeed.Soon:CardNeed.None;
        }
    }
    // MiB for each second since the last look. One jump is an ordinary program that opened. Two in a row are a load that goes on.
    double Pace(int now){
        var at=clock.GetUtcNow();
        if(last is not {} was){last=(now,at);return 0;}
        double seconds=(at-was.At).TotalSeconds;
        if(seconds<.3)return 0; // Windows can call in between.
        last=(now,at);
        double pace=(was.Free-now)/seconds;
        // While the model settles in, the fall is its own.
        if(pace<FastMiB || seconds>6 || at-placedAt<Settle){falls=0;return 0;}
        falls++;fellAt=at;return pace;
    }
    internal void Leave(){
        lock(gate){
            if(aside)return;
            var now=clock.GetUtcNow();
            moves=now-backAt<Calm?moves+1:1;
            aside=true;leftAt=now;roomSince=null;low=0;
        }
    }
    // A game that keeps pushing Godview out gets the card for longer each time.
    static TimeSpan Wait(int moves)=>moves switch{<=1=>TimeSpan.Zero,2=>TimeSpan.FromMinutes(5),_=>TimeSpan.FromMinutes(20)};
    // A model that nearly fills the card never finds its reserve there. It returns when the card is as free as it
    // was before it loaded. The margin is smaller than what drove it out, so it can't come back beside the same game.
    int Wanted(){long most=(bytes>>20)+SpareMiB;return (int)Math.Min(most,before is int had?Math.Max(0,had-MarginMiB):most);}
    // True once, when there was room for the model and its reserve for a whole minute.
    /// <param name="over">Whether the program that took the card has ended. Then only a short look is needed whether the room is really there.
    /// Null when nobody knows which one it was.</param>
    internal bool Return(int? free,bool? over=null){
        lock(gate){
            if(!aside)return false;
            var now=clock.GetUtcNow();
            if(free is not int room || room<Wanted()){roomSince=null;return false;}
            roomSince??=now;
            // As empty as before the model was there: probably nothing of the other program is left.
            bool empty=over==null && before is int had && room>=had-MarginMiB;
            if(now-roomSince<(over==true?Sure:empty?Empty:Quiet) || over!=true && now-leftAt<Wait(moves))return false;
            if(over==true)moves=0; // It didn't push anybody out again. It is gone.
            aside=false;backAt=now;last=null;falls=0;return true;
        }
    }
}
