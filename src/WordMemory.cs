using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace DrewOrbit;

// What Windows read in a part of a picture, kept for the next time somebody asks about exactly the same pixels.
// One different pixel gives another key, so an answer can never belong to an older picture. Memory only.
internal sealed class WordMemory<T> where T:class{
    internal const int Most=32;
    readonly object gate=new();
    readonly Dictionary<string,(Task<T> Words,long Used)> kept=new();
    long turn;
    int epoch;

    internal static string Key(ReadOnlySpan<byte> digest,string how)=>how+" "+Convert.ToHexString(digest);
    internal int Count{get{lock(gate)return kept.Count;}}
    internal void Clear(){lock(gate){epoch++;kept.Clear();}}

    // Also a reading that is still going on. Waiting for it is shorter than starting the same one again.
    internal Task<T>? Find(string key){
        lock(gate){
            if(!kept.TryGetValue(key,out var found))return null;
            if(found.Words.IsFaulted || found.Words.IsCanceled){kept.Remove(key);return null;}
            kept[key]=(found.Words,++turn);
            return found.Words;
        }
    }
    internal Task<T> Keep(string key,Func<Task<T>> read){
        int started;
        lock(gate)started=epoch;
        if(Find(key) is {} known)return known;
        var words=read();
        lock(gate){
            // Cleared meanwhile: whoever asked still gets the words, but nothing is kept.
            if(started!=epoch || kept.ContainsKey(key))return words;
            if(kept.Count>=Most){
                string? oldest=null;long least=long.MaxValue;
                foreach(var (name,entry) in kept)if(entry.Used<least){least=entry.Used;oldest=name;}
                if(oldest!=null)kept.Remove(oldest);
            }
            kept[key]=(words,++turn);
        }
        return words;
    }
}
