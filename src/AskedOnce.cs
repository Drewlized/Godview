using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// The model answers the same question about exactly the same picture in the same words. So for a while it isn't asked again,
// for example when the same icon is pressed a second time. One different pixel is a new picture and a new question.
// Every check of the spot itself still runs for each click. Kept in memory only: a hash instead of the picture, and the short answer.
internal static partial class SmallIcon{
    const int Kept=300;const long KeptFor=10*60*1000;
    static readonly object askedLock=new();
    static readonly Dictionary<string,(string Answer,long At)> asked=new();
    internal static void Forget(){lock(askedLock)asked.Clear();}
    static async Task<string> AskOnce(Brain brain,string question,string? picture,string grammar,int tokens,CancellationToken token,string rules=""){
        if(!Together)return await brain.Short(question,picture,grammar,tokens,token,rules);
        // Another model size may answer differently, so it counts as another question.
        string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",brain.Profile,tokens,grammar,rules,question,picture))));
        lock(askedLock)if(asked.TryGetValue(key,out var known) && Environment.TickCount64-known.At<KeptFor)return known.Answer;
        string answer=await brain.Short(question,picture,grammar,tokens,token,rules);
        // An empty answer is a failure more often than an answer.
        if(answer.Trim().Length>0)lock(askedLock){
            if(asked.Count>=Kept)asked.Clear();
            asked[key]=(answer,Environment.TickCount64);
        }
        return answer;
    }
}
