// When the listener for a short stop over another voice reads, and what counts as a stop. Made-up sounds and readers;
// the recordings with real readers are in tests/spoken-path (stops).
using DrewOrbit;

int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"ok   ":"FAIL ")+name);if(!ok)failed++;}
foreach(var yes in new[]{"Stop.","Stop!","Stop it.","Um, stop.","Uh... stop now.","Please stop.","No, stop!","Stomp.","Unstoppable.","I'm stopping.","You stop.","Stub.","Snub.","Cancel."})Check(RoomStop.Is(yes),$"\"{yes}\" counts");
foreach(var no in new[]{"","Stop?","Stop the music.","Stop watching that folder.","The bus stop is on the left.","Start.","Step back.","Shop for shoes.","Top story.","Stock prices.","How do I stop a download?","He told her to stop.","Stay.","Store."})Check(!RoomStop.Is(no),$"\"{no}\" doesn't");

const float Person=.05f;
var random=new Random(5);
// A word: a buzz with the sound of a vowel, so that Hush takes it for a voice.
float[] Word(int blocks,float loud){var x=new float[blocks*512];for(int i=0;i<x.Length;i++){double t=i/16000.0,v=0;for(int h=1;h<30;h++)v+=Math.Sin(2*Math.PI*130*h*(1+.02*Math.Sin(12*t))*t)/h*(h is >3 and <9?1.6:.7);x[i]=(float)(v*loud*Math.Sin(Math.PI*(i+1)/x.Length));}double s=Math.Sqrt(x.Sum(v=>(double)v*v)/x.Length);return x.Select(v=>(float)(v*loud/s)).ToArray();}
float[] Hum(int blocks)=>Enumerable.Range(0,blocks*512).Select(_=>(float)(random.NextDouble()-.5)*.002f).ToArray();
int reads=0,said=0;string words="Stop.";var sizes=new List<int>();Exception? problem=null;
RoomStop.Said=()=>Interlocked.Increment(ref said);
string Reader(float[] x,CancellationToken ct){reads++;sizes.Add(x.Length);if(problem!=null)throw problem;return words;}
int Play(RoomStop r,float[] x,bool behind=true,double person=Person){
    reads=said=0;sizes.Clear();
    for(int i=0;i+512<=x.Length;i+=512){var b=x[i..(i+512)];double s=0;foreach(float v in b)s+=v*v;r.Push(b,Math.Sqrt(s/512),behind,person);}
    r.Reading.Wait();return said;
}
using var one=new RoomStop(()=>new MainVoice(HushFile.Get()),Reader);
var spoken=Hum(60).Concat(Word(16,Person)).Concat(Hum(40)).ToArray();
RoomStop.Wanted=()=>false;Play(one,spoken);Check(reads==0,"Nothing runs: nothing is read");
RoomStop.Wanted=()=>true;Play(one,Hum(5));Thread.Sleep(1500); // The model loads.
Play(one,spoken,false);Check(reads==0,"No other voice: nothing is read");
Play(one,spoken);Check(reads==1 && said==1,$"A short word that stands out is read once ({reads}), and a stop is told once ({said})");
Check(sizes.Count==1 && sizes[0] is >16*400 and <16*2200,"Only that word and a little around it is read");
words="Open Notepad.";Play(one,spoken);Check(reads==1 && said==0,"Another word is no stop");words="Stop.";
Play(one,Hum(60).Concat(Word(16,Person*.12f)).Concat(Hum(40)).ToArray());Check(said==0,"A far softer one isn't the person");
Play(one,Hum(60).Concat(Enumerable.Range(0,8).SelectMany(_=>Word(16,Person))).Concat(Hum(40)).ToArray());Check(said==0,"A long sentence isn't a short stop");
using var two=new RoomStop(()=>new MainVoice(HushFile.Get()),(x,ct)=>"Starby?",Reader);Play(two,Hum(5));Thread.Sleep(1500);
Play(two,spoken);Check(said==1,"The second reader can hear it too");
problem=new IOException("broken");Play(one,spoken);Check(said==0,"A reader that fails does nothing");problem=null;
Play(one,spoken);Check(said==1,"And the next stop works");
using var none=new RoomStop(()=>throw new FileNotFoundException(),Reader);Play(none,Hum(5));Thread.Sleep(200);Play(none,spoken);Check(said==0,"Without the model it stays silent, and nothing breaks");
Console.WriteLine(failed==0?"All passed":failed+" failed");return failed;
