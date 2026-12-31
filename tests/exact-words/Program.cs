using DrewOrbit;
int bad=0;void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)bad++;}
(string Text,ExactWords.Heard[] Now) Read(ExactWords.Heard[] last,float seconds,params (string Piece,float At)[] pieces){var now=ExactWords.Words([..pieces.Select(p=>p.Piece)],[..pieces.Select(p=>p.At)]);int n=ExactWords.Agree(now,last,(int)(seconds*16000));return (string.Join(' ',now.Take(n).Select(w=>w.Raw)),now);}
var a=Read([],1f,(" In",.3f),(" store",.6f));Check(a.Text=="","a first guess doesn't show");
var b=Read(a.Now,1.3f,(" Install",.3f));Check(b.Text=="","another first word starts again");
var c=Read(b.Now,1.4f,(" Install",1.1f),(" Aud",1.3f));Check(c.Text=="","0.1 s later is too soon for a word that was only just said");
c=Read(b.Now,1.4f,(" Install",.3f),(" Aud",1.1f));Check(c.Text=="Install","for one that was over a while ago it is enough");c=Read(b.Now,1.36f,(" Install",.3f),(" Aud",1.1f));Check(c.Text=="","but not one packet of sound later");
var d=Read(c.Now,1.7f,(" Install",.3f),(" Aud",1.1f),("acity",1.3f));Check(d.Text=="Install","a word shows once two readings agree");
var e=Read(d.Now,2f,(" Install",.3f),(" Aud",1.1f),("acity",1.3f),(".",1.4f));Check(e.Text=="Install Audacity.","the pieces of a word count together, and a mark at its end is no other word");
var f=Read(e.Now,1.4f+.1f,(" Install",.3f),(" Aud",1.1f),("acity",1.45f));Check(f.Text=="Install","a word that is still being spoken waits");
// On a PC that reads quickly the words that are often misread stand a step longer. A third number is the sentence before.
string Quick(float seconds,int before,params string[] words){ExactWords.Heard[] W()=>ExactWords.Words([..words.Select(w=>" "+w)],[..words.Select((_,i)=>.2f+i*.1f)]);var first=W();ExactWords.Agree(first,[],16000,true,before);var now=W();int n=ExactWords.Agree(now,first,16000+(int)(seconds*16000),true,before);return string.Join(' ',now[..n].Select(w=>w.Raw));}
Check(Quick(.1f,0,"Maybe","weather")=="Maybe weather","a first long word shows after 0.1 s");Check(Quick(.1f,0,"Go","to")=="Go","so does a short one, when it is the first");
Check(Quick(.1f,0,"Open","Downloads","and","play")=="Open Downloads" && Quick(.2f,0,"Open","Downloads","and","play")=="Open Downloads and play","a short word waits 0.1 s longer");
Check(Quick(.2f,5,"weather")=="weather","the end of a long sentence isn't its beginning");
// A slow PC looks twice only now and then. A longer word that the quick reader has as well shows at the first look.
string Both(string live,float end,params string[] words){var now=ExactWords.Words([..words.Select(w=>" "+w)],[..words.Select((_,i)=>.2f+i*.1f)]);int n=ExactWords.Agree(now,[],(int)(end*16000),false,0,live);return string.Join(' ',now[..n].Select(w=>w.Raw));}
Check(Both("OPEN DOWNLOADS",1f,"Open","Downloads","please")=="Open Downloads","both readers have it");
Check(Both("OPEN DOWN",1f,"Open","Downloads")=="Open","a word that only one has waits");
Check(Both("TURN IT",1f,"Turn","it","off")=="Turn","so does a short word");
Check(Both("OPEN DOWNLOADS",.5f,"Open","Downloads")=="Open","and one that was only just said");
Check(Both("",1f,"Open")=="" && Both("PLEASE",1f,"Open")=="","without the quick reader's word nothing changes");
long time=0;ExactWords.Clock=()=>time;int reads=0;var go=new SemaphoreSlim(0);var shown=new List<string>();
var r=new ExactWords(x=>{Interlocked.Increment(ref reads);go.Wait();return ("words "+x.Length,[],[]);}){Shown=shown.Add};
var sound=new List<float>(new float[8000]);
r.Hear(sound,false);Check(r.Reading==null,"nothing is read in a pause");
r.Hear(sound,true);sound.AddRange(new float[8000]);r.Hear(sound,true);SpinWait.SpinUntil(()=>reads==1,1000);Check(reads==1,"one reading at a time");
time=600;go.Release();r.Reading!.Wait();Check(shown.SequenceEqual(["words 8000"]),"it shows");
time=1700;r.Hear(sound,true);Thread.Sleep(30);Check(reads==1,"a slow reading of 600 ms rests for 1200 ms, so a busy PC gets fewer");
time=1801;r.Hear(sound,true);SpinWait.SpinUntil(()=>reads==2,1000);Check(reads==2,"then it reads again");
r.End();go.Release();r.Reading!.Wait();Check(shown.Count==1,"words of a finished sentence never show late");
time=9999;ExactWords.Wanted=()=>false;r.Hear(sound,true);Thread.Sleep(30);Check(reads==2,"not during a task");ExactWords.Wanted=null;
r=new ExactWords(_=>throw new IOException()){Shown=shown.Add};r.Hear(sound,true);r.Reading!.Wait();time=99999;sound.AddRange(new float[8000]);r.Hear(sound,true);r.Reading!.Wait();Check(shown.Count==1,"a broken model stays silent and doesn't get stuck");
// A long sentence: every word takes 0.4 s. After a while only its end is read, and nothing gets lost or doubled.
List<(int From,int Length)> parts=new();int misread=-1;string[] say=[..Enumerable.Range(0,24).Select(n=>"w"+n)];
(string,string[],float[]) Speak(float[] x){int from=(int)x[0],n=0;var t=new List<string>();var at=new List<float>();parts.Add((from,x.Length));
    foreach(var w in say){int begins=n++*6400;if(begins<from || begins+3200>from+x.Length)continue;t.Add(" "+(t.Count==0?w.ToUpperInvariant():w)+(from>0 && t.Count==0 && parts.Count==misread?"x":""));at.Add((begins-from)/16000f);}
    return (string.Concat(t),[..t],[..at]);}
foreach(int wrong in new[]{-1,40}){
    parts.Clear();misread=wrong;shown.Clear();time=0;r=new ExactWords(Speak){Shown=shown.Add};
    var talk=new List<float>();
    for(int n=0;n<24*6400;n+=512){for(int k=0;k<512;k++)talk.Add(n+k);time+=32;r.Hear(talk,true);r.Reading?.Wait();}
    string all=string.Join(' ',say);
    Check(shown.All(x=>all.StartsWith(x.Replace("W0","w0"),StringComparison.Ordinal)),"every reading shows the sentence from its start, "+(wrong<0?"end only":"after a misread part"));
    Check(shown[^1].Split(' ').Length>=22,"it keeps up to the end");
    if(wrong<0)Check(parts.Max(x=>x.Length)<16000*4,$"never more than 4 s are read at once ({parts.Max(x=>x.Length)/16000.0:0.0})");
    else Check(parts[^1].From==0,"a part that begins differently is read whole from then on");
}
// With another voice behind the person the sentence is read whole every time. A PC that needs 0.1 s for a second of sound.
foreach(bool behind in new[]{false,true}){
    time=0;long busy=0,until=0;int far=0;r=new ExactWords(x=>{long took=x.Length/160;time+=took;busy+=took;return Speak(x);}){Shown=_=>{}};parts.Clear();misread=-1;
    var talk=new List<float>();
    for(int n=0;n<24*6400;n+=512){for(int k=0;k<512;k++)talk.Add(n+k);until+=32;if(time>until)continue;time=until;if(n>16000*6)far++;long was=busy;r.Hear(talk,true,behind?x=>x[..^1]:null);r.Reading?.Wait();if(n<=16000*6)busy=0;}
    double share=busy/(until-6000d);
    Check(behind?share<.45:share<.95,$"after 6 s of talk, {(behind?"with":"without")} another voice, reading takes {share:0%} of the time");
}
foreach(var (x,y) in new[]{("light","lights"),("notifications","notification"),("open","opened")})Check(ExactWords.Near(x,y),$"\"{x}\" and \"{y}\" are nearly the same");
foreach(string w in new[]{"no","not","don't","can’t","never","25"})Check(ExactWords.Weighs(w),$"\"{w}\" is put right at once");Check(!ExactWords.Weighs("note") && !ExactWords.Weighs("lights"),"other words are not");
foreach(var (x,y) in new[]{("can","can't"),("do","don't"),("do","does"),("20","205"),("close","open"),("light","lightroom"),("on","one")})Check(!ExactWords.Near(x,y),$"\"{x}\" and \"{y}\" are not");
{
    // The readings change between "light" and "lights", and once to another word. Only the other word shows.
    long at=0;ExactWords.Clock=()=>at;string end="lights";var said=new List<string>();
    var eye=new ExactWords(_=>("",[" turn"," off"," the"," "+end," now"],[.1f,.3f,.5f,.7f,.9f])){Shown=said.Add};var talk=new List<float>();
    void Talk(float seconds,Func<int,string> word){int k=0;for(float n=0;n<seconds;n+=.032f){end=word(k++/8);talk.AddRange(new float[512]);at+=200;eye.Hear(talk,true);eye.Reading?.Wait();}}
    Talk(1.6f,_=>"lights");Check(said[^1].Contains("lights"),"\"lights\" shows: "+said[^1]);
    int from=said.Count;Talk(1.6f,k=>k%2==0?"light":"lights");Check(said.Skip(from).All(x=>!x.Split(' ').Contains("light")),"and never gives way while the readings change");
    from=said.Count;Talk(.8f,_=>"fan");Check(said[^1].Contains("the fan"),"another word replaces it: "+said[^1]);
    eye.End();
}
Console.WriteLine(bad==0?"ALL PASSED":bad+" FAILED");return bad;
