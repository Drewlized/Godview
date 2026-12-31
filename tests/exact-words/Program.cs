using DrewOrbit;
int bad=0;void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)bad++;}
Check(ExactWords.Settled(" Open Spotify",[" Open"," Spot","ify"],[.1f,.6f,.9f],1f)=="Open","a word still being spoken waits, from its first piece");
Check(ExactWords.Settled(" Open Spotify.",[" Open"," Spot","ify","."],[.1f,.5f,.6f,.65f],1.2f)=="Open Spotify.","finished words show");
Check(ExactWords.Settled(" Hey",[" Hey"],[.3f],.4f)=="","a first guess alone doesn't show");
long time=0;ExactWords.Clock=()=>time;int reads=0;var go=new SemaphoreSlim(0);var shown=new List<string>();
var r=new ExactWords(x=>{Interlocked.Increment(ref reads);go.Wait();return ("words "+x.Length,[],[]);}){Shown=shown.Add};
var sound=new List<float>(new float[8000]);
r.Hear(sound,false);Check(r.Reading==null,"nothing is read in a pause");
r.Hear(sound,true);sound.AddRange(new float[8000]);r.Hear(sound,true);SpinWait.SpinUntil(()=>reads==1,1000);Check(reads==1,"one reading at a time");
time=600;go.Release();r.Reading!.Wait();Check(shown.SequenceEqual(["words 8000"]),"it shows");
time=1700;r.Hear(sound,true);Thread.Sleep(30);Check(reads==1,"a reading of 600 ms rests for 1200 ms");
time=1801;r.Hear(sound,true);SpinWait.SpinUntil(()=>reads==2,1000);Check(reads==2,"then it reads again");
r.End();go.Release();r.Reading!.Wait();Check(shown.Count==1,"words of a finished sentence never show late");
time=9999;ExactWords.Wanted=()=>false;r.Hear(sound,true);Thread.Sleep(30);Check(reads==2,"not during a task");ExactWords.Wanted=null;
r=new ExactWords(_=>throw new IOException()){Shown=shown.Add};r.Hear(sound,true);r.Reading!.Wait();time=99999;sound.AddRange(new float[8000]);r.Hear(sound,true);r.Reading!.Wait();Check(shown.Count==1,"a broken model stays silent and doesn't get stuck");
Console.WriteLine(bad==0?"ALL PASSED":bad+" FAILED");return bad;
