using System;
using System.Linq;
namespace DrewOrbit;

// Follows the person at the microphone while another voice, a video or a call goes on more softly
// behind them. It compares loudness only: it doesn't know or keep anyone's voice. In a quiet room it
// changes nothing, so soft speech there is heard as before.
internal sealed class NearVoice
{
    internal const int Block=512; // 32 ms at 16 kHz.
    // Softer than half the person's voice may be somebody else. Softer than Silent is no talk at all.
    const double Soft=.5,Silent=.007,Least=.15,Most=.45;
    readonly float[] recent=new float[160],sorted=new float[160];int count; // The last five seconds.
    // The soft start and end of the person's own words lie within a quarter second of a loud part of them.
    const int Own=8;readonly bool[] own=new bool[160];
    readonly float[] top=new float[6];int blocks;
    double before,rested=1,earlier,settled;int hold,loudRun;bool behind,alone,along,lone,soon;int started;double peak;
    /// <summary>The person's usual loudness, or 0 while it isn't known.</summary>
    internal Func<float>? Usual;
    // While another app plays sound, a softer voice after a pause may be its video. Once the person's loudness is known,
    // that alone keeps the video out, and one loud sentence over music doesn't cost the next request.
    double Kept=>nearer?0:Playing?.Invoke()==true && !Known?1:rested;
    // How long another app has played, and how long nobody was as loud as the person before, in blocks.
    int playing,quiet,apart;bool nearer;
    // The loudest quarter second of the softer voice since then. A video stays a video while its scene is quiet. Halves in a minute.
    double video;
    bool Known=>(Usual?.Invoke()??0)>0;
    // One person talks in a room that was still before them. A voice far below the known loudness is somebody else.
    bool Alone=>alone && !(blocks>=top.Length && (Known && top[^1]<Usual!()*.35 || soon && top[^1]<before*.35));
    /// <summary>Another app plays sound, so a softer voice after a pause may be the video that goes on.</summary>
    internal Func<bool>? Playing;
    /// <summary>This PC's own sound is being taken out of the microphone. Bits of it stay, too few to look like a voice.</summary>
    internal bool Removing;
    /// <summary>Somebody else talks behind the person right now.</summary>
    internal bool Behind=>behind;
    /// <summary>How loud the person is, as far as this sentence, the last minute and earlier requests show.</summary>
    // One sentence much louder than those before it says little about the person's usual loudness. While another app
    // plays and that loudness isn't known, the one from before the loud sentence decides.
    double Memory=>!nearer && Playing?.Invoke()==true && !Known && earlier>0?earlier:before*Kept;
    internal double Voice=>Math.Max(blocks>=top.Length?top[^1]:0,Math.Max(Memory,(Usual?.Invoke()??0)*.8));
    // Just above the loudest moments of the softer voice, and never close to the person's own.
    double other,bits,clicks;bool remains,fresh;int removing;
    double Limit=>Math.Clamp(other*1.5,Voice*Least,Voice*Most);

    /// <summary>Takes one block and says whether it can belong to the person.</summary>
    internal bool Hear(float[] block,double rms){
        recent[count++%recent.Length]=(float)rms;blocks++;
        for(int i=0;i<top.Length;i++)if(rms>top[i]){Array.Copy(top,i,top,i+1,top.Length-1-i);top[i]=(float)rms;break;}
        before*=1-.011*block.Length/16000;earlier*=1-.011*block.Length/16000; // Halves in a minute.
        // After a loud scene or a shout and a pause, the person's normal voice isn't somebody behind them. So while
        // nobody talks, what was loud before soon counts for half. Not for less: a video that goes on after a pause
        // is softer still.
        if(Still(rms))rested=Math.Max(.5,rested*(1-.35*block.Length/16000));
        // Between a person's words a room is still. Behind another voice it isn't.
        playing=Playing?.Invoke()==true?playing+1:0;quiet=before>0 && Over(before*.5)>=4?0:quiet+1;
        if(!nearer && Nearer(rms))nearer=true;
        // Looked at half a second late, so the first words of a nearer person don't count as the video.
        apart=nearer?0:apart+1;video*=1-.011*block.Length/16000;
        if(before>0 && apart>=3*Own && quiet>=3*Own && count>=3*Own){
            var late=new float[Own];for(int i=0;i<Own;i++)late[i]=At(2*Own+i);Array.Sort(late);video=Math.Max(video,late[Own-4]);
        }
        double voice=Voice;int soft=0,talk=0,n=Math.Min(count,recent.Length),oldest=count>recent.Length?count%recent.Length:0;
        // Only sound away from the person's own words can show another voice. Alone in a quiet room, the soft
        // parts of a long sentence would otherwise look like somebody talking behind them.
        double loud=Math.Max(voice*Soft,.0015);int since=Own+1;
        for(int j=0;j<n;j++){since=recent[(oldest+j)%recent.Length]>=loud?0:since+1;own[j]=since<=Own;}
        since=Own+1;
        for(int j=n-1;j>=0;j--){since=recent[(oldest+j)%recent.Length]>=loud?0:since+1;if(since<=Own)own[j]=true;}
        for(int j=0;j<n;j++){float r=recent[(oldest+j)%recent.Length];if(r<voice*Soft && !own[j]){sorted[soft++]=r;if(r>Math.Max(.0009,voice*Silent))talk++;}}
        // While the person talks on without a pause there is nothing new to go by, and what was true stays true.
        // What echo removal leaves is far softer than the person, and it is known from the time before their first loud word.
        // Afterwards the person's own words may get softer too, and those are not bits of a video.
        // The last sentence is over, so its words don't count here, and what was left behind it still is until the next look.
        removing=Removing?removing+1:0;
        // Neither does what came before it began to take the video out.
        int lately=Math.Min(n,Math.Min(blocks,removing)),heard=0;bool open=true;double[] steady=[];
        if(Removing && Known){steady=new double[lately];for(int i=0;i<lately;i++)steady[i]=At(i);steady=Steady(steady);open=!steady.Any(l=>l>=loud);}
        if(!Removing || !Known)bits=0;
        // The last quarter second may be the soft beginning of the person's first word.
        else if(open && (lately-=Own)>=16){
            steady=steady[Own..];
            for(int i=0;i<lately;i++)if(At(Own+i)>Math.Max(.0009,voice*Silent))heard++;
            if(heard>=6){
                var raw=new float[lately];for(int i=0;i<lately;i++)raw[i]=At(Own+i);Array.Sort(raw);clicks=Math.Min(raw[lately*98/100],voice*.3);Array.Sort(steady);double most=Math.Max(steady[lately*98/100],voice*Silent);bits=most<voice*.3?fresh?Math.Max(bits,most):most:0;fresh=true;}
        }
        bool left=bits>0 && (open || blocks>8);
        if(soft>=16)behind=talk>=soft*(behind?.45:.6);
        if(behind && soft>=16){
            // Talk rises and falls. A fan or a hum stays the same, and soft speech over it still counts.
            Array.Sort(sorted,0,soft);other=sorted[soft*9/10];
            behind=sorted[soft*6/10]>sorted[soft*15/100]*1.4;
        }
        remains=left;if(remains){behind=true;other=bits;}
        // The room was still just before the first word, so what gets softer or louder now is the same person. Looked at
        // again when somebody much louder comes in: over a video it wasn't still before them.
        if(rms>=Math.Max(.003,voice*.06)){
            if(started==0 || rms>peak*3 && blocks-started>8){
                int still=0,seen=0;float low=float.MaxValue,high=0;if(started==0)started=blocks;
                for(int j=n-1-Own;j>=0 && seen<32;j--,seen++){float r=recent[(oldest+j)%recent.Length];low=Math.Min(low,r);high=Math.Max(high,r);if(r<=Math.Max(.0015,voice*.02))still++;}
                // Silence, or a fan or a hum, which stays the same. Talk rises and falls.
                alone=seen>=8 && (still>=seen*.85 || high<=low*2 && high<rms*.35);
                // The person was alone in the last sentence, and the short pause since then was still. Then they still are.
                // Without this, the soft end of a sentence soon after another one looked like somebody behind them.
                if(!alone && lone && started==blocks){
                    int k=n-2,on=0;while(k>=0 && on<3 && !Quiet(k)){k--;on++;}
                    int rest=0;while(k>=0 && rest<6 && Quiet(k)){k--;rest++;}
                    alone=soon=rest>=6;
                }
                bool Quiet(int j)=>recent[(oldest+j)%recent.Length]<=Math.Max(.0015,voice*.02);
                along=Playing?.Invoke()==true;if(along && !Known)alone=false;peak=rms;
            }else if(blocks-started<=8)peak=Math.Max(peak,rms);
        }
        // A video on this PC that starts in the middle of the sentence is somebody else.
        if(alone && !along && Playing?.Invoke()==true)alone=false;
        if(left)alone=false;
        if(Alone)behind=false;
        // One loud block alone behind echo removal is a click it left, not a word.
        return !behind || rms>=Limit && (!remains || rms>=voice*.8 || At(1)>=Limit);
    }
    // The loudness without anything shorter than a tenth of a second. Echo removal leaves clicks that are as loud as a voice,
    // and no word is that short.
    static double[] Steady(double[] level){
        var all=new double[level.Length];
        for(int i=0;i+2<level.Length;i++){double low=Math.Min(level[i],Math.Min(level[i+1],level[i+2]));for(int k=i;k<i+3;k++)all[k]=Math.Max(all[k],low);}
        return all;
    }
    // One loud sentence over music must not cost the next request at a normal loudness. The video that went on in between
    // was heard, or it doesn't reach the microphone at all. A voice far above that is nearer than the video. The time must
    // be longer than a pause in the video: after a second without sound the app doesn't count as playing any more.
    bool Nearer(double rms){
        int window=Math.Min(62,Math.Min(quiet,count)-2*Own);
        if(before<=0 || window<35 || playing<window+Own || rms<Math.Max(.003,before*.1))return false;
        var level=new float[window];for(int i=0;i<window;i++)level[i]=At(Own+i);
        Array.Sort(level);double least=Math.Max(Math.Max(level[window*85/100]*2.5,video*1.5),.003);
        return Over(least)>=4;
    }
    float At(int back)=>recent[(count-1-back)%recent.Length];
    // How many of the last eight blocks, a quarter second, are at least this loud.
    int Over(double least){int over=0;for(int i=0;i<Math.Min(Own,count);i++)if(At(i)>=least)over++;return over;}
    // Nobody talks: silence, or a fan or a hum, which stays the same for half a second. Talk rises and falls.
    bool Still(double rms){
        if(rms<Math.Max(.0015,before*.02))return true;
        if(rms>before*.3 || count<16)return false;
        float low=float.MaxValue,high=0;
        for(int i=1;i<=16;i++){float r=recent[(count-i)%recent.Length];low=Math.Min(low,r);high=Math.Max(high,r);}
        return high<=low*2;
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
    /// <summary>
    /// The same sentence from its first clear word to its last, with silence around it. The bits of a video that stay in front
    /// of the first word are far too soft to be words, but the careful reader makes some of them: "you can open Chrome".
    /// </summary>
    internal static float[]? Closer(float[] sound){
        int n=sound.Length/Block;if(n<8)return null;
        var level=new double[n];
        for(int i=0;i<n;i++){double s=0;for(int j=i*Block;j<(i+1)*Block;j++)s+=sound[j]*sound[j];level[i]=Math.Sqrt(s/Block);}
        double least=level.OrderDescending().ElementAt(2)*.2;
        int first=Array.FindIndex(level,l=>l>=least),last=Array.FindLastIndex(level,l=>l>=least);
        int from=Math.Max(0,first-1)*Block,to=Math.Min(n,last+3)*Block;
        var closer=new float[4800+to-from+8000];Array.Copy(sound,from,closer,4800,to-from);
        return closer;
    }
    /// <summary>A part of this sentence is the same person's.</summary>
    internal static void Follow(float[] whole,float[] part){if(StoodOut(whole))cut.AddOrUpdate(part,part);if(Unheard(whole))unheard.AddOrUpdate(part,part);}
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<float[],object> unheard=new();
    /// <summary>Another app plays, but this microphone doesn't hear it. So the voice in it is the person's.</summary>
    internal static bool Unheard(float[] sound)=>unheard.TryGetValue(sound,out _);
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<float[],object> freed=new();
    /// <summary>What this PC played was taken out of this sentence, all the way through.</summary>
    internal static bool Freed(float[] sound)=>freed.TryGetValue(sound,out _);
    /// <summary>Remembers it for a sentence that goes on to be read.</summary>
    internal void Note(float[] sound){if(blocks>0 && removing>=blocks)freed.AddOrUpdate(sound,this);}
    // How loud another voice gets in a sentence, away from the person's own words. Null when there is none.
    static double? Softer(double[] level,double voice){
        int n=level.Length;var near=new bool[n];
        for(int i=0;i<n;i++)if(level[i]>=voice*Soft)for(int k=Math.Max(0,i-Own);k<=Math.Min(n-1,i+Own);k++)near[k]=true;
        var rest=level.Where((_,i)=>!near[i]).Order().ToArray();
        if(rest.Length<16 || rest.Count(l=>l>Math.Max(.0009,voice*Silent))<rest.Length*.6)return null;
        double most=rest[rest.Length*9/10];
        // A person who gets quieter is no second voice, so the gap must be wide.
        return most<voice*.3 && rest[rest.Length*6/10]>rest[rest.Length*15/100]*1.4?most:null;
    }
    /// <summary>How much of the last sentence came before the person's first word, in samples.</summary>
    internal int CutBefore{get;private set;}
    /// <summary>Where the person's last word ends, in samples, and how many blocks of theirs there are. 0 when nothing was cut.</summary>
    internal int CutAfter{get;private set;}
    internal int Loud{get;private set;}
    /// <summary>The sentence without what only the softer voice said. Empty when the person said nothing.</summary>
    internal float[] Mine(float[] sound){
        CutBefore=CutAfter=Loud=0;
        if(playing>=94 && Known){
            // Another app has played for three seconds, and next to the person's words the microphone hears nothing of it: headphones.
            int still=0,heard=0;
            for(int i=0,since=Own+1,m=Math.Min(count,recent.Length);i<m;i++){
                float r=At(i);since=r>=Usual!()*Least?0:since+1;
                if(since>Own && (i<Own || i+Own>=m || At(i+Own)<Usual!()*Least)){if(r>Math.Max(.0015,Usual!()*.02))heard++;else still++;}
            }
            if(still>=60 && heard<=still*.1)unheard.AddOrUpdate(sound,this);
        }
        if(Alone)return sound;
        int n=sound.Length/Block;if(n<4)return sound;
        var level=new double[n];
        for(int i=0;i<n;i++){double s=0;for(int j=i*Block;j<(i+1)*Block;j++)s+=sound[j]*sound[j];level[i]=Math.Sqrt(s/Block);}
        if(remains)level=Steady(level);
        double limit=Limit,voice=Voice,softer=other;
        if(!behind){
            // Before the person spoke, the softer voice looked like the only one. The whole sentence shows both.
            if(n<32 || Softer(level,voice) is not {} most)return sound;
            softer=most;limit=Math.Clamp(most*1.5,voice*Least,voice*Most);
        }
        // A sentence of the person's own has at least 0.13 s near their usual loudness.
        if(level.Count(l=>l>=Math.Max(limit,voice*.5))<4)return [];
        // Loud moments of the softer voice can reach over the limit. A stretch without anything near the person's
        // loudness is theirs, unless it touches the person's own words.
        // The other voice's loudest moments are up to two and a half times as loud as most of it.
        double clear=Math.Clamp(softer*2.6,voice*.35,voice*.55);
        var mine=new bool[n];int begin=0;double first=0;
        // The end of a long sentence is often half as loud as its beginning. It follows the clear part closely.
        void Grow(double least,int gap){
            for(int step=-1;step<=1;step+=2)for(int i=step>0?0:n-1,still=gap;i>=0 && i<n;i+=step){
                if(mine[i] || still<(i<begin && first>0?Math.Min(gap,5):gap) && level[i]>=(i<begin?Math.Max(least,first):least)){mine[i]=true;still=0;}else still++;
            }
        }
        for(int i=0;i<n;i++)mine[i]=level[i]>=clear;
        // Somebody who starts right after a word of the video: only what touches
        // the first clear word and is louder than the video was until then is theirs.
        begin=Array.IndexOf(mine,true);
        // The seconds before this sentence tell it too, without what the person said in them.
        if(begin>0 && !remains){
            var until=level[..Math.Max(0,begin-Own)].ToList();for(int back=n;back<Math.Min(count,recent.Length);back++)if(At(back) is var r && r<clear)until.Add(r);
            if(until.Count>=16){until.Sort();first=until[until.Count*95/100]*1.2;}
        }
        Grow(Math.Max(limit,clear*.65),12);Grow(limit,4);
        // Behind the person are only bits that echo removal left. From the first clear word on, everything above them is
        // the person's own, also a softer end after a short pause.
        if(remains && softer==other){
            int start=Array.IndexOf(mine,true),end=start;double above=Math.Max(Math.Max(softer*1.5,clicks),voice*.06);
            for(int i=start+1;start>=0 && i<n && i-end<=24;i++)if(level[i]>=above)end=i;
            for(int i=start+1;start>=0 && i<=end;i++)mine[i]=true;
        }
        // Soft beginnings and endings of a word sit within 0.16 s of its loud part. The farther ones are turned down a little.
        const int Near=5,Whole=2;
        var open=new bool[n];var gains=new float[n];Array.Fill(gains,.03f);
        for(int i=0;i<n;i++)if(mine[i])for(int k=Math.Max(0,i-Near);k<=Math.Min(n-1,i+Near);k++){open[k]=true;gains[k]=Math.Max(gains[k],Math.Abs(k-i)<=Whole?1:.4f);}
        int opens=Array.IndexOf(open,true),last=Array.LastIndexOf(open,true);
        int from=Math.Max(0,opens-5)*Block,to=Math.Min(sound.Length,(last+8)*Block);
        var kept=new float[to-from];double gain=0;
        for(int i=from;i<to;i++){double want=i/Block<n?gains[i/Block]:.03;gain+=(want-gain)*.01;kept[i-from]=(float)(sound[i]*gain);}
        CutBefore=from;CutAfter=to;Loud=mine.Count(m=>m);
        cut.Add(kept,this);
        return kept;
    }
    /// <summary>The sentence is over.</summary>
    internal void End(bool said){
        if(said)lone=Alone;
        if(said && blocks>=top.Length){
            double mark=top[^1];
            // Twice as loud as the last sentence that set the loudness: remember that one. Three loud ones in a row,
            // with no normal one between them, are the person's own new loudness.
            // Not when the last one was as soft as the voice behind this one: that was the video, and now the person speaks.
            if(settled>0 && mark>=settled*2 && earlier==0 && !(behind && settled<other*2)){earlier=settled;loudRun=1;}
            else if(earlier>0 && mark>=before*.5){if(++loudRun>=3)earlier=0;}
            else if(earlier>0){loudRun=0;earlier=Math.Max(earlier,mark);}
            if(mark>before*Kept){before=nearer?Math.Max(mark,before*.5):mark;rested=1;settled=mark;}
        }
        if(said){video=0;apart=0;}
        nearer=false;Array.Clear(top);blocks=0;alone=soon=false;started=0;peak=0;remains=fresh=false;
    }
}
