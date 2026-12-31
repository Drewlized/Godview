using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Hears a short "stop" while somebody else, such as a TV in the room, talks on behind the person.
// It runs only while a task runs or GODVIEW speaks, and only while another voice is heard. Hush makes
// that voice softer. A short sound that then stands out, near the person's own loudness, is read by the
// careful readers. Nothing but a stop comes out of here. Nothing is kept longer than three seconds.
internal sealed class RoomStop : IDisposable
{
    /// <summary>Something runs that a stop would end. Asked on the reading thread.</summary>
    internal static Func<bool>? Wanted;
    /// <summary>The person said stop. Called from any thread.</summary>
    internal static Action? Said;
    internal static Action<string>? Log;
    int count;
    /// <summary>How many stops came out of here. A sentence that holds one must not stop once more when it ends.</summary>
    internal int Heard=>Volatile.Read(ref count);
    const int Block=NearVoice.Block,Kept=48000,Before=4000,Longest=50,Quiet=8,Loud=3;
    // Hush makes the person about this much softer. Never count more than what was there.
    const double Lift=3.5;
    // A stop said at less than a third of the usual loudness can't be told from the TV.
    internal const double Least=.28;
    readonly Func<MainVoice> load;
    readonly Func<float[],CancellationToken,string>[] readers;
    readonly CancellationTokenSource closing=new();
    readonly List<float> sound=new();
    readonly Queue<double> room=new();
    Task<MainVoice>? loading;MainVoice? voice;bool failed;
    int length,loud,calm;double first,second,third; // The stretch under way, and its loudest blocks.
    Task reading=Task.CompletedTask;int waiting;

    internal RoomStop(Func<MainVoice> load,params Func<float[],CancellationToken,string>[] readers){this.load=load;this.readers=readers;}

    // "Stop" over a TV is often written as a word like it. In a short sound that stands out like this one, they count.
    static readonly Regex stop=new(@"^(?:(?:no+|wait|hey|oh|uh|um|i m|okay|o k|ok|please|just|now|i said|and|a|i|is|so|you|they|home|the|god ?view) ){0,2}(?:(?:un)?st[aou][bmp]+(?:able|ing|er|ed)?|snub|cancel|halt)(?: (?:it|that|this|now|please|stop|everything|on))*$",RegexOptions.CultureInvariant);
    internal static bool Is(string text)=>text.Length<60 && !text.TrimEnd().EndsWith('?') && stop.IsMatch(Regex.Replace(text.ToLowerInvariant(),@"[^a-z]+"," ").Trim());

    /// <summary>The next 32 ms from the microphone, before anything was turned down.</summary>
    internal void Push(float[] block,double rms,bool behind,double person){
        if(failed || block.Length==0)return;
        if(!behind || person<=0 || Wanted?.Invoke()!=true){if(sound.Count>0)Forget();return;}
        if(voice==null){
            loading??=Task.Run(load);
            if(!loading.IsCompleted)return;
            if(!loading.IsCompletedSuccessfully){failed=true;Log?.Invoke("room stop "+loading.Exception?.InnerException?.GetType().Name);return;}
            voice=loading.Result;
        }
        sound.AddRange(block);if(sound.Count>Kept+16000)sound.RemoveRange(0,sound.Count-Kept);
        double level;
        try{
            double power=0;foreach(float v in voice.Clean(block))power+=(double)v*v;
            level=Math.Min(rms,Math.Sqrt(power/block.Length)*Lift);
        }catch(Exception ex){failed=true;Log?.Invoke("room stop "+ex.GetType().Name);return;}
        double other=0;
        if(room.Count>30){var all=room.Order().ToArray();other=all[all.Length*9/10];}
        if(level>=Math.Max(other*1.5,person*.15)){
            if(length++==0){loud=0;first=second=third=0;}
            loud++;calm=0;
            if(level>first){third=second;second=first;first=level;}else if(level>second){third=second;second=level;}else if(level>third)third=level;
        }else if(length>0){length++;calm++;}
        if(length==0 || calm>0 || length>Longest){room.Enqueue(level);if(room.Count>160)room.Dequeue();}
        if(length==0 || calm<Quiet)return;
        int size=length;bool good=loud>=Loud && length-calm<=Longest && third>=person*Least;
        length=loud=calm=0;
        if(good)Read(sound.Skip(Math.Max(0,sound.Count-size*Block-Before)).ToArray());
    }
    void Read(float[] heard){
        // Two may wait. More would come too late to help.
        if(Volatile.Read(ref waiting)>=2)return;
        Interlocked.Increment(ref waiting);var ct=closing.Token;
        reading=reading.ContinueWith(_=>{
            try{
                foreach(var read in readers){
                    if(ct.IsCancellationRequested || Wanted?.Invoke()!=true)return;
                    string words=read(heard,ct);
                    if(!Is(words))continue;
                    Log?.Invoke("room stop heard");Interlocked.Increment(ref count);Said?.Invoke();return;
                }
            }
            catch(OperationCanceledException){}
            catch(Exception ex){Log?.Invoke("room stop "+ex.GetType().Name);}
            finally{Interlocked.Decrement(ref waiting);}
        },CancellationToken.None,TaskContinuationOptions.None,TaskScheduler.Default);
    }
    internal Task Reading=>reading;
    /// <summary>Sound is missing from here, or nothing runs any more.</summary>
    internal void Forget(){sound.Clear();room.Clear();length=loud=calm=0;voice?.Reset();}
    public void Dispose(){
        closing.Cancel();
        // Not while it is still loading. Then it goes when it is there.
        loading?.ContinueWith(t=>{if(t.IsCompletedSuccessfully)t.Result.Dispose();},TaskScheduler.Default);voice=null;failed=true;
    }
}
