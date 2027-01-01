using System;
using System.Collections.Generic;

namespace DrewOrbit;

// Called under the meter lock, once per complete scan. Only conversational
// playback classification uses this copy. Approval checks keep the raw peaks.
internal sealed class PlaybackRelay
{
    const int History=11, MaxDelay=6;
    readonly List<Dictionary<uint,float>> frames=new();
    long last;
    uint owner;

    internal void Reset()=>frames.Clear();

    internal void Filter(Dictionary<uint,float> observed,uint self,long now)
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
        foreach(var (pid,peak) in raw){
            if(pid==0 || pid==self || peak<.01f)continue;
            for(int lag=1;lag<=MaxDelay;lag++){
                if(!Matches(pid,peak,lag))continue;
                observed.Remove(pid);
                break;
            }
        }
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
