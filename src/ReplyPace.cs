using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace DrewOrbit;

// Waits for the moment at which Windows puts its next picture together, so a
// movement gets one new frame for each picture of the display and never two.
internal sealed class ReplyPace{
    // Windows 11 has a clock that follows the fastest display in use.
    [DllImport("dcomp.dll")] static extern uint DCompositionWaitForCompositorClock(uint count,nint handles,uint timeout);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    static bool newer=true;
    // A frame must never take more than this part of the time between two pictures.
    internal const double Share=.45;
    // Slower than any display, and faster than any display is worth drawing for.
    internal const double Longest=40,Shortest=3.6;
    double last=double.MinValue,interval=16.7,work;
    /// <summary>Milliseconds between two frames at least. For what costs more than words.</summary>
    internal double Least;
    int atOnce;
    static double Now=>Stopwatch.GetTimestamp()*1000d/Stopwatch.Frequency;

    // Pictures of the display for each new frame. More than one only when drawing is slow.
    internal static int Skip(double work,double interval,double least=0)=>Math.Clamp((int)Math.Ceiling(Math.Max(work/(Share*Math.Max(1,interval)),least/Math.Max(1,interval)-.1)),1,4);
    internal void Rest(){last=double.MinValue;}
    internal void Wait(){
        // The first frame after a pause comes at once.
        if(last==double.MinValue){last=Now;return;}
        double start=last;int count=Skip(work,interval,Least);
        for(int i=0;i<count;i++){
            double before=Now;
            // Some remote and virtual displays have no beat. Those get sixty frames a second.
            if(atOnce>=4 && atOnce++<60){Thread.Sleep((int)Math.Clamp(start+16-Now,1,16));break;}
            if(atOnce>=60)atOnce=0;
            Beat();double took=Now-before;atOnce=took<.3?atOnce+1:0;
            if(i>0)interval+=(Math.Clamp(took,Shortest,Longest)-interval)*.1;
        }
        double left=start+Shortest-Now;if(left>0)Thread.Sleep((int)Math.Ceiling(left));
        last=Now;
        if(count==1)interval+=(Math.Clamp(last-start,Shortest,Longest)-interval)*.1;
    }
    internal void Worked(double since)=>work+=(Now-since-work)*.2;
    internal static double Moment=>Now;
    static void Beat(){
        if(newer)
            try{if(DCompositionWaitForCompositorClock(0,0,(uint)Longest)!=uint.MaxValue)return;newer=false;}
            catch(Exception e) when(e is EntryPointNotFoundException or DllNotFoundException){newer=false;}
        if(DwmFlush()!=0)Thread.Sleep(15);
    }
}
