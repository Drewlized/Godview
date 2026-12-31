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
// The person speaks up for the first time over a softer voice that goes on all the time. Loudness isn't known yet.
var late=Add(Talk(150,.02f,5),Room(125).Concat(Talk(12,.15f,6)).Concat(Room(13)).ToArray());var first=Play(late);var word=first.N.Mine(late);
Check(word.Length<45*512 && first.N.CutBefore>100*512,"one loud word at the end: what the softer voice said before it is cut ("+word.Length/512+" blocks stay)");
Check(first.N.Loud is >4 and <=16 && first.N.CutAfter>=137*512,"and it counts as one short word ("+first.N.Loud+" blocks)");
var fading=Room(20).Concat(Talk(60,.1f,3,5)).Concat(Talk(60,.05f,4,5)).Concat(Room(20)).ToArray();var fade=Play(fading);
Check(fade.N.Mine(fading).Length==fading.Length && fade.N.Loud==0,"one person who gets quieter stays whole");
// Somebody dictates: one sentence, a pause of a third of a second, and a second sentence with a soft end.
(int Kept,int Of,bool Behind) Second(float[] pause,float[] next,float[]? under=null){
    var one=Room(60).Concat(Talk(60,.09f,3)).Concat(pause).ToArray();var two=next.Concat(Room(12)).ToArray();var all=one.Concat(two).ToArray();if(under!=null)all=Add(all,under);
    var n=new NearVoice{Usual=()=>0};bool behind=false;
    for(int i=0;i+512<=all.Length;i+=512){
        if(i==one.Length){n.Mine(all[..i]);n.End(true);}
        var b=all[i..(i+512)];double q=0;foreach(float v in b)q+=v*v;n.Hear(b,Math.Sqrt(q/512));if(i>=one.Length)behind|=n.Behind;}
    return (n.Mine(all[one.Length..]).Length/512,two.Length/512,behind);
}
var tail=Talk(60,.09f,4).Concat(Talk(50,.034f,8)).ToArray();
var whole=Second(Room(11),tail);Check(whole.Kept==whole.Of && !whole.Behind,"dictation: the soft end of the next sentence stays ("+whole.Kept+" of "+whole.Of+" blocks)");
var answer=Second(Room(11),Talk(60,.02f,8));Check(answer.Kept<answer.Of/2,"a much softer voice right after the person isn't theirs ("+answer.Kept+" of "+answer.Of+" blocks)");
var began=Second(Room(11),tail,Room(125).Concat(Talk(128,.025f,12)).ToArray());Check(began.Behind,"a video that begins in the pause is noticed");
// A loud scene, five seconds of quiet, and then a long request at the person's normal loudness.
(int Kept,int All) After(float[] pause,bool playing,float usual=0){
    var n=new NearVoice{Usual=()=>usual,Playing=()=>playing};var loud=Talk(100,.12f,3,5);var ask=Talk(120,.03f,4,7);
    foreach(var part in new[]{loud,pause,ask}){if(part==ask)n.End(false);for(int i=0;i+512<=part.Length;i+=512){var b=part[i..(i+512)];n.Hear(b,Level(b));}if(part==loud)n.End(true);}
    return (n.Mine(ask).Length,ask.Length);
}
var paused=After(Room(156),false);Check(paused.Kept==paused.All,"a loud scene and a pause: the next long request stays whole");
var headphones=After(Room(156),true,.03f);Check(headphones.Kept==headphones.All,"the same with music in the headphones, once the loudness is known");
// One person whose voice fades to a third, in a room that was still before.
float[] Fade(float to){var x=Talk(200,.05f,8,6);for(int i=0;i<x.Length;i++)x[i]*=1-(1-to)*i/x.Length;return Room(40).Concat(x).Concat(Room(10)).ToArray();}
foreach(float usual in new[]{0f,.05f}){var soft=Fade(.35f);var f=Play(soft,usual);Check(f.Behind==0 && f.N.Mine(soft).Length==soft.Length,"a voice that fades stays whole, usual loudness "+usual);}
// Known loudness: a TV at a fifth that begins in a still room is somebody else.
var set=Room(60).Concat(Talk(200,.01f,5,4)).ToArray();Check(Play(set,.05f).N.Mine(set).Length==0,"a TV that begins in a still room isn't the person");
var hum=After(fan[..(156*512)],false);Check(hum.Kept==hum.All,"the same with a fan");
// Music or a video plays, the loudness isn't known yet, and one sentence was loud. Seen on Drew's PC: every request after it was lost.
foreach(int pause in new[]{60,156}){var still=After(Room(pause),true);Check(still.Kept==still.All,"the same while another app plays that the microphone doesn't hear, after "+pause*.032+" s");}
var video=After(Talk(156,.006f,8,6),true);Check(video.Kept>90*512,"the same over a softer video in the room ("+video.Kept/512+" of "+video.All/512+" blocks stay)");
// The video is all there is. It must not become the person, also not after a pause of a second in it.
(int Kept,int Mine) Video(int silent){
    bool playing=true;var n=new NearVoice{Usual=()=>0,Playing=()=>playing};int mine=0,hush=0;
    void Feed(float[] x){for(int i=0;i+512<=x.Length;i+=512){var b=x[i..(i+512)];double l=Level(b);hush=l<.001?hush+1:0;playing=hush<=31;if(n.Hear(b,l))mine++;}}
    Feed(Talk(100,.12f,3,5));n.End(true);Feed(Talk(120,.025f,8,6));Feed(Room(silent));n.End(false);mine=0;var on=Talk(150,.025f,9,6);Feed(on);return (n.Mine(on).Length,mine);
}
foreach(int silent in new[]{0,15,30,60,150})Check(Video(silent).Kept==0,"a video that goes on after "+silent*.032+" s without sound isn't the person");
// Echo removal leaves bits of a video, much softer than the person and with gaps, in what was a still room.
(int Kept,int Before) Left(bool removing){
    var rest=Room(140);var bit=Talk(26,.02f,8,6);foreach(int at in new[]{8,62})for(int i=0;i<bit.Length;i++)rest[at*512+i]+=bit[i];
    var x=Add(rest,Room(100).Concat(Talk(14,.12f,6)).Concat(Room(26)).ToArray());
    var n=new NearVoice{Usual=()=>.12f,Playing=()=>true,Removing=removing};for(int i=0;i+512<=x.Length;i+=512){var b=x[i..(i+512)];n.Hear(b,Level(b));}
    return (n.Mine(x).Length/512,n.CutBefore/512);
}
Check(Left(true) is {Kept:<40,Before:>85},"what echo removal leaves of a video is cut away before a short word ("+Left(true)+", without the sign "+Left(false)+")");
var clean=Room(100).Concat(Talk(120,.1f,4,7)).Concat(Room(30)).ToArray();var open=new NearVoice{Usual=()=>.1f,Playing=()=>true,Removing=true};
for(int i=0;i+512<=clean.Length;i+=512){var b=clean[i..(i+512)];open.Hear(b,Level(b));}
Check(open.Mine(clean).Length==clean.Length,"and when nothing is left of it, a long sentence stays whole");
// The end of the person's own request gets softer while this PC's sound is being taken out, with and without bits of a video.
foreach(bool bits in new[]{false,true}){
    var x=Room(100).Concat(Talk(60,.1f,4,7)).Concat(Room(12)).Concat(Talk(50,.035f,5,7)).Concat(Room(30)).ToArray();
    if(bits){var bit=Talk(26,.012f,8,6);foreach(int at in new[]{8,62})for(int i=0;i<bit.Length;i++)x[at*512+i]+=bit[i];}
    var n=new NearVoice{Usual=()=>.1f,Playing=()=>true,Removing=true};for(int i=0;i+512<=x.Length;i+=512){var b=x[i..(i+512)];n.Hear(b,Level(b));}
    var kept=n.Mine(x);int end=kept.Length==x.Length?x.Length/512:n.CutAfter/512;
    Check(end>=218 && Level(kept[^((end-180)*512)..^((end-210)*512)])>.015,"a softer end stays whole behind echo removal"+(bits?", and bits of a video before it don't":"")+" ("+end+")");
}
// A video talks before the first request, with an app playing and the loudness not known. It isn't the person's earlier loudness.
{
    var n=new NearVoice{Usual=()=>0,Playing=()=>true};void Feed(float[] x){for(int i=0;i+512<=x.Length;i+=512){var b=x[i..(i+512)];n.Hear(b,Level(b));}}
    Feed(Talk(120,.026f,8,6));n.End(true);Feed(Add(Talk(130,.026f,8,6),Room(60).Concat(Talk(50,.145f,5)).Concat(Room(20)).ToArray()));n.End(true);
    var on=Talk(150,.026f,9,6);Feed(on);Check(n.Mine(on).Length==0,"the video that talked before the first request isn't the person afterwards");
}
// Echo removal leaves clicks of one block that are as loud as a voice, all the time.
{
    var x=Room(100).Concat(Talk(14,.12f,6)).Concat(Room(60)).ToArray();var click=Talk(1,.08f,1);for(int at=6;at<170;at+=9)if(at is <98 or >118)for(int i=0;i<512;i++)x[at*512+i]+=click[i];
    var n=new NearVoice{Usual=()=>.12f,Playing=()=>true,Removing=true};int awake=0;for(int i=0;i+512<=x.Length;i+=512){var b=x[i..(i+512)];bool own=n.Hear(b,Level(b));if(own && i>=124*512)awake++;}
    int kept=n.Mine(x).Length/512;Check(awake==0 && kept<45,$"clicks that echo removal leaves aren't words and don't keep a sentence open ({awake}, {kept} blocks)");
}
var block=tv[..512];Check(Level(alone.N.Quieted(block,false))<Level(block)*.05,"the live reader gets it turned down");
// Another app plays, but the microphone hears only the person: headphones. Over loudspeakers it hears the video.
foreach(bool heard in new[]{false,true}){
    var x=Room(150).Concat(Talk(30,.05f,6)).Concat(Room(20)).ToArray();if(heard)x=Add(x,Talk(200,.009f,5));
    var n=new NearVoice{Usual=()=>.06f,Playing=()=>true};for(int i=0;i<x.Length;i+=512){var b=x[i..(i+512)];n.Hear(b,Level(b));}
    var last=x[^(60*512)..];Check(NearVoice.Unheard(n.Mine(last))==!heard,heard?"a video that the microphone hears is no headphones":"with headphones the voice is the person's");
}
// What is far too soft for a word goes from the front and the back. The words in between stay as they are.
{
    var words=Talk(40,.05f,6,5);var x=Talk(20,.003f,2).Concat(words).Concat(Talk(20,.003f,4)).ToArray();var c=NearVoice.Closer(x)!;
    int loud=c.Length/512-25;Check(loud is >=36 and <=46,$"only the clear part stays ({loud} blocks of 40)");
    Check(Level(c[..4800])==0 && Level(c[^8000..])==0,"with silence around it");
    var closer=NearVoice.Closer(words)!;Check(closer.Length>=words.Length+4800+8000-6*512,"a sentence without anything around it keeps all its words");
    var last=NearVoice.Closer(words.Concat(Talk(4,0,1)).Concat(Talk(8,.02f,7)).ToArray())!;Check(last.Length>=(40+4+4)*512+12800,"a softer last word stays");
    Check(NearVoice.Closer(new float[3*512])==null,"too short for that");
}
Console.WriteLine(bad==0?"ALL PASSED":bad+" FAILED");return bad;
