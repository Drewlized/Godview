namespace DrewOrbit;

// Light: on battery. Low: battery saver is on, or on battery with less than 20% left.
internal enum PowerLevel{Normal,Light,Low}

// Decides how careful Godview is with power, from the numbers in Windows' SYSTEM_POWER_STATUS.
// A change counts only after it has lasted, so a loose plug doesn't switch back and forth.
internal sealed class PowerSense
{
    internal const long Settle=5000;
    // 255 means unknown in the first three. Bit 128 of the flags means that there is no battery.
    internal static PowerLevel Read(byte line,byte flags,byte percent,byte saver){
        if(flags!=255 && (flags&128)!=0)return PowerLevel.Normal;
        if(saver==1)return PowerLevel.Low;
        if(flags==255 || line!=0)return PowerLevel.Normal;
        return percent<20?PowerLevel.Low:PowerLevel.Light;
    }
    bool started;
    PowerLevel waiting;
    long since;
    internal PowerLevel Level{get;private set;}
    /// <summary>Takes a new reading. Returns how long to wait before the next one is needed, or 0.</summary>
    internal long Add(PowerLevel now,long at){
        if(!started){started=true;Level=waiting=now;return 0;}
        if(now==Level){waiting=now;return 0;}
        if(now!=waiting){waiting=now;since=at;}
        long left=since+Settle-at;
        if(left>0)return left;
        Level=now;return 0;
    }
}
