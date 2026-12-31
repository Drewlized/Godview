using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Dispatcher-owned. A queued final must carry the key that produced its decode.
internal sealed class SpeechDraft(string key,Task<string> text,CancellationTokenSource source):IDisposable{
    internal Task<string> Text=>text;
    internal bool Matches(string revisedKey)=>key==revisedKey;
    /// <summary>
    /// It was read in a real pause, and a new sound from the person ends it. The quick reader writes its last words
    /// up to a second after they were said, so other words from it don't mean that something was added.
    /// </summary>
    internal bool FromPause{get;init;}
    /// <summary>The early reading has everything that the quick reader heard up to the end. If in doubt it is false, and the whole sound is read.</summary>
    internal static bool Covers(string early,string live){
        string[] a=Words(early),b=Words(live);
        if(a.Length==0)return false;
        if(b.Length==0)return true;
        string x=string.Concat(a),y=string.Concat(b);
        return (a.Length>=b.Length || CloseName.Alike(a[^1],b[^1])>=.5) && x.Length>=y.Length-2 ||
            CloseName.Alike(x[^Math.Min(6,x.Length)..],y[^Math.Min(6,y.Length)..])>=.6;
    }
    static string[] Words(string text)=>Regex.Split(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+").Where(w=>w.Length>0).ToArray();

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
