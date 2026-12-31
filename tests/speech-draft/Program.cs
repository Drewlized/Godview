using DrewOrbit;

static void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    Console.WriteLine("PASS "+name);
}
foreach(bool reset in new[]{false,true})
foreach(bool consumed in new[]{false,true}){
    string mode=$"reset={reset} consumed={consumed}";
    var first=new CancellationTokenSource();
    var second=new CancellationTokenSource();
    var oldToken=first.Token;
    var nextToken=second.Token;
    var delayed=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    SpeechDraft? slot=new("open paint",delayed.Task,first);
    var queued=SpeechDraft.Take(ref slot);
    Check(slot==null && queued!=null,"detached "+mode);
    slot=new("select two",Task.FromResult("select two"),second);
    var next=slot;
    slot=SpeechDraft.Take(ref queued);
    var finalizer=consumed?SpeechDraft.Take(ref slot):null;
    string heard=reset?"replacement session":"";
    new SpeechPartial("select two",next).Restore(ref heard,ref slot,!reset);
    Check(heard==(reset?"replacement session":"select two"),"partial words "+mode);
    Check(queued==null && oldToken.IsCancellationRequested!=consumed,"prior ownership "+mode);
    Check(nextToken.IsCancellationRequested==reset && (reset?slot==null:slot==next),"session ownership "+mode);
    delayed.SetResult("open paint");
    if(finalizer!=null){
        Check(await finalizer.Text=="open paint","late prior result "+mode);
        finalizer.Dispose();
    }
    if(reset)continue;
    Check(slot!=null && slot.Matches("select two") && await slot.Text=="select two","next key and task "+mode);
    foreach(string revision in new[]{"select three","do not select two","cancel"})
        Check(!slot!.Matches(revision),"reject "+revision+" "+mode);
    SpeechDraft.Take(ref slot)?.Dispose();
    Check(nextToken.IsCancellationRequested && slot==null,"corrected decode retired "+mode);
}
var shared=Task.FromResult("open paint");
var source=new CancellationTokenSource();
using var forecast=CancellationTokenSource.CreateLinkedTokenSource(source.Token);
var preview=new SpeechDraft("open paint",shared,source);
using var replacement=new SpeechDraft("open paint",shared,new CancellationTokenSource());
Check(!ReferenceEquals(preview,replacement) && preview.Text==replacement.Text,"preview identity independent of shared task");
preview.Release();
Check(!forecast.IsCancellationRequested,"consumption preserves matching intent forecast");
