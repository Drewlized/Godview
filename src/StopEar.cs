using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SherpaOnnx;

namespace DrewOrbit;

// Hears "stop" while this PC plays sound. It gets the microphone after only the played
// sound itself was subtracted, so a person who speaks at the same time is still whole. It
// knows no other words. It does nothing while nothing plays.
internal sealed class StopEar(OnlineRecognizer decoder):IDisposable
{
    // Only at the end of what was heard: "stop the music" is a request, not a stop.
    const string Lead="(?:(?:please|okay|o k|ok|hey|no|god ?view) )*",
        Words="(?:stop(?: (?:it|that|this|please|talking|speaking|reading|listening|everything))?(?: (?:now|please|stop))*|be quiet)";
    static readonly Regex End=new("(?:^| )(?<stop>"+Lead+Words+")$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex Whole=new("^(?:"+Lead+")?(?:"+Words+"|stob|stopper)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // "Please don't stop", "when does it stop", "how do I stop this".
    static readonly Regex Other=new(@"\bto$|\b(?:don ?['’]?t|do not|not|never|can ?['’]?t|cannot|won ?['’]?t|didn ?['’]?t|doesn ?['’]?t|shouldn ?['’]?t|without|how|when|where|why|if|until|who|make|makes|let|bus|train|next|last|full|non)(?: \w+){0,4}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool Says(string words)=>End.Match(words) is {Success:true} m && !Other.IsMatch(words[..m.Groups["stop"].Index].TrimEnd());
    // What was played sounds like it. Then nobody needs to have said it.
    static readonly Regex Alike=new(@"\b(?:s?top\w*|stock\w*|shops?|stuff|step\w*|stab\w*|start\w*|be quiet|quiet)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    const int Still=6400,Kept=40000,Voice=16000*3/2;
    OnlineStream? stream;
    readonly List<float> open=new(),played=new();
    readonly Queue<(double Open,double Played)> recent=new();
    double leak=.02;string last="";int since,pause,stretch,spoken,calm;
    /// <summary>Is there anything that a stop could end? Without it this listener rests. Asked on the reading thread.</summary>
    internal static Func<bool>? Wanted;
    /// <summary>Somebody said stop. It can be a loud TV, so it ends the task or the spoken answer and nothing else.</summary>
    internal static Action? Said;
    /// <summary>One packet. Returns the words and their sound when a person said stop, otherwise null.</summary>
    internal (string Words,float[] Sound)? Push(float[] left,float[] sound,bool playing)
    {
        if(!playing || left.Length==0){if(stream!=null)Forget();recent.Clear();return null;}
        if(Wanted?.Invoke()==false){
            // Only how much of the sound is usually left. Without it, the first stop of the next task would take a second longer.
            if(stream!=null)Forget();
            Learn(Power(left),Power(sound));return null;
        }
        stream??=decoder.CreateStream();
        Keep(open,left);Keep(played,sound);
        double now=Power(left),loud=Power(sound);
        Remember(now,loud);
        pause=Math.Max(0,pause-left.Length);
        stream.AcceptWaveform(16000,left);
        while(decoder.IsReady(stream))decoder.Decode(stream);
        string words=decoder.GetResult(stream).Text.Trim();
        since=words==last?since+left.Length:0;last=words;
        bool said=words!="" && Says(words);
        // What is usually left of the played sound. It rises slowly, and not while something is said.
        if(!said)Learn(now);
        if(said && since>=Still && since<Still+left.Length && pause==0 && Someone() && !WasPlayed()){
            var got=(End.Match(words).Groups["stop"].Value.ToLowerInvariant(),open.TakeLast(Voice).ToArray());
            pause=16000*2;Reset();return got;
        }
        if(pause==0 && Ended(now) is {} length){
            // Someone spoke over it. Heard by itself, without what was left before and after.
            var burst=open.TakeLast(length).ToArray();
            string alone=Hear(burst);
            if(Whole.IsMatch(alone) && !WasPlayed()){pause=16000*2;Reset();return (alone.ToLowerInvariant(),open.TakeLast(Math.Max(length,Voice)).ToArray());}
        }
        if(decoder.IsEndpoint(stream) || since>16000 && words!="")Reset();
        return null;
    }
    void Remember(double now,double loud){recent.Enqueue((now,loud));while(recent.Count>40)recent.Dequeue();}
    void Learn(double now){double usual=now/(Played()+1e-7);leak+=(usual-leak)*(usual<leak?.02:.002);}
    void Learn(double now,double loud){Remember(now,loud);Learn(now);}
    // A stretch that is far louder than what usually remains, up to two seconds long. Returns
    // how much of the newest sound holds it, once it is over.
    int? Ended(double now)
    {
        bool clear=now>4e-6 && now>2.5*leak*(Played()+1e-7);
        if(clear){spoken++;calm=0;stretch++;return null;}
        if(stretch==0)return null;
        stretch++;if(++calm<9)return null; // About 0.3 seconds.
        int all=stretch,loud=spoken;stretch=spoken=calm=0;
        return loud>=3 && all<=75?(all+8)*512:null;
    }
    string Hear(float[] sound)
    {
        using var check=decoder.CreateStream();
        check.AcceptWaveform(16000,new float[3200]);check.AcceptWaveform(16000,sound);check.AcceptWaveform(16000,new float[9600]);
        while(decoder.IsReady(check))decoder.Decode(check);
        return decoder.GetResult(check).Text.Trim();
    }
    double Played(){double sum=0;foreach(var p in recent)sum+=p.Played;return sum/Math.Max(1,recent.Count);}
    // The loudest part of the last second is clearly more than what is usually left.
    bool Someone()
    {
        var last=recent.ToArray();double most=0;
        for(int i=0;i+4<=last.Length;i++)most=Math.Max(most,(last[i].Open+last[i+1].Open+last[i+2].Open+last[i+3].Open)/4);
        return most>4e-6 && most>3*leak*(Played()+1e-7);
    }
    bool WasPlayed()=>Alike.IsMatch(Hear(played.ToArray()));
    static double Power(float[] x){double p=0;foreach(float v in x)p+=v*v;return p/Math.Max(1,x.Length);}
    static void Keep(List<float> all,float[] more){all.AddRange(more);if(all.Count>Kept+8000)all.RemoveRange(0,all.Count-Kept);}
    // One "stop" can reach both listeners. The second one would be another stop, and that
    // could end a timer that the person still wants.
    internal sealed class Once
    {
        const long Same=2000;
        long ear=long.MinValue/2,main=long.MinValue/2;
        /// <summary>May the words of the usual listener go on?</summary>
        internal bool Main(string words,bool final,long now)
        {
            if(!StopRequest.Is(words))return true;
            // The same stop again. Its end goes on: Popup knows whether it is that one, or a new one for something that began since.
            if(now-ear<Same)return final || Wanted?.Invoke()==true;
            if(final)main=now;
            return true;
        }
        internal bool Ear(long now){if(now-main<Same || now-ear<Same)return false;ear=now;return true;}
    }
    void Reset(){decoder.Reset(stream!);last="";since=0;}
    void Forget(){stream!.Dispose();stream=null;open.Clear();played.Clear();recent.Clear();last="";since=stretch=spoken=calm=0;}
    public void Dispose(){stream?.Dispose();stream=null;}
}
