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
    static bool Remembers;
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
        await EarlyArrow();
        // The same request again, with the window as it was. The spot is checked each time, the model isn't asked again.
        typeof(Brain).GetProperty(nameof(Brain.ActiveModel))!.SetValue(brain,"4B"); // Nothing is remembered while no model is loaded.
        Remembers=true;SmallIcon.Forget();await request("click the moon icon");
        for(int i=0;i<3;i++){
            var r=await request("click the moon icon");
            IconPress.Check(r.Pressed=="moon" && r.Asked=="","The same icon again is pressed once",$"{r.Ms} ms");
        }
        Remembers=false;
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
    // The arrow that sets off early only shows a place. It must end where the click is, give way to another trip, and leave the mouse alone.
    static async Task EarlyArrow(){
        var h=Desktop.Target(0);var real=Desktop.PointerFeedback;var seen=new List<System.Drawing.Point>();
        Desktop.PointerFeedback=(p,_,_)=>{lock(seen)seen.Add(p);};
        System.Drawing.Point Last(){lock(seen)return seen.Count>0?seen[^1]:default;}
        try{
            var box=Desktop.BoundsForTest(h);System.Drawing.Point At(int x,int y)=>Desktop.ImagePoint(box,x,y);
            var mouse=System.Windows.Forms.Cursor.Position;
            Desktop.LeadPointer(h,300,300,default);await Task.Delay(150);
            var clock=Stopwatch.StartNew();Desktop.AnnounceIndependent(At(300,300),default);
            IconPress.Check(Last()==At(300,300),"The early arrow and the click's own trip end in one place",$"{Last()}, {clock.ElapsedMilliseconds} ms after the click was ready");
            Desktop.LeadPointer(h,700,300,default);await Task.Delay(100);
            Desktop.AnnounceIndependent(At(300,700),default);await Task.Delay(300);
            IconPress.Check(Last()==At(300,700),"A trip to another place ends the early one",$"{Last()}");
            using(var stop=new CancellationTokenSource()){
                Desktop.LeadPointer(h,800,800,stop.Token);await Task.Delay(100);stop.Cancel();await Task.Delay(60);
                int then;lock(seen)then=seen.Count;await Task.Delay(300);
                IconPress.Check(then==seen.Count && Last()!=At(800,800),"A stopped request stops the early arrow",$"{Last()}");
            }
            IconPress.Check(System.Windows.Forms.Cursor.Position==mouse,"The early arrow never moves the mouse",$"{System.Windows.Forms.Cursor.Position}");
        }finally{Desktop.PointerFeedback=real;}
    }
}
