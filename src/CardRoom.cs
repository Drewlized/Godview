using System;
using System.Threading;

namespace DrewOrbit;

internal enum CardNeed{None,Soon,Now}

// Decides when Godview's model leaves the graphics card for another program, such as a game,
// and when it may return. It gets the free memory of the whole card, whoever uses it.
internal sealed class CardRoom(TimeProvider clock){
    // Under Low a game is about to run out. Under Least there is no time to be polite.
    internal const int LowMiB=1536,LeastMiB=640,SpareMiB=3072,GrewMiB=384,MarginMiB=256;
    static readonly TimeSpan Quiet=TimeSpan.FromSeconds(60),Settle=TimeSpan.FromSeconds(8),Calm=TimeSpan.FromMinutes(20);
    readonly object gate=new();
    int? usual,before;
    int low,moves;
    long bytes;
    bool aside;
    DateTimeOffset placedAt,leftAt,backAt;
    DateTimeOffset? roomSince;
    internal bool Aside{get{lock(gate)return aside;}}

    // The engine has loaded a model onto the card. Free is what the card had right before that.
    internal void Placed(long size,int? free){lock(gate){bytes=size;before=free;usual=null;low=0;placedAt=clock.GetUtcNow();}}

    internal CardNeed Look(int? free){
        lock(gate){
            // Unknown never moves anything.
            if(aside || free is not int now){low=0;return CardNeed.None;}
            // What is left with the model in place. Only a fall below that is somebody else's doing.
            if(usual==null || clock.GetUtcNow()-placedAt<Settle)usual=Math.Min(usual??now,now);
            // A model that rests gives its memory back, so what is usual then is higher.
            else if(now>usual)usual=now;
            if(usual-now<GrewMiB){low=0;return CardNeed.None;}
            if(now<LeastMiB)return CardNeed.Now;
            low=now<LowMiB?low+1:0;
            return low>=2?CardNeed.Soon:CardNeed.None;
        }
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
    internal bool Return(int? free){
        lock(gate){
            if(!aside)return false;
            var now=clock.GetUtcNow();
            if(free is not int room || room<Wanted()){roomSince=null;return false;}
            roomSince??=now;
            if(now-roomSince<Quiet || now-leftAt<Wait(moves))return false;
            aside=false;backAt=now;return true;
        }
    }
}
