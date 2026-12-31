using DrewOrbit;
int bad=0;void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)bad++;}
float[] Say(float loud){var x=new float[16000];for(int i=4000;i<12000;i++)x[i]=(float)(loud*1.414*Math.Sin(i*.3));return x;}
bool Is(AutoLevel a,float v)=>a.Usual>v*.9f && a.Usual<v*1.1f;
var a=new AutoLevel();a.Understood(Say(.06f));a.Understood(Say(.06f));Check(!a.Sure,"two requests are not enough");
a.Understood(Say(.06f));Check(a.Sure && Is(a,.06f),"three are");
for(int i=0;i<4;i++)a.Understood(Say(.004f));Check(Is(a,.06f),"four lines from a softer voice change nothing");
a.Understood(Say(.055f));for(int i=0;i<4;i++)a.Understood(Say(.004f));Check(a.Usual>.054f,"and they start from zero after a request of the person's own");
for(int i=0;i<9;i++)a.Understood(Say(.1f),false);Check(a.Usual<.066f,"while another app plays, nothing changes it");
a=new AutoLevel();for(int i=0;i<7;i++)a.Understood(Say(.010f));Check(a.Sure && a.Keep,"a TV in the room was learned first");
a.Understood(Say(.14f));Check(a.Sure && Is(a,.14f),"the first request of the person replaces it at once");Check(!a.Keep,"one request isn't saved");
a.Understood(Say(.13f));a.Understood(Say(.14f));Check(a.Keep && a.Usual>.12f,"three are");
a=new AutoLevel(.010f);a.Understood(Say(.14f),false);Check(a.Sure && Is(a,.14f) && !a.Keep,"a wrongly saved value goes at once too, also while a video plays");
a=new AutoLevel(.06f);a.Understood(Say(.15f));for(int i=0;i<5;i++)a.Understood(Say(.06f));Check(Is(a,.06f),"after one shout, five normal requests bring it back");
a=new AutoLevel();foreach(float v in new[]{.004f,.004f,.06f})a.Understood(Say(v));Check(Is(a,.06f) && !a.Sure,"the louder one of two voices counts");
a=new AutoLevel();for(int i=0;i<5;i++)a.Understood(Say(.05f),false);Check(!a.Sure,"with music on, five are not enough");
a.Understood(Say(.05f),false);Check(a.Sure && Is(a,.05f),"six at one loudness are");
a=new AutoLevel(.06f);for(int i=0;i<5;i++)a.Understood(Say(.02f));Check(Is(a,.02f) && a.Sure,"a microphone that was turned down is learned after five");
// How much a sound is lifted: room noise first, then whatever comes, at the level of the microphone's slider.
float Lift(AutoLevel l,double set,double seconds,Func<int,double> loud){var r=new Random(5);for(int i=0;i<seconds*31.25;i++){var x=new float[512];double v=loud(i);for(int k=0;k<512;k++)x[k]=(float)((Math.Sin(k*.3)*v*1.41+(r.NextDouble()*2-1)*.0004)*set+(r.NextDouble()*2-1)*.000015);l.Apply(x);if(x.Any(y=>Math.Abs(y)>1))return -1;}return l.Gain;}
double Words(int i)=>i%100<50 && i%8<6?.06:0;
Check(Lift(new(),1,8,_=>0)==1 && Lift(new(),1,8,Words)==1,"a normal microphone stays as it is");
Check(Lift(new(),1,20,i=>i%100<60?.004:0)==1,"a quiet TV beside a normal microphone isn't lifted");
Check(Lift(new(){SetLow=false},.1,20,_=>0)==1 && Lift(new(.06f){SetLow=false},.1,20,i=>i%100<60?.04:0)==1,"nor is anything in a very quiet room, when Windows has the microphone up");
Check(Lift(new(.006f){SetLow=false},.1,4,_=>0)>7,"a voice that is known to be soft is lifted all the same");
Check(Lift(new(),.1,4,_=>0) is >8 and <40 && Lift(new(),.1,20,Words) is >4 and <12,"at ten percent the voice comes up to its usual level");
var knocked=new AutoLevel();Lift(knocked,.1,4,_=>0);Lift(knocked,.1,.1,_=>.6);Check(Lift(knocked,.1,3,_=>0)>8,"a door that slams doesn't keep it soft");
Check(Lift(new(.06f),1,20,Words)==1 && Lift(new(.06f),.1,4,_=>0)>4,"a slider that was turned down since is noticed, although the voice is known");
Check(Lift(new(.006f),.1,4,_=>0) is >7 and <8 && Lift(new(.006f),1,3,i=>i<60?0:.06)>0,"a known soft microphone is lifted at once, and nothing leaves the scale when it's loud again");
var down=new AutoLevel(.06f);Lift(down,.1,3,_=>0);for(int i=0;i<4;i++)down.LeftOut(Say(.006f*down.Gain));Check(Is(down,.06f),"four soft requests that were left out change nothing");
down.LeftOut(Say(.006f*down.Gain));Check(Is(down,.006f),"five in a row do, when nothing loud came for minutes");
var here=new AutoLevel(.06f);Lift(here,1,3,Words);for(int i=0;i<9;i++)here.LeftOut(Say(.006f));Check(Is(here,.06f),"but never while the person is heard at the usual level");
var evening=new AutoLevel(.06f);Lift(evening,1,3,Words);evening.Understood(Say(.06f));Lift(evening,1,600,i=>i%100<60?.004:0);for(int i=0;i<6;i++){evening.LeftOut(Say(.004f));Lift(evening,1,600,j=>j%100<60?.004:0);}
Check(Is(evening,.06f) && evening.Gain==1,"a TV that runs alone for an hour is neither lifted nor taken for the person");
Console.WriteLine(bad==0?"ALL PASSED":bad+" FAILED");return bad;
