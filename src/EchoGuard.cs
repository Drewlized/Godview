using System;
using System.Collections.Generic;

namespace DrewOrbit;

// Takes everything this PC plays out of the microphone: Godview's own voice, videos and
// music. First exactly what the loudspeaker sent, then what the room and the loudspeaker
// made of it. Call from the one thread that reads the microphone queue.
internal sealed class EchoGuard:IDisposable
{
    // When a packet arrived: by Godview's own playback, and by the clock.
    internal readonly record struct Stamp(long Own,long Time);
    readonly PlaybackReference own;readonly RoomSound? room;readonly Func<bool>? working;readonly Func<int>? output;int known;
    EchoFilter filter=new();
    readonly EchoCanceller? rest;
    // What was played, in step with the microphone, for the second stage.
    readonly float[] order=new float[16384];long orders;
    readonly Queue<float> micIn=new(),refIn=new(),cleanOut=new(),micOut=new(),refOut=new();
    float[]? held;Stamp heldAt;
    double cursor=double.NaN,step=1,runs,moved,least=double.MaxValue,usual;int seen,windows;bool settled;
    long ownCursor,ownKnown;int owed;bool ownPlaying;
    int quiet=int.MaxValue/2;
    // For the listener that waits for "stop": nothing in it was turned down.
    internal float[] Open {get;private set;}=[];
    internal float[] Played {get;private set;}=[];
    // Something that was played can still be in the room.
    internal bool Playing=>quiet<16000;

    internal EchoGuard(PlaybackReference own,RoomSound? room=null,Func<bool>? working=null,Func<int>? output=null)
    {
        this.own=own;this.room=room;this.working=working;this.output=output;
        rest=EchoCanceller.TryCreate(Order);
    }
    internal Stamp Now()=>new(own.Position,RoomSound.Moment);
    bool Order(long end,float[] buffer)
    {
        if(end>orders || orders-end+buffer.Length>order.Length)return false;
        for(int i=0;i<buffer.Length;i++)buffer[i]=order[(end-buffer.Length+i)&(order.Length-1)];
        return true;
    }
    /// <summary>Changes the packet in place, a little later than it came. False: what was played may still be in it.</summary>
    internal bool Process(float[] packet,Stamp at)
    {
        // The loudspeaker's sound comes in small parts and can be some milliseconds late.
        // One packet later it is complete.
        if(room!=null){
            var now=(float[])packet.Clone();var was=held;var wasAt=heldAt;held=now;heldAt=at;
            if(was==null){Array.Clear(packet);Open=Played=[];return true;}
            if(was.Length!=packet.Length)Array.Resize(ref was,packet.Length);
            was.CopyTo(packet,0);at=wasAt;
        }
        // Other loudspeakers have another way through the room. Starting fresh is quicker than changing the old one.
        if(output?.Invoke() is {} now2 && now2!=known){known=now2;filter=new();}
        var played=new float[packet.Length];
        // The loudspeaker's own sound has everything in it. Without it, only Godview's voice is known.
        bool all=room!=null && working?.Invoke()!=false && (at.Own==0 || room.Heard(at.Time,600));
        if(all)Follow(at.Time,played);else{cursor=double.NaN;OwnVoice(at.Own,played);}
        bool sound=false;foreach(float v in played)if(Math.Abs(v)>.0002f){sound=true;break;}
        quiet=sound?0:Math.Min(int.MaxValue/2,quiet+packet.Length);

        foreach(float v in packet)micIn.Enqueue(v);foreach(float v in played)refIn.Enqueue(v);
        var a=new float[EchoFilter.Hop];var b=new float[EchoFilter.Hop];
        while(micIn.Count>=EchoFilter.Hop){
            for(int i=0;i<a.Length;i++){a[i]=micIn.Dequeue();b[i]=refIn.Dequeue();}
            // Nothing to take away: leave it untouched and learn nothing.
            if(Playing)filter.Process(a,b);
            foreach(float v in a)cleanOut.Enqueue(v);foreach(float v in b)refOut.Enqueue(v);
        }
        // A packet that is no whole number of steps waits for its last part.
        int late=packet.Length-cleanOut.Count;
        for(int i=0;i<packet.Length;i++){packet[i]=i<late?0:cleanOut.Dequeue();played[i]=i<late?0:refOut.Dequeue();}
        Open=(float[])packet.Clone();Played=played;
        foreach(float v in played)order[orders++&(order.Length-1)]=v;
        return rest?.Process(packet,orders)==true;
    }
    // Reads what was played at the moment the microphone heard it. Packets arrive unevenly,
    // and the two sound cards count a little differently.
    void Follow(long time,float[] played)
    {
        double end=double.IsNaN(cursor)?time:cursor+played.Length*step,off=time-end;
        // A gap in the recording. The way through the room did not change.
        if(double.IsNaN(cursor) || Math.Abs(off-usual)>3200){end=time-usual;moved=windows=0;least=double.MaxValue;seen=0;off=usual;settled=!double.IsNaN(cursor) && settled;}
        // A packet can only be late, so the earliest of many tells how the clocks run. Where
        // it began does not matter: the filter learns that together with the room.
        least=Math.Min(least,off);
        if(++seen>=64){
            if(!settled){settled=true;usual=least;moved=windows=0;step=1;seen=0;least=double.MaxValue;cursor=end;room!.Read(end-played.Length,1,played);return;}
            double apart=(least-usual)/(64d*512);
            // Measured from the first window on, so it gets more exact with time.
            moved+=(step-1)*64*512;windows++;
            if(windows>1)runs=Math.Clamp((least-usual+moved)/(windows*64d*512),-.0004,.0004);
            step=1+Math.Clamp(runs+.3*apart,-.0005,.0005);seen=0;least=double.MaxValue;
        }
        cursor=end;
        room!.Read(end-played.Length*step,step,played);
    }
    // Godview's voice is known before it is played, in larger parts.
    void OwnVoice(long at,float[] played)
    {
        const int Behind=8000;
        if(at<=0){ownPlaying=false;owed=0;return;}
        if(!ownPlaying){ownCursor=Math.Max(ownKnown,at-Behind);ownPlaying=true;}
        ownKnown=at;
        int skip=(int)Math.Min(owed,ownKnown-ownCursor);if(skip>0){ownCursor+=skip;owed-=skip;}
        if(ownKnown-ownCursor>Behind)ownCursor=ownKnown-Behind;
        int ready=(int)Math.Min(played.Length,ownKnown-ownCursor);
        if(ready>0){
            var part=new float[ready];
            if(own.Copy(ownCursor+ready,part)){part.CopyTo(played,0);ownCursor+=ready;}else ready=0;
        }
        owed+=played.Length-Math.Max(0,ready);
    }
    public void Dispose()=>rest?.Dispose();
}
