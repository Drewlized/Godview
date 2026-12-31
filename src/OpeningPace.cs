using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

/// <summary>How much of the graphics card an opening may take. Only numbers, so it can be checked on any system.</summary>
internal static class OpeningPace
{
    /// <summary>The part of each second the card may draw for the opening, on all displays together.</summary>
    internal const double Part=.25;
    /// <summary>From here on the card is busy with something else.</summary>
    internal const double Busy=.40,Full=.75;
    // The scene is soft light. Only its last step, with the size of the display, is sharp. More pixels than this can't be told apart.
    const int MainWide=1920,SideWide=1120;
    /// <summary>Beside the main display half of the threads, each twice as bright, look the same.</summary>
    internal const double SideLines=.5;
    /// <summary>Threads on the main display. More of them, each darker, look the same.</summary>
    internal const int Lines=60000;

    /// <summary>Every how many pictures of the display one is drawn: never more than 75 in a second, or 125 when the card has room for it.
    /// Never fewer than 60 because of the AI: it gets its room from smaller pictures, since a film with 30 pictures stutters on a fast display.</summary>
    internal static int Every(int hertz,bool fast)=>Math.Clamp((int)Math.Ceiling((hertz is >=24 and <=1000?hertz:60)/(fast?125d:75d)),1,4);
    internal readonly record struct Rate(int Every,bool SidesToo);
    /// <summary>The smoothest rate at which all displays together stay within the part.</summary>
    /// <param name="cost">Milliseconds of the card for one picture of the main display.</param>
    internal static Rate Choose(int hertz,double cost,double[] sides,bool gentle){
        double beat=hertz is >=24 and <=1000?hertz:60;
        if(!gentle)foreach(bool fast in new[]{true,false})foreach(bool also in new[]{true,false})
            if(cost<=Budget(beat/Every(hertz,fast),sides,also))return new(Every(hertz,fast),also);
        return new(Every(hertz,false),false);
    }
    /// <summary>How sharp the scene is drawn, as a part of the display.</summary>
    internal static double Sharp(int w,int h,bool main)=>Math.Min(1,(main?MainWide:SideWide)/(double)Math.Max(1,Math.Max(w,h)));
    /// <summary>The displays beside the main one get every second picture, one after the other.</summary>
    internal static bool Turn(int picture,int place,bool main,bool also=false)=>main || also || (picture+place)%2==0;
    /// <summary>The longest time in milliseconds for one picture of the main display, so that all of them stay within the part.</summary>
    /// <param name="sides">The drawn pixels of the other displays, as parts of those of the main one.</param>
    /// <param name="also">They get every picture too, not every second one.</param>
    internal static double Budget(double pictures,IEnumerable<double> sides,bool also=false)=>1000*Part/Math.Max(1,pictures)/(1+sides.Sum()*(also?1:.5));

    /// <summary>The moment a picture is drawn for. The film goes on by whole pictures of the display. The time at which the processor
    /// happened to come around differs by a few milliseconds each time, and that is seen as trembling.</summary>
    internal struct Beat{
        double shown;bool begun;
        /// <param name="now">Seconds.</param><param name="every">Pictures of the display since the last one.</param>
        internal double Next(double now,int every,double hertz){
            double one=1/hertz,wanted=shown+every*one,off=now-wanted;
            if(!begun || Math.Abs(off)>.25){begun=true;return shown=now;}
            // Left out: go on with the picture that is really due.
            if(Math.Abs(off)>.9*one){double whole=Math.Round(off/one)*one;wanted+=whole;off-=whole;}
            return shown=Math.Max(shown,wanted+off*.06);
        }
    }

    internal enum How{Whole,Gentle,Short}
    /// <param name="others">What games and other programs take of the card now, 0 to 1.</param>
    /// <param name="engine">What Godview's own AI takes. It comes first, and the opening makes room.</param>
    internal static How Begin(double others,double engine,bool game)=>game || others>=Busy?How.Short:engine>=.15?How.Gentle:How.Whole;

    /// <summary>Another program plays or records a video on the graphics card.</summary>
    internal static bool Video(IEnumerable<(string Name,double Percent)> counters,int own)=>counters.Any(c=>c.Percent>=1 &&
        c.Name.Contains("engtype_video",StringComparison.OrdinalIgnoreCase) && !c.Name.StartsWith($"pid_{own}_",StringComparison.OrdinalIgnoreCase));
    /// <summary>What the card does, from Windows' own counters.</summary>
    /// <param name="counters">Names such as pid_4_luid_0x0_0x1_phys_0_eng_0_engtype_3D, with percent.</param>
    /// <param name="card">Only this card, as luid_0x0_0x1. Empty: every card.</param>
    internal static (double Others,double Engine) Read(IEnumerable<(string Name,double Percent)> counters,string card,int own,Func<int,bool> engine){
        var others=new Dictionary<string,double>();var ours=new Dictionary<string,double>();
        foreach(var (name,percent) in counters){
            if(!(percent>0) || !name.StartsWith("pid_",StringComparison.OrdinalIgnoreCase))continue;
            int end=name.IndexOf('_',4);if(end<0 || !int.TryParse(name.AsSpan(4,end-4),out int id) || id==own)continue;
            if(card!="" && !name.Contains(card+"_",StringComparison.OrdinalIgnoreCase))continue;
            // Watching a film or copying doesn't compete with drawing.
            int at=name.LastIndexOf("engtype_",StringComparison.OrdinalIgnoreCase);string kind=at<0?"":name[(at+8)..];
            if(kind.Contains("video",StringComparison.OrdinalIgnoreCase) || kind.Contains("copy",StringComparison.OrdinalIgnoreCase))continue;
            var into=engine(id)?ours:others;string part=name[end..];into[part]=into.GetValueOrDefault(part)+percent/100;
        }
        static double Most(Dictionary<string,double> d)=>d.Count==0?0:Math.Min(1,d.Values.Max());
        return(Most(others),Most(ours));
    }
}
