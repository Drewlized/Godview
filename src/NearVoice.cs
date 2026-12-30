using System;
using System.Linq;
namespace DrewOrbit;

// Follows the person at the microphone while another voice, a video or a call goes on more softly
// behind them. It compares loudness only: it doesn't know or keep anyone's voice. In a quiet room it
// changes nothing, so soft speech there is heard as before.
internal sealed class NearVoice
{
    internal const int Block=512; // 32 ms at 16 kHz.
    // Softer than half the person's voice may be somebody else. Softer than Still is no talk at all.
    const double Soft=.5,Still=.02,Least=.15,Most=.45;
    readonly float[] recent=new float[160],sorted=new float[160];int count; // The last five seconds.
    // The soft start and end of the person's own words lie within a quarter second of a loud part of them.
    const int Own=8;readonly bool[] own=new bool[160];
    readonly float[] top=new float[6];int blocks;
    double before;int hold;bool behind;
    /// <summary>The person's usual loudness, or 0 while it isn't known.</summary>
    internal Func<float>? Usual;
    /// <summary>Somebody else talks behind the person right now.</summary>
    internal bool Behind=>behind;
    /// <summary>How loud the person is, as far as this sentence, the last minute and earlier requests show.</summary>
    internal double Voice=>Math.Max(blocks>=top.Length?top[^1]:0,Math.Max(before,(Usual?.Invoke()??0)*.8));
    // Just above the loudest moments of the softer voice, and never close to the person's own.
    double other;
    double Limit=>Math.Clamp(other*1.5,Voice*Least,Voice*Most);

    /// <summary>Takes one block and says whether it can belong to the person.</summary>
    internal bool Hear(float[] block,double rms){
        recent[count++%recent.Length]=(float)rms;blocks++;
        for(int i=0;i<top.Length;i++)if(rms>top[i]){Array.Copy(top,i,top,i+1,top.Length-1-i);top[i]=(float)rms;break;}
        before*=1-.011*block.Length/16000; // Halves in a minute.
        // Between a person's words a room is still. Behind another voice it isn't.
        double voice=Voice;int soft=0,talk=0,n=Math.Min(count,recent.Length),oldest=count>recent.Length?count%recent.Length:0;
        // Only sound away from the person's own words can show another voice. Alone in a quiet room, the soft
        // parts of a long sentence would otherwise look like somebody talking behind them.
        double loud=Math.Max(voice*Soft,.0015);int since=Own+1;
        for(int j=0;j<n;j++){since=recent[(oldest+j)%recent.Length]>=loud?0:since+1;own[j]=since<=Own;}
        since=Own+1;
        for(int j=n-1;j>=0;j--){since=recent[(oldest+j)%recent.Length]>=loud?0:since+1;if(since<=Own)own[j]=true;}
        for(int j=0;j<n;j++){float r=recent[(oldest+j)%recent.Length];if(r<voice*Soft && !own[j]){sorted[soft++]=r;if(r>Math.Max(.0009,voice*Still))talk++;}}
        // While the person talks on without a pause there is nothing new to go by, and what was true stays true.
        if(soft>=16)behind=talk>=soft*(behind?.45:.6);
        if(behind && soft>=16){
            // Talk rises and falls. A fan or a hum stays the same, and soft speech over it still counts.
            Array.Sort(sorted,0,soft);other=sorted[soft*9/10];
            behind=sorted[soft*6/10]>sorted[soft*15/100]*1.4;
        }
        return !behind || rms>=Limit;
    }
    /// <summary>The same block for the live reader, with the softer voice turned down.</summary>
    internal float[] Quieted(float[] block,bool mine){
        hold=mine?8:Math.Max(0,hold-1);
        if(!behind || hold>0)return block;
        return Array.ConvertAll(block,v=>v*.03f);
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<float[],object> cut=new();
    /// <summary>This sound stood out clearly from another voice behind it.</summary>
    internal static bool StoodOut(float[] sound)=>cut.TryGetValue(sound,out _);
    /// <summary>The sentence without what only the softer voice said. Empty when the person said nothing.</summary>
    internal float[] Mine(float[] sound){
        if(!behind)return sound;
        int n=sound.Length/Block;if(n<4)return sound;
        var level=new double[n];
        for(int i=0;i<n;i++){double s=0;for(int j=i*Block;j<(i+1)*Block;j++)s+=sound[j]*sound[j];level[i]=Math.Sqrt(s/Block);}
        double limit=Limit;
        // A sentence of the person's own has at least 0.13 s near their usual loudness.
        if(level.Count(l=>l>=Math.Max(limit,Voice*.5))<4)return [];
        // Soft beginnings and endings of a word sit within 0.16 s of its loud part. The farther ones are turned down a little.
        const int Near=5,Whole=2;
        var open=new bool[n];var gains=new float[n];Array.Fill(gains,.03f);
        for(int i=0;i<n;i++)if(level[i]>=limit)for(int k=Math.Max(0,i-Near);k<=Math.Min(n-1,i+Near);k++){open[k]=true;gains[k]=Math.Max(gains[k],Math.Abs(k-i)<=Whole?1:.4f);}
        int first=Array.IndexOf(open,true),last=Array.LastIndexOf(open,true);
        int from=Math.Max(0,first-5)*Block,to=Math.Min(sound.Length,(last+8)*Block);
        var kept=new float[to-from];double gain=0;
        for(int i=from;i<to;i++){double want=i/Block<n?gains[i/Block]:.03;gain+=(want-gain)*.01;kept[i-from]=(float)(sound[i]*gain);}
        cut.Add(kept,this);
        return kept;
    }
    /// <summary>The sentence is over.</summary>
    internal void End(bool said){
        if(said && blocks>=top.Length)before=Math.Max(before,top[^1]);
        Array.Clear(top);blocks=0;
    }
}
