[Flags]
internal enum PacketFlags:uint { None=0,Discontinuity=1,Silent=2,TimestampError=4 }
internal readonly record struct PacketStamp(long Generation,long Position,long Qpc100ns,int Frames,PacketFlags Flags);
internal sealed class PacketClock
{
    long generation=-1,next,firstPosition,firstQpc,lastQpc;
    bool started;
    int streamRate;
    internal bool Valid{get;private set;}
    internal double? DriftPpm{get;private set;}
    internal void Begin(long g){
        if(g<0 || g<=generation)throw new ArgumentException("Generation must advance");
        generation=g;started=false;streamRate=0;Valid=true;DriftPpm=null;
    }
    internal void Invalidate(){Valid=false;DriftPpm=null;}
    internal bool Accept(PacketStamp p,int rate){
        if(p.Generation!=generation || !Valid)return false;
        if(rate<=0 || (started && rate!=streamRate) || p.Frames<=0 || p.Position<0 || p.Qpc100ns<0 || p.Position>long.MaxValue-p.Frames ||
           (p.Flags & ~PacketFlags.Silent)!=0 ||
           (started && (p.Position!=next || p.Qpc100ns<=lastQpc))){
            Invalidate();return false;
        }
        if(!started){streamRate=rate;firstPosition=p.Position;firstQpc=p.Qpc100ns;started=true;}
        else if(p.Qpc100ns-firstQpc>=10000000)
            DriftPpm=((p.Position-firstPosition)*10000000.0/(p.Qpc100ns-firstQpc)/rate-1)*1000000;
        next=p.Position+p.Frames;lastQpc=p.Qpc100ns;return true;
    }
}
