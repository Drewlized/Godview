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
Console.WriteLine(bad==0?"ALL PASSED":bad+" FAILED");return bad;
