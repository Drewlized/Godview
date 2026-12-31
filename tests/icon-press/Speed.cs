using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Where the time goes from the end of a request to the press, step by step, before and after the steps ran side by side.
// The model is made up and answers after a fixed time, so only the rest is measured here.
public partial class Popup{
    static readonly bool Timed=Environment.GetEnvironmentVariable("ICON_SPEED")=="1";
    async Task TimeRequests(Func<string,Task<(string Answer,string Asked,string Pressed,long Ms)>> request){
        var all=new Dictionary<(string Goal,bool Together),List<(long Ms,string Step)[]>>();
        var goals=new[]{("click Preview","preview"),("click Library","library"),("click the moon icon","moon"),("click the rocket icon","")};
        foreach(var (goal,_) in goals)await request(goal); // The first time loads code and fills the made-up model.
        for(int round=0;round<6;round++)foreach(bool together in round%2==0?new[]{false,true}:[true,false])foreach(var (goal,wanted) in goals){
            SmallIcon.Together=together;
            var steps=new List<(long,string)>();long start=Environment.TickCount64;
            Took.Listener=step=>{lock(steps)steps.Add((Environment.TickCount64-start,step));};
            var r=await request(goal);Took.Listener=null;
            string[] log;lock(turnLog)log=turnLog.ToArray();
            foreach(string line in log){
                var parts=line.Split(' ',3);long at=long.Parse(parts[0][..^2]);
                if(at>=start)steps.Add((at-start,parts[2]));
            }
            if(r.Pressed!=wanted || r.Asked!="")IconPress.Check(false,goal+(together?" together":" one by one"),$"pressed «{r.Pressed}», asked «{r.Asked}», {r.Answer}");
            steps.Add((r.Ms,"answered"));
            if(!all.TryGetValue((goal,together),out var list))all[(goal,together)]=list=[];
            list.Add(steps.OrderBy(s=>s.Item1).ToArray());
        }
        SmallIcon.Together=true;
        foreach(var (goal,_) in goals)foreach(bool together in new[]{false,true}){
            Console.WriteLine($"== {goal} · {(together?"side by side":"one after another")}, middle of {all[(goal,together)].Count}");
            var runs=all[(goal,together)];long last=0;
            foreach(var step in runs.SelectMany(r=>r.Select(s=>s.Step).Distinct()).GroupBy(s=>s).Where(g=>g.Count()*2>runs.Count)
                .Select(g=>(g.Key,At:Middle(runs.Where(r=>r.Any(s=>s.Step==g.Key)).Select(r=>r.First(s=>s.Step==g.Key).Ms)))).OrderBy(s=>s.At)){
                Console.WriteLine($"  {step.At,5} ms  +{step.At-last,-5} {step.Key}");last=step.At;}
        }
        IconPress.Check(true,"Every timed request pressed what it should");
        static long Middle(IEnumerable<long> of){var a=of.Order().ToArray();return a[a.Length/2];}
    }
}
