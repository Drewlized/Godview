using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DrewOrbit;

/// <summary>What was asked fits another moment, so it is not carried out without asking.</summary>
internal sealed class LateRequestException(string why):Exception(why+", so I stopped before the next step.")
{
    internal string Why=>why;
}

/// <summary>Knows how long the PC slept since the words of a request. "Close this" from last night must not close
/// what is in front this morning. One for each window, and every action of a request asks it.</summary>
internal sealed class RequestMoment(Func<long> asleepMs)
{
    internal const long StillFresh=60_000;
    internal const string Slept="The PC slept in between";
    // The readings are of the time that the PC has slept since Windows started. None: there is no request.
    const long None=-1;
    readonly Dictionary<int,long> heard=new();
    long hearing=None,turn=None;
    int stepped;

    /// <summary>Words arrived for this sentence. Fresh: they are its first ones.</summary>
    internal void Hear(int id,bool fresh){
        if(!fresh && heard.ContainsKey(id))return;
        foreach(int old in heard.Keys.Where(x=>x<id-32 || x>id).ToArray())heard.Remove(old);
        long now=asleepMs();heard[id]=now;Volatile.Write(ref hearing,now);
    }
    /// <summary>A request begins. A typed one, or one whose words nobody noted, was asked just now.</summary>
    /// <param name="since">For a later part of a sentence: the moment of the part before it.</param>
    internal void Begin(int id,bool spoken,long? since=null){
        Volatile.Write(ref stepped,0);
        Volatile.Write(ref turn,since??(spoken && heard.Remove(id,out long at)?at:asleepMs()));
    }
    /// <summary>The person has just said that it goes on.</summary>
    internal void Renew(){if(Volatile.Read(ref turn)!=None)Volatile.Write(ref turn,asleepMs());}
    internal void End(){Volatile.Write(ref turn,None);Volatile.Write(ref hearing,None);}
    /// <summary>For the model, which may be asked before the sentence ends. Null when there is no request.</summary>
    internal long? At(bool running,bool listening)=>(running?Volatile.Read(ref turn):listening?Volatile.Read(ref hearing):None) is var at && at!=None?at:null;

    /// <summary>A step may already be done, so the request can't simply begin again.</summary>
    internal bool Stepped=>Volatile.Read(ref stepped)!=0;
    internal void Step()=>Volatile.Write(ref stepped,1);
    // Any thread.
    internal void Require(){
        long at=Volatile.Read(ref turn);
        if(at!=None && asleepMs()-at>StillFresh)throw new LateRequestException(Slept);
    }
}
