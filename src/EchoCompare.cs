using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SherpaOnnx;

namespace DrewOrbit;

// The counting part of --echo-check. Without a window, so that it can be tried with made-up sound.
internal static partial class EchoCheck
{
    internal readonly record struct Part(double From,double To,string Show,string Expect);
    internal static readonly Part[] Parts=[
        new(0,20,"Please stay silent and let the video play.",""),
        new(21,25,"Say:  Stop","stop"),new(26,30,"Say:  Stop","stop"),new(31,35,"Say it softly:  Stop","stop"),new(36,40,"Say it softly:  Stop","stop"),
        new(41,46,"Say:  Open the calculator","calculator"),new(47,52,"Say it softly:  Open the calculator","calculator")];

    // Both ways side by side: the microphone as it is, and without the PC's sound.
    internal sealed class Compare:IDisposable
    {
        internal sealed class Way(OnlineRecognizer decoder):IDisposable
        {
            readonly OnlineStream stream=decoder.CreateStream();
            internal bool Stop,Request;internal double Power;
            internal void Push(float[] x)
            {
                foreach(float v in x)Power+=v*v;
                stream.AcceptWaveform(16000,x);while(decoder.IsReady(stream))decoder.Decode(stream);
                string words=decoder.GetResult(stream).Text.Trim();
                Stop|=StopRequest.Is(words);Request|=words.Contains("calculator",StringComparison.OrdinalIgnoreCase);
                if(decoder.IsEndpoint(stream))decoder.Reset(stream);
            }
            internal void Next(){decoder.Reset(stream);Stop=Request=false;Power=0;}
            public void Dispose()=>stream.Dispose();
        }
        readonly EchoGuard guard;readonly StopEar ear;readonly Way before,after;
        readonly Queue<float[]> late=new();
        internal readonly List<(string Expect,bool Before,bool After)> Said=new();
        internal double Removed,Proof=double.NaN,Ms,Slowest;internal int False;
        internal int Wait=>guard.Later*32;internal bool Aside=>guard.Aside;internal bool Rests=>guard.Useless;
        int part=-1,packets;double had,left;bool rang;
        internal Compare(OnlineRecognizer decoder,EchoGuard guard){this.guard=guard;ear=new(decoder);before=new(decoder);after=new(decoder);}
        // at: seconds since the start. Parts beyond the list only look at the sound.
        internal void Push(float[] raw,EchoGuard.Stamp stamp,double at)
        {
            var clean=(float[])raw.Clone();long clock=Stopwatch.GetTimestamp();
            guard.Process(clean,stamp);
            bool heard=ear.Push(guard.Open,guard.Played,guard.Playing && !guard.Useless)!=null;
            double ms=Stopwatch.GetElapsedTime(clock).TotalMilliseconds;Ms+=ms;Slowest=Math.Max(Slowest,ms);packets++;
            late.Enqueue(raw);var same=late.Count>guard.Later?late.Dequeue():new float[raw.Length];
            if(double.IsNaN(Proof) && !guard.Aside)Proof=at;
            int now=Array.FindIndex(Parts,p=>at>=p.From && at<p.To+1);
            if(now!=part){Close();part=now;before.Next();after.Next();rang=false;}
            before.Push(same);after.Push(clean);rang|=heard;
            if(part==0 && at>8){foreach(float v in same)had+=v*v;foreach(float v in clean)left+=v*v;Removed=10*Math.Log10((had+1e-9)/(left+1e-9));}
        }
        void Close()
        {
            if(part<0)return;
            string want=Parts[part].Expect;
            if(want=="stop")Said.Add((want,before.Stop,after.Stop || rang));
            else if(want!="")Said.Add((want,before.Request,after.Request));
            else if(rang || after.Stop)False++;
        }
        internal void End(){Close();part=-1;}
        internal double Average=>Ms/Math.Max(1,packets);
        internal string Report(bool? phones)
        {
            int Count(string what,bool now)=>Said.Count(s=>s.Expect==what && (now?s.After:s.Before));
            return $"PC sound removed: {Removed:0.0} dB\nUseful after: {(double.IsNaN(Proof)?"never":Proof.ToString("0.0")+" s")}\n"+
                $"\"Stop\" heard: {Count("stop",false)} of 4 before, {Count("stop",true)} of 4 with it\nRequests heard: {Count("calculator",false)} of 2 before, {Count("calculator",true)} of 2 with it\n"+
                $"False stops: {False}\nWait for Windows' sound: {Wait} ms\nWork for each 32 ms: {Average:0.0} ms, at most {Slowest:0} ms\n"+
                $"Headphones: {(phones switch{null=>"not tried",true=>"left alone, as it should",false=>"changed the sound"})}\nResult: {(Good(phones)?"can be on by default":"keep it off by default")}";
        }
        internal bool Good(bool? phones)
        {
            int s0=Said.Count(s=>s.Expect=="stop" && s.Before),s1=Said.Count(s=>s.Expect=="stop" && s.After),r0=Said.Count(s=>s.Expect!="stop" && s.Before),r1=Said.Count(s=>s.Expect!="stop" && s.After);
            return Removed>=6 && Proof<8 && s1>=3 && s1>=s0 && r1>=r0 && r1>=1 && False==0 && Average<16 && phones!=false;
        }
        public void Dispose(){ear.Dispose();before.Dispose();after.Dispose();}
    }
}
