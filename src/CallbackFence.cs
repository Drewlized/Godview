using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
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
    int late;
    void DeliverWords(Delivery stamp,string words,bool final,float[] samples,CancellationToken token,int waited=0){
        if(!AcceptDelivery(stamp,token))return;
        late=waited;
        try{
            if(final && samples.Length>0)receipts.GetOrCreateValue(samples).Late=waited;
            OnWords(words,final,samples,token);
        }finally{late=0;}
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
    Desktop.Pointing? SpokenPoint(){
        if(late<300 || pointed.Count==0)return Desktop.PointNow();
        long at=Now-late;
        return pointed.MinBy(x=>Math.Abs(x.At-at)).Point;
    }
    // Feed creates one fresh array per endpoint. Weak keys avoid retaining the audio.
    sealed class EndpointReceipt { public CancellationToken Stream; public bool OtherSound; public int Late; }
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
