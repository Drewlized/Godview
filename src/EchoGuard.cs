using System;
using System.Collections.Generic;

namespace DrewOrbit;

// Takes everything this PC plays out of the microphone: Godview's own voice, videos and
// music, as the room changed it. It only subtracts what was played and never turns anything
// down, so a person who talks at the same time stays whole. Call from the one thread that reads the microphone queue.
internal sealed class EchoGuard
{
    // When a packet arrived: by Godview's own playback, and by the clock.
    internal readonly record struct Stamp(long Own,long Time);
    readonly PlaybackReference own;readonly RoomSound? room;readonly Func<bool>? working;readonly Func<int>? output;int known;
    EchoFilter filter=new();
    readonly Queue<float> micIn=new(),refIn=new(),cleanOut=new(),rawOut=new(),refOut=new();
    // The loudspeaker's sound comes a little after it was played. The microphone waits one packet for it, or up to three
    // when Windows is slower.
    const int Longest=3;
    readonly Queue<(float[] Sound,Stamp At)> held=new();int hold=1,looked,behind;long soundEnd;
    /// <summary>How many packets later the sound comes out.</summary>
    internal int Later=>room==null?0:hold;
    double cursor=double.NaN,step=1,runs,moved,least=double.MaxValue,usual;int seen,windows;bool settled;
    long ownCursor,ownKnown;int owed;bool ownPlaying;
    int quiet=int.MaxValue/2;
    // The last packet, and what was played during it. For the listener that waits for "stop".
    internal float[] Open {get;private set;}=[];
    internal float[] Played {get;private set;}=[];
    // Is what is played really in the microphone? With headphones, a muted loudspeaker or the
    // sound of another output it is not. The filter can take away only what was really
    // played. Until it has clearly done so, the microphone stays as it is.
    const int Kept=625;      // Ten seconds of what plays.
    const int Knows=60; // Steps of 16 ms. A second: sooner, a soft voice that begins together with music is damaged.
    double had,left;int proven,clear;float part;
    internal bool Aside=>proven==0;
    // With headphones or a muted loudspeaker there is nothing to take away. Trying costs next to nothing and goes on, but
    // after twelve seconds of sound without a proof the listener for "stop" over that sound rests.
    const int Tries=750; // Steps of 16 ms.
    int useless;double quickHad,quickLeft;bool worse;
    internal bool Useless=>useless>=Tries;
    // A loudspeaker that plays late, such as a Bluetooth one: from when on the filter looks. When the delay jumps, only this
    // moves, and what the filter learned about the room stays.
    readonly EchoDelay delay=new();int lag,sinceLook,lastFound=-1;double way=double.NaN;bool tried;
    /// <summary>How much later than usual the loudspeaker plays, in ms.</summary>
    internal int Behindhand=>lag/16;
    void Forget(){proven=clear=useless=0;had=left=quickHad=quickLeft=0;}
    void Weigh(double before,double after,double loud)
    {
        if(loud<1e-7)return;
        // The loudspeaker just got softer or silent. Not a moment with more sound than there was.
        quickHad+=(before-quickHad)*.4;quickLeft+=(after-quickLeft)*.4;worse=quickLeft>quickHad*1.1;
        had+=(before-had)*.12;left+=(after-left)*.12;
        // It adds sound: the loudspeaker was muted or moved.
        if(left>1e-6 && left>had*1.5){proven=clear=0;useless=Math.Min(Tries,useless+1);return;}
        if(had>2e-6 && left<had*.6){if(++clear>=Knows)proven=Math.Min(Kept,proven+60);}
        else if(proven>0 && --proven==0)clear=0;
        useless=Aside?Math.Min(Tries,useless+1):0;
    }
    static double Power(float[] x){double p=0;foreach(float v in x)p+=v*v;return p/x.Length;}
    // Something that was played can still be in the room.
    internal bool Playing=>quiet<16000;

    internal EchoGuard(PlaybackReference own,RoomSound? room=null,Func<bool>? working=null,Func<int>? output=null)
    {
        this.own=own;this.room=room;this.working=working;this.output=output;
    }
    internal Stamp Now()=>new(own.Position,RoomSound.Moment);
    /// <summary>Changes the packet in place, a little later than it came. False: what was played may still be in it.</summary>
    internal bool Process(float[] packet,Stamp at)
    {
        if(room!=null){
            held.Enqueue(((float[])packet.Clone(),at));
            if(held.Count<=hold){Array.Clear(packet);Open=Played=[];return true;}
            var (was,wasAt)=held.Dequeue();
            if(was.Length!=packet.Length)Array.Resize(ref was,packet.Length);
            was.CopyTo(packet,0);at=wasAt;
        }
        // Other loudspeakers have another way through the room. Starting fresh is quicker than changing the old one.
        if(output?.Invoke() is {} now2 && now2!=known){known=now2;filter=new();Forget();lag=0;way=double.NaN;lastFound=-1;delay.Clear();}
        var played=new float[packet.Length];
        // The loudspeaker's own sound has everything in it. Without it, only Godview's voice is known.
        bool all=room!=null && working?.Invoke()!=false && (at.Own==0 || room.Heard(at.Time,600+lag/16));
        if(all){Follow(at.Time,played);if(!Useless)Wait();delay.Hear(packet);if(Playing)Look(packet.Length);}
        else{cursor=double.NaN;delay.Clear();OwnVoice(at.Own,played);}
        bool sound=false;foreach(float v in played)if(Math.Abs(v)>.0002f){sound=true;break;}
        quiet=sound?0:Math.Min(int.MaxValue/2,quiet+packet.Length);

        foreach(float v in packet)micIn.Enqueue(v);foreach(float v in played)refIn.Enqueue(v);
        var a=new float[EchoFilter.Hop];var b=new float[EchoFilter.Hop];
        while(micIn.Count>=EchoFilter.Hop){
            for(int i=0;i<a.Length;i++){a[i]=micIn.Dequeue();b[i]=refIn.Dequeue();}
            foreach(float v in a)rawOut.Enqueue(v);
            // Nothing to take away: leave it untouched and learn nothing.
            if(Playing){double before=Power(a);filter.Process(a,b);Weigh(before,Power(a),Power(b));}
            foreach(float v in a)cleanOut.Enqueue(v);foreach(float v in b)refOut.Enqueue(v);
        }
        // A packet that is no whole number of steps waits for its last part.
        int late=packet.Length-cleanOut.Count;
        var raw=new float[packet.Length];
        for(int i=0;i<packet.Length;i++){packet[i]=i<late?0:cleanOut.Dequeue();raw[i]=i<late?0:rawOut.Dequeue();played[i]=i<late?0:refOut.Dequeue();}
        // Never with a jump.
        float goal=Aside || worse?0:1;
        for(int i=0;i<packet.Length;i++){part+=Math.Clamp(goal-part,-1/160f,1/160f);packet[i]=raw[i]+(packet[i]-raw[i])*part;}
        Open=(float[])packet.Clone();Played=played;
        return !Aside;
    }
    // Costs a few ms, so about once a second, and rarely when there was nothing to take away for long.
    void Look(int samples)
    {
        const int Early=1600,Far=4800; // 100 ms before the sound comes in, and only when it comes in later than 300 ms.
        if((sinceLook+=samples)<(Useless?64000:16000) || !delay.Ready)return;
        sinceLook=0;int found=delay.Find(room!,cursor,step),before=lastFound;lastFound=found;
        // Twice the same, so one odd moment changes nothing.
        if(found<0 || before<0 || Math.Abs(found-before)>32)return;
        double now=found-lag;bool works=proven>0 && !worse && left<had*.5;
        if(works){way=now;filter.Keep();tried=false;return;}
        if(!double.IsNaN(way) && !tried){
            // It worked, and then the delay jumped. The room is the same.
            int jump=(int)Math.Round(now-way);
            if(Math.Abs(jump)<16)return;
            // Once. If it doesn't help, the room is another one, and the filter learns it by itself.
            tried=true;if(lag+jump>=0){lag+=jump;lastFound=-1;filter.Back();}
            return;
        }
        int wanted=found>Far?found-Early:0;
        if(Math.Abs(wanted-lag)<Early/2 || now>=0 && now<=Far && lag>0)return;
        lag=wanted;way=double.NaN;filter=new();Forget();
    }
    // Is the newest sound missing although more keeps coming? Then wait longer from now on.
    void Wait()
    {
        long now=room!.Known;
        if(now>soundEnd && cursor-lag>now && cursor-now<(Longest-hold+1)*512)behind++;
        soundEnd=now;
        if(++looked<64)return;
        if(behind>=20 && hold<Longest)hold++;
        looked=behind=0;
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
            if(!settled){settled=true;usual=least;moved=windows=0;step=1;seen=0;least=double.MaxValue;cursor=end;room!.Read(end-played.Length-lag,1,played);return;}
            double apart=(least-usual)/(64d*512);
            // Measured from the first window on, so it gets more exact with time.
            moved+=(step-1)*64*512;windows++;
            if(windows>1)runs=Math.Clamp((least-usual+moved)/(windows*64d*512),-.0004,.0004);
            step=1+Math.Clamp(runs+.3*apart,-.0005,.0005);seen=0;least=double.MaxValue;
        }
        cursor=end;
        room!.Read(end-played.Length*step-lag,step,played);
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
}
