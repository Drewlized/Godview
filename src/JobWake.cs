using System;
using System.Windows.Threading;

namespace DrewOrbit;

// Dispatcher-owned. A repeat that waits for a box, a window or a page goes on when that is gone.
public partial class Popup{
    // The question stays open meanwhile, so any words of the person come first.
    DispatcherTimer? jobWake;
    bool jobPeeking;
    int jobClear;
    long jobWakeUntil;
    const int JobWakeMinutes=5,JobCalmMs=2000,MostWakes=3;
    void WakeJob(ShownRun run){
        jobWake?.Stop();jobClear=0;
        if(!run.Blocked || run.Woke>=MostWakes)return;
        jobWakeUntil=Now+JobWakeMinutes*60000L;
        jobWake??=new(){Interval=TimeSpan.FromMilliseconds(500)};
        jobWake.Tick-=JobWakes;jobWake.Tick+=JobWakes;jobWake.Start();
    }
    // Only when nothing else goes on and the person's hands have been still for a while.
    bool JobCalm{
        get{
            if(modal || session!=null || mode is not (0 or 1) || Options.IsVisible || heard!="" || speakerPending!=0 || pendingTurns.Count>0)return false;
            try{return unchecked((uint)Environment.TickCount-Desktop.Measure().At)>=JobCalmMs && !Desktop.InputHeld();}
            catch(InputTakeoverException){return false;}
        }
    }
    async void JobWakes(object? sender,EventArgs e){
        if(windowsOpen.Job is not {Kind:JobQuestion.Run,Why:JobStop.Ready,Run:{Blocked:true} run} || Now>=windowsOpenUntil || Now>=jobWakeUntil || jobWaiting!=run || !NewParts.Jobs){jobWake?.Stop();return;}
        if(jobPeeking)return;
        if(!JobCalm){jobClear=0;return;}
        jobPeeking=true;
        bool clear;var open=windowsOpen;
        try{clear=await JobHands.Clear(run.Step);}finally{jobPeeking=false;}
        if(windowsOpen!=open || !JobCalm){jobClear=0;return;}
        // Seen twice, so a box that is only being replaced by the next one doesn't count.
        if(!clear){jobClear=0;return;}
        if(++jobClear<2)return;
        jobWake?.Stop();run.Woke++;Flow(0,"job goes on by itself");
        Run("continue");
    }
}
