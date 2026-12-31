using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Dispatcher-owned. A queued final must carry the key that produced its decode.
internal sealed class SpeechDraft(string key,Task<string> text,CancellationTokenSource source):IDisposable{
    internal Task<string> Text=>text;
    // The careful reading is a whole list of presses. The live reader only catches up after that.
    internal bool WholeList;
    internal bool Matches(string revisedKey)=>key==revisedKey;

    internal static SpeechDraft? Take(ref SpeechDraft? slot){
        var current=slot;
        slot=null;
        return current;
    }

    // A consumed preview may have started a matching local intent forecast.
    // Releasing its decoder must not revoke that forecast.
    internal void Release()=>source.Dispose();

    public void Dispose(){
        try{source.Cancel();}
        finally{source.Dispose();}
    }
}

// HandleWords temporarily owns the shared fields while it starts an older final.
internal readonly record struct SpeechPartial(string Words,SpeechDraft? Draft){
    internal void Restore(ref string heard,ref SpeechDraft? slot,bool sameSession){
        SpeechDraft.Take(ref slot)?.Dispose();
        if(sameSession){
            heard=Words;
            slot=Draft;
        }else Draft?.Dispose();
    }
}
