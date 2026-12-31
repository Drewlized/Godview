using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// The model on this PC, asked before the sentence has ended. It never loads, wakes, moves or restarts a model, never counts as a fault and
// never holds a request up: when anything is not as it should be, nothing is asked. See AheadAnswers for what a request gets from it.
internal sealed partial class Brain
{
    internal readonly AheadAnswers Early=new();
    (int At,int Times) aheadFailed;
    // Only a model that is there already, on the card, and the one that the request would get.
    (HttpClient Http,int Seen,string Model)? Awake(string goal,bool picture){
        if(Health.Resting || OffCard || Profile=="Gaming")return null;
        string wanted=Suited(Available(SelectSize(goal,false,picture,false),size=>ModelSafety.Required(ModelSafety.Suffix(size)).All(ModelSafety.Present)));
        lock(lifecycle){
            if(!Ready || client is not {} http || placed.Card==null || wanted!=ActiveModel || EngineSlots.Count(wanted)==2)return null;
            if(aheadFailed.At!=generation)aheadFailed=(generation,0);
            return aheadFailed.Times>=2?null:(http,generation,wanted);
        }
    }
    bool Asking(int seen)=>Volatile.Read(ref asked)>0 && Volatile.Read(ref generation)==seen;

    /// <summary>One question exactly as Short or Plan would ask it. Null when the model isn't ready, failed or was needed elsewhere.</summary>
    /// <param name="shape">Null for a step of the planner.</param>
    internal async Task<string?> AskAhead(string rules,string prompt,string? picture,string goal,AnswerShape? shape,CancellationToken token)
    {
        if(Awake(goal,picture!=null) is not {} now)return null;
        string saved=shape==null && goal.Length>0?Memories?.Invoke(goal,true)??"":"";
        string preferences=Preferences==null?"":await Preferences.Read(false,true,picture!=null,token);
        token.ThrowIfCancellationRequested();
        var question=await Task.Run(()=>LocalQuestion(rules,saved.Length>0?WithSaved(prompt,saved):prompt,preferences,picture,now.Model,shape,false,false,false),token);
        return await Send(question,now.Http,now.Seen,shape!=null,token);
    }
    /// <summary>Only reads: the rules and the list or the picture that the next question begins with stay in the engine's place for it.</summary>
    internal async Task<bool> ReadAhead(string rules,string? picture,int slot,CancellationToken token)
    {
        if(Awake("",picture!=null) is not {} now)return false;
        var question=await Task.Run(()=>JsonSerializer.SerializeToUtf8Bytes(new {model="local",messages=new object[]{new {role="system",content=rules},BuildUserMessage(picture==null?"":"{","",picture)},
            id_slot=slot,temperature=0.0,max_tokens=1,stream=true}),token);
        // Its one letter is no answer to anything, and nobody asks this question again.
        return await Send(question,now.Http,now.Seen,true,token)!=null;
    }
    async Task<string?> Send(byte[] question,HttpClient http,int seen,bool partial,CancellationToken token)
    {
        bool broke=false,learned;lock(lifecycle)learned=lesson!=null;
        if(learned)question=EngineRest.WithLesson(question,false); // As the request itself will ask it: only the sorting uses the lesson.
        var answer=await Early.Ask(question,async stop=>{
            try{return await Complete(http,question,null,stop,partial:partial).ConfigureAwait(false);}
            catch(Exception e)when(!stop.IsCancellationRequested && e is not IncompleteReplyException){broke=true;throw;}
        },()=>Asking(seen),token);
        if(broke)lock(lifecycle)if(aheadFailed.At==seen)aheadFailed.Times++; // An engine that can't do it isn't asked again and again.
        return Volatile.Read(ref generation)==seen?answer:null;
    }
}
