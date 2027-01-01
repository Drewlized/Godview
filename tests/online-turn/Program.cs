using DrewOrbit;

// Link the production helper directly. No UI, model, provider, files or network.
int passed=0,failed=0;
void Check(bool ok,string label){
    if(ok){passed++;Console.WriteLine("PASS "+label);}
    else{failed++;Console.WriteLine("FAIL "+label);}
}
async Task<bool> Cancelled(Func<Task<string>> run){
    try{await run();return false;}
    catch(OperationCanceledException){return true;}
}

var off=new Probe();
Check(await off.Run(false)=="local:" && off.Events.SequenceEqual(["local:"]),
    "off uses local only with an empty notice");

var changed=new Probe{Capture=()=>Task.FromResult<string?>(null)};
const string notice="I can't share this page";
Check(await changed.Run(true)=="local:"+notice && changed.Events.SequenceEqual(["capture","local:"+notice]),
    "a changed foreground rejects the frame and explains the local fallback once");

var empty=new Probe{Capture=()=>Task.FromResult<string?>("")};
Check(await empty.Run(true)=="local:"+notice && empty.Events.SequenceEqual(["capture","local:"+notice]),
    "an empty image cannot be sent");

int version=0;
var fresh=new Probe{Capture=()=>Task.FromResult<string?>("frame-"+(++version))};
Check(await fresh.Run(true)=="online:frame-1" && fresh.Events.SequenceEqual(["capture","send:frame-1"]),
    "one captured frame is sent exactly once");
Check(await fresh.Run(true)=="online:frame-2" &&
    fresh.Events.SequenceEqual(["capture","send:frame-1","capture","send:frame-2"]),
    "successive requests use fresh frames");
fresh.Capture=()=>Task.FromResult<string?>(null);
Check(await fresh.Run(true)=="local:"+notice &&
    fresh.Events.Skip(4).SequenceEqual(["capture","local:"+notice]),
    "a new rejection never reuses a previously accepted frame");

foreach(bool allowed in new[]{false,true}){
    var before=new Probe();
    Check(await Cancelled(()=>before.Run(allowed,new CancellationToken(true))) && before.Events.Count==0,
        $"cancelled before dispatch calls no delegates with allowed={allowed}");
}
foreach(string? value in new string?[]{"stale-frame",null}){
    using var stop=new CancellationTokenSource();
    var gate=new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
    var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var during=new Probe{Capture=()=>{started.TrySetResult();return gate.Task;}};
    var request=during.Run(true,stop.Token);
    await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
    stop.Cancel();
    gate.SetResult(value);
    Check(await Cancelled(()=>request) && during.Events.SequenceEqual(["capture"]),
        "cancellation during capture prevents "+(value==null?"local fallback":"online send"));
}

var failedSend=new Probe{Send=_=>Task.FromException<string>(new IOException("simulated transport failure"))};
bool propagated=false;
try{await failedSend.Run(true);}
catch(IOException e)when(e.Message=="simulated transport failure"){propagated=true;}
Check(propagated,"the original send failure reaches the caller");
Check(failedSend.Events.SequenceEqual(["capture","send:frame"]),
    "failed transmission never captures, sends or dispatches another request");

Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;

sealed class Probe{
    internal readonly List<string> Events=[];
    internal Func<Task<string?>> Capture=()=>Task.FromResult<string?>("frame");
    internal Func<string,Task<string>> Send=frame=>Task.FromResult("online:"+frame);
    internal Task<string> Run(bool allowed,CancellationToken token=default)=>OnlineScreenRequest.Run(allowed,
        ()=>{Events.Add("capture");return Capture();},
        frame=>{Events.Add("send:"+frame);return Send(frame);},
        prefix=>{Events.Add("local:"+prefix);return Task.FromResult("local:"+prefix);},token);
}
