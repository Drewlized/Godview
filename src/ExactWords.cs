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
    // Sound comes in packets of 512. A step that is no whole number of them would wait for one more.
    const int Step=3*512,Shortest=6400,Longest=16000*20;
    // A word shows once two readings, this far apart, agree on it and on everything before it. A single
    // reading of a sentence that goes on is often a guess ("in store" for "install").
    const int Apart=2*Step;
    // A word that ended a while ago is surer, so half of that is enough. Waiting for more made the first word later on a
    // fast PC. But a PC that reads quickly reads so often that a wrong guess can stand that long too. There the words
    // that are most often misread, the short ones, stand one step longer before they show. Only the first word never waits longer.
    const int Over=5120;
    bool quick;
    // The shorter the pause between readings, the sooner a word shows. A PC that is busy with something
    // else reads slowly. The slower, the longer the pause, up to twice the reading, so the answer is not held up.
    // It grows step by step. With one fixed limit a small PC changed between the two and showed words late.
    // A sentence that must be read whole, as with a TV behind the person, takes longer and longer. From 0.4 s for one
    // reading on it rests longer too, because the final reading waits for the one under way.
    static long Rest(long took,int samples,bool whole){
        double rate=took*16d/Math.Max(25600,samples),slow=Math.Max((rate-.15)/.15,whole?(took-400)/400d:0);
        return (long)(took*(.15+1.85*Math.Clamp(slow,0,1)));
    }
    /// <summary>What the quick reader has so far. It is another reader, so a word that it has too needs no second look.</summary>
    internal volatile string Live="";
    internal static Func<long> Clock=()=>Environment.TickCount64;
    readonly object gate=new();
    int sentence,readAt;bool busy;long next;
    // A word of a reading. Raw is how it is written, Start and End are samples of the sentence. Since is how long the
    // sentence was when this word, with all before it, first stood there.
    internal readonly record struct Heard(string Word,string Raw,int Start,int End,int Since);
    Heard[] last=[];
    // A long sentence takes long to read. What two readings agree on is kept, and only the end is read again, from a
    // word that is known. When that word can't be found again, the rest of this sentence is read whole.
    const int Long=28000,Back=19200,Before=5600;
    int from;Heard[] kept=[];bool whole;
    /// <summary>Runs on a background thread, never after the sentence has ended.</summary>
    internal Action<string>? Shown;
    internal static Func<bool>? Wanted;
    /// <summary>Somebody dictates, so the words matter more than the processor.</summary>
    internal static volatile bool Often;
    internal Task? Reading{get;private set;}

    /// <param name="talking">Somebody is making sound right now. In a pause the full reading comes anyway.</param>
    /// <param name="only">Leaves out what somebody behind the person said.</param>
    internal void Hear(List<float> recorded,bool talking,Func<float[],float[]>? only=null){
        if(!talking || recorded.Count<Shortest || recorded.Count>Longest)return;
        lock(gate){
            if(busy || recorded.Count-readAt<Step || Clock()<next || Shown==null || Wanted?.Invoke()==false)return;
            busy=true;readAt=recorded.Count;
        }
        int mine=sentence,start=whole?0:from,length=recorded.Count;var sound=CollectionsMarshal.AsSpan(recorded).ToArray();
        if(only!=null)sound=only(sound);
        // Without the softer voice the times are others.
        if(sound.Length!=length){start=0;lock(gate)whole=true;}
        sound=sound[start..];
        Reading=Task.Run(()=>{
            long began=Clock();(string Text,Heard[] Words) got=("",[]);
            try{if(sound.Length>=Shortest){var r=read(sound);got=(r.Text,Words(r.Tokens,r.Times,start));}}
            catch(Exception){} // The full reading reports a broken model.
            lock(gate){
                long took=Clock()-began;busy=false;next=Clock()+(Often?took:Rest(took,sound.Length,whole));quick=took<100+sound.Length/200;
                if(mine!=sentence)return;
                string words=Take(got.Text,got.Words,start,start+sound.Length);
                if(words!="")Shown?.Invoke(words);
            }
        });
    }
    string Take(string text,Heard[] now,int start,int length){
        if(now.Length==0)return start==0?text.Trim():"";
        if(start>0){
            // Before the known word there may be the end of another one.
            int at=-1;for(int i=0;i<now.Length && i<4 && at<0;i++)if(now[i].Word==last[0].Word && Math.Abs(now[i].Start-last[0].Start)<=4800)at=i;
            if(at<0){whole=true;from=0;last=[..kept,..last];kept=[];return "";}
            now=now[at..];now[0]=now[0] with{Raw=last[0].Raw}; // The first word of a reading gets a capital letter.
        }else{last=[..kept,..last];kept=[];}
        int agreed=Agree(now,last,length,quick,kept.Length,Live);
        last=now;from=start;
        string shown=string.Join(' ',Steady([..kept,..now[..agreed]],length));
        if(agreed<now.Length)shown=shown.TrimEnd(',','.','?','!');
        if(!whole && length-start>=Long){
            int at=-1;for(int i=1;i<agreed-1;i++)if(now[i].Start<=length-Back)at=i;
            if(at>0){kept=[..kept,..now[..at]];last=now[at..];from=Math.Max(0,now[at].Start-Before);}
        }
        return agreed==0?"":shown;
    }
    // What is on screen, word by word. The readings often change between "light" and "lights" while somebody goes on. A word
    // that is on screen gives way to one that is nearly the same only when that one has stood for a second. The final
    // reading puts it right in any case. A really different word replaces it at once, but one that changed before must stand longer.
    const int Hold=16000;
    readonly List<(string Word,string Raw,int Changed)> screen=new();
    IEnumerable<string> Steady(Heard[] words,int length){
        for(int i=0;i<words.Length;i++){
            if(i>=screen.Count){screen.Add((words[i].Word,words[i].Raw,0));continue;}
            var (word,_,changed)=screen[i];bool other=word!=words[i].Word;
            if(other && !Weighs(word) && !Weighs(words[i].Word) && length-words[i].Since<(Near(word,words[i].Word)?Hold:Math.Min(Hold,changed*Hold/2)))continue;
            screen[i]=(words[i].Word,words[i].Raw,other?changed+1:changed);
        }
        return screen.Take(words.Length).Select(w=>w.Raw);
    }
    // A no or a number changes what was said, so it is put right at once.
    internal static bool Weighs(string word)=>word is "no" or "not" or "never" or "cannot" || word.EndsWith("n't") || word.EndsWith("n’t") || word.Any(char.IsDigit);
    // One is the other with an ending: "light" and "lights", "download" and "downloaded".
    internal static bool Near(string a,string b){
        if(a.Length>b.Length)(a,b)=(b,a);
        return a.Length>=3 && b.Length-a.Length<=2 && b.StartsWith(a,StringComparison.Ordinal) && b.All(char.IsLetter); // Never "can" for "can't", and no numbers.
    }
    /// <summary>The sentence ended or was thrown away.</summary>
    internal void End(){lock(gate){sentence++;readAt=0;last=[];from=0;kept=[];whole=false;screen.Clear();}}

    internal static Heard[] Words(string[] tokens,float[] times,int start=0){
        if(tokens.Length!=times.Length)return [];
        var list=new List<Heard>();
        for(int at=0,to;at<tokens.Length;at=to){
            to=at+1;while(to<tokens.Length && !Starts(tokens[to]))to++;
            string raw=string.Concat(tokens[at..to]).Trim(' ','▁');
            list.Add(new(raw.Trim(',','.','?','!').ToLowerInvariant(),raw,start+(int)(times[at]*16000),start+(int)(times[to-1]*16000),0));
        }
        return [..list];
    }
    /// <summary>How many words two readings agree on. A word that is still being spoken waits.</summary>
    internal static int Agree(Heard[] now,Heard[] last,int length,bool quick=false,int before=0,string? live=null){
        string[] other=live is {Length:>0}?live.ToLowerInvariant().Split(' ',StringSplitOptions.RemoveEmptyEntries):[];
        int agreed=0;bool same=true;
        for(int i=0;i<now.Length;i++){
            same=same && i<last.Length && last[i].Word==now[i].Word;
            now[i]=now[i] with{Since=same?last[i].Since:length};
            if(agreed==i && (Stood(i) || !quick && Same(i)))agreed++;
        }
        return agreed;
        bool Stood(int i){
            int stood=length-now[i].Since,over=length-now[i].End,more=quick && before+i>0?(now[i].Word.Length<=3?(Has(i)?0:Step):Has(i) || other.Length<=before+i?0:Step):0;
            return over>=2560 && stood>=Apart+more || over>=Over && stood>=Step+more;
        }
        bool Has(int i){for(int j=Math.Max(0,before+i-2);j<other.Length && j<=before+i+2;j++)if(other[j]==now[i].Word)return true;return false;}
        // Only a longer word that is over. The quick reader may count the words a little differently.
        bool Same(int i){
            if(other.Length==0 || now[i].Word.Length<=3 || now[i].End>length-4800)return false;
            for(int j=Math.Max(0,before+i-2);j<other.Length && j<=before+i+2;j++)if(other[j]==now[i].Word && (i==0 || j==0 || other[j-1]==now[i-1].Word))return true;
            return false;
        }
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
        if(DictationHears(words))return;
        if(standby || session!=null || mode is 2 or 3 or 4 || SmallTalk(words) || IsEcho(words))return;
        exact=CloseName.Fix(words,Apps.SpokenNames());exactAt=Now;
        BarHears(exact,careful:true);
        if(ScreenHides(exact))return;
        if(!BarShowsWords)Caption(exact);
        if(!mini){if(ThreadPane.Visibility!=System.Windows.Visibility.Visible)Thread("Listening live",exact);else{Question.Text="Listening live";Answer.Text=exact;Answer.ScrollToEnd();}}
    }
}
