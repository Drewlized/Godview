using System;
using System.Collections.Generic;

namespace DrewOrbit;

// Called under the meter lock, once per complete scan. Only conversational
// playback classification uses this copy. Approval checks keep the raw peaks.
internal sealed class PlaybackRelay
{
    const int History=11, MaxDelay=6;
    readonly List<Dictionary<uint,float>> frames=new();
    readonly List<HashSet<uint>> independent=new();
    long last;
    uint owner;
    readonly HashSet<uint> monitors=new();
    long lastSpeech=long.MinValue/2;
    long onset=long.MinValue/2;
    int speechOutput=-1;

    internal void Reset(){
        frames.Clear();monitors.Clear();independent.Clear();
        onset=lastSpeech=long.MinValue/2;speechOutput=-1;
    }

    internal void Filter(Dictionary<uint,float> observed,uint self,long now,Dictionary<uint,int>? outputs=null)
    {
        if(frames.Count!=0 && (owner!=self || now-last is <100 or >350))Reset();
        if(self==0){Reset();return;}
        foreach(float peak in observed.Values)
            if(!float.IsFinite(peak) || peak is <0 or >1){Reset();return;}
        owner=self;
        last=now;
        // Never train on filtered data or keep the caller's mutable dictionary.
        var raw=new Dictionary<uint,float>(observed);
        frames.Add(raw);
        if(frames.Count>History+MaxDelay+1)frames.RemoveAt(0);
        // A monitor can compress the signal and shift each peak across a
        // meter boundary. Check onset and output identity as well as gain.
        // Never hide audio that was already playing before our reply.
        if(now-lastSpeech>500)monitors.Clear();
        bool speaking=raw.GetValueOrDefault(self)>=.01f;
        if(speaking){
            if(now-lastSpeech>500)onset=now;
            lastSpeech=now;
            speechOutput=outputs?.GetValueOrDefault(self,-1)??-1;
        }
        foreach(var (pid,peak) in raw){
            if(pid==0 || pid==self || peak<.01f)continue;
            int output=outputs?.GetValueOrDefault(pid,-1)??-1;
            if(output>=0 && speechOutput>=0 && now-lastSpeech<=500){
                // Virtual cables can report the same endpoint for both sessions.
                // In that case require a matching level at the start of the echo.
                float nearby=0;
                for(int k=frames.Count-1;k>=Math.Max(0,frames.Count-3);k--)
                    nearby=Math.Max(nearby,frames[k].GetValueOrDefault(self));
                bool aligned=output!=speechOutput || peak>=nearby*.08f && peak<=nearby*2.5f;
                if(aligned && now-onset<=450 && frames.Count>=4 && !AlreadyPlaying(pid,now-onset))
                    monitors.Add(pid);
                if(monitors.Contains(pid)){observed.Remove(pid);continue;}
            }
            for(int lag=1;lag<=MaxDelay;lag++){
                if(!Matches(pid,peak,lag))continue;
                observed.Remove(pid);
                break;
            }
        }
        // A pause between our sentences must not turn the preceding
        // sentence's monitor return into an independent audio source.
        var active=new HashSet<uint>();
        foreach(var (pid,level) in observed)if(pid!=self && level>=.01f)active.Add(pid);
        independent.Add(active);
        if(independent.Count>History)independent.RemoveAt(0);
    }

    bool AlreadyPlaying(uint pid,long age){
        int before=independent.Count-1-(int)Math.Round(age/200d);
        // An isolated pre-roll peak isn't evidence of a continuing source.
        int count=0;
        for(int i=before;i>=Math.Max(0,before-6);i--)
            if(independent[i].Contains(pid) && ++count>=2)return true;
        return false;
    }

    bool Matches(uint pid,float current,int lag)
    {
        int end=frames.Count-1;
        int n=Math.Min(History,end-lag);
        if(n<7)return false;
        double expected=frames[end-lag].GetValueOrDefault(owner);
        if(expected<.01)return false;
        // Fit a constant gain to *previous* readings. Silence, a steady tone
        // or a single coincident peak cannot establish a relay.
        double x=0,y=0,xx=0,yy=0,xy=0;
        int audible=0;
        for(int i=end-n;i<end;i++){
            double a=frames[i-lag].GetValueOrDefault(owner),b=frames[i].GetValueOrDefault(pid);
            if(a>=.01 && b>=.01)audible++;
            x+=a;y+=b;xx+=a*a;yy+=b*b;xy+=a*b;
        }
        double vx=n*xx-x*x,vy=n*yy-y*y,cov=n*xy-x*y;
        if(audible<5 || vx<.06*x*x || vy<.06*y*y || cov<=0 ||
            cov*cov<.97*.97*vx*vy || xy*xy<.985*xx*yy)return false;
        // Leave the very first independent sound visible, even if that same
        // process was previously replaying only GODVIEW.
        double gain=xy/xx;
        bool Fits(double a,double b)=>Math.Abs(b-gain*a)<=Math.Max(.003,.18*gain*a);
        if(!Fits(expected,current))return false;
        for(int i=end-n;i<end;i++)
            if(!Fits(frames[i-lag].GetValueOrDefault(owner),frames[i].GetValueOrDefault(pid)))return false;
        return true;
    }
}
