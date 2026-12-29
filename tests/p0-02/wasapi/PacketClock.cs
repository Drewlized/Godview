[Flags]
internal enum PacketFlags:uint { None=0,Discontinuity=1,Silent=2,TimestampError=4 }
internal readonly record struct PacketStamp(long Generation,long Position,long Qpc100ns,int Frames,PacketFlags Flags);
internal sealed class PacketClock
{
    long generation=-1,next,lastQpc;
    bool started;
    int streamRate;
    readonly Queue<(long Position,long Qpc)> window=new();
    internal bool Valid{get;private set;}
    internal bool TimestampValid{get;private set;}
    internal double? DriftPpm{get;private set;}
    internal void Begin(long g){
        if(g<0 || g<=generation)throw new ArgumentException("Generation must advance");
        generation=g;started=false;streamRate=0;Valid=true;ResetTime();
    }
    void ResetTime(){window.Clear();TimestampValid=false;DriftPpm=null;lastQpc=-1;}
    internal void Invalidate(){Valid=false;ResetTime();}
    internal bool Accept(PacketStamp p,int rate){
        if(p.Generation!=generation || !Valid)return false;
        if(rate<=0 || (started && rate!=streamRate) || p.Frames<=0 || p.Position<0 || p.Position>long.MaxValue-p.Frames ||
           (p.Flags & ~(PacketFlags.Silent|PacketFlags.TimestampError))!=0 ||
           (started && p.Position!=next)){
            Invalidate();return false;
        }
        streamRate=rate;started=true;next=p.Position+p.Frames;
        if((p.Flags & PacketFlags.TimestampError)!=0 || p.Qpc100ns<0 || p.Qpc100ns<=lastQpc){ResetTime();return true;}
        lastQpc=p.Qpc100ns;
        window.Enqueue((p.Position,p.Qpc100ns));
        while(window.Count>128 || p.Qpc100ns-window.Peek().Qpc>100000000)window.Dequeue();
        TimestampValid=true;
        var first=window.Peek();
        if(p.Qpc100ns-first.Qpc>=10000000){
            double ppm=((p.Position-first.Position)*10000000.0/(p.Qpc100ns-first.Qpc)/rate-1)*1000000;
            if(Math.Abs(ppm)>2000){ResetTime();return true;}
            DriftPpm=ppm;
        }else DriftPpm=null;
        return true;
    }
}
