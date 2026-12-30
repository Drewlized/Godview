using System;
using System.Collections.Generic;
using SherpaOnnx;

namespace DrewOrbit;

/// <summary>
/// Reads a short order the moment the voice falls quiet. The live speech model waits for about a third of a second of further
/// sound before it gives its last word. Here it gets silence instead, so the word is there right away. Only used while something moves.
/// </summary>
internal sealed class QuickWord(OnlineRecognizer model)
{
    const int Slice=160,Quiet=9,Longest=16000*5/2; // 10 ms, 90 ms, two and a half seconds.
    readonly List<float> heard=new();readonly float[] slice=new float[Slice];int filled,quiet,voiced;double floor=.001,peak;
    static readonly float[] Silence=new float[16000*6/10];
    /// <summary>The words of the short sentence that just ended, or null.</summary>
    internal string? Push(float[] sound){
        bool ended=false;
        foreach(float v in sound){
            slice[filled++]=v;if(filled<Slice)continue;
            filled=0;double sum=0;foreach(float x in slice)sum+=x*x;
            double loud=Math.Sqrt(sum/Slice);
            floor=Math.Clamp(floor+(loud-floor)*(loud<floor?.2:.002),.0002,.02);
            heard.AddRange(slice);
            // The breath at the end of a word is much softer than the word.
            if(loud>Math.Max(Math.Max(.004,floor*3.5),peak*.07)){voiced++;quiet=0;peak=Math.Max(loud,peak*.995);}
            else if(++quiet==Quiet && voiced>=12)ended=true;
            // A little sound from before the voice stays, because words begin softly.
            if(voiced==0 && heard.Count>4000)heard.RemoveRange(0,heard.Count-4000);
            if(quiet>=60){heard.Clear();voiced=0;peak=0;}
        }
        // A long sentence is no order. The ordinary way reads it.
        if(!ended || heard.Count>Longest)return null;
        using var once=model.CreateStream();
        // The model misses the first sound of a word when nothing comes before it.
        once.AcceptWaveform(16000,Silence);once.AcceptWaveform(16000,heard.ToArray());once.AcceptWaveform(16000,Silence);
        while(model.IsReady(once))model.Decode(once);
        string text=model.GetResult(once).Text.Trim();
        return text==""?null:text;
    }
}
