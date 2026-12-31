using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Dispatcher-owned. A queued final must carry the key that produced its decode.
internal sealed class SpeechDraft(string key,Task<string> text,CancellationTokenSource source):IDisposable{
    internal Task<string> Text=>text;
    // The careful reading is a whole list of presses. The live reader only catches up after that.
    internal bool WholeList;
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
        // A no, a wait or an addition that only the quick reader has came after the pause, however alike the rest is.
        if(b.Where(After.Contains).GroupBy(w=>w).Any(g=>g.Count()>a.Count(w=>w==g.Key)))return false;
        // The last careful word stands earlier in the quick reading, so other words follow it, or it was said twice.
        // Written in two parts ("Wi-Fi", "note pad") it is looked for as one.
        string whole=a[^1],pair=a.Length>1?a[^2]+a[^1]:whole;
        int Said(string[] all)=>all.Count(w=>CloseName.Alike(w,whole)>=.8 || CloseName.Alike(w,pair)>=.8);
        bool ends=CloseName.Alike(b[^1],whole)>=.8 || CloseName.Alike(b[^1],pair)>=.8;
        if(Said(b[..^1])>0 && !ends || Said(b)>Math.Max(1,Said(a)))return false;
        string x=string.Concat(a),y=string.Concat(b);
        return (a.Length>=b.Length || CloseName.Alike(a[^1],b[^1])>=.5) && x.Length>=y.Length-2 ||
            CloseName.Alike(x[^Math.Min(6,x.Length)..],y[^Math.Min(6,y.Length)..])>=.6;
    }
    static readonly System.Collections.Generic.HashSet<string> After=[.."no don nope nah not dont never nevermind wait stop cancel hold actually instead sorry yet later without except only unless until then and also too but or if".Split(' ')];
    static string[] Words(string text)=>Regex.Split(Regex.Replace(text.ToLowerInvariant(),@"n\s*['’]\s*t\b"," not"),@"[^\p{L}\p{N}]+").Where(w=>w.Length>0).ToArray();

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
