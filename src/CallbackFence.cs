using System;
using System.Runtime.CompilerServices;
using System.Threading;
namespace DrewOrbit;
partial class Popup {
    // The single Feed reader stamps events before dispatch. Do not infer identity from text.
    long callbackSequence, lastDelivery;
    // An individual device attempt can end while the live session stays open.
    CancellationToken captureInput;
    long holdRevision;
    readonly record struct Delivery(long Sequence,int Epoch,CancellationTokenSource? Owner);
    Delivery StampDelivery()=>new(Interlocked.Increment(ref callbackSequence),
        Volatile.Read(ref speechEpoch),Volatile.Read(ref session));
    bool CurrentStream(CancellationToken token)=>
        !token.IsCancellationRequested && (check || !token.CanBeCanceled || (live!=null && !live.IsCancellationRequested && (live.Token==token || captureInput==token)));
    bool AcceptDelivery(Delivery stamp,CancellationToken token){
        if(!CurrentStream(token) || stamp.Sequence<=lastDelivery || stamp.Epoch!=speechEpoch ||
           stamp.Owner!=session || stamp.Owner?.IsCancellationRequested==true)return false;
        lastDelivery=stamp.Sequence;
        return true;
    }
    void DeliverWords(Delivery stamp,string words,bool final,float[] samples,CancellationToken token){
        if(AcceptDelivery(stamp,token))OnWords(words,final,samples,token);
    }
    // Feed creates one fresh array per endpoint. Weak keys avoid retaining the audio.
    sealed class EndpointReceipt { public CancellationToken Stream; }
    readonly ConditionalWeakTable<float[],EndpointReceipt> receipts=new();
    bool ReplayedFinal(float[] samples,CancellationToken token){
        if(samples.Length==0 || !token.CanBeCanceled || check)return false;
        var receipt=receipts.GetOrCreateValue(samples);
        if(receipt.Stream==token)return true;
        receipt.Stream=token;
        return false;
    }
    bool StillOwned(CancellationTokenSource? owner,int epoch,CancellationToken token)=>
        epoch==speechEpoch && CurrentStream(token) &&
        (owner==null || (session==owner && !owner.IsCancellationRequested));
}
