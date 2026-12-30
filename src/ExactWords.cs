using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
namespace DrewOrbit;

// The quick reader decides when to act, but it misspells ("OPEN SPOTTIFY"). The words on screen
// come from the careful reader instead, which reads the sentence so far again while the person
// talks. This only shows words. It never starts, stops or approves anything.
internal sealed class ExactWords(Func<float[],(string Text,string[] Tokens,float[] Times)> read)
{
    static int Step=int.Parse(Environment.GetEnvironmentVariable("XSTEP")??"4800");static double Hold=double.Parse(Environment.GetEnvironmentVariable("XHOLD")??"0.32",System.Globalization.CultureInfo.InvariantCulture);const int Shortest=6400,Longest=16000*20;
    // At most a third of the time goes to this, so a busy PC gets fewer updates and not a slower answer.
    static double Rest=double.Parse(Environment.GetEnvironmentVariable("XREST")??"2",System.Globalization.CultureInfo.InvariantCulture);
    internal static Func<long> Clock=()=>Environment.TickCount64;
    readonly object gate=new();
    int sentence,readAt;bool busy;long next;
    /// <summary>Runs on a background thread, never after the sentence has ended.</summary>
    internal Action<string>? Shown;
    internal static Func<bool>? Wanted;
    internal Task? Reading{get;private set;}

    /// <param name="talking">Somebody is making sound right now. In a pause the full reading comes anyway.</param>
    /// <param name="only">Leaves out what somebody behind the person said.</param>
    internal void Hear(List<float> recorded,bool talking,Func<float[],float[]>? only=null){
        if(!talking || recorded.Count<Shortest || recorded.Count>Longest)return;
        lock(gate){
            if(busy || recorded.Count-readAt<Step || Clock()<next || Shown==null || Wanted?.Invoke()==false)return;
            busy=true;readAt=recorded.Count;
        }
        int mine=sentence;var sound=CollectionsMarshal.AsSpan(recorded).ToArray();
        if(only!=null)sound=only(sound);
        Reading=Task.Run(()=>{
            long began=Clock();string words="";
            try{if(sound.Length>=Shortest){var r=read(sound);words=Settled(r.Text,r.Tokens,r.Times,sound.Length/16000f);}}
            catch(Exception){} // The full reading reports a broken model.
            lock(gate){
                busy=false;next=Clock()+(long)((Clock()-began)*Rest);
                if(mine==sentence && words!="")Shown?.Invoke(words);
            }
        });
    }
    /// <summary>The sentence ended or was thrown away.</summary>
    internal void End(){lock(gate){sentence++;readAt=0;}}

    // A word that is still being spoken is a guess. It waits for the next reading.
    internal static string Settled(string text,string[] tokens,float[] times,float length){
        if(tokens.Length==0 || tokens.Length!=times.Length)return text.Trim();
        int keep=tokens.Length;
        for(int i=0;i<tokens.Length;i++)if(times[i]>length-Hold){
            for(keep=i;keep>0 && !Starts(tokens[keep]);)keep--;
            break;
        }
        return keep==tokens.Length?text.Trim():string.Concat(tokens.Take(keep)).Replace('▁',' ').Trim().TrimEnd(',','.','?','!');
    }
    static bool Starts(string token)=>token.Length>0 && token[0] is ' ' or '▁';
}

public partial class Popup
{
    string exact="";long firstHeard,exactAt;
    // What to show for words from the quick reader: the exact ones when they are there, nothing for a
    // moment while they are on their way, and tidied quick words when the careful reader can't keep up.
    string? OnScreen(string quick){
        if(exact!="" && Now-exactAt<4000)return exact;
        if(ExactOn && Now-firstHeard<1200)return null;
        return Tidy(quick);
    }
    // Call once for every delivery of quick words, before they are shown.
    string? ScreenWords(string quick,bool final){
        if(firstHeard==0)firstHeard=Now;
        var show=OnScreen(quick);
        if(final){show??=Tidy(quick);exact="";firstHeard=0;}
        return show;
    }
    bool ExactOn=>voice.Language=="en" && voice.WhisperModel=="default" && !SpeakerFilter.Enabled;
    internal static string Tidy(string quick){
        if(quick.Any(char.IsLower) || quick.Length==0)return quick;
        string s=System.Text.RegularExpressions.Regex.Replace(quick.ToLowerInvariant(),@"\bi\b","I");
        return char.ToUpperInvariant(s[0])+s[1..];
    }
    void ShowExact(string words){
        if(standby || session!=null || mode is 2 or 3 or 4 || SmallTalk(words) || IsEcho(words))return;
        exact=CloseName.Fix(words,Apps.SpokenNames());exactAt=Now;
        BarHears(exact,careful:true);
        if(ScreenHides(exact))return;
        if(!BarShowsWords)Caption(exact);
        if(!mini){if(ThreadPane.Visibility!=System.Windows.Visibility.Visible)Thread("Listening live",exact);else{Question.Text="Listening live";Answer.Text=exact;Answer.ScrollToEnd();}}
    }
}
