using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
namespace DrewOrbit;
partial class Popup {
    // The single Feed reader stamps events before dispatch. Do not infer identity from text.
    long callbackSequence, lastDelivery;
    long holdRevision;
    readonly record struct Delivery(long Sequence,int Epoch,CancellationTokenSource? Owner);
    Delivery StampDelivery()=>new(Interlocked.Increment(ref callbackSequence),
        Volatile.Read(ref speechEpoch),Volatile.Read(ref session));
    bool CurrentStream(CancellationToken token)=>
        !token.IsCancellationRequested && (check || !token.CanBeCanceled || (live!=null && live.Token==token));
    bool AcceptDelivery(Delivery stamp,CancellationToken token){
        if(!CurrentStream(token) || stamp.Sequence<=lastDelivery || stamp.Epoch!=speechEpoch ||
           stamp.Owner!=session || stamp.Owner?.IsCancellationRequested==true)return false;
        lastDelivery=stamp.Sequence;
        return true;
    }
    // How long the words being handled had waited for the speech model.
    int late;bool halfWords;
    void DeliverWords(Delivery stamp,string words,bool final,float[] samples,CancellationToken token,int waited=0,bool half=false,long began=0){
        if(!AcceptDelivery(stamp,token) && !AcceptLate(stamp,words,final,token))return;
        // In a dictation the rest of a sentence is still text. It just can't end as a request.
        if(half && !Dictating){HalfSentence(words,final,samples,token);return;}
        if(final && waited>=300){
            // A busy PC can deliver words long after they were said. They can't answer a question that came later.
            DropLateWindowsAnswer(Now-waited);
            if(waited>5000 && possibleStop==null && WholeRequest(words) && AboutNow(words) && !WhilePointing(waited)){
                DropDraft();heard="";Flow(phrase,"late words about the screen skipped");
                Caption("I heard “"+words.Trim()+"” too late, so I skipped it.");return;
            }
        }
        late=waited;halfWords=half;
        try{
            if(final && samples.Length>0){var receipt=receipts.GetOrCreateValue(samples);receipt.Late=waited;receipt.Began=began;}
            bool taken=false;
            DropHush(words,final,ref taken);
            DropOwnLine(words,final,samples,token,ref taken);
            if(!taken)OnWords(words,final,samples,token);
        }finally{late=0;halfWords=false;}
    }
    // On a busy PC the oldest sound can go, and the cut can fall right after "Don't". So "Close this tab" is no request
    // here. A whole "stop" still stops, and a whole "no" still answers a question. Everything else says nothing.
    void HalfSentence(string words,bool final,float[] samples,CancellationToken token){
        if(final || words!="")onset.Known();
        if(voice.Language=="en" && Halts(words)){OnWords(words,final,Array.Empty<float>(),token);return;}
        if(!final)return;
        Flow(phrase,"half a sentence after a gap left out");
        // The quick reader may have missed a short "stop". It is only worth reading again when there is something to stop.
        if(samples.Length is >=3200 and <=64000 && (session!=null || mode==4))_=HalfStop(samples,token,speechEpoch,session,possibleStop);
        else if(StrongHold)ReleaseStopHold();
    }
    bool Halts(string words)=>StopWords(words) || mode==4 && OnlyRefuses(words) ||
        System.Text.RegularExpressions.Regex.IsMatch(Actions.CommandText(words),@"(?i)^(?:wait|hold on|stop talking|that's wrong|wrong one|(?:pause|hold) (?:the )?task|pause work)$");
    async Task HalfStop(float[] samples,CancellationToken token,int epoch,CancellationTokenSource? owner,TaskCompletionSource? held){
        try{
            string text=await Refine(samples,token);
            if(!StillOwned(owner,epoch,token))return;
            if(voice.Language!="en")text=TaskLanguage.Normalize(text,voice.Language);
            if(text!="" && Halts(text) && !IsEcho(text))OnWords(text,true,Array.Empty<float>(),token);
            else if(held!=null && possibleStop==held)ReleaseStopHold();
        }catch(OperationCanceledException){}
    }
    bool Waited(float[] samples)=>receipts.TryGetValue(samples,out var receipt) && receipt.Late>=300;
    // Where the pointer was while the speech model was loading, so "click this" means that place.
    readonly List<(long At,Desktop.Pointing? Point)> pointed=new();
    async Task FollowPointer(Task load,CancellationToken token){
        pointed.Clear();
        try{
            for(long end=Now+40000;!load.IsCompleted && Now<end && !token.IsCancellationRequested;await Task.Delay(100,token))
                pointed.Add((Now,Desktop.PointNow()));
        }catch(OperationCanceledException){}
    }
    // Known for the time that the model was loading.
    bool WhilePointing(int waited){long at=Now-waited;return pointed.Exists(x=>Math.Abs(x.At-at)<=500);}
    Desktop.Pointing? SpokenPoint(){
        if(late<300 || pointed.Count==0)return Desktop.PointNow();
        long at=Now-late;
        // A busy PC can also be late, long after the model was loaded. Then those places are old.
        var (then,point)=pointed.MinBy(x=>Math.Abs(x.At-at));
        return Math.Abs(then-at)<=500?point:Desktop.PointNow();
    }
    // A task started or ended while these words were on their way. A whole new request still counts.
    // An answer was meant for the other task, and after a stop or a typed request nothing older counts.
    // "Stop" counts for the task that runs now, because an earlier sentence started it.
    bool AcceptLate(Delivery stamp,string words,bool final,CancellationToken token){
        if(!CurrentStream(token) || stamp.Sequence<=lastDelivery || stamp.Epoch!=speechEpoch || stamp.Owner==session)return false;
        if(session!=null && StopWords(words)){lastDelivery=stamp.Sequence;Flow(phrase,"stop kept across a task change");return true;}
        if(!final || mode==4 || !WholeRequest(words))return false; // Never an answer to a newer question.
        lastDelivery=stamp.Sequence;
        // A question that came up after these words can't be answered by them.
        DropLateWindowsAnswer(long.MinValue);
        Flow(phrase,"request kept across a task change");
        return true;
    }
    // The task ended by itself while this sentence was read. A stop or a typed request changes speechEpoch, so then nothing counts.
    bool Outlived(ref CancellationTokenSource? owner,int epoch,CancellationToken token,string words,int id){
        if(owner==null || session==owner || epoch!=speechEpoch || !CurrentStream(token) || standby || mode==4 || StopWords(words))return false;
        var turn=SpokenRepair.Resolve(words,priorSpeech);
        if(WholeRequest(words) || turn.Kind is SpokenRepair.Kind.Rewritten or SpokenRepair.Kind.Replace && WholeRequest(turn.Text)){
            owner=mode==2?session:null;
            DropLateWindowsAnswer(long.MinValue); // It can't answer a question that came up after it.
            Flow(id,"request kept after its task ended");
            return true;
        }
        if(session==null && (HeardRequest.Refuses(words) || HeardRequest.RefusesInput(words)))Caption("The task had already ended, so I couldn’t take it back.");
        return false;
    }
    internal static bool WholeRequest(string words){
        string cmd=Actions.CommandText(words);
        return cmd.Trim().Contains(' ') && !StopWords(words) && WindowsControl.YesNo(cmd)==null && SpokenRepair.Resolve(words).Kind==SpokenRepair.Kind.Same &&
            !Regex.IsMatch(cmd,@"^(?:(?:pause|resume|hold|continue|cancel|stop|keep|wait|no|not|don['’]?t|do not|actually|instead|yes|yeah|ok|okay|the (?:first|second|third|fourth|last|other)|that|this)\b)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    partial void DropHush(string words,bool final,ref bool taken);
    partial void DropOwnLine(string words,bool final,float[] samples,CancellationToken token,ref bool taken);
    // Feed creates one fresh array per endpoint. Weak keys avoid retaining the audio.
    sealed class EndpointReceipt { public CancellationToken Stream; public bool OtherSound; public int Late; public long Began; }
    /// <summary>When the first sample of this sentence was heard, in TickCount64, or 0 when nobody noted it.</summary>
    long BeganAt(float[] samples)=>receipts.TryGetValue(samples,out var receipt)?receipt.Began:0;
    readonly ConditionalWeakTable<float[],EndpointReceipt> receipts=new();
    bool ReplayedFinal(float[] samples,CancellationToken token){
        if(samples.Length==0 || !token.CanBeCanceled || check)return false;
        var receipt=receipts.GetOrCreateValue(samples);
        if(receipt.Stream==token)return true;
        receipt.Stream=token;receipt.OtherSound=SoundWithin(samples,receipt.Late);
        return false;
    }
    bool StillOwned(CancellationTokenSource? owner,int epoch,CancellationToken token)=>
        epoch==speechEpoch && CurrentStream(token) &&
        (owner==null || (session==owner && !owner.IsCancellationRequested));
}
