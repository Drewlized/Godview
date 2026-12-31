using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Why GODVIEW did nothing with what it heard. Each one has a short sentence for the bar.
internal enum HearReason{
    TooQuiet,TooLoud,NotSpeech,TooShort,NoWords,ReadingsDiffer,SoundedLikeMe,ComputerBusy,MicrophoneGap,VoiceNotRecognised,AlreadyDoing,Standby,Cancelled,
    InstalledCopyOpen,MicrophoneInUse,MicrophoneBlocked,MicrophoneLost,CheckFailed,QueueFull,QueueExpired,PointerMoved,Unclear,Unsure,SettingsOpen,WindowWaits
}
internal enum BarKind{Listening,Working,Done,Said,Problem,Setup}
/// <summary>What the bar shows now. Null keeps the text it had before this file existed.</summary>
internal readonly record struct BarView(BarKind Kind,string Title,bool Level,bool Tail=false,int Edit=0);
internal readonly record struct BarNow(long Time,int Mode,bool Live,bool Standby,string Health,bool AiStarting);

// Decides the bar's words. No windows and no timers, so the tests run it anywhere.
internal sealed class BarStory
{
    internal const int ReasonMs=6000,WordsMs=4000,DoneMs=1600,SaidMs=2500,AmbientMs=2500,AmbientEveryMs=15000,LoudEveryMs=300_000;
    string words="",doing="",outcome="",reason="",heard="";
    BarKind outcomeKind,reasonKind;
    // A headset that removes noise is silent between sentences. That is no problem while it was understood a moment ago.
    const int ProvenMs=300_000;
    long spokeAt=-ProvenMs;
    long wordsAt=-WordsMs,outcomeUntil,reasonUntil,ambientAt=-AmbientEveryMs,loudAt=-LoudEveryMs,loudUntil;
    bool loudWaits;
    internal bool Working=>doing!="";

    internal static string Text(HearReason reason)=>reason switch{
        HearReason.TooQuiet=>"The microphone is quiet",
        HearReason.TooLoud=>"Your microphone is too loud",
        HearReason.NotSpeech=>"That was background sound",
        HearReason.TooShort=>"That was too short to hear",
        HearReason.NoWords=>"I couldn’t make out any words",
        HearReason.ReadingsDiffer=>"I heard two different things",
        HearReason.SoundedLikeMe=>"That sounded like my own voice",
        HearReason.ComputerBusy=>"The PC was too busy to listen",
        HearReason.MicrophoneGap=>"The microphone paused for a moment",
        HearReason.VoiceNotRecognised=>"That didn’t sound like you",
        HearReason.AlreadyDoing=>"Already doing that",
        HearReason.Standby=>"Paused. Say “Godview, wake up”",
        HearReason.Cancelled=>"Stopped",
        HearReason.InstalledCopyOpen=>"My other copy has the microphone",
        HearReason.MicrophoneInUse=>"Another app has the microphone",
        HearReason.MicrophoneBlocked=>"Windows is blocking the microphone",
        HearReason.MicrophoneLost=>"The microphone is unplugged",
        HearReason.CheckFailed=>"My speech check failed",
        HearReason.QueueFull=>"Not added. Eight jobs are waiting",
        HearReason.QueueExpired=>"The waiting jobs got too old",
        HearReason.PointerMoved=>"The mouse moved before I could look",
        HearReason.Unsure=>"I wasn’t sure about that",
        HearReason.SettingsOpen=>"I can’t work while Settings is open",
        HearReason.WindowWaits=>"One of my windows is waiting for you",
        _=>"I couldn’t tell what to change"
    };
    // Codes from Windows audio (AUDCLNT_E_*), the old waveIn calls and the privacy setting.
    internal static HearReason? Microphone(int code,string message){
        if(code is unchecked((int)0x8889000A) or unchecked((int)0x88890017) || message.Contains("AlreadyAllocated",StringComparison.Ordinal))return HearReason.MicrophoneInUse;
        if(code==unchecked((int)0x80070005))return HearReason.MicrophoneBlocked;
        if(code==unchecked((int)0x88890004) || Regex.IsMatch(message,@"(?i)BadDeviceId|NoDriver|\b(?:moved or disconnected|unplugged)\b"))return HearReason.MicrophoneLost;
        return null;
    }

    string candidate="";bool ended;
    /// <summary>Counts the times shown words were replaced, so the bar can fade that once.</summary>
    internal int Edits{get;private set;}
    /// <summary>
    /// Words as they are read. New words join at once. A word that is on screen changes only when two readings
    /// in a row agree, or when the whole sentence was read. So nothing jumps around. The careful reader compares its own readings.
    /// </summary>
    internal void Hear(string text,long now,bool careful=false,bool whole=false){
        text=text.Trim();
        if(text.Length==0){
            // The careful reader found no words after all. What stood there was a guess.
            if(careful)words=candidate="";
            return;
        }
        if(ended || words=="" || now-wordsAt>=WordsMs){words=candidate="";ended=false;}
        if(words!="" && words!=text){
            string[] shown=Bare(words),read=Bare(text);
            bool grows=read.Length>=shown.Length && shown.AsSpan().SequenceEqual(read.AsSpan(0,shown.Length));
            // The careful reader already read its words twice. Fewer of the same words only mean that it isn't sure of the rest again.
            if(careful && !whole && read.Length<shown.Length && read.AsSpan().SequenceEqual(shown.AsSpan(0,read.Length))){wordsAt=now;return;}
            if(!grows && !whole && !careful){
                // Both readings must agree on everything that is on screen now, or on all of the shorter one.
                string[] before=Bare(candidate);int need=Math.Min(shown.Length,read.Length);
                candidate=text;
                if(before.Length<need || !before.AsSpan(0,need).SequenceEqual(read.AsSpan(0,need))){wordsAt=now;return;}
            }
            if(!grows)Edits++;
        }
        words=text;wordsAt=spokeAt=now;candidate="";ended=whole;
        // New words are the news. An old reason must not cover them.
        reasonUntil=0;outcomeUntil=0;
    }
    static string[] Bare(string text)=>Regex.Replace(text.ToLowerInvariant().Replace('’','\''),@"[^\p{L}\p{N}' ]+"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries);
    /// <summary>Private words never show. The level still moves, so it is clear that it listens.</summary>
    /// <summary>Something was understood, also when the words don't show.</summary>
    internal void Understood(long now)=>spokeAt=now;
    internal void HearPrivate(){words=heard=candidate="";reasonUntil=outcomeUntil=0;}
    internal const int SlowMs=8000;
    long doingSince=-1;
    /// <summary>The line under the bar while a task takes long: what waits behind it, or how to end it. A slow PC must not look like one that hears nothing.</summary>
    internal string? Slow(long now,string? next,int more,bool live)=>doing=="" || doingSince<0 || now-doingSince<SlowMs && next==null?null:
        next!=null?"Next: “"+(next.Length>60?next[..59].TrimEnd()+"…":next)+"”"+(more>0?$", and {more} more":""):
        live?"This takes a while. Say “stop” to end it":"This takes a while. Esc ends it";
    internal void Begin(string request,bool hidden){
        doingSince=-1;
        doing=hidden?"Doing it":"Doing it: "+Lower(request.Trim().TrimEnd('.','!'));
        words="";reasonUntil=0;outcomeUntil=0;
    }
    internal void HideDoing(){if(doing!="")doing="Doing it";}
    internal void End(){doing="";}
    /// <summary>"Done" needs proof: something GODVIEW saw or read back. Without it the bar shows the answer's own words.</summary>
    internal void Answer(string answer,long now,bool proven=false,bool hidden=false){
        doing="";words="";
        if(Ending(answer,proven) is not {} end)return;
        (outcomeKind,outcome)=end;
        if(hidden && outcomeKind!=BarKind.Done)outcome=outcomeKind==BarKind.Problem?"That didn’t work":"I tried that";
        outcomeUntil=now+(outcomeKind==BarKind.Problem?ReasonMs:outcomeKind==BarKind.Done?DoneMs:SaidMs);
    }
    const string DidWords="opened|closed|clicked|copied|inserted|moved|switched|pressed|typed|turned|muted|unmuted|paused|resumed|played|saved|added|removed|deleted|renamed|minimized|maximized|restored|scrolled|"+
        "selected|started|created|cleared|filled|drafted|enabled|disabled|canceled|cancelled|increased|lowered|raised|connected|disconnected|locked|unlocked|finished|completed|sent|set|put|brought";
    // Replies that Godview gives only after it read the clipboard back itself. Anything else needs proof.
    static readonly string[] ReadBack=["Copied.","Copied the text at your pointer.","Copied your words."];
    // A doubt is lower case inside a sentence. "Opened Still Life." is a name.
    static string Start(string text)=>text.Length<2 || char.IsUpper(text[1])?text:char.ToLowerInvariant(text[0])+text[1..];
    const string Doubts=@"\b(?:[Cc]ouldn't|can't|cannot|could not|didn't|did not|won't|wasn't|were not|isn't|is not|aren't|unable|not (?:yet|sure|found|available|installed|confirmed|verified)|failed|unavailable|may (?:have|be|not)|might|timed out|took too long|but|however|nothing|unknown|still|empty|already)\b|\b\d+ of \d+\b";
    internal static (BarKind,string)? Ending(string answer,bool proven=false){
        answer=answer.Trim();
        if(answer.Length==0 || answer.EndsWith('?') || answer.EndsWith('…'))return null;
        string[] parts=Regex.Split(answer,@"(?<=[.!?…])\s+|\n+").Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
        static string Plain(string text)=>text.Replace('’','\'');
        string first=parts[0];
        bool did=first.Length<=90 && Regex.IsMatch(first,@"(?i)^(?:I )?(?:done|"+DidWords+@")\b");
        bool under=Regex.IsMatch(first,@"(?i)^(?:opening|searching|showing|playing|going|starting|closing|switching|setting)\b") && first.Length<=40 && first.Split(' ').Length<=6;
        // The doubt is the news, wherever it stands in the answer.
        if(did || under){
            string? doubt=parts.FirstOrDefault(x=>Regex.IsMatch(Start(Plain(x)),Doubts));
            if(doubt!=null)return (BarKind.Problem,Doubt(doubt));
            if(did && (proven || ReadBack.Contains(answer)))return (BarKind.Done,"Done");
            return (BarKind.Said,Regex.IsMatch(first,@"(?i)^done\b")?"Windows got the command":first.TrimEnd('.'));
        }
        if(Regex.IsMatch(Plain(first),@"(?i)^(?:stopped\b|no action|(?:changed )?nothing\b)|\b(?:couldn't|can't|cannot|didn't|won't|wasn't|isn't|unable|not (?:sure|found|available|installed)|failed|unavailable|may have|timed out|took too long)\b"))
            return (BarKind.Problem,first.TrimEnd('.'));
        return proven?(BarKind.Done,"Done"):null; // An answer to a question. The reply itself shows it.
    }
    // "Clicked Save, but nothing visible changed" is too long for the bar. Its second half matters.
    static string Doubt(string sentence){
        sentence=sentence.TrimEnd('.');
        var turn=Regex.Match(sentence,@"(?i),? \b(?:but|however)\b,? (.+)$");
        if(!turn.Success || sentence.Length<=36)return sentence;
        string rest=turn.Groups[1].Value;
        return char.ToUpperInvariant(rest[0])+rest[1..];
    }
    /// <summary>Words that must not show on a screen others may see. Stricter than the rule for captions.</summary>
    internal static bool Private(string text)=>Regex.IsMatch(text,
        @"(?i)\b(?:my|the|your|his|her|our|their) (?:\w+ )?(?:pin|code|passcode|cvv|cvc)\b|\b(?:passcode|passphrase|cvv|cvc)\b|\b(?:pin|code)\b.*\d|"+
        @"(?:\d[ -]?){6,}|(?:\b(?:zero|oh|one|two|three|four|five|six|seven|eight|nine)\b[\s,-]*){4,}");
    internal void Why(HearReason why,string? said,long now){
        // Uncertain words are often wrong, and often not the person's. The bar says so and doesn't quote them.
        if(why is HearReason.Unsure or HearReason.NoWords or HearReason.ReadingsDiffer or HearReason.CheckFailed or HearReason.NotSpeech or HearReason.TooShort)said=null;
        // A cough or a video in the room is not news. It shows briefly, and not again for a while.
        bool ambient=string.IsNullOrWhiteSpace(said) && why is (HearReason.NotSpeech or HearReason.TooShort or HearReason.SoundedLikeMe);
        if(ambient && (now-ambientAt<AmbientEveryMs || now<reasonUntil || now<outcomeUntil))return;
        if(ambient)ambientAt=now;
        reason=Text(why);heard=(said??"").Trim();
        reasonKind=why==HearReason.AlreadyDoing?BarKind.Working:BarKind.Problem;
        reasonUntil=now+(why==HearReason.AlreadyDoing?2000:ambient?AmbientMs:ReasonMs);
        words="";outcomeUntil=0;
    }
    /// <summary>The words behind the last reason, for the line under the bar.</summary>
    internal string? Heard=>heard.Length==0?null:"I heard “"+(heard.Length>70?heard[..69].TrimEnd()+"…":heard)+"”";
    /// <summary>A setting to change, not a failed request. It waits for a quiet moment and returns only after a while.</summary>
    internal bool Loud(long now){
        if(loudWaits || now-loudAt<LoudEveryMs)return false;
        return loudWaits=true;
    }
    internal bool ShowsLoud(long now)=>now<loudUntil;
    bool LoudNow(long now){
        if(loudWaits){loudWaits=false;loudAt=now;loudUntil=now+ReasonMs;}
        return now<loudUntil;
    }
    internal void Say(BarKind kind,string title,long now,int ms){(outcomeKind,outcome)=(kind,title);outcomeUntil=now+ms;reasonUntil=0;}
    internal void Clear(){words=doing=heard="";reasonUntil=outcomeUntil=loudUntil=0;}

    internal BarView? Show(BarNow now,string? setup){
        bool open=now.Live && !now.Standby || now.Mode==1;
        // Speaking, a question that waits, and standby keep their own title. No reason covers a question.
        if(now.Mode is 3 or 4)return null;
        if(now.Time<reasonUntil)return new(reasonKind,reason,false);
        if(now.Standby)return null;
        if(open && words!="" && now.Time-wordsAt<WordsMs)return new(BarKind.Listening,words,true,true,Edits);
        if(now.Mode==2 && doingSince<0)doingSince=now.Time;
        if(now.Mode==2)return new(BarKind.Working,now.AiStarting?"My AI is starting":doing==""?"Doing it":doing,false);
        if(now.Time<outcomeUntil)return new(outcomeKind,outcome,open);
        bool starting=now.Live && now.Health is ("Starting mic" or "Getting ready");
        if(open && !starting && LoudNow(now.Time))return new(BarKind.Problem,Text(HearReason.TooLoud),true);
        if(open){
            // Words said now wait for the speech model, so this is no problem.
            if(starting)return new(BarKind.Setup,"Getting ready",false);
            string? trouble=now.Live?now.Health switch{"Mic stalled"=>"The microphone stopped","Low input" when now.Time-spokeAt>=ProvenMs=>"No sound from the microphone",_=>null}:null;
            if(trouble!=null)return new(BarKind.Problem,trouble,false);
            return setup==null?new(BarKind.Listening,"Listening",true):new(BarKind.Setup,setup,true);
        }
        return setup==null?null:new(BarKind.Setup,setup,false);
    }
    static string Lower(string text){
        string first=text.Split(' ')[0];
        return text.Length==0 || first=="I" || first.StartsWith("I’") || first.StartsWith("I'") || first.Skip(1).Any(char.IsUpper)?text:char.ToLowerInvariant(text[0])+text[1..];
    }
    /// <summary>The newest words stay in view. Older ones leave at the front.</summary>
    internal static string Tail(string text,double room,Func<string,double> width){
        if(width(text)<=room)return text;
        for(int at=text.IndexOf(' ');at>=0;at=text.IndexOf(' ',at+1))
            if(width("…"+text[(at+1)..])<=room)return "…"+text[(at+1)..];
        return text;
    }
}

// Four bars that follow the voice. They rise quickly and fall slowly.
internal sealed class HearMeter
{
    internal const double Rest=.2;
    double level;long at=-1,movedAt=-1;
    /// <summary>Nothing moved for a second. The timer may run slower until a sound comes.</summary>
    internal bool Resting(long now)=>movedAt<0 || now-movedAt>1000;
    float input;
    internal readonly double[] Bars=[Rest,Rest,Rest,Rest];
    /// <summary>Called from the microphone thread.</summary>
    internal void Offer(float value)=>System.Threading.Volatile.Write(ref input,float.IsFinite(value)?Math.Clamp(value,0,1):0);
    internal void Reset(){Offer(0);level=0;at=-1;Array.Fill(Bars,Rest);}
    /// <summary>Returns false when nothing moved enough to be seen.</summary>
    internal bool Step(long now){
        double seconds=at<0?.033:Math.Clamp((now-at)/1000d,0,.25);at=now;
        double to=System.Threading.Volatile.Read(ref input);
        level+=(to-level)*(1-Math.Exp(-seconds/(to>level?.05:.18)));
        bool moved=false;
        for(int i=0;i<Bars.Length;i++){
            double next=Rest+(1-Rest)*Math.Min(1,level*(.95+.28*Math.Sin(now/(83d+i*29)+i*2.1)));
            if(Math.Abs(next-Bars[i])<.03 && !(level<.01 && Bars[i]!=Rest))continue;
            if(level<.01)next=Rest;
            moved|=next!=Bars[i];Bars[i]=next;
        }
        if(moved)movedAt=now;
        return moved;
    }
}

// Size, speed and time left for the AI model download.
internal sealed class SetupTally(IReadOnlyList<long> steps)
{
    readonly Dictionary<string,long> files=new();
    readonly Queue<(long At,long Done)> recent=new();
    int step;
    internal long Total=>steps.Sum();
    internal long Done{get;private set;}
    internal double Speed{get;private set;}
    internal bool Checking{get;private set;}
    // "2/3 · 4B · Downloading model-4B.gguf · 1,234 / 2,381 MiB". Separators differ by country.
    static readonly Regex line=new(@"^(\d+)/\d+ · .+? · (\S.*?)(?: (\S+))? · ([\d\p{Zs}.,'’]+) / ([\d\p{Zs}.,'’]+) MiB$",RegexOptions.CultureInvariant);
    // The faster downloader counts a whole step and measures its own speed:
    // "3/3 · 27B · Downloading · 2.10 of 14.07 GB · 8.0 MB/s · about 25 min left".
    static readonly Regex whole=new(@"^\d+/\d+ · .+? · (\w+)[^·]* · ([\d.]+) of [\d.]+ (GB|MB)(?: · ([\d.]+) MB/s)?",RegexOptions.CultureInvariant);
    double told;
    internal void Read(string message,long now){
        var place=Regex.Match(message,@"^(\d+)/(\d+) · ");
        if(!place.Success)return;
        int next=Math.Clamp(int.Parse(place.Groups[1].Value)-1,0,steps.Count-1);
        if(next!=step){step=next;files.Clear();}
        told=0;
        var m=whole.Match(message);
        if(m.Success){
            Checking=m.Groups[1].Value=="Verifying";
            if(!Checking)files[""]=(long)(Number(m.Groups[2].Value)*(m.Groups[3].Value=="GB"?1e9:1e6));
            told=m.Groups[4].Success?Number(m.Groups[4].Value)*1e6:0;
        }else if((m=line.Match(message)).Success){
            static long MiB(string text)=>long.TryParse(string.Concat(text.Where(char.IsAsciiDigit)),out long n)?n*1048576:0;
            long done=MiB(m.Groups[4].Value),total=MiB(m.Groups[5].Value);
            // A file is only checked once all of it is here.
            Checking=m.Groups[2].Value.StartsWith("Verifying",StringComparison.Ordinal);
            files[m.Groups[3].Value]=Checking?total:done;
        }
        static double Number(string text)=>double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out double n)?n:0;
        Note(steps.Take(step).Sum()+Math.Min(steps[step],files.Values.Sum()),now);
    }
    internal void Note(long done,long now){
        Done=Math.Clamp(done,0,Total);
        if(Checking || recent.Count>0 && Done<recent.Last().Done)recent.Clear();
        recent.Enqueue((now,Done));
        while(recent.Count>2 && now-recent.Peek().At>8000)recent.Dequeue();
        var first=recent.Peek();
        Speed=now-first.At>=1000?(Done-first.Done)*1000d/(now-first.At):recent.Count<2?0:Speed;
    }
    internal string Title=>Checking && Done>=Total?"Checking my AI model":"Setting up my AI: "+Percent(Done,Total)+"%";
    internal string Line=>Describe(Done,Total,Checking?0:told>0?told:Speed,Checking);
    internal static int Percent(long done,long total)=>total<=0?0:(int)Math.Min(99,done*100/total);
    internal static string Describe(long done,long total,double speed,bool checking){
        string size=$"{done/1e9:F1} of {total/1e9:F1} GB";
        if(checking)return size+", checking the files";
        if(speed<20000)return size+", waiting for the server";
        string pace=speed>=1e6?$"{speed/1e6:F0} MB/s":$"{speed/1e3:F0} KB/s";
        double minutes=(total-done)/speed/60;
        string left=minutes<1?"under a minute left":minutes<90?$"{Math.Ceiling(minutes):F0} min left":$"about {Math.Round(minutes/60):F0} hours left";
        return $"{size}, {pace}, {left}";
    }
}
