using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// Which browser windows the screen index may read. A window that has not been
// proven normal stays out. Holds window numbers and answers, never a title.
internal sealed class ScenePrivacy{
    internal readonly record struct Key(nint Window,uint Process);
    internal const int FirstWaitMs=2000,LongestWaitMs=300_000;
    sealed class Entry{internal bool Normal,Final;internal long Next;internal int Wait=FirstWaitMs;}
    readonly object gate=new();
    readonly Dictionary<Key,Entry> known=new();
    int round;

    internal bool Readable(Key key){
        lock(gate){
            if(!known.TryGetValue(key,out var entry))known[key]=entry=new();
            return entry.Normal;
        }
    }
    // The next window to ask about. One that gave no clear answer is asked again, less and less often.
    internal (Key Key,int Round)? Due(long now){
        lock(gate){
            foreach(var (key,entry) in known){
                if(entry.Final || entry.Next>now)continue;
                entry.Next=now+entry.Wait;entry.Wait=Math.Min(entry.Wait*2,LongestWaitMs);
                return (key,round);
            }
            return null;
        }
    }
    // True is normal, false is private and null is no clear answer. A window never
    // changes between normal and private, so the first two are kept.
    internal void Answer((Key Key,int Round) asked,bool? normal){
        lock(gate)if(asked.Round==round && normal is {} sure && known.TryGetValue(asked.Key,out var entry)){entry.Final=true;entry.Normal=sure;}
    }
    // Windows reuses numbers, so a closed window's answer goes at once.
    internal void Keep(IReadOnlySet<nint> open){
        lock(gate)foreach(var gone in known.Keys.Where(k=>!open.Contains(k.Window)).ToArray())known.Remove(gone);
    }
    internal void Clear(){lock(gate){round++;known.Clear();}}

    // Black, not left out: an area that may be read again later then counts as changed.
    internal static void Blacken(Span<byte> bgrx,int stride,IEnumerable<Rectangle> parts){
        foreach(var part in parts)
            for(int y=part.Top;y<part.Bottom;y++)bgrx.Slice(y*stride+part.Left*4,part.Width*4).Clear();
    }
}
