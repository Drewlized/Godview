using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace DrewOrbit;

// Brings a quiet microphone up to the level that the speech readers expect. Turning the Windows
// slider down makes the voice and the room equally quiet, so the quietest moments show how much
// is missing. Once a request was understood, the level of that voice decides instead. A TV or a
// call across the room therefore stays as far below the person's voice as it really is.
internal sealed class AutoLevel
{
    // Loudness is the RMS of one 32 ms packet, on a scale where 1 is full.
    internal const float Room=.0006f,Voice=.045f,Most=40;
    const int Window=16; // About half a second.
    readonly Queue<float> quietest=new(),usual=new();
    float low=float.MaxValue,loudest,gain=1;
    int count,turn;
    readonly float[] lately=new float[9];
    internal float Gain=>gain;
    internal static bool On=true; // Off only for measuring.
    // A quiet voice or a quiet room is heard well enough as it is, and lifting it would let more of a soft TV in.
    // So only a level that is clearly too low is lifted, and then until it's clearly normal again.
    const float Begin=4,End=3;
    /// <summary>The level of the person's own voice before any change, or 0 while it isn't known.</summary>
    internal float Usual{get;private set;}
    /// <summary>Known from earlier, or from three requests that both readers understood.</summary>
    internal bool Sure=>Usual>0 && (known || moved || usual.Count>=3);
    readonly bool known;bool moved;
    internal readonly string Device;
    internal AutoLevel(float known=0,string device=""){Device=device;if(known is >.00002f and <1){Usual=known;this.known=true;}}

    /// <param name="own">GODVIEW is playing sound, so this packet says nothing about the room.</param>
    internal void Apply(float[] block,bool own=false){
        if(!On || block.Length==0)return;
        blocks++;
        double sum=0;float peak=0;
        foreach(float v in block){sum+=v*v;peak=Math.Max(peak,Math.Abs(v));}
        float rms=(float)Math.Sqrt(sum/block.Length);
        // Exact silence is a muted or starting microphone and says nothing about the room.
        if(!own){
        if(rms>.000005f)low=Math.Min(low,rms);
        // The middle of 0.3 s: a door or a key is over sooner, and one slam must not keep a soft microphone soft.
        lately[turn++%lately.Length]=rms;
        loudest=Math.Max(loudest*.9999f,lately.Order().ElementAt(lately.Length/2)); // Halves in about four minutes.
        if(++count>=(quietest.Count<2?4:Window)){
            count=0;
            if(low<float.MaxValue){quietest.Enqueue(low);if(quietest.Count>20)quietest.Dequeue();}
            low=float.MaxValue;
        }
        }
        float before=gain,want=Wanted();
        // Rise in the pauses, so a word never swells. Fall at once when the sound would be too loud.
        if(want<gain)gain+=(want-gain)*.25f;
        else if(!own && quietest.Count>0 && rms<=quietest.Max()*2.5f)gain+=(want-gain)*(quietest.Count<4?.5f:.12f);
        gain=Math.Clamp(gain,1,Most);if(want==1 && gain<1.01f)gain=1;
        if(peak*gain>.9f)gain=Math.Max(1,.9f/peak);
        if(before==1 && gain==1)return;
        for(int i=0;i<block.Length;i++)block[i]*=before+(gain-before)*(i+1)/block.Length;
        for(int i=0;i<block.Length;i++)block[i]=Math.Clamp(block[i],-1f,1f);
    }
    /// <summary>Windows itself has this microphone turned down. Only then can the room show how much is missing: a very quiet
    /// room with a soft TV sounds the same as a low microphone.</summary>
    internal volatile bool SetLow=true;
    bool lifting;
    long blocks,leftFrom;float usualRoom; // How quiet the room was when the person last spoke at their usual level.
    float Quiet=>quietest.Order().ElementAt(quietest.Count/2);
    // A slider that goes down takes the room with it. Only a TV that is left alone leaves the room as it was. A room
    // that is cut to nothing by the microphone itself says neither.
    bool Lowered=>SetLow && quietest.Count>=4 && (usualRoom<.00003f || Quiet<usualRoom*.5f);
    float Wanted(){float want=Needed();lifting=want>=(lifting?End:Begin);return lifting?want:1;}
    float Needed(){
        float known=Usual>0?Math.Clamp(Voice/Usual,1,Most):1;
        // The slider may have been turned down since. Then even the known voice doesn't come near its level any more.
        // A microphone that is known to be soft is lifted enough as it is.
        if(!SetLow || quietest.Count==0 || Usual>0 && (known>=Begin || !Lowered || loudest>Usual*.5f))return known;
        float room=Quiet;
        return Math.Clamp(Math.Min(Room/room,Voice/Math.Max(loudest,1e-6f)),1,Most);
    }
    /// <summary>How loud the voice in this sound is, before any change of level.</summary>
    internal float Loudness(float[] heard)=>Speech(heard)/gain;
    static float Speech(float[] heard){
        if(heard.Length<512)return 0;
        var levels=new List<float>();
        for(int i=0;i+512<=heard.Length;i+=512){double s=0;for(int j=i;j<i+512;j++)s+=heard[j]*heard[j];levels.Add((float)Math.Sqrt(s/512));}
        // The sixth loudest of these 32 ms is the voice, also when one short word sits in a long quiet stretch.
        return levels.OrderDescending().ElementAt(Math.Min(5,levels.Count-1));
    }
    readonly List<float> softer=new(),doubtful=new();
    int confirmed; // Requests in a row at this loudness, with no other app playing.
    /// <summary>Call with the sound of a request that was understood. Other sounds must never set the level.</summary>
    /// <param name="certain">False when another app was playing, so the request may come from a video.</param>
    internal void Understood(float[] heard,bool certain=true){
        if(heard.Length<4800)return;
        float level=Speech(heard)/gain;
        if(level<=.00002f)return;
        if(certain && level>=Usual*.5f && quietest.Count>0)usualRoom=quietest.Min(); // While somebody talks, only the shortest pause shows the room.
        if(Usual>0 && level>=Usual*2.5f){
            // Much louder than anything before: this is the person at the microphone, and the earlier voice was not.
            bool sure=Sure;
            usual.Clear();softer.Clear();doubtful.Clear();confirmed=certain?1:0;moved=sure;
            usual.Enqueue(level);Usual=level;return;
        }
        if(!certain){
            // Six at one loudness are a person who plays music. They never change a level that is known.
            if(Sure)return;
            doubtful.Add(level);if(doubtful.Count>6)doubtful.RemoveAt(0);
            if(doubtful.Count<6 || doubtful.Max()>doubtful.Min()*2)return;
            foreach(float x in doubtful)usual.Enqueue(x);
            doubtful.Clear();
        }
        else if(Usual>0 && level<Usual*.5f){
            // One softer line may be somebody else. Five in a row mean that the person or the microphone moved.
            if(softer.Count>0 && (level<softer[0]*.6f || level>softer[0]*1.7f))softer.Clear();
            softer.Add(level);if(softer.Count<5)return;
            usual.Clear();foreach(float x in softer)usual.Enqueue(x);
            confirmed=softer.Count;softer.Clear();Usual=0;
        }
        else{softer.Clear();confirmed++;usual.Enqueue(level);}
        while(usual.Count>9)usual.Dequeue();
        // The louder requests are the person at the desk.
        float now=usual.Order().ElementAt(usual.Count*3/4);
        Usual=Usual==0 || usual.Count<3?now:Usual+(now-Usual)*.3f;
    }
    /// <summary>Call with a clear request that was left out for being far too soft. If nothing came near the known level for
    /// minutes, five of them in a row at one loudness mean that the microphone was turned down, and not that it's a TV.</summary>
    /// They have to come within three minutes. A TV that runs all evening also says five such lines, but not so close together.
    internal void LeftOut(float[] heard){
        if(!Sure || !Lowered || loudest>=Usual*.5f)return;
        if(softer.Count==0 || blocks-leftFrom>5625){softer.Clear();leftFrom=blocks;}
        Understood(heard);
        if(softer.Count==1)leftFrom=blocks;
    }
    static string FileFor(string device)=>Path.Combine(AppPaths.Data("microphones"),
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(device)))[..16]+".txt");
    internal static AutoLevel For(string device)=>new(Load(FileFor(device)),device);
    // A level heard over another app is used, but not kept for the next start.
    internal bool Keep=>confirmed>=3;
    /// <summary>One clear request with no other app playing. It may have been a shout, so it only says roughly how loud the person is.</summary>
    internal bool Rough=>Usual>0 && confirmed>0;
    internal void Save(){if(Keep)Save(FileFor(Device));}
    static float Load(string file){try{return File.Exists(file) && float.TryParse(File.ReadAllText(file),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float v)?v:0;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){return 0;}}
    void Save(string file){try{if(Usual>0){Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file,Usual.ToString("R",System.Globalization.CultureInfo.InvariantCulture));}}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}
}
