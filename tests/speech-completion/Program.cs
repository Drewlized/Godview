namespace DrewOrbit;

// Compile the actual completion loop with a simulated dispatcher state.
// No Windows UI, microphone, model, or desktop input.
public partial class Popup{
    readonly Voice voice=new();
    sealed class Voice{internal string Language=>"en";}
    long Now;
    int mode=2,phrase=1,ends,dispatches;
    CancellationTokenSource? session=new();
    Task speakerTail=Task.CompletedTask;
    TaskCompletionSource? pausedTask;
    bool StrongHold,standby;
    bool Live=true;
    TaskCompletionSource? possibleStop;
    void AbortUnresolved(TaskCompletionSource hold,string reason){pendingTurns.Clear();caption=reason;}
    void Run(string words,bool fromMic,Desktop.Pointing? point,int turn){
        if(words!="next" || !fromMic || turn!=5)throw new Exception("lost queued request");
        dispatches++;
    }
    string caption="";
    void Caption(string text)=>caption=text;
    void Flow(int id,string stage){}
    void EndTurn(){
        ends++;
        session?.Cancel();
        session=null;
        pausedTask?.TrySetCanceled();
        pausedTask=null;
    }
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    static async Task Main(){
        foreach(var action in new[]{"resume","stop","replace","pause again","fault","cancel tail","timeout"}){
            var p=new Popup();
            p.pendingTurns.Enqueue(("next",null,0,5));
            using var owner=p.session!;
            var first=new TaskCompletionSource();
            p.speakerTail=first.Task;
            var done=p.FinishWithSpeech(owner);
            Check(!done.IsCompleted && p.dispatches==0,"await initial final "+action);
            var pause=p.pausedTask=new();
            first.SetResult();
            Check(!done.IsCompleted && p.ends==0 && p.dispatches==0,"pause arrived during final "+action);
            p.Now=5000;
            if(action=="stop")owner.Cancel();
            else if(action=="replace"){
                p.session=new();
                owner.Cancel();
            }else{
                var later=new TaskCompletionSource();
                p.speakerTail=later.Task;
                pause.SetResult();
                Check(!done.IsCompleted && p.dispatches==0,"wait for newer final "+action);
                if(action=="pause again")p.pausedTask=new();
                if(action=="fault")later.SetException(new IOException());
                else if(action=="cancel tail")later.SetCanceled();
                else{
                    if(action=="timeout"){p.Now+=3001;p.speakerTail=new TaskCompletionSource().Task;}
                    later.SetResult();
                }
                if(action=="pause again"){
                    Check(!done.IsCompleted && p.ends==0,"second pause retained");
                    p.pausedTask!.SetResult();
                }
            }
            await done.WaitAsync(TimeSpan.FromSeconds(2));
            bool success=action is "resume" or "pause again";
            Check(p.dispatches==(success?1:0) && p.ends==(action=="replace"?0:1) &&
                p.pendingTurns.Count==(action=="replace"?1:0),"completion "+action);
            if(action=="timeout")Check(p.caption.Contains("timed out"),"timeout feedback");
            if(action=="replace")p.session!.Dispose();
        }

        foreach(string state in new[]{"fresh","expired","standby","disabled","held stop","empty"}){
            var p=new Popup{Now=state=="expired"?15001:15000,standby=state=="standby",
                Live=state!="disabled",StrongHold=state=="held stop",possibleStop=new()};
            using var owner=p.session!;
            if(state!="empty")p.pendingTurns.Enqueue(("next",null,0,5));
            p.pausedTask=new();
            var done=p.FinishWithSpeech(owner);
            Check(!done.IsCompleted && p.dispatches==0,"initial pause "+state);
            p.pausedTask.SetResult();
            await done.WaitAsync(TimeSpan.FromSeconds(2));
            Check(p.ends==1 && p.dispatches==(state=="fresh"?1:0),"queue admission "+state);
            if(state=="expired")Check(p.caption.Contains("expired") && p.pendingTurns.Count==0,"expired request cleared");
            if(state=="held stop")Check(p.caption=="task ended","unresolved stop owns completion");
        }
    }
}
internal static class Desktop{internal sealed record Pointing;}
