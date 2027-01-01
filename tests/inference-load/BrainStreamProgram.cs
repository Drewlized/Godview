using DrewOrbit;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Collections.Concurrent;
using System.Text.Json;

var passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);passed++;}
void SameUserMessage(string prompt,string preferences,string? picture,string name){
    object actual=Brain.BuildUserMessage(prompt,preferences,picture);
    object content=preferences.Length==0?prompt:$"Default style for this turn: {preferences}. An explicit preference in the current request takes priority. Earlier one-turn overrides have expired.\nCurrent request: {prompt}";
    if(picture!=null)content=new object[]{new{type="image_url",image_url=new{url="data:image/jpeg;base64,"+picture}},new{type="text",text=prompt}};
    object expected=new{role="user",content};
    Check(JsonSerializer.SerializeToUtf8Bytes(actual).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(expected)),name);
}
var startup=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
using(var abandonedWait=new CancellationTokenSource()){
    var canceledStartupWait=Brain.AwaitStartup(startup.Task,abandonedWait.Token);
    var sharedStartupWait=Brain.AwaitStartup(startup.Task,default);
    abandonedWait.Cancel();bool canceled=false;try{await canceledStartupWait;}catch(OperationCanceledException){canceled=true;}
    startup.SetResult();await sharedStartupWait;
    Check(canceled&&sharedStartupWait.IsCompletedSuccessfully,"canceling one startup waiter preserves shared initialization for another request");
}
var failedStartup=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var failedStartupWait=Brain.AwaitStartup(failedStartup.Task,default);failedStartup.SetException(new IOException("synthetic startup failure"));
bool startupFailurePropagated=false;try{await failedStartupWait;}catch(IOException){startupFailurePropagated=true;}
Check(startupFailurePropagated,"shared startup failures propagate to waiting requests");
SameUserMessage("check this","",null,"plain text user-message serialization stays byte-identical");
SameUserMessage("check this","briefly","", "style preference and empty-image serialization stays byte-identical");
SameUserMessage("describe","briefly",new string('A',1_398_104),"large image data-URI serialization stays byte-identical");
static HttpClient Client(Func<CancellationToken,Task<HttpResponseMessage>> make)=>new(new StubHandler(make)){BaseAddress=new Uri("http://127.0.0.1/")};
const string complete="data: {\"choices\":[{\"delta\":{\"content\":\"hello world.\"},\"finish_reason\":\"stop\"}]}\n";
const string compact="data:{\"choices\":[{\"delta\":{\"content\":\"do not \"}}]}\n";
const string tail="data: {\"choices\":[{\"delta\":{\"content\":\"click\"}}]}\n";
const string stopOnly="data:{\"choices\":[{\"finish_reason\":\"stop\"}]}\n";
const string usage="data: {\"choices\":[],\"timings\":{\"predicted_n\":3,\"predicted_ms\":50}}\n";
const string doneOnly="data:[DONE]\n";
HttpClient ReplayFrames(string frames)=>Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(frames,Encoding.UTF8,"text/event-stream")}));
using(var client=ReplayFrames(compact+tail+stopOnly+usage+doneOnly)){
    Brain.CompletionTiming? measured=null;
    string value=await Brain.Complete(client,[],null,default,observe:m=>measured=m);
    Check(value=="do not click" && measured is {ContentChunks:2,Outcome:"complete",Decode:{Tokens:3}},
        "compact frames keep the leading negation, standalone finish and trailing usage");
}
foreach(var invalid in new[]{
    compact+"data:{\"error\":{\"message\":\"bad\"}}\n"+stopOnly,
    compact+"data:{\"choices\":[{}]}\n"+stopOnly,
    compact+stopOnly+tail+doneOnly,
    compact+"data:{\"choices\":[{\"finish_reason\":\"length\"}]}\n"+stopOnly,
    compact+doneOnly
}){
    using var client=ReplayFrames(invalid);
    bool refused=false;
    try{await Brain.Complete(client,[],null,default);}catch(IOException){refused=true;}
    Check(refused,"invalid or incomplete compact stream cannot yield an action");
}
static string Event(string chunk)=>"data: "+JsonSerializer.Serialize(new {choices=new[]{new {delta=new {content=chunk}}}})+"\n";
{
    var sentences=Enumerable.Range(0,800).Select(i=>$" Unique sentence {i:D4} {new string('a',48)}.").ToArray();
    var stream=string.Concat(sentences.Select(Event))+stopOnly;
    var expected=string.Concat(sentences).Trim();
    var samples=new List<double>();
    long allocated=0;
    for(int run=0;run<21;run++){
        using var client=ReplayFrames(stream);
        long before=GC.GetTotalAllocatedBytes(true);
        var timer=System.Diagnostics.Stopwatch.StartNew();
        string reply=await Brain.Complete(client,[],_=>{},default);
        timer.Stop();
        if(reply!=expected)throw new Exception("punctuated stream lost data");
        if(run==0)continue;
        allocated+=GC.GetTotalAllocatedBytes(true)-before;
        samples.Add(timer.Elapsed.TotalMilliseconds);
    }
    Check(allocated/20<12_000_000,"punctuated replies avoid copying all prior text for each sentence");
    samples.Sort();
    Console.WriteLine($"PUNCTUATED 800 events n=20 p50={(samples[9]+samples[10])/2:F2} ms p95={samples[18]:F2} ms bytes_per_reply={allocated/20}");
}
const string end="data: {\"choices\":[{\"delta\":{},\"finish_reason\":\"stop\"}]}\n";
{
    const string sentence="The same reply is looping.";
    var parts=Enumerable.Repeat(sentence+" ",40).ToArray();
    foreach(var (form,frames) in new[]{
        ("events",string.Concat(parts.Select(s=>Event(s.TrimEnd())+Event(" ")))),
        ("packed",Event(string.Concat(parts).TrimEnd())),
        ("split",string.Concat(parts.Select(s=>Event(s[..10])+Event(s[10..])))),
        ("one per event",string.Concat(parts.Select((s,i)=>Event((i==0?"":" ")+s.TrimEnd()))))
    }){
        using var client=ReplayFrames(frames+end);
        var previews=new List<string>();
        string repeatedReply=await Brain.Complete(client,[],previews.Add,default);
        Check(repeatedReply==sentence && previews.All(p=>sentence.StartsWith(p,StringComparison.Ordinal)),
            "40 repeated sentences yield one answer and no repeated preview, "+form);
    }
    using var chat=ReplayFrames(string.Concat(parts.Select(s=>Event(s)))+end);
    int chunks=0;
    var spoken=await Brain.Complete(chat,[],_=>{},default,partial:true,observe:t=>chunks=t.ContentChunks);
    Check(spoken==sentence && chunks==3,"stop conversational decoding after the original and two repeats out of 40");
}
foreach(var (parts,expected) in new[]{
    (new[]{"This was clear."," This was clear."},"This was clear."),
    (new[]{"This was clear. This was clear."," Correction follows."},"This was clear. This was clear. Correction follows."),
    (new[]{"Intro? Yes! This was clear.","\nTHIS WAS CLEAR."},"Intro? Yes! This was clear."),
    (new[]{"Intro?No break. No break."},"Intro?No break. No break."),
    (new[]{"Keep both. This was clear. This was different."},"Keep both. This was clear. This was different.")
}){
    using var client=ReplayFrames(string.Concat(parts.Select(Event))+end);
    Check(await Brain.Complete(client,[],_=>{},default)==expected,"duplicate sentence boundary: "+expected);
}
foreach(string cutoff in new[]{"length","content_filter","refusal"}){
    string repeated=complete.Replace("hello world.","hello world. hello world.");
    foreach(string frames in new[]{repeated.Replace("stop",cutoff), Event("hello world. hello world.")+end.Replace("stop",cutoff)}){
        using var client=ReplayFrames(frames);
        bool refused=false;
        try{await Brain.Complete(client,[],_=>{},default);}
        catch(Brain.IncompleteReplyException){refused=true;}
        Check(refused,"duplicate text does not override "+cutoff);
        using var reading=ReplayFrames(frames);
        var resultText=await Brain.Complete(reading,[],_=>{},default,partial:true);
        Check(resultText!="hello world." && Brain.WithoutNotice(resultText)=="hello world.","partial duplicate keeps cutoff notice");
    }
}
using(var client=ReplayFrames(Event("hello world. hello world."))){
    bool rejected=false;
    try{await Brain.Complete(client,[],_=>{},default);}
    catch(IOException){rejected=true;}
    Check(rejected,"repetition alone is not a successful finish");
}
{
    string spaces=new string(' ',300000);
    string reply="Initial sentence."+spaces+"A long sentence."+spaces+"Another sentence.";
    using var client=ReplayFrames(Event(reply)+end);
    var timer=System.Diagnostics.Stopwatch.StartNew();
    var output=await Brain.Complete(client,[],_=>{},default);
    Console.WriteLine($"spacing: {timer.Elapsed.TotalMilliseconds:F2} ms");
    Check(output==reply && timer.ElapsedMilliseconds<1500,"long spacing does not block parsing");
    foreach(int length in new[]{180,181}){
        string sentence=new string('x',length)+".";
        string first="Initial sentence."+spaces+sentence;
        string doubled=first+spaces+sentence;
        using var repeated=ReplayFrames(Event(first)+Event(spaces)+Event(sentence)+end);
        Check(await Brain.Complete(repeated,[],_=>{},default)==(length==180?first:doubled),
            $"long spacing retains the {length}-character repetition boundary");
    }
}
{
    int failed=0;
    foreach(var (line,count,label) in new[]{(Event("."),100000,"tiny"),(Event(""),100000,"empty"),
        (":"+new string('x',65535)+"\n",300,"metadata"),(new string('\n',65536),300,"blank")}){
        // A valid finish after the flood must never resurrect this turn.
        var meter=new ReadMeter(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat(line,count))+complete));
        using var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(meter)}));
        var timer=System.Diagnostics.Stopwatch.StartNew();
        bool rejected=false;
        try{await Brain.Complete(client,[],_=>{},default);}
        catch(IOException error){rejected=error.Message.Contains("too large",StringComparison.Ordinal);}
        Console.WriteLine($"flood {label}: {timer.Elapsed.TotalMilliseconds:F2} ms, read {meter.Consumed}");
        int limit=label=="blank"?65536:Math.Min((1<<24),line.Length*16385);
        if(!rejected || meter.Consumed>limit+4096)failed++;
    }
    using var allowed=ReplayFrames(string.Concat(Enumerable.Repeat(Event("x").TrimEnd()+"\r\n\r\n",16383))+end.TrimEnd());
    Check(await Brain.Complete(allowed,[],null,default)==new string('x',16383),"allow the full event budget including a final unterminated line");
    Check(failed==0,"floods stop before excess events, metadata or empty framing exhaust the turn");
}
var oversized=new ReadMeter(Encoding.UTF8.GetBytes(":"+new string('x',2<<20)+"\n"+complete));
using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(oversized)}))){
    bool rejected=false;
    try{await Brain.Complete(client,[],null,default);}
    catch(IOException e){rejected=e.Message.Contains("too large",StringComparison.Ordinal);}
    Check(rejected && oversized.Consumed<=(1<<20)+4096,"a giant event cannot accumulate without limit before the next newline");
}
using(var client=ReplayFrames(string.Concat(Enumerable.Repeat("data: {\"choices\":[{\"delta\":{\"content\":\""+new string('x',65536)+"\"}}]}\n",16))+complete)){
    bool rejected=false;
    try{await Brain.Complete(client,[],null,default);}
    catch(IOException e){rejected=e.Message.Contains("too large",StringComparison.Ordinal);}
    Check(rejected,"many individually valid chunks cannot grow the reply beyond its limit");
}
using(var client=ReplayFrames(":"+new string('x',4094)+"\r\n"+complete.TrimEnd())){
    Check(await Brain.Complete(client,[],null,default)=="hello world.","accept split CRLF and an unterminated final line");
}
Brain.CompletionTiming? result=null;
using(var client=Client(async token=>{await Task.Delay(40,token);return new(HttpStatusCode.OK){Content=new StringContent(complete,Encoding.UTF8,"text/event-stream")};})){
    string answer=await Brain.Complete(client,[],null,default,observe:timing=>result=timing);
    Check(answer=="hello world." && result is {Outcome:"complete",ContentChunks:1,OutputCharacters:12},"successful stream returns timing counters without response content in the sample");
    Check(result!.Value.TimeToFirstContentMs>=25 && result.Value.TotalMs>=result.Value.TimeToFirstContentMs && result.Value.StreamMs>=0,"delayed response separates first-content and total wall time");
Check(Brain.CancellationOutcome(new OperationCanceledException(),false,false,null)=="unexpected cancellation","unexpected cancellation is not mislabeled as a timeout");
Check(Brain.CancellationOutcome(new OperationCanceledException("transport",new TimeoutException()),false,false,null)=="HTTP transport timeout","transport timeout is identified from its exception");
Check(Brain.CancellationOutcome(new OperationCanceledException(),true,true,"application shutdown")=="application shutdown + request deadline","simultaneous cancellation sources are both recorded");
Check(Brain.CancellationOutcome(new OperationCanceledException(),true,false,"model replacement")=="model replacement","model replacement reason is preserved");
}

// A transport can accept the request yet ignore cancellation before returning headers.
foreach(bool userStop in new[]{true,false}){
    using var stop=new CancellationTokenSource();
    var headerClock=new ManualTimeProvider();
    var pending=new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
    using var client=Client(_=>pending.Task);
    var late=new DisposalProbe();
    var work=Brain.Complete(client,[],null,stop.Token,timeProvider:headerClock);
    if(userStop)stop.Cancel();else headerClock.FireTimers();
    bool canceled=false;
    try{await work.WaitAsync(TimeSpan.FromSeconds(1));}
    catch(OperationCanceledException){canceled=true;}
    catch(TimeoutException){}
    finally{pending.SetResult(new HttpResponseMessage(HttpStatusCode.OK){Content=late});}
    Check(canceled,(userStop?"stop":"deadline")+" releases a turn even when header delivery ignores cancellation");
    await late.Closed.Task.WaitAsync(TimeSpan.FromSeconds(1));
    Check(late.Closed.Task.IsCompletedSuccessfully,"late HTTP response discarded and disposed");
}
var pendingContent="data: {\"choices\":[{\"delta\":{\"content\":\"partial\"}}]}\n";
// Both success streams and GPU diagnostics may stall during a read.
foreach(var status in new[]{HttpStatusCode.OK,HttpStatusCode.InternalServerError})
foreach(bool userStop in new[]{true,false}){
    using var bodyStop=new CancellationTokenSource();
    var bodyClock=new ManualTimeProvider();
    var body=new StalledBody();
    using var client=Client(_=>Task.FromResult(new HttpResponseMessage(status){Content=new StreamContent(body)}));
    int reports=0;
    var work=Brain.Complete(client,[],_=>reports++,bodyStop.Token,timeProvider:bodyClock);
    await body.Started.Task.WaitAsync(TimeSpan.FromSeconds(1));
    if(userStop)bodyStop.Cancel();else bodyClock.FireTimers();
    bool canceled=false;
    try{await work.WaitAsync(TimeSpan.FromSeconds(1));}
    catch(OperationCanceledException){canceled=true;}
    catch(TimeoutException){}
    finally{body.Release.TrySetResult();}
    Check(canceled && !body.CanRead && reports==0,(userStop?"stop":"deadline")+" closes a stalled "+status+" body without waiting for the transport");
}
{
    var error=new ReadMeter(Encoding.UTF8.GetBytes(new string('x',1018)+"Compute error"+new string('x',100000)));
    using var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError){Content=new StreamContent(error)}));
    bool detected=false;
    try{await Brain.Complete(client,[],null,default);}catch(Brain.EngineFaultException){detected=true;}
    Check(detected && error.Consumed<=4096,"split compute diagnostic is detected without buffering the whole error response");
}
{
    var error=new ReadMeter(new byte[200000]);
    using var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError){Content=new StreamContent(error)}));
    bool failed=false;
    try{await Brain.Complete(client,[],null,default);}catch(IOException ex){failed=ex is not Brain.EngineFaultException;}
    Check(failed && error.Consumed<=65536+4096,"unrelated local error response is bounded and does not misclassify GPU failures");
}
var streamRead=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
using(var canceled=new CancellationTokenSource())
using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(new WaitingStream(Encoding.UTF8.GetBytes(pendingContent),streamRead))}))){
    var work=Brain.Complete(client,[],null,canceled.Token,observe:timing=>result=timing);
    await streamRead.Task.WaitAsync(TimeSpan.FromSeconds(2));
    canceled.Cancel();
    bool threw=false;
    try{await work;}catch(OperationCanceledException){threw=true;}
    Check(threw && result is {Outcome:"caller cancellation",ContentChunks:1,OutputCharacters:7},"cancellation during streaming is measured and remains an exception");
}

var finalRead=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var finalContent="data: {\"choices\":[{\"delta\":{\"content\":\"done now.\"},\"finish_reason\":\"stop\"}]}\n";
using(var finalCancel=new CancellationTokenSource())
using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(new WaitingStream(Encoding.UTF8.GetBytes(finalContent),finalRead))}))){
    var work=Brain.Complete(client,[],null,finalCancel.Token,observe:timing=>result=timing);
    await finalRead.Task.WaitAsync(TimeSpan.FromSeconds(2));
    finalCancel.Cancel();
    bool threw=false;try{await work;}catch(OperationCanceledException){threw=true;}
    Check(threw && result is {Outcome:"caller cancellation",OutputCharacters:9},"cancellation after final content but before stream termination is honored");
}
using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("data: {\"choices\":[{\"delta\":{\"content\":\"bad\"}}]}\n",Encoding.UTF8,"text/event-stream")}))){
    bool failed=false;
    try{await Brain.Complete(client,[],null,default,observe:timing=>result=timing);}catch(IOException){failed=true;}
    Check(failed && result is {Outcome:"failed",ContentChunks:1,OutputCharacters:3},"incomplete stream failure is recorded without weakening completion checks");
}

using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)))){
    bool failed=false;
    try{await Brain.Complete(client,[],null,default,observe:timing=>result=timing);}catch(IOException e){failed=e.Message.Contains("503",StringComparison.Ordinal);}
    Check(failed && result is {Outcome:"failed",ContentChunks:0},"server error remains visible and records a failed request sample");
}

var clock=new ManualTimeProvider();
var deadlineRead=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(new WaitingStream(Encoding.UTF8.GetBytes(pendingContent),deadlineRead))}))){
    bool timedOut=false;
    var timeoutWork=Brain.Complete(client,[],null,default,observe:timing=>result=timing,timeout:TimeSpan.FromSeconds(60),timeProvider:clock);
    await deadlineRead.Task.WaitAsync(TimeSpan.FromSeconds(2));
    clock.FireTimers();
    try{await timeoutWork;}catch(OperationCanceledException){timedOut=true;}
    Check(timedOut && result is {Outcome:"request deadline",ContentChunks:1},"explicit deadline cancellation is deterministic");
}

using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("data: {not-json}\n",Encoding.UTF8,"text/event-stream")}))){
    bool malformed=false;
    try{await Brain.Complete(client,[],null,default,observe:timing=>result=timing);}catch(JsonException){malformed=true;}
    Check(malformed && result is {Outcome:"failed",ContentChunks:0},"malformed structured stream data fails and records a failed sample");
}

using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(complete,Encoding.UTF8,"text/event-stream")}))){
    string answer=await Brain.Complete(client,[],null,default,observe:_=>throw new InvalidOperationException("metrics observer failure"));
    Check(answer=="hello world.","metrics observer exceptions cannot alter a valid response");
}

var concurrentResults=new ConcurrentBag<(string Answer,Brain.CompletionTiming Timing)>();
var responseNumber=0;
using(var client=Client(async token=>{
    int number=Interlocked.Increment(ref responseNumber);
    await Task.Delay(number*10,token);
    return new(HttpStatusCode.OK){Content=new StringContent(complete,Encoding.UTF8,"text/event-stream")};
})){
    await Task.WhenAll(Enumerable.Range(0,3).Select(async _=>{
        Brain.CompletionTiming? sample=null;
        string answer=await Brain.Complete(client,[],null,default,observe:timing=>sample=timing);
        concurrentResults.Add((answer,sample!.Value));
    }));
}
Check(concurrentResults.Count==3 && concurrentResults.All(x=>x.Answer=="hello world." && x.Timing.Outcome=="complete" && x.Timing.ContentChunks==1),"concurrent requests retain independent completion timing");

var beforeHeaders=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
using(var beforeCancel=new CancellationTokenSource())
using(var client=Client(async token=>{beforeHeaders.TrySetResult();await Task.Delay(Timeout.Infinite,token);return new HttpResponseMessage(HttpStatusCode.OK);} )){
    var work=Brain.Complete(client,[],null,beforeCancel.Token,observe:timing=>result=timing);
    await beforeHeaders.Task.WaitAsync(TimeSpan.FromSeconds(2));
    beforeCancel.Cancel();
    bool threw=false;try{await work;}catch(OperationCanceledException){threw=true;}
    Check(threw && result is {Outcome:"caller cancellation",ContentChunks:0},"caller cancellation before response headers is classified");
}

using(var client=Client(_=>Task.FromException<HttpResponseMessage>(new OperationCanceledException("unexpected")))){
    bool threw=false;try{await Brain.Complete(client,[],null,default,observe:timing=>result=timing);}catch(OperationCanceledException){threw=true;}
    Check(threw && result is {Outcome:"unexpected cancellation"},"unowned cancellation is not mislabeled as a timeout");
}

using(var client=Client(_=>Task.FromException<HttpResponseMessage>(new TaskCanceledException("transport",new TimeoutException())))){
    bool threw=false;try{await Brain.Complete(client,[],null,default,observe:timing=>result=timing);}catch(OperationCanceledException){threw=true;}
    Check(threw && result is {Outcome:"HTTP transport timeout"},"HTTP transport timeout remains distinct from app deadline");
}

using(var client=Client(_=>Task.FromException<HttpResponseMessage>(new IOException("server ended")))){
    bool failed=false;try{await Brain.Complete(client,[],null,default,observe:timing=>result=timing,requestContext:()=>"server terminated");}catch(IOException){failed=true;}
    Check(failed && result is {Outcome:"server terminated"},"server termination is distinct from request cancellation");
}

using(var shutdown=new CancellationTokenSource())
using(var client=Client(async token=>{await Task.Delay(Timeout.Infinite,token);return new HttpResponseMessage(HttpStatusCode.OK);} )){
    var work=Brain.Complete(client,[],null,shutdown.Token,observe:timing=>result=timing,requestContext:()=>"application shutdown");
    shutdown.Cancel();
    bool canceled=false;try{await work;}catch(OperationCanceledException){canceled=true;}
    Check(canceled && result is {Outcome:"application shutdown"},"application shutdown is preserved in timing outcome");
}

using(var replaced=new CancellationTokenSource())
using(var client=Client(async token=>{await Task.Delay(Timeout.Infinite,token);return new HttpResponseMessage(HttpStatusCode.OK);} )){
    var work=Brain.Complete(client,[],null,replaced.Token,observe:timing=>result=timing,requestContext:()=>"model replacement");
    replaced.Cancel();
    bool canceled=false;try{await work;}catch(OperationCanceledException){canceled=true;}
    Check(canceled && result is {Outcome:"model replacement"},"model replacement is preserved in timing outcome");
}
var firstChunk=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var requestId=0;
using(var cancellation=new CancellationTokenSource())
using(var client=Client(_=>{
    if(Interlocked.Increment(ref requestId)==1)
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(new WaitingStream(Encoding.UTF8.GetBytes(pendingContent),firstChunk))});
    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(complete,Encoding.UTF8,"text/event-stream")});
})){
    Brain.CompletionTiming? canceledSample=null;
    var canceledWork=Brain.Complete(client,[],null,cancellation.Token,observe:timing=>canceledSample=timing);
    await firstChunk.Task.WaitAsync(TimeSpan.FromSeconds(2));
    Brain.CompletionTiming? completeSample=null;
    string independent=await Brain.Complete(client,[],null,default,observe:timing=>completeSample=timing);
    cancellation.Cancel();
    bool threw=false;
    try{await canceledWork;}catch(OperationCanceledException){threw=true;}
    Check(independent=="hello world." && completeSample is {Outcome:"complete"} && threw && canceledSample is {Outcome:"caller cancellation"},"canceling one concurrent request does not cancel its sibling");
}

SameUserMessage("boundary","",new string('a',8191)+"🖼/+","Unicode across segment boundary stays byte identical");
SameUserMessage("multilingual café 🔍","style","AA+/=\"\\\n🖼","segmented escaping is byte identical");
using(var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(complete,Encoding.UTF8,"text/event-stream")}))){
    var bufferedClock=new ManualTimeProvider();
    bool rejected=false;
    try{await Brain.Complete(client,[],_=>bufferedClock.FireTimers(),default,timeProvider:bufferedClock);}
    catch(OperationCanceledException){rejected=true;}
    Check(rejected,"deadline during final buffered callback cannot report success");
}
// Sixty chunks, 20 seconds apart: 20 minutes in all, never silent for the limit.
foreach(var (chunks,gap,finishes) in new[]{(12,20,true),(2,101,false),(60,20,false)}){
    var steps=new SteppedClock();
    var slow=new SteppedStream(chunks,()=>steps.Advance(TimeSpan.FromSeconds(gap)));
    using var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(slow)}));
    bool ended=false;
    try{ended=(await Brain.Complete(client,[],null,default,timeProvider:steps)).Length>0;}catch(OperationCanceledException){}
    Check(ended==finishes,$"{chunks} pieces {gap} seconds apart {(finishes?"finish":"stop at the limit")}");
}
await MeasureScreenPipeline();
async Task MeasureScreenPipeline(){
    var bytes=new byte[1024*1024];
    new Random(185).NextBytes(bytes);
    var picture=Convert.ToBase64String(bytes);
    const string prompt="Describe the selected area.";
    byte[] Payload(bool candidate){
        object msg=candidate ? Brain.BuildUserMessage(prompt,"",picture) :
            new {role="user",content=new object[]{new{type="image_url",image_url=new{url="data:image/jpeg;base64,"+picture}},new{type="text",text=prompt}}};
        return JsonSerializer.SerializeToUtf8Bytes(new {model="local",messages=new[]{msg},id_slot=1,repeat_penalty=1.12,repeat_last_n=160,temperature=0.35,max_tokens=480,stream=true});
    }
    Check(Payload(false).SequenceEqual(Payload(true)),"exact 1 MiB request-body parity");
    using var client=Client(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(complete,Encoding.UTF8,"text/event-stream")}));
    async Task Once(bool candidate){
        if(await Brain.Complete(client,Payload(candidate),null,default)!="hello world.")throw new Exception("response mismatch");
    }
    for(int i=0;i<8;i++)await Once(i%2==0);
    var samples=new[]{new List<double>(),new List<double>()};
    long[] alloc=new long[2];int[] gen2=new int[2];
    using var proc=System.Diagnostics.Process.GetCurrentProcess();
    double[] cpu=new double[2];
    for(int round=0;round<10;round++){
        foreach(int arm in new[]{0,1,1,0}){
            var cpuStart=proc.TotalProcessorTime;
            int gc=GC.CollectionCount(2);
            long a=GC.GetTotalAllocatedBytes(true);
            for(int n=0;n<5;n++){
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                await Once(arm==1);
                samples[arm].Add(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
            alloc[arm]+=GC.GetTotalAllocatedBytes(true)-a;
            gen2[arm]+=GC.CollectionCount(2)-gc;
            cpu[arm]+=(proc.TotalProcessorTime-cpuStart).TotalMilliseconds;
        }
    }
    for(int i=0;i<2;i++){
        var x=samples[i];x.Sort();
        Console.WriteLine($"SCREEN arm={i} n={x.Count} alloc_per_request={alloc[i]/x.Count} gen2={gen2[i]} CPU_ms={cpu[i]:F1} p50={x[49]:F3} p95={x[94]:F3} p99={x[98]:F3} synthetic_http=true");
    }
    Check(alloc[1]<alloc[0],"segmented request reduces managed allocations");
}
var queue=new HeldContext();
var received=new List<string>();
bool activeRequest=true;
using(var gateToken=new CancellationTokenSource())
using(var delivery=new BrainProgress(queue,received.Add,gateToken.Token,()=>activeRequest)){
    for(int i=1;i<=1000;i++)delivery.Report(i.ToString());
    Check(queue.Count==1,"1000 stalled partial updates retain only one callback");
    queue.Drain();
    Check(received.SequenceEqual(new[]{"1000"}),"latest partial update delivered");
    delivery.Report("stale");
    activeRequest=false;
    queue.Drain();
    Check(received.Count==1,"provider replacement invalidates a queued update");
    activeRequest=true;
    delivery.Report("cancelled");
    gateToken.Cancel();
    queue.Drain();
    Check(received.Count==1,"cancelled partial update suppressed");
}
using(var delivery=new BrainProgress(queue,received.Add,default,()=>true)){
    delivery.Report("completed");
}
queue.Drain();
Check(received.Count==1,"queued partial cannot overwrite final response");
using(var delivery=new BrainProgress(null,received.Add,default,()=>true)){
    delivery.Report("live");
    Check(received.Last()=="live","direct progress remains synchronous");
}
Console.WriteLine($"Verified {passed} Brain message-serialization and streaming-timing checks.");

var window=new BrainTimingWindow();
for(int i=1;i<=20;i++)window.Add(i);
var p20=window.Snapshot();
Check(p20.Count==20 && Math.Abs(p20.MedianMs-10.5)<.001 && p20.P95Ms is double p95 && Math.Abs(p95-19.05)<.001 && p20.P99Ms==null,"bounded timing window reports p50 and p95 at 20 samples but withholds p99");
Parallel.For(21,101,i=>window.Add(i));
var p100=window.Snapshot();
Check(p100.Count==100 && p100.P95Ms!=null && p100.P99Ms is double p99 && p99>99,"timing window enables p99 after 100 concurrent completed samples");
Parallel.For(101,301,i=>window.Add(i));
Check(window.Snapshot().Count==128,"timing window bounds retained samples during long runs");
Console.WriteLine("Verified 3 timing-window percentile checks.");

sealed class ManualTimeProvider:TimeProvider
{
    readonly List<ManualTimer> timers=new();
    public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period){var timer=new ManualTimer(callback,state,dueTime);timers.Add(timer);return timer;}
    internal void FireTimers(){foreach(var timer in timers.ToArray())timer.Fire();}
    sealed class ManualTimer(TimerCallback callback,object? state,TimeSpan dueTime):ITimer
    {
        TimeSpan due=dueTime;bool disposed;
        public bool Change(TimeSpan dueTime,TimeSpan period){if(disposed)return false;due=dueTime;return true;}
        public void Fire(){if(disposed||due==Timeout.InfiniteTimeSpan)return;due=Timeout.InfiniteTimeSpan;callback(state);}
        public void Dispose(){disposed=true;due=Timeout.InfiniteTimeSpan;}
        public ValueTask DisposeAsync(){Dispose();return ValueTask.CompletedTask;}
    }
}
sealed class StubHandler(Func<CancellationToken,Task<HttpResponseMessage>> make):HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>make(token);
}

sealed class StalledBody:MemoryStream{
    internal TaskCompletionSource Started {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal TaskCompletionSource Release {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default){
        Started.TrySetResult();
        await Release.Task;
        return 0;
    }
}

sealed class WaitingStream(byte[] prefix,TaskCompletionSource? firstRead=null):Stream
{
    bool sent;
    public override bool CanRead=>true; public override bool CanSeek=>false; public override bool CanWrite=>false;
    public override long Length=>throw new NotSupportedException(); public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
    public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default){
        if(!sent){sent=true;firstRead?.TrySetResult();int count=Math.Min(buffer.Length,prefix.Length);prefix.AsMemory(0,count).CopyTo(buffer);return count;}
        await Task.Delay(Timeout.Infinite,token);return 0;
    }
    public override Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token)=>ReadAsync(buffer.AsMemory(offset,count),token).AsTask();
    public override void Flush()=>throw new NotSupportedException(); public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
    public override void SetLength(long value)=>throw new NotSupportedException(); public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
}

sealed class DisposalProbe():ByteArrayContent([]){
    internal TaskCompletionSource Closed {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected override void Dispose(bool disposing){
        base.Dispose(disposing);
        if(disposing)Closed.TrySetResult();
    }
}

sealed class HeldContext:SynchronizationContext{
    readonly Queue<(SendOrPostCallback Callback,object? State)> queued=new();
    public int Count=>queued.Count;
    public override void Post(SendOrPostCallback d,object? state)=>queued.Enqueue((d,state));
    public void Drain(){while(queued.TryDequeue(out var item))item.Callback(item.State);}
}
sealed class SteppedClock:TimeProvider{
    long now;readonly List<Due> timers=new();
    public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
    public override long GetTimestamp()=>now;
    internal void Advance(TimeSpan by){now+=by.Ticks;foreach(var t in timers.ToArray())t.Fire(now);}
    public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period){
        var timer=new Due(this,callback,state);timer.Change(dueTime,period);timers.Add(timer);return timer;
    }
    sealed class Due(SteppedClock owner,TimerCallback callback,object? state):ITimer{
        long at=long.MaxValue;
        public bool Change(TimeSpan dueTime,TimeSpan period){at=dueTime<TimeSpan.Zero?long.MaxValue:owner.now+dueTime.Ticks;return true;}
        internal void Fire(long time){if(time<at)return;at=long.MaxValue;callback(state);}
        public void Dispose()=>at=long.MaxValue;
        public ValueTask DisposeAsync(){Dispose();return ValueTask.CompletedTask;}
    }
}
sealed class SteppedStream(int chunks,Action wait):MemoryStream{
    int sent;
    public override bool CanRead=>true;
    public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default){
        if(sent>chunks)return ValueTask.FromResult(0);
        if(sent>0)wait();
        token.ThrowIfCancellationRequested();
        string line=sent<chunks?"data: {\"choices\":[{\"delta\":{\"content\":\"w"+sent+" \"}}]}\n":"data: {\"choices\":[{\"delta\":{},\"finish_reason\":\"stop\"}]}\ndata: [DONE]\n";
        sent++;
        return ValueTask.FromResult(Encoding.UTF8.GetBytes(line,buffer.Span));
    }
}

sealed class ReadMeter(byte[] bytes):MemoryStream(bytes){
    internal long Consumed {get; private set;}
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default){
        int read=await base.ReadAsync(buffer,token);
        Consumed+=read;
        return read;
    }
}
