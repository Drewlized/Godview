// Which reader writes the final words, and that a request is never lost to a missing, slow or broken model.
using DrewOrbit;

int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"ok   ":"FAIL ")+name);if(!ok)failed++;}
var sound=new float[16000];
string Usual(float[] pcm,CancellationToken ct){ct.ThrowIfCancellationRequested();return "usual";}
FinalWords Make(Func<bool> there,Func<ISpeechReader> load)=>new(there,load,Usual,t=>t.Contains("loop"),t=>t is "Stop." or "stop");

int loads=0;
var missing=Make(()=>false,()=>{loads++;return new Fake(_=>"best");});
Check(missing.Read(sound,default)=="usual" && loads==0,"Not installed: the usual reader, and nothing is loaded");

bool there=false;
var later=Make(()=>there,()=>{loads++;return new Fake(_=>"best");});
later.Read(sound,default);there=true;
Check(later.Read(sound,default)=="usual","Just installed: this request does not wait for loading");
await later.Prepare();
Check(later.Read(sound,default)=="best" && loads==1,"The next one uses it, without a restart");

var hold=new ManualResetEventSlim();loads=0;
var slow=Make(()=>true,()=>{Interlocked.Increment(ref loads);hold.Wait();return new Fake(_=>"best");});
var watch=System.Diagnostics.Stopwatch.StartNew();
for(int i=0;i<20;i++)if(slow.Read(sound,default)!="usual")failed++;
Check(watch.ElapsedMilliseconds<500,"A slow load holds up no request");
var both=slow.Prepare();hold.Set();await both;
Check(loads==1 && slow.Ready,"It is loaded once, however often it is asked for");

loads=0;
var damaged=Make(()=>true,()=>{loads++;throw new InvalidDataException("bad file");});
for(int i=0;i<8;i++){Check(damaged.Read(sound,default)=="usual","A damaged model: the usual reader");await damaged.Prepare();}
Check(loads==3 && damaged.Problem=="InvalidDataException","After three tries it is left alone");

Fake? broken=null;
var breaks=Make(()=>true,()=>broken=new Fake(_=>throw new Exception("out of memory")));
await breaks.Prepare();
for(int i=0;i<5;i++)Check(breaks.Read(sound,default)=="usual","A model that fails while reading: the usual reader");
for(int i=0;i<100 && !broken!.Gone;i++)await Task.Delay(10);
Check(broken!.Gone && broken.Reads==3 && !breaks.Ready,"After three failures its memory is given back");

string says="";
var odd=Make(()=>true,()=>new Fake(_=>says));await odd.Prepare();
Check(odd.Read(sound,default)=="usual","No words from it: the usual reader has a look");
says="loop loop";Check(odd.Read(sound,default)=="usual","The same words over and over: the usual reader");
says=" Stop. ";Check(odd.Read(sound,default)=="Stop.","Ordinary words are used");

string second="";int looks=0;string first="";
var near=new FinalWords(()=>true,()=>new Fake(_=>first),(_,_)=>{looks++;return second=="error"?throw new Exception(second):second;},_=>false,t=>t is "Stop." or "stop");
await near.Prepare();
string Near(string a,string b,int length=16000){first=a;second=b;looks=0;return near.Read(new float[length],default);}
Check(Near("Stub.","Stop.")=="Stop.","\"Stub.\" that the usual reader hears as \"Stop.\": stop");
Check(Near("Skip.","Step.")=="Skip." && looks==1,"Any other second reading changes nothing");
Check(Near("Stub.","error")=="Stub.","A second look that fails changes nothing");
Check(Near("Stop.","Stub.")=="Stop." && looks==0,"\"Stop.\" needs no second look");
Check(Near("Go back.","Stop.")=="Go back." && Near("Scroll down now","Stop.")=="Scroll down now" && Near("Stub.","Stop.",48000)=="Stub." && looks==0,"No second look for other words, three words or a longer sound");

foreach(var (heard,want) in new[]{("Um, stop.","Stop."),("Uh... mute.","Mute."),("Um, uh, close.","Close."),("Hmm, go back.","Go back."),("Umbrella shops near me.","Umbrella shops near me."),("Error message.","Error message."),("Open um the browser.","Open um the browser."),("er, stop","Stop")}){
    says=heard;Check(odd.Read(sound,default)==want,$"\"{heard}\" is \"{want}\"");
}
says="Um.";Check(odd.Read(sound,default)=="usual","Only an \"um\": the usual reader has a look");

int turn=0;
var tired=Make(()=>true,()=>new Fake(_=>++turn%50==0?throw new Exception("once"):"best"));await tired.Prepare();
for(int i=0;i<1000;i++)tired.Read(sound,default);
Check(tired.Ready,"Single failures between good readings never switch it off");

// Several callers while the third failure closes the reader. Nobody may use it after that.
int late=0,wrong=0;
for(int round=0;round<300;round++){
    var frail=new Frail(()=>Interlocked.Increment(ref late));
    var shared=Make(()=>true,()=>frail);await shared.Prepare();
    Parallel.For(0,40,new ParallelOptions{MaxDegreeOfParallelism=8},_=>{if(shared.Read(sound,default) is not ("best" or "usual"))Interlocked.Increment(ref wrong);});
}
Check(late==0 && wrong==0,"A closed reader is never used, and every request gets its words");

using var stop=new CancellationTokenSource();
var busy=new Fake(ct=>{ct.WaitHandle.WaitOne(3000);ct.ThrowIfCancellationRequested();return "late";});
var cancels=Make(()=>true,()=>busy);await cancels.Prepare();
var early=Task.Run(()=>cancels.Read(sound,stop.Token));await Task.Delay(100);
var next=Task.Run(()=>{try{return cancels.Read(sound,new CancellationTokenSource(300).Token);}catch(OperationCanceledException){return "ended";}});
stop.Cancel();
try{await early;Check(false,"A reading that is no longer needed ends");}catch(OperationCanceledException){Check(true,"A reading that is no longer needed ends");}
Check(await next=="ended" && cancels.Ready && cancels.Problem==null,"The next one starts at once, and ending is not a failure");

Console.WriteLine(failed==0?"All passed":failed+" failed");
return failed;

sealed class Fake(Func<CancellationToken,string> read):ISpeechReader{
    internal int Reads;internal bool Gone;
    public string Read(float[] pcm,CancellationToken ct){Reads++;return read(ct);}
    public void Dispose()=>Gone=true;
}
sealed class Frail(Action late):ISpeechReader{
    volatile bool gone;
    public string Read(float[] pcm,CancellationToken ct){if(gone)late();if(Random.Shared.Next(3)==0)throw new Exception("memory");Thread.SpinWait(200);if(gone)late();return "best";}
    public void Dispose()=>gone=true;
}
