using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;

/// <summary>What the reader made of one stretch of sound. Without times, sentences are never read again together.</summary>
internal readonly record struct Reading(string Text,string[] Tokens,float[] Times);
internal enum DictationEnd{None,Stop,Request}

// One dictation. Sound goes in, the text that should be in the box comes out. The whole text is worked out
// again after every sentence, so whoever types only has to make the box match it.
// It lives in memory only and is gone when the dictation ends.
internal sealed class Dictation(string behind,Func<float[],Reading> read,Func<string,bool>? addressed=null,Func<string,bool>? halts=null)
{
    const int Rate=16000,Longest=28*Rate,Roll=12*Rate;
    const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    string before=behind;
    /// <summary>A single message was written. Only a correction of it is still for the box.</summary>
    internal bool OnlyCorrections;
    string done="";readonly List<int> marks=new(); // What no longer changes, and where each thing said in it began.
    string doc="";List<int> docMarks=new();
    // The sound since then. It is read again with every new sentence, so that a pause isn't taken for a full stop.
    readonly List<float> run=new();readonly List<double> parts=new();
    readonly Queue<string> waiting=new(); // Sentences that ended but are not read yet, as they were shown.
    string[] earlier=[],agreed=[];string live="";
    readonly object gate=new();
    /// <summary>What should be in the box, behind the text that was there.</summary>
    internal string Text{get{lock(gate)return doc+string.Concat(waiting)+live;}}
    /// <summary>Only the sentences that were read to their end.</summary>
    internal string Finished{get{lock(gate)return doc;}}
    /// <summary>How often the person changed something said before.</summary>
    internal int Fixes{get;private set;}
    /// <summary>What the person wants to hear. Asking takes it away.</summary>
    internal string? ReadBack(){lock(gate){string? t=back;back=null;return t;}}
    string? back;
    /// <summary>The next sentence takes the place of this one.</summary>
    internal bool Asks{get{lock(gate)return place!=null;}}
    (int From,int To)? place;
    // The last sentence that was changed on request, for "put it back": what stood there, and what is around it now.
    (string Front,string Old,string New,string Next)? was;int since;
    void Swap(int from,int to,string fresh){
        string old=done[from..to];Put(from,to,fresh);int end=from+fresh.Length;
        was=(done[..from],old,fresh,done[end..Math.Min(done.Length,end+40)]);since=0;
    }
    void Put(int from,int to,string fresh){
        done=done[..from]+fresh+done[to..];int moved=fresh.Length-(to-from);
        for(int i=marks.Count-1;i>=0;i--)if(marks[i]>=to && marks[i]>from)marks[i]+=moved;else if(marks[i]>from)marks.RemoveAt(i);
        marks.RemoveAll(x=>x>done.Length);
    }
    /// <summary>What is being said now was no text.</summary>
    internal void Drop(){lock(gate){live="";earlier=agreed=[];}}

    // ---- While somebody talks -------------------------------------------------------------------------------
    /// <summary>The sentence so far. A word is shown when two readings in a row agree about it.</summary>
    internal void Hear(string said){
        lock(gate){
            var now=said.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            int same=0;while(same<now.Length && same<earlier.Length && Bare(now[same])==Bare(earlier[same]))same++;
            earlier=now;
            // Never take back a shown word only because the next reading is shorter or unsure.
            if(same<agreed.Length && agreed.Take(same).Select(Bare).SequenceEqual(now.Take(same).Select(Bare)) && now.Length<=agreed.Length)return;
            agreed=now[..same];
            live=Shown(agreed);
        }
    }
    string Shown(string[] agreed){
        int keep=agreed.Length-Held(agreed);
        if(keep<=0)return "";
        var w=DictationText.Spoken(DictationText.Clean(agreed.Take(keep).Select(x=>new SpokenWord(x,0))));
        if(w.Count==0)return "";
        string text=DictationText.Join(w,Tail(doc+string.Concat(waiting)));
        return text.TrimEnd(',','.','?','!',';',':');
    }
    static string Bare(string w)=>new SpokenWord(w,0).Bare;
    static readonly Regex opening=new(@"^(?:no|wait|sorry|oh)\b(?: (?:no|wait|sorry|i|i meant?\b.*|make\b.*|at|on)?)?$|^(?:no|wait|sorry|oh)\b.*\bi mea|^make$|^(?:make (?:that|it|this)|split|join|break (?:that|it)|capitali[sz]e|(?:scratch|delete|undo|strike|erase|remove) (?:the|that|my) last|put a|add an?)(?: \w+){0,3}$|^(?:scratch|delete|undo|strike|stop|end|finish|quit|send|submit|press|hit|cancel|okay|ok|and|please|now)(?: \w+){0,2}$|^(?:god ?view|hey|orbit)\b",Any);
    // How many of the last words wait, because they may become a command, a longer number or a filler.
    static int Held(string[] w){
        string all=string.Join(' ',w.Select(Bare));
        if(opening.IsMatch(all) || DictationSentences.Opens(all))return w.Length;
        int held=0;
        for(int i=w.Length-1;i>=0;i--){
            string b=Bare(w[i]);
            if(DictationText.IsNumber(b) || b is "um" or "uh" or "ah" or "and" && held>0 || b is "dot" or "underscore" or "point" or "dollars" && held==0){held=w.Length-i;continue;}
            break;
        }
        // "… scratch", "… new", "… stop", "… no, I": the next word decides.
        for(int k=Math.Min(4,w.Length);k>held;k--){
            string tail=string.Join(' ',w[^k..].Select(Bare));
            bool fresh=k==w.Length || w[^(k+1)][^1] is '.' or '?' or '!' or ',';
            if(Regex.IsMatch(tail,@"^(?:new|new lines?|new paragraphs?|question|exclamation|full|open|close|comma|period|colon|semicolon)$",Any) || fresh && opening.IsMatch(tail))return k;
        }
        return held;
    }
    /// <summary>The sentence ended. What was shown of it stays until it is read.</summary>
    internal void Ended(){lock(gate){waiting.Enqueue(live);live="";earlier=agreed=[];}}
    /// <summary>What ended was not for the box, such as GODVIEW's own voice.</summary>
    internal void Skip(){lock(gate){waiting.TryDequeue(out _);}}

    // ---- A finished sentence --------------------------------------------------------------------------------
    static readonly Regex stop=new(@"^(?:(?:okay|ok|please|and|now|alright|all right|god ?view),? )*(?:(?:stop|end|finish|quit)(?: the| my)? (?:writing|typing|dictating|dictation|taking notes)|stop|stop it|stop that|stop here|i['’]?m done (?:writing|typing|dictating)|done (?:writing|typing|dictating))(?: now| here| please| god ?view)*$",Any);
    static readonly Regex send=new(@"^(?:(?:okay|ok|please|and|now|then) )*(?:send (?:it|that|this|(?:the|this|that|my) (?:message|e-?mail|reply|text|chat|answer))|send|submit(?: it)?|(?:press|hit) (?:enter|send|return)|post it)(?: now| please)*$",Any);
    static readonly Regex scratch=new(@"^(?:no )?(?:scratch|delete|undo|strike|erase|remove) (?:that|this)(?: please| last (?:part|sentence|bit))?$|^(?:scratch|delete|undo|strike|erase|remove) (?:the|that) last (?:part|sentence|bit|line)$",Any);
    // "I meant it", "I meant every word" and "I meant to call you" change nothing.
    const string NoSwap=@"(?!(?:it|well|every\w*|what)\b|to (?!(?:the|an?|my|your|say)\b|(?-i:\p{Lu})))";
    static readonly Regex meant=new(@"^(?:(?:oh|no|wait|sorry|oops|actually)[, ]+)*i mean?t(?: to say)?[, ]+"+NoSwap+@"(?<new>.+)$|^(?:(?:oh|no|wait|sorry|oops)[, ]+)+(?:i mean[, ]+|make (?:it|that)[, ]+|i['’]?m in[, ]+(?=(?:(?:at|on|in) )?[^ ]+$))?(?<unsure>.+)$",Any);
    internal static bool IsCorrection(string text)=>Plain(text) is var p && (scratch.IsMatch(p) || DictationEdit.Is(p) || Regex.IsMatch(p,@"^(?:(?:oh|no|wait|sorry|oops|actually) )*i meant (?:to say )?"+NoSwap,Any));
    /// <summary>The quick reader often hears "I meant" as "I mean" or "I'm in". The careful one decides.</summary>
    internal static bool MayCorrect(string text)=>Plain(text) is var p && p.Split(' ').Length<=14 && (IsCorrection(p) || Regex.IsMatch(p,@"^(?:oh|no|know|now|not|wait|sorry|oops|actually|scratch|i mean|i meant|make (?:it|that))\b",Any));
    /// <summary>The careful words so far, and behind them what only the quick reader has yet. Null when they don't fit together.</summary>
    internal static string? GoOn(string[] exact,string quick){
        var q=quick.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(exact.Length==0)return quick;
        for(int back=1;back<=Math.Min(3,exact.Length);back++){
            string end=Bare(exact[^back]);int near=exact.Length-back;
            var at=Enumerable.Range(0,q.Length).Where(i=>Math.Abs(i-near)<=6 && string.Equals(Bare(q[i]),end,StringComparison.OrdinalIgnoreCase)).OrderBy(i=>Math.Abs(i-near)).ToArray();
            if(at.Length>0)return at[0]+back>=q.Length?null:string.Join(' ',exact.Concat(q[(at[0]+back)..]));
        }
        return null;
    }
    static string Plain(string s)=>Regex.Replace(s.Trim(DictationText.Marks),@"[.,!?;:]+(?=\s|$)","").Trim();

    /// <summary>Reads one finished sentence and works out the text again. Not for the window's own thread.</summary>
    internal DictationEnd Finish(float[] sound,string quick=""){
        var end=Take(sound,quick);
        lock(gate){
            waiting.TryDequeue(out _);
            // What is being said now was fitted to the old text.
            if(live!="")live=Shown(agreed);
        }
        return end;
    }
    DictationEnd Take(float[] sound,string quick){
        var r=read(sound);var said=DictationText.Words(r.Text,r.Tokens,r.Times);
        string plain=Plain(string.Join(' ',said.Select(x=>x.Text)));
        if(DictationText.Clean(said).Count==0)return DictationEnd.None;
        // "No, I meant at seven" can come back as "No, I'm in at seven". When the quick reader heard the correction, that counts.
        if(!IsCorrection(plain) && Regex.Match(plain,@"^(?:(?:oh|no|wait|sorry),? )+i(?:(?:['’]m| am) in| met| mint| ment)\b",Any) is {Success:true} odd && Regex.IsMatch(quick,odd.Value.Contains(' '+"m",StringComparison.OrdinalIgnoreCase)?@"\bI(?: MEANT?|['’]?M IN| AM IN)\b":@"\bI MEANT?\b",Any)){
            var fixedWords=Regex.Replace(string.Join(' ',said.Select(x=>x.Text)),@"\bi(?:(?:['’]m| am) in| met| mint| ment)\b","I meant",Any);
            r=new(fixedWords,[],[]);said=DictationText.Words(fixedWords,[],[]);plain=Plain(fixedWords);
        }
        if(OnlyCorrections && !IsCorrection(plain))return DictationEnd.Request;
        if(stop.IsMatch(plain))return DictationEnd.Stop;
        if(send.IsMatch(plain) || addressed?.Invoke(plain)==true)return DictationEnd.Request;
        if(halts?.Invoke(plain)==true)return DictationEnd.Stop;
        if(scratch.IsMatch(plain)){Fixes++;Commit(double.MaxValue);lock(gate){string all=done;Scratch(ref done,marks);if(all.StartsWith(done,StringComparison.Ordinal)){was=(done,all[done.Length..],"","");since=0;}Show();}return DictationEnd.None;}
        if(place is {} open){
            lock(gate)place=null;
            if(DictationSentences.Leaves(plain))return DictationEnd.None;
            if(DictationSentences.Other(done,plain) is {} meant){lock(gate)place=meant;return DictationEnd.None;}
            if(DictationSentences.Deletes(plain) && open.To<=done.Length){
                int from=open.From,to=open.To;if(to<done.Length && done[to]==' ')to++;else while(from>0 && done[from-1]==' ')from--;
                Fixes++;lock(gate){Swap(from,to,"");Show();}return DictationEnd.None;
            }
            if(!DictationEdit.Is(plain) && DictationSentences.Read(done,plain)==null && open.To<=done.Length){
                Fixes++;lock(gate){Swap(open.From,open.To,DictationSentences.Written(string.Join(' ',said.Select(x=>x.Text)),done[open.From..open.To]));Show();}
                return DictationEnd.None;
            }
        }
        if(was is {} last && DictationSentences.Returns(plain)){
            Commit(double.MaxValue);
            if(done.StartsWith(last.Front+last.New+last.Next,StringComparison.Ordinal)){
                Fixes++;was=null;lock(gate){Put(last.Front.Length,last.Front.Length+last.New.Length,last.Old);Show();}return DictationEnd.None;
            }
        }
        // It is asked for right after the change. Later on "put it back" is ordinary text again.
        if(++since>2)was=null;
        if(DictationSentences.Read(doc,plain) is {} aloud){lock(gate)back=aloud;return DictationEnd.None;}
        if(DictationSentences.Change(doc,string.Join(' ',said.Select(x=>x.Text)),plain)!=null){
            Commit(double.MaxValue);
            // The text is settled now and may read a little differently, so look for the place again.
            if(DictationSentences.Change(done,string.Join(' ',said.Select(x=>x.Text)),plain) is {} there)
                lock(gate){if(there.New==null)place=(there.From,there.To);else{Fixes++;Swap(there.From,there.To,there.New);Show();}}
            return DictationEnd.None;
        }
        if(DictationEdit.Is(plain)){
            Fixes++;Commit(double.MaxValue);
            lock(gate){done=DictationEdit.Apply(done,plain);marks.RemoveAll(x=>x>=done.Length);Show();}
            return DictationEnd.None;
        }
        bool alone=r.Times.Length==0;
        double start=0;sound=Trim(sound);
        if(run.Count>0 && !alone && run.Count+sound.Length<=Longest && !StartsCorrection(plain)){
            var joined=new float[run.Count+sound.Length];run.CopyTo(joined);sound.CopyTo(joined,run.Count);
            var both=read(joined);var all=DictationText.Words(both.Text,both.Tokens,both.Times);
            // The long reading sometimes swallows a part. Then the two short ones stand.
            int heard=lastSaid+said.Count;
            if(all.Count>=heard*.85 && all.Count<=heard*1.15+2 && !Swallows(current.Concat(said),all)){start=run.Count/(double)Rate;said=Ends(all,current.Concat(said).ToArray());}
            else Commit(double.MaxValue);
        }else Commit(double.MaxValue);
        if(start==0){run.Clear();parts.Clear();}
        parts.Add(start);run.AddRange(sound);current=said;lastSaid=said.Count;
        var (text,at,ended,changed)=Write(current,double.MaxValue);
        lock(gate){doc=text;docMarks=at;}
        if(changed && !ended)Fixes++;
        if(changed || alone)Commit(double.MaxValue);
        else if(run.Count>Roll)Commit(RollAt());
        return ended?DictationEnd.Stop:DictationEnd.None;
    }
    // Two words or more in a row that only the short readings have, with nothing in their place.
    internal static bool Swallows(IEnumerable<SpokenWord> apart,IEnumerable<SpokenWord> joined){
        string[] a=DictationText.Clean(apart).Select(x=>x.Bare).ToArray(),b=DictationText.Clean(joined).Select(x=>x.Bare).ToArray();
        var most=new int[a.Length+1,b.Length+1];
        for(int i=a.Length-1;i>=0;i--)for(int j=b.Length-1;j>=0;j--)most[i,j]=string.Equals(a[i],b[j],StringComparison.OrdinalIgnoreCase)?most[i+1,j+1]+1:Math.Max(most[i+1,j],most[i,j+1]);
        for(int i=0,j=0;i<a.Length || j<b.Length;){
            int gone=0,came=0;
            while((i<a.Length || j<b.Length) && !(i<a.Length && j<b.Length && string.Equals(a[i],b[j],StringComparison.OrdinalIgnoreCase)))
                if(j>=b.Length || i<a.Length && most[i+1,j]>=most[i,j+1]){i++;gone++;}else{j++;came++;}
            if(gone-came>=2)return true;
            i++;j++;
        }
        return false;
    }
    // Where two sentences are joined, the quiet behind a word can sound like an "s": "everyones" for "everyone". The
    // sentence read alone doesn't have that, so there it is right.
    static List<SpokenWord> Ends(List<SpokenWord> joined,SpokenWord[] alone){
        for(int i=0,k=0;i<joined.Count && k<alone.Length;i++,k++){
            string a=joined[i].Bare;bool Near(int at)=>at<alone.Length && (alone[at].Bare.Equals(a,StringComparison.OrdinalIgnoreCase) || More(a,alone[at].Bare));
            int at=new[]{k,k+1,k-1,k+2}.FirstOrDefault(x=>x>=0 && Near(x),-1);if(at<0)continue;
            k=at;string b=alone[k].Bare;
            if(More(a,b))joined[i]=joined[i] with{Text=Regex.Replace(joined[i].Text,b.Length<a.Length && a!=b[..^1]+"us"?@"s(?=\W*$)":@"us(?=\W*$)",b.Length<a.Length && a!=b[..^1]+"us"?"":"a",Any)};
        }
        return joined;
    }
    static bool More(string joined,string alone)=>alone.Length>2 && joined.Length>2 && char.IsLetter(alone[^1]) && (joined.Equals(alone+"s",StringComparison.OrdinalIgnoreCase) || joined.Equals(alone[..^1]+"us",StringComparison.OrdinalIgnoreCase) && alone.EndsWith('a'));
    // The quiet around a sentence, down to a breath. Long pauses make the reader end sentences that go on.
    internal static int Breath=1600;
    static float[] Trim(float[] s){
        const int n=320;int blocks=s.Length/n;if(blocks<10)return s;
        var e=new double[blocks];for(int i=0;i<blocks;i++){double x=0;for(int k=i*n;k<(i+1)*n;k++)x+=s[k]*s[k];e[i]=Math.Sqrt(x/n);}
        double edge=Math.Max(e.Max()*.03,.0008);int a=0,b=blocks;
        while(a<b && e[a]<edge)a++;while(b>a && e[b-1]<edge)b--;
        return a>=b?s:s[Math.Max(0,a*n-Breath/2)..Math.Min(s.Length,b*n+Breath/2)];
    }
    List<SpokenWord> current=new();int lastSaid;
    /// <summary>Words that came with the request itself.</summary>
    internal void Add(string text){
        parts.Clear();parts.Add(0);
        var (now,at,_,_)=Write(DictationText.Words(text,[],[]),double.MaxValue);
        lock(gate){done=now;marks.Clear();marks.AddRange(at);parts.Clear();Show();}
    }
    /// <summary>The box was found only now. What was said so far is fitted to the text in it.</summary>
    internal void Place(string behind){
        lock(gate){
            before=behind;if(behind.Length==0)return;
            string Fit(string t)=>t.Length==0 || t[0]=='\n'?t:DictationText.Join([new(t.Split(' ')[0],0)],Tail(""))+(t.Contains(' ')?t[t.IndexOf(' ')..]:"");
            int was=done.Length;done=Fit(done);for(int i=0;i<marks.Count;i++)if(marks[i]>0)marks[i]+=done.Length-was;
            was=doc.Length;doc=Fit(doc);for(int i=0;i<docMarks.Count;i++)if(docMarks[i]>0)docMarks[i]+=doc.Length-was;
        }
    }
    static bool StartsCorrection(string plain)=>Regex.IsMatch(plain,@"^(?:(?:oh|no|wait|sorry|oops|actually) )*i mean?t ",Any);
    void Show(){doc=done;docMarks=new(marks);}

    // The last sentence end that already has words behind it. Everything up to there is settled.
    double RollAt(){
        for(int i=current.Count-2;i>0;i--)if(current[i].Ends && current[i+1].At>current[i].At+.2)return current[i+1].At;
        return run.Count>Longest*3/4?double.MaxValue:0;
    }
    void Commit(double until){
        if(run.Count==0 || until<=0)return;
        var (text,at,_,_)=Write(current,until);
        lock(gate){done=text;marks.Clear();marks.AddRange(at);}
        if(until==double.MaxValue){run.Clear();parts.Clear();current=new();lastSaid=0;lock(gate)Show();return;}
        double from=current.Last(x=>x.At<until).At+.12;int cut=Quietest((int)(from*Rate),(int)(until*Rate));
        run.RemoveRange(0,cut);double moved=cut/(double)Rate;
        current=current.Where(x=>x.At>=until).Select(x=>x with{At=x.At-moved}).ToList();lastSaid=current.Count;
        var left=parts.Select(p=>p-moved).ToList();parts.Clear();
        parts.Add(Math.Max(left.Where(p=>p<=0).DefaultIfEmpty(0).Max(),0));parts.AddRange(left.Where(p=>p>0));
        seam=true;
    }
    bool seam; // The run begins in the middle of something said, so its start is no new thing to take back.
    int Quietest(int a,int b){
        a=Math.Clamp(a,0,run.Count);b=Math.Clamp(b,a,run.Count);int best=(a+b)/2;double least=double.MaxValue;
        for(int i=a;i+320<=b;i+=160){double e=0;for(int k=i;k<i+320;k++)e+=run[k]*run[k];if(e<least){least=e;best=i+160;}}
        return best;
    }

    // ---- Words to text --------------------------------------------------------------------------------------
    string Tail(string text){string all=before+text;return all.Length>300?all[^300..]:all;}
    (string Text,List<int> Marks,bool Ended,bool Changed) Write(List<SpokenWord> said,double until){
        string text=done;var at=new List<int>(marks);bool ended=false,changed=false;int part=0;
        if(seam && parts.Count>0 && at.Count>0)part=1;
        var stretch=new List<SpokenWord>();
        void Put(){
            var w=DictationText.Spoken(DictationText.Clean(stretch));stretch.Clear();
            for(int i=0;i<w.Count;){
                while(part<parts.Count && w[i].At>=parts[part]-.05){if(at.Count==0 || at[^1]!=text.Length)at.Add(text.Length);part++;}
                int n=i+1;while(n<w.Count && !(part<parts.Count && w[n].At>=parts[part]-.05))n++;
                text+=DictationText.Join(w[i..n],Tail(text));i=n;
            }
        }
        for(int i=0;i<said.Count && said[i].At<until;i++){
            bool fresh=i==0 || said[i-1].Ends || said[i-1].Text.EndsWith(',') || parts.Any(p=>p>0 && Math.Abs(said[i].At-p)<.6 && said[i-1].At<p);
            int stopAt=i;while(stopAt<said.Count && !said[stopAt].Ends)stopAt++; // The end of this sentence.
            int close=i;while(close<said.Count && !said[close].Ends && !said[close].Text.EndsWith(','))close++;
            if(fresh){
                string to(int last)=>Plain(string.Join(' ',said.Skip(i).Take(last-i+1).Select(x=>x.Text)));
                int last=Math.Min(close,said.Count-1);
                if(last-i<4 && scratch.IsMatch(to(last))){Put();Scratch(ref text,at);changed=true;i=last;continue;}
                if(last-i<9 && DictationEdit.Is(to(last))){Put();text=DictationEdit.Apply(text,to(last));at.RemoveAll(x=>x>=text.Length);changed=true;i=last;continue;}
                if(i>0 && last==said.Count-1 && last-i<5 && to(last)!="stop" && stop.IsMatch(to(last))){Put();ended=true;changed=true;break;}
                int full=Math.Min(stopAt,said.Count-1);
                if(full-i<16 && DictationEdit.MayExchange(to(full))){
                    string prior=text;var priorAt=new List<int>(at);var keep=new List<SpokenWord>(stretch);int priorPart=part;Put();
                    if(DictationEdit.Exchange(text,to(full)) is {} other){
                        text=other;at.RemoveAll(x=>x>text.Length);changed=true;i=full;while(part<parts.Count && parts[part]<=said[i].At)part++;
                        continue;
                    }
                    text=prior;at=priorAt;stretch=keep;part=priorPart;
                }
                if(meant.Match(to(full)) is {Success:true} m){
                    bool sure=m.Groups["new"].Success;string raw=sure?m.Groups["new"].Value:m.Groups["unsure"].Value;
                    if(raw.Split(' ').Length<=(sure?12:4)){
                        // Spoken numbers in the correction are written the same way as in the text.
                        string fresher=DictationText.Join(DictationText.Clean(raw.Split(' ').Select(x=>new SpokenWord(x,0))),"x,").Trim();
                        // An address is said in words, and "at" alone doesn't tell that it is one.
                        if(text.Contains('@') && Regex.IsMatch(fresher,@"^\S+ at [\w-]+(?:\.[\w-]+)+$",Any))fresher=Regex.Replace(fresher," at ","@",Any);
                        fresher+=(full<said.Count && said[full].Ends?said[full].Text[^1..]:"");
                        string prior=text;var priorAt=new List<int>(at);var keep=new List<SpokenWord>(stretch);int priorPart=part;Put();
                        if(Correction.Apply(text,fresher,sure) is {} better){
                            text=better;at.RemoveAll(x=>x>text.Length);changed=true;i=full;while(part<parts.Count && parts[part]<=said[i].At)part++;
                            continue;
                        }
                        // Not a correction after all. Take the words as they are.
                        text=prior;at=priorAt;stretch=keep;part=priorPart;
                    }
                }
            }
            stretch.Add(said[i]);
        }
        Put();
        return (Letter(text,at),at,ended,changed);
    }
    // "Dear Anna" and "Kind regards" on a line of their own have a comma behind them.
    static readonly Regex greeting=new(@"(?<=^|\n)(?:(?:dear|hi|hello|hey|good (?:morning|afternoon|evening))(?: (?:mr|mrs|ms|dr|prof)\.)?(?: [^\s,.!?]+){1,4}|(?<=\n)(?:sincerely|(?:kind|best|warm|kindest) regards|regards|best wishes|best|all the best|yours(?: truly| sincerely| faithfully)?|(?:many )?thanks|thank you|cheers|love|take care)(?=\.?\n\S))\.?(?=\n)",Any);
    string Letter(string text,List<int> at){
        if(!text.Contains('\n'))return text;
        for(int from=0;greeting.Match(text,from) is {Success:true} m;){
            from=m.Index+m.Length;
            if(m.Index==0 && before.Length>0 && !before.EndsWith('\n'))continue;
            bool dot=m.Value[^1]=='.';text=text[..(dot?from-1:from)]+","+text[from..];
            if(!dot)for(int i=0;i<at.Count;i++)if(at[i]>=from)at[i]++;
        }
        return text;
    }
    // Takes back the last thing said, or only its last sentence. Never more than this dictation wrote.
    internal static void Scratch(ref string text,List<int> marks){
        string body=text.TrimEnd(' ');
        while(marks.Count>0 && marks[^1]>=body.Length)marks.RemoveAt(marks.Count-1);
        if(body.Length==0){text="";return;}
        int from=marks.Count>0?marks[^1]:0;
        var m=Regex.Matches(body[..^1],@"[.?!](?=\s)|\n");
        if(!body.EndsWith('\n') && m.Count>0 && m[^1].Index+1>from)from=m[^1].Index+1;
        text=body[..from];if(marks.Count>0 && marks[^1]>=text.Length)marks.RemoveAt(marks.Count-1);
    }
}

// "No, I meant Tuesday": finds what the new words stand for. Only in what was dictated, near the end.
internal static class Correction
{
    static readonly string[] days=["monday","tuesday","wednesday","thursday","friday","saturday","sunday","today","tomorrow","tonight"];
    static readonly string[] months=["january","february","march","april","may","june","july","august","september","october","november","december"];
    static readonly HashSet<string> small=[.."a an the at on in to for with by from of and or about after before until around my your our his her their".Split(' ')];
    // Words that begin a sentence and are no names.
    static readonly HashSet<string> starts=[.."i you he she it we they there here this that these those who what when where why how which whose if because so but then also maybe perhaps please yes no not never always all some many most every each one two three both nobody everybody everyone someone something nothing thanks thank hello hi hey dear good great sorry sure okay ok well now today tomorrow yesterday tonight just only even still again first second last next another other let don't can could will would should may might must do does did is are was were have has had am be being come go get give take make see tell ask call send bring put keep try look check buy open close write read meet wait stop start use work".Split(' ')];
    static string Kind(string word,bool first){
        string b=word.Trim(DictationText.Marks);string l=b.ToLowerInvariant().Replace("’s","").Replace("'s","");
        if(days.Contains(l))return "day";
        if(months.Contains(l) && (l is not ("may" or "march") || char.IsUpper(b[0])))return "month";
        if(b.Contains('@'))return "mail";
        if(DictationText.IsNumber(l) || Regex.IsMatch(l,@"^\d"))return "number";
        if(l is "noon" or "midnight")return "number";
        if(b.Length>1 && char.IsUpper(b[0]) && !first && l is not ("i'm" or "i'll" or "i've" or "i'd"))return "name";
        return "";
    }
    internal static string? Apply(string text,string said,bool sure){
        string body=text.TrimEnd();if(body.Length==0)return null;
        if(!sure && body.EndsWith('?'))return null; // "Is it Monday? No, Tuesday." is what they wanted written.
        var w=Regex.Matches(body,@"\S+").ToArray();int least=Math.Max(0,w.Length-(sure?40:14));
        bool First(int i)=>i==0 || body[..w[i].Index].TrimEnd(' ')is var b && (b.EndsWith('.')||b.EndsWith('?')||b.EndsWith('!')||b.EndsWith('\n'));
        if(!sure)for(int i=w.Length-1;i>least;i--)if(First(i)){least=i;break;} // Only the last sentence.
        var add=said.Trim().Trim('.',',','!','?').Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(add.Length==0)return null;
        string B(int i)=>w[i].Value.Trim(DictationText.Marks).ToLowerInvariant();
        string A(int i)=>add[i].Trim(DictationText.Marks).ToLowerInvariant();
        string Swap(int from,int to){
            // The marks behind the old words stay. A sentence that began large still does.
            string tail=w[to].Value[w[to].Value.TrimEnd(DictationText.Marks).Length..],lead=w[from].Value[..(w[from].Value.Length-w[from].Value.TrimStart('“','(','"').Length)];
            if(to==w.Length-1 && tail is "" or "," && Regex.Match(said.TrimEnd(),@"[.!?]$") is {Success:true} end)tail=end.Value;
            string now=string.Join(' ',add);if(First(from))now=DictationText.Upper(now);
            return body[..w[from].Index]+lead+now+tail+body[(w[to].Index+w[to].Length)..];
        }
        // "Saturday at seven" for "6:30 on Friday": the day takes the place of the day, and the time that of the time.
        if(Enumerable.Range(0,add.Length).Where(k=>!small.Contains(A(k))).Select(k=>(Word:add[k],Kind:Kind(add[k],false))).ToArray() is {Length:>1} each
            && each.All(x=>x.Kind is "day" or "month" or "number" or "mail") && each.Select(x=>x.Kind).Distinct().Count()==each.Length){
            var spots=each.Select(x=>(x.Word,At:Enumerable.Range(least,w.Length-least).LastOrDefault(i=>Kind(w[i].Value,First(i))==x.Kind,-1))).OrderByDescending(x=>x.At).ToArray();
            if(spots.All(x=>x.At>=0)){
                string all=body;
                foreach(var (word,i) in spots){string old=w[i].Value.Trim(DictationText.Marks);int from=w[i].Index+w[i].Value.IndexOf(old,StringComparison.Ordinal);all=all[..from]+(First(i)?DictationText.Upper(word):word).Trim(DictationText.Marks)+all[(from+old.Length)..];}
                return all;
            }
        }
        for(int k=0;k<add.Length;k++){
            string kind=Kind(add[k],k==0 && add.Length>1);
            if(kind=="" || kind=="name" && !sure)continue;
            for(int i=w.Length-1;i>=least;i--){
                if(Kind(w[i].Value,First(i))!=kind && !(kind=="name" && First(i) && char.IsUpper(w[i].Value[0]) && !small.Contains(B(i)) && (add.Length==1 && w.Length-i<=1 || sure && !starts.Contains(B(i).Split('\'','’')[0]) && !w[(i+1)..].Any(x=>First(x.Index==0?0:Array.IndexOf(w,x))))))continue;
                // "555-2017. No, I meant 2019" is about the end of the number.
                if(kind=="number" && Regex.Match(w[i].Value.TrimEnd(DictationText.Marks),@"^(.*\d-)(\d+)$") is {Success:true} parts && Regex.IsMatch(A(k),@"^\d+$") && A(k).Length==parts.Groups[2].Length)add[k]=parts.Groups[1].Value+A(k);
                int from=i,left=k;
                // "4 5 6 2" stands for the whole row of digits.
                if(kind=="number" && k==0 && add.Length>1 && Enumerable.Range(0,add.Length).All(x=>Regex.IsMatch(A(x),@"^\d$")) && i-add.Length+1>=least && Enumerable.Range(i-add.Length+1,add.Length).All(x=>Regex.IsMatch(B(x),@"^\d$")))return Swap(i-add.Length+1,i);
                while(left>0 && from>0 && (A(left-1)==B(from-1) || small.Contains(A(left-1)) && small.Contains(B(from-1)))){left--;from--;}
                if(left>0){ // Words that weren't there: "in March" for "April" keeps only what fits.
                    if(add.Take(left).All(x=>small.Contains(x.ToLowerInvariant())))add=add[left..];
                    else if(!sure)return null;
                }
                int to=i,right=k-left+1;
                // The rest of the new words replaces as many old ones only when they are the same kind of thing.
                while(right<add.Length && to+1<w.Length && w[to].Value.TrimEnd(DictationText.Marks)==w[to].Value && (A(right)==B(to+1) || Kind(add[right],false) is var q && q!="" && q==Kind(w[to+1].Value,First(to+1)))){right++;to++;}
                if(kind=="name")while(from>least && to==i && add.Length>1 && Kind(w[from-1].Value,First(from-1))=="name" && w[from-1].Value.TrimEnd(DictationText.Marks)==w[from-1].Value)from--;
                return Swap(from,to);
            }
        }
        if(!sure)return null;
        // The same first word: "the soup" for "the salad".
        for(int i=w.Length-1;i>=Math.Max(least,w.Length-12);i--)if(add.Length>1 && B(i)==A(0)){
            int to=add.Length>=w.Length-i?w.Length-1:i+add.Length-1;
            return Swap(i,to);
        }
        // Words that sound alike: "affect" for "effect".
        if(add.Length==1){
            int best=-1;double most=.55;
            for(int i=w.Length-1;i>=Math.Max(least,w.Length-12);i--){double near=CloseName.Near(A(0),B(i));if(near>most){most=near;best=i;}}
            if(best>=0)return Swap(best,best);
        }
        return add.Length<=6?Swap(Math.Max(least,w.Length-add.Length),w.Length-1):null;
    }
}

// How a dictation begins.
internal static class DictationStart
{
    const RegexOptions Any=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Lead=@"^(?:(?:please|okay|ok|now|and|so|hey|alright|can you|could you|would you|will you|i want you to|i['’]d like you to|i want to|i['’]d like to|let me|let['’]?s)[, ]+)*";
    static readonly Regex open=new(Lead+@"(?:(?:start|begin|do|turn on|switch on|take) (?:a |the |my |some )?(?:dictating|dictation|dictation mode|writing|typing|writing down)|(?:dictate|dictation|dictation mode))(?: now| here| please| for me| in here| in(?:to)? (?:this|the) (?:box|field|text box|window|document|note))*(?:$|[.!?]+$|[.:,!?]+\s+(?<rest>.+)$)",Any|RegexOptions.Singleline);
    static readonly Regex down=new(Lead+@"(?:(?:write|take|type|jot|note) (?:this|the following|that) down|put this down (?:in writing|as text)|(?:write|type|note) (?:down )?(?:what|everything|whatever) (?:i say|i['’]?m saying|i am saying|i tell you|i['’]?m going to say)|(?:write|type) (?:this|the following|down the following)(?=\s*(?:[:.,]|$)))(?: now| here| please| for me)*(?:$|[.!?]+$|[.:,!?]*\s+(?<rest>.+)$)",Any|RegexOptions.Singleline);
    static readonly Regex reply=new(Lead+@"(?<verb>answer|reply to|respond to|tell|write(?: back)?(?: to)?|text|message) (?<who>him|her|them)(?: back)?(?<link>,? that|,? saying|,? to say)?(?<link>[:,])? (?<rest>.+)$",Any|RegexOptions.Singleline);

    /// <summary>Null when it doesn't ask for dictation. Once is a single message, after which GODVIEW listens for requests again.</summary>
    internal static (string Text,bool Once,bool Sends)? Of(string q){
        q=q.Trim();
        if(open.Match(q) is {Success:true} a)return (a.Groups["rest"].Value.Trim(),false,false);
        if(down.Match(q) is {Success:true} d){
            string rest=d.Groups["rest"].Value.Trim();
            // "Take this down a notch" is no text. After "take" it needs a mark or a pause in front.
            if(rest!="" && Regex.IsMatch(q,Lead+@"take [\w ]+? down(?: now| here| please| for me)* [^.:,!?\s]",Any))return null;
            // "Write this down in my notes" names a place. That is another job.
            return Regex.IsMatch(rest,@"^(?:in|into|on|onto|to|as|for|somewhere|and (?:send|save|open))\b",Any)?null:(rest,false,false);
        }
        if(reply.Match(q) is {Success:true} r){
            string rest=r.Groups["rest"].Value.Trim(),who=r.Groups["who"].Value.ToLowerInvariant();
            if(Regex.IsMatch(rest,@"^(?:to|about|how|when|where|why|what|who|if|whether|on|in|via|with|an? |the |something|anything|this|it)\b|\b(?:(?:and|then)(?: then)? (?:then )?(?:send|press|hit|click|open|submit|close)|(?:press|hit) (?:enter|send|return)|on (?:whatsapp|slack|discord|teams|messenger|instagram|telegram))\b",Any))return null;
            if(Regex.IsMatch(rest,@"^(?:(?:very|more|really|a bit|a little) )?(?:now|again|later|soon|please|back|off|apart|down|all|both|first|last|next|only|too|instead|here|there|today|tonight|tomorrow|nice|short|formal|polite|friendly|(?!(?:absolutely|definitely|probably|certainly|exactly|totally|really|hopefully|sadly|unfortunately|possibly|clearly|obviously|actually)\b)\w+ly)(?: (?:and \w+ly|now|please|for me|of them|too))*[.!?]*$",Any))return null;
            // "Write her name" and "tell her mother" are about something of hers.
            if(who=="her" && !r.Groups["link"].Success && !Regex.IsMatch(rest,@"^(?:i|we|you|he|she|they|it|there|that|my|our|yes|yeah|no|okay|ok|sure|sorry|thanks|thank|hi|hello|hey|happy|good|congrat\w*|please|see|can|could|do|don['’]?t|are|is|will|let|come|call|great|nice|well|maybe|not|never|just)(?:['’]\w+)?\b",Any))return null;
            return (Toward(rest,who),true,!Regex.IsMatch(r.Groups["verb"].Value,@"^(?:write|answer)",Any));
        }
        return null;
    }
    // "Tell him that he can come" is written to him: "You can come".
    static string Toward(string text,string who){
        var (he,his,him)=who switch{"him"=>("he","his","him"),"her"=>("she","her","her"),_=>("they","their","them")};
        string Say(string s,string pattern,string to)=>Regex.Replace(s,pattern,to,Any);
        text=Say(text,$@"\b{he}['’]s\b",text.Contains("been")?"you've":"you're");text=Say(text,$@"\b{he} is\b","you are");text=Say(text,$@"\b{he} was\b","you were");text=Say(text,$@"\b{he} has\b","you have");
        text=Say(text,$@"\b{he}['’](re|ll|ve|d)\b","you'$1");text=Say(text,$@"\b{he}\b","you");
        if(who=="her")return Say(Say(text,@"\bher\b(?=\s+(?!(?:tonight|today|tomorrow|yesterday|now|later|soon|again|back|at|on|in|to|by|for|with|from|about|after|before|when|if|and|or|but|so|that|up|off|out|over|there|here|the|an?|as|because|while|until|this|next|every|please)\b)[a-z])","your"),@"\bher\b","you");
        return Say(Say(text,$@"\b{his}\b","your"),$@"\b{him}\b","you");
    }
}
