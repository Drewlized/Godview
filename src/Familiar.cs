using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Whether GODVIEW knows this app or website. Only lists that the code already has. Nothing is recorded.</summary>
internal static class Familiar
{
    internal static bool Knows(string process,string title,string address)
    {
        process=process.ToLowerInvariant();
        var ids=SkillApps.InFront(process,title,address);
        // Knowing the browser says nothing about the page in it.
        return SkillApps.Browsers.Contains(process)?ids.Any(id=>SkillApps.Find(id)?.Site!=null):ids.Length>0 || SecondCheck.KnowsProgram(process);
    }
}

/// <summary>What the second look saw. Unsure means that it did not finish or could not read.</summary>
internal enum Sight { Same, Moved, Another, Gone, Unsure }
/// <summary>One control in a reading, in screen pixels.</summary>
internal readonly record struct Spot(string Kind,string Name,double X,double Y,double Width,double Height);

/// <summary>
/// A second look at a control that the model chose, before it is pressed in an app that GODVIEW does not know.
/// It allows nothing. Every rule, question and check of a press still follows. Off unless ORBIT_LOOK_TWICE=1.
/// </summary>
internal static class LookTwice
{
    internal static readonly bool On=Environment.GetEnvironmentVariable("ORBIT_LOOK_TWICE")=="1";
    internal const int MostMs=400;

    /// <summary>Only for a control the model picked from a reading that is seconds old by now.</summary>
    internal static bool Needed(bool chosen,string act,string value,Func<bool> familiar)=>
        chosen && act is "click" or "double" or "right" && value.Length>0 && !familiar();

    /// <param name="before">How many controls had this name and kind when the model chose. A pair it already saw is no change.</param>
    internal static Sight Compare(Spot chosen,int before,IEnumerable<Spot> now)
    {
        var fits=now.Where(s=>s.Kind==chosen.Kind && s.Name==chosen.Name).Distinct().ToArray();
        if(fits.Length==0)return Sight.Gone; // Also when it has another name now.
        if(!fits.Any(s=>Near(s.X,chosen.X) && Near(s.Y,chosen.Y) && Near(s.Width,chosen.Width) && Near(s.Height,chosen.Height)))return Sight.Moved;
        return fits.Length>Math.Max(1,before)?Sight.Another:Sight.Same;
    }
    static bool Near(double a,double b)=>Math.Abs(a-b)<=1;

    static int reading;
    /// <summary>
    /// Runs one reading and waits for it at most this long. A call into another app can't be cut short, so a stuck
    /// one is left behind. While it is stuck no other starts, so they can't pile up.
    /// </summary>
    internal static async Task<Sight> Within(Func<Sight> read,int ms,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(Interlocked.CompareExchange(ref reading,1,0)!=0)return Sight.Unsure;
        var work=Task.Run(()=>{try{return read();}finally{Volatile.Write(ref reading,0);}},CancellationToken.None);
        try{return await work.WaitAsync(TimeSpan.FromMilliseconds(ms),token);}
        catch(TimeoutException){return Sight.Unsure;}
    }

    /// <summary>
    /// Looks, and plans again once when the screen is not what the plan was made for. A second difference ends the step.
    /// Unsure goes on: the checks at the press itself still demand the same control with the same name in the same place.
    /// </summary>
    /// <param name="look">Null when this step needs no second look.</param>
    internal static async Task<(T Plan,string? Stop)> Check<T>(T plan,Func<T,Task<Sight?>> look,Func<Task<T>> again,CancellationToken token)
    {
        for(bool first=true;;first=false){
            token.ThrowIfCancellationRequested();
            var seen=await look(plan);
            token.ThrowIfCancellationRequested();
            if(seen is null or Sight.Same or Sight.Unsure)return (plan,null);
            if(!first)return (plan,seen==Sight.Another?
                "There is more than one control with that name now, so I pressed nothing. Say “show numbers” to choose.":
                "This screen keeps changing, so I pressed nothing. Ask again when it is still.");
            plan=await again();
        }
    }
}
