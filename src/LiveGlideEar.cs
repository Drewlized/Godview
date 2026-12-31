using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SherpaOnnx;

namespace DrewOrbit;

/// <summary>
/// Reads a short order the moment the voice falls quiet. The live speech model waits for about a third of a second of further
/// sound before it gives its last word. Here it gets silence instead, so the word is there right away. Only used while something moves.
/// </summary>
/// <param name="careful">The slower, better reader. It is asked about short sounds that are no clear order. Without one they count as "wait".</param>
internal sealed class QuickWord(OnlineRecognizer model,Func<float[],Task<string>>? careful=null)
{
    const int Slice=160,Quiet=9,Gap=18,Longest=16000*5/2,Short=110,Alone=80; // 10 ms, 90 ms, 180 ms, two and a half seconds, about a second, 0.8 seconds.
    readonly List<float> heard=new();readonly float[] slice=new float[Slice];int filled,quiet,voiced,burst,from,run;bool again;Task<string>? asked;bool alone,askedAlone,near;long silent=100;(float[] Sound,bool Alone)? next;readonly List<float> recent=new();double floor=-1,peak;
    static readonly float[] Silence=new float[16000*6/10];
    /// <summary>What was just said: the words so far, and the last few by themselves when there was a pause before them.</summary>
    internal string[] Push(float[] sound){
        var said=new List<string>(2);
        if(near){near=false;said.Add(GlideWords.Unknown);}
        if(asked is {IsCompleted:true} done){
            asked=null;
            // When it can't be read at all, waiting is the safe side.
            string better=done.IsCompletedSuccessfully?done.Result:GlideWords.Unknown;
            // One short sound with silence before it, and even the careful reader has no real word for it: that may have been a "stop".
            if(better==GlideWords.Unknown || askedAlone && GlideWords.Doubtful(better))said.Add(GlideWords.Unknown);
            else if(GlideWords.Clear(better))said.Add(better);
            if(next is {} waits){next=null;Ask(waits.Sound,waits.Alone);}
        }
        recent.AddRange(sound);if(recent.Count>56000)recent.RemoveRange(0,recent.Count-40000);
        bool ended=false;
        foreach(float v in sound){
            slice[filled++]=v;if(filled<Slice)continue;
            filled=0;double sum=0;foreach(float x in slice)sum+=x*x;
            double loud=Math.Sqrt(sum/Slice);
            if(floor<0)floor=loud;
            floor=Math.Clamp(floor+(loud-floor)*(loud<floor?.2:.002),.0002,.02);
            // The breath at the end of a word is much softer than the word.
            if(loud>Math.Max(Math.Max(.0012,floor*1.9),peak*.07)){
                if(quiet>=Gap || voiced==0){burst=0;from=Math.Max(0,heard.Count-2400);}
                if(voiced==0)alone=silent>=Alone;else if(burst==0)alone=false;
                voiced++;burst++;run++;quiet=0;silent=0;peak=Math.Max(loud,peak*.995);
            }
            else{silent++;if(++quiet==Quiet && burst>=6)ended=true;if(quiet>=Quiet)run=0;}
            // Music leaves no quiet moment to wait for. So the last second is read again and again there, only for "stop".
            if(run>=30 && run%25==0 && loud>0 && peak<floor*8)again=true;
            heard.AddRange(slice);
            // A little sound from before the voice stays, because words begin softly.
            if(voiced==0 && heard.Count>4000)heard.RemoveRange(0,heard.Count-4000);
            if(quiet>=60){heard.Clear();voiced=burst=from=0;peak=0;}
        }
        if(again){again=false;if(!ended && Words(Math.Max(0,heard.Count-17600)) is var last && GlideWords.Halts(last))said.Add(last);}
        if(!ended){if(heard.Count>48000 && burst>0){heard.RemoveRange(0,heard.Count-24000);from=0;}return said.ToArray();}
        // A long sentence is no order. The ordinary way reads it. A "stop" at its end counts all the same.
        if(heard.Count<=Longest && !Sure(Words(0)) && burst<=Short && (burst>=8 || peak>floor*8))Unclear(0);
        if(from>4000 && burst<=Short && !Sure(Words(from)))Unclear(from);
        return said.ToArray();
        bool Sure(string words){
            if(GlideWords.Clear(words)){said.Add(words);return true;}
            return !GlideWords.Short(words);
        }
        void Unclear(int start){
            // So quiet that no reader's words can be trusted.
            if(alone && burst>=8 && peak<.02 && peak>floor*3){said.Add(GlideWords.Unknown);return;}
            if(careful!=null)Ask(heard.GetRange(start,heard.Count-start).ToArray(),alone && burst>=8 && peak>floor*4);
            // A short sound without words may still have been one. Not while music plays, which is full of such sounds.
            else if(peak>floor*8)said.Add(GlideWords.Unknown);
        }
    }
    /// <summary>The ordinary way finished a sentence. If it was short and no clear order, the careful reader looks at it too.</summary>
    internal void Ended(string words){
        // One word that is close to "stop" or "wait", such as "still" or "white", is close enough.
        if(GlideWords.Near(words)){near=true;return;}
        if(careful!=null && GlideWords.Short(words) && !GlideWords.Clear(words))Ask(recent.ToArray(),false);
    }
    void Ask(float[] sound,bool only){
        if(asked!=null){next=(sound,only);return;}
        askedAlone=only;
        var whole=new float[sound.Length+8000];Array.Copy(sound,0,whole,4000,sound.Length);Louder(whole);
        try{asked=careful!(whole);}catch(Exception e){asked=Task.FromException<string>(e);}
    }
    static void Louder(float[] part){
        // A quiet voice is made as loud as an ordinary one. The model writes nothing for it otherwise.
        double sum=0;foreach(float x in part)sum+=x*x;
        float gain=(float)Math.Clamp(.08/Math.Sqrt(sum/part.Length+1e-12),1,40);
        for(int i=0;i<part.Length;i++)part[i]=Math.Clamp(part[i]*gain,-1,1);
    }
    string Words(int start){
        var part=heard.GetRange(start,heard.Count-start).ToArray();
        Louder(part);
        using var once=model.CreateStream();
        // The model misses the first sound of a word when nothing comes before it.
        once.AcceptWaveform(16000,Silence);once.AcceptWaveform(16000,part);once.AcceptWaveform(16000,Silence);
        while(model.IsReady(once))model.Decode(once);
        return model.GetResult(once).Text.Trim();
    }
}
