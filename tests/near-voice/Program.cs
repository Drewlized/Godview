using DrewOrbit;
// Loudness only: made-up syllables stand in for voices.
int bad=0;void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)bad++;}
static float[] Talk(int blocks,float loud,int seed,int gap=0){ // gap: every so many syllables one pause
    var r=new Random(seed);var x=new float[blocks*512];
    for(int i=0;i<x.Length;i++){int syllable=i/2560;double shape=Math.Sin(Math.PI*(i%2560)/2560)*.75+.25;if(gap>0 && syllable%gap==gap-1)shape=0;x[i]=(float)((r.NextDouble()*2-1)*1.73*loud*shape);}
    return x;
}
static float[] Room(int blocks)=>Talk(blocks,.0004f,1);
static float[] Add(float[] a,float[] b)=>a.Zip(b,(x,y)=>x+y).ToArray();
static (NearVoice N,int Mine,int Behind) Play(float[] x,float usual=0){
    var n=new NearVoice{Usual=()=>usual};int mine=0,behind=0;
    for(int i=0;i+512<=x.Length;i+=512){var b=x[i..(i+512)];double s=0;foreach(float v in b)s+=v*v;if(n.Hear(b,Math.Sqrt(s/512)))mine++;if(n.Behind)behind++;}
    return (n,mine,behind);
}
static double Level(float[] x)=>Math.Sqrt(x.Sum(v=>(double)v*v)/Math.Max(1,x.Length));
foreach(float usual in new[]{0f,.06f}){
    string who=usual==0?"voice unknown: ":"voice known: ";
    var quiet=Room(100).Concat(Talk(60,.05f,3,5)).Concat(Room(40)).ToArray();
    var q=Play(quiet,usual);Check(q.Behind==0 && q.N.Mine(quiet).Length==quiet.Length,who+"a quiet room changes nothing");
    var soft=Room(100).Concat(Talk(60,.012f,3,5)).Concat(Room(40)).ToArray();
    Check(Play(soft,usual).N.Mine(soft).Length==soft.Length,who+"soft speech in a quiet room stays whole");
}
var fan=new float[300*512];{var r=new Random(9);for(int i=0;i<fan.Length;i++)fan[i]=(float)((r.NextDouble()*2-1)*1.73*.004);}
var over=Add(fan,Room(100).Concat(Talk(60,.012f,3,5)).Concat(Room(140)).ToArray());var o=Play(over,.06f);Check(o.Behind==0 && o.N.Mine(over).Length==over.Length,"soft speech over a loud fan stays whole");
var tv=Talk(260,.009f,5);var person=Room(120).Concat(Talk(40,.05f,6)).Concat(Room(100)).ToArray();var both=Add(tv,person);
var p=Play(both,.06f);var mine=p.N.Mine(both);
Check(p.N.Behind,"a voice behind the person is noticed");
Check(mine.Length is >40*512 and <66*512,"what the softer voice said before and after is cut ("+mine.Length/512+" blocks of 40 stay)");
Check(Level(mine)>.02,"the person's part keeps its level ("+Level(mine).ToString("F3")+" of "+Level(person[(120*512)..(160*512)]).ToString("F3")+")");
var alone=Play(tv,.06f);Check(alone.N.Mine(tv).Length==0,"the softer voice alone gives nothing");
Check(alone.Mine<40,"and never holds a sentence open ("+alone.Mine+" of 260 blocks)");
var stranger=Play(tv);Check(stranger.N.Mine(tv).Length>200*512,"with no known voice, the only voice is heard");
var block=tv[..512];Check(Level(alone.N.Quieted(block,false))<Level(block)*.05,"the live reader gets it turned down");
Console.WriteLine(bad==0?"ALL PASSED":bad+" FAILED");return bad;
