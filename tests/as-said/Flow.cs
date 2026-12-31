using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// SpokenIntent.ps1 -Flow tests/as-said/Flow.cs -World tests/as-said/World.ps1
// A long request is carried out in a short form. The window, the task history and the bar still show what was said.
public partial class Popup{
    async Task Flow(){
        using var log=new StreamWriter("verification.txt"){AutoFlush=true};
        void Is(bool ok,string what)=>log.WriteLine((ok?"PASS ":"FAIL ")+what);
        try{
            pastTasks.TurnOn();pastTasks.Clear();
            foreach(var (say,want,history) in new[]{
                ("Hey, so I was thinking, can you please open the notepad for me?","app:Notepad",true),
                ("I'm bored, so, uh, go to, go to YouTube, man.","site:YouTube",false),
                ("Open Notepad.","app:Notepad",true),
                ("My eyes hurt a little, so could you please scroll down for me?","scroll:down",false),
                ("Open, um, open the notepad.","app:Notepad",true)}){
                SpokenProbe.Effects.Clear();SpokenProbe.Browsing=true;EndTurn();ResetTurns();ClearQueuedSpeech();pastTasks.Clear();
                using var mic=new CancellationTokenSource();live=mic;previous=SpokenProbe.Window;
                recent=lastLive=earlyDone=echo="";issuedAt=echoEnd=0;negativeUntil=0;priorSpeech="";standby=false;Question.Text="";
                DeliverWords(StampDelivery(),say,true,[],mic.Token);await Idle(mic);
                string did=string.Join('+',SpokenProbe.Effects),kept=string.Join('|',pastTasks.List().Select(t=>t.Request+" / "+t.Shown));
                Is(did==want,$"«{say}» does {did}");
                Is(Question.Text.TrimEnd('.')==say.TrimEnd('.'),$"the window shows «{Question.Text}»");
                if(history)Is(pastTasks.List() is [{} one] && one.Shown.TrimEnd('.')==say.TrimEnd('.'),$"the history keeps «{kept}»");
                live=null;mic.Cancel();
            }
            // While another request runs.
            {
                SpokenProbe.Effects.Clear();EndTurn();ResetTurns();ClearQueuedSpeech();
                using var mic=new CancellationTokenSource();live=mic;previous=SpokenProbe.Window;recent=lastLive=earlyDone=echo="";issuedAt=echoEnd=0;priorSpeech="";
                SpokenProbe.Reached=new(TaskCreationOptions.RunContinuationsAsynchronously);SpokenProbe.Gate=new(TaskCreationOptions.RunContinuationsAsynchronously);
                DeliverWords(StampDelivery(),"Go to example.com",true,[],mic.Token);await Task.WhenAny(SpokenProbe.Reached.Task,Task.Delay(3000));
                string say="Hey, so I was thinking, can you please open the notepad for me?";
                DeliverWords(StampDelivery(),say,true,[],mic.Token);await Task.Delay(60);
                Is(PillText.Text=="Next · "+say,$"a waiting request reads «{PillText.Text}»");
                var gate=SpokenProbe.Gate;SpokenProbe.Gate=null;gate.TrySetResult();await Idle(mic);
                Is(SpokenProbe.Effects.LastOrDefault()=="app:Notepad" && Question.Text==say,$"then it does {string.Join('+',SpokenProbe.Effects)} and shows «{Question.Text}»");
                live=null;mic.Cancel();
            }
            log.WriteLine("END OF FLOW");
        }catch(Exception e){log.WriteLine("FAIL "+e);Environment.ExitCode=1;}
    }
}
