using System.Diagnostics;
using System.Text.Json;
using DrewOrbit;
using K=DrewOrbit.OpeningRequest.Kind;

int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
string? save=args.SkipWhile(a=>a!="--save").Skip(1).FirstOrDefault();

// Wording
void Means(K kind,string value,params string[] all){
    foreach(var q in all){var got=OpeningRequest.Read(q);Check(got==new OpeningRequest.Ask(kind,value),$"\"{q}\" should be {kind} {value}, not {got}");}
}
void Nothing(params string[] all){foreach(var q in all)Check(OpeningRequest.Read(q)==null,$"\"{q}\" is about something else, not {OpeningRequest.Read(q)}");}
Means(K.Start,"rings","change the opening to the rings","Change the opening to rings.","please change your opening to the rings","use the rings opening","set the opening to the rings","make the opening the rings","I want the rings as my opening","can you switch the opening animation to the rings","the opening should be the rings","rings opening","Godview, use the rings for the opening");
Means(K.Start,"threads","use the threads opening","change the intro to the threads","Use the threads opening, please","change the opening to the light threads","change Godview's opening to the threads","change the startup animation to the threads");
Means(K.Start,"eclipse","change the opening to the eclipse","use the eclipse opening");
Means(K.Start,"streams","change the opening to two streams","use the streams opening");
Means(K.Start,"voice","change the opening to your voice","use the voice opening","change the opening to the voice one");
Means(K.Start,"galaxies","change the opening to two galaxies","use the galaxy opening","change the opening to the one with the galaxies");
Means(K.Start,"eye","change the opening to the eye","use the eye opening");
Means(K.Start,"glass","change the opening to the glass","use the glass opening","change the opening to the shattered glass","use the broken screen opening","change the opening to the broken glass");
Means(K.Start,"deep","change the opening to the deep","use the deep opening","change the opening to the jellyfish","use the jellyfish opening","change the opening to the one with the jellyfish","change the opening to the creature of light");
Means(K.Next,"","next opening","the next opening","Next opening, please.","play the next opening","show me the next opening","switch to the next opening","change the opening to the next one","go to the next opening","change to the next opening");
Means(K.Play,"deep","play the jellyfish opening","show me the deep opening");Means(K.Play,"glass","play the shattered glass opening");
Means(K.Start,"none","no opening","no opening please","turn off the opening","turn the opening off","disable the opening animation","don't show the opening","don't play the opening anymore","change the opening to none","skip the opening from now on");
Means(K.Start,"mix","surprise me with openings","surprise me with the opening","a different opening each time","use a different opening every time","a random opening","change the opening to something different every time","change the opening to a surprise","mix the openings","change the opening to a random one each time");
Means(K.Play,"","play the opening","show me the opening","play the opening again","Play the opening.","run the opening animation","watch the opening","preview the opening");
Means(K.Play,"rings","play the rings opening","show me the rings opening","preview the rings opening","play the opening rings");
Means(K.Menu,"line","change the menu style to light line","change the menu style to the light line","use the light line menu style","set the menu animation to light line","use light line for the menu style","menu style light line","change the menu style to line");
Means(K.Menu,"circle","change the menu style to the circle","use the circle menu style","switch the menu style to circle");
Means(K.Menu,"weave","change the menu style to threads","use the threads menu style");
Means(K.Menu,"glitch","change the menu style to the glitch","use the glitchy menu style");
Means(K.Menu,"liquid","change the menu style to liquid","use the water drop menu style","change the menu style to water");
Means(K.Menu,"star","change the menu style to the star gate","use the stargate menu style","change the menu style to the star");
Means(K.Menu,"tiles","change the menu style to tiles","use the tiles menu style","change the menu style to small squares");
Means(K.Menu,"bolt","change the menu style to lightning","use the lightning bolt menu style","change the menu style to the one with the lightning");
Means(K.Menu,"next","next menu style","the next menu style please","use the next menu style","switch to the next menu style","change the menu style to the next one","show me the next menu style");
Means(K.Menu,"none","no menu style","no menu animation","turn off the menu animation","turn the menu effects off","change the menu style to none");
Means(K.Menu,"mix","surprise me with menu styles","surprise me with the menu style","a different menu style each time","change the menu style to a different one every time","mix the menu styles");
Means(K.Sound,"off","turn off the opening sounds","turn the menu sounds off","no opening sound","opening and menu sounds off","turn off the sound of the opening","turn off the opening and menu sounds");
Means(K.Sound,"on","turn on the opening sounds","turn the menu sounds back on","opening sounds on","turn on the opening and menu sounds");
Means(K.ListStarts,"","what openings are there","which openings do you have","list the openings");
Means(K.ListMenus,"","what menu styles are there","which menu styles do you have?");
Means(K.UnknownStart,"","change the opening");
Means(K.UnknownMenu,"","change the menu style to the dragon","change the menu style to unfold","change the menu style");
Nothing("skip the intro","skip intro","stop the intro","play the intro","skip the opening","mute the intro","change the intro to a question","change the opening to something shorter","set the opening to monday","open the menu","close the menu","open the start menu","show me the menu","change the style","make it bigger","change the opening hours to nine","what are the opening hours","when is the opening","play the opening of the movie","play the opening song","what is the opening","open the rings","play the rings","use threads","skip the intro of this video","read the opening paragraph","change the opening sentence to hello","open the file menu","no","","turn off the sound","stop","what's on the menu",
    "type change the opening to the rings","search for opening styles","what do you think of the opening","the grand opening","change the title of the opening to the rings","remind me about the opening","when is the next opening","next","next one","the storm","play the storm","what is the next opening of the store","open the screen","delete the menu","the menu","opening","play the opening theme","is there an opening on friday");
foreach(var o in Openings.Offered)foreach(var q in new[]{$"change the opening to {o.Title}",$"use {o.Title} opening",$"play {o.Title} opening"})Check(OpeningRequest.Read(q)?.Value==o.Id,"its own name works: "+q+" "+OpeningRequest.Read(q));
foreach(var m in Openings.OfferedMenus)foreach(var q in new[]{$"change the menu style to {m.Title}",$"use the {m.Title} menu style".Replace("the The","the")})Check(OpeningRequest.Read(q)==new OpeningRequest.Ask(K.Menu,m.Id),"its own name works: "+q+" "+OpeningRequest.Read(q));
// The floating answer has its own "change the style".
foreach(var q in new[]{"change the menu style to threads","use the circle menu style","no opening"})Check(ReplyChange.Read(q,false,false)==null,"the floating answer leaves this alone: "+q);
foreach(K kind in Enum.GetValues<K>()){
    foreach(var value in kind switch{K.Start=>[..Openings.Offered.Select(o=>o.Id),"none","mix"],K.Menu=>[..Openings.OfferedMenus.Select(o=>o.Id),"none","mix"],K.Sound=>new[]{"on","off"},_=>[""]}){
        string words=OpeningRequest.Reply(new(kind,value),new());
        Check(kind==K.Play || words.Length>10 && !words.Contains("  ") && !words.Contains(" .") && (words[^1] is '.') && !words.Contains("  "),$"an answer for {kind} {value}: {words}");
    }
}

// "Next" goes through all of them and starts again.
{var seen=new List<string>();string at="line";for(int i=0;i<Openings.OfferedMenus.Count();i++)seen.Add(at=Openings.MenuAfter(at));
Check(at=="line" && seen.Distinct().Count()==8,"the next menu style visits all eight: "+string.Join(" ",seen));
Check(Openings.MenuAfter("none")=="line" && Openings.MenuAfter("mix")=="line","the next one after none or a mix is the first");}

// What the settings show
foreach(var o in Openings.All)Check(o.Says.Length is >10 and <60 && !o.Says.EndsWith('.'),"a sentence for "+o.Id);
foreach(var m in Openings.Menus)Check(m.Says.Length is >10 and <60 && !m.Says.EndsWith('.'),"a sentence for "+m.Id);

// The saved choice
{
    var normal=new OpeningChoice();
    Check(normal is {Start:"threads",Menu:"line",Sound:true},"the normal choice is The threads, Light line and sound");
    Check(OpeningChoice.Checked(null)==normal,"nothing saved gives the normal choice");
    Check(OpeningChoice.Checked(new("dragon","dragon",false,"dragon"))==normal with{Sound=false},"unknown names give the normal ones and keep the rest");
    Check(OpeningChoice.Checked(new("storm","unfold",true,"storm"))==normal,"the two that were taken out give the normal ones");
    Check(OpeningChoice.Checked(new(null!,null!,true,null!))==normal,"missing names give the normal ones");
    foreach(var start in Openings.Offered.Select(o=>o.Id).Append("none").Append("mix"))foreach(var menu in Openings.OfferedMenus.Select(o=>o.Id).Append("none").Append("mix"))foreach(bool sound in new[]{true,false}){
        var choice=new OpeningChoice(start,menu,sound,"threads");
        Check(OpeningChoice.Checked(JsonSerializer.Deserialize<OpeningChoice>(JsonSerializer.Serialize(choice)))==choice,"saved and read again: "+choice);
    }
    Check(OpeningChoice.Checked(JsonSerializer.Deserialize<OpeningChoice>("{\"Start\":\"none\"}"))==normal with{Start="none"},"an older file without the other values");
    for(int dice=-9;dice<40;dice++){
        var next=Openings.Next("mix","threads",dice);
        Check(next is {Ready:true} && (next.Id!="threads" || Openings.Offered.Count()==1),"a mix changes: "+next?.Id);
        Check(Openings.NextMenu("mix","line",dice) is {Ready:true} m && m.Id!="line","a menu mix changes");
        Check(Openings.Next("none","",dice)==null && Openings.NextMenu("none","",dice)==null && Openings.Next("eye","",dice)?.Id==(Openings.Find("eye")?.Id),"a choice stays");
    }
    var walk=new OpeningChoice();var met=new List<string>();
    for(int n=0;n<Openings.Offered.Count();n++){var next=Openings.After(walk);Check(next.Id!=walk.Start,"next is another one");met.Add(next.Id);walk=walk with{Start=next.Id};}
    Check(met.Distinct().Count()==Openings.Offered.Count() && walk.Start=="threads","next goes through all of them and comes round");
    Check(Openings.After(new("mix",Last:"deep")).Id=="threads" && Openings.After(new("none")).Id==Openings.All[0].Id,"next after a mix is the one after the last, and there is always one");
    Check(string.Join(" ",Openings.All.Select(o=>o.Id))=="glass deep threads eclipse streams voice galaxies rings eye","the order of the list");
    Check(Openings.All.Select(o=>o.Id).Distinct().Count()==Openings.All.Length && Openings.Menus.Select(o=>o.Id).Distinct().Count()==Openings.Menus.Length,"every name is used once");
}

// The way to the small bar
foreach(var o in Openings.All){
    Check(o.Hit<o.Name && o.Name<o.Land && o.Land<o.End && o.End<9,$"{o.Id}: the moments are in order");
    foreach(var (x,y,r) in new[]{(0f,.88f,.075f),(-1.2f,.6f,.05f),(1.6f,-.9f,.1f)}){
        var start=OpeningPath.Land(o,o.Land-.01f,x,y,r,4);var end=OpeningPath.Land(o,o.End,x,y,r,4);
        Check(start is {X:0,Y:0,Size:1},$"{o.Id}: still in the middle before it lands");
        if(o.Jumps){
            var gone=OpeningPath.Land(o,o.Land+Opening.Shrinks,x,y,r,4);
            Check(gone is {X:0,Y:0,Size:<.01f,Edge:0} && end is {X:0,Y:0,Edge:0},$"{o.Id}: shrinks to a point where it is, and only its spark jumps: {gone}");
            float size=2,rim=99;for(float t=o.Land;t<=o.End;t+=.01f){var at=OpeningPath.Land(o,t,x,y,r,4);Check(at.Size<=size && at.Edge<=rim && float.IsFinite(at.Edge),"it only gets smaller");size=at.Size;rim=at.Edge;}
            continue;
        }
        Check(Math.Abs(end.X-x)<.001 && Math.Abs(end.Y-y)<.001 && Math.Abs(end.Size*.7-r)<.001,$"{o.Id}: ends on the circle of the small bar: {end}");
        float before=9;for(float t=o.Land;t<=o.End;t+=.02f){var at=OpeningPath.Land(o,t,x,y,r,4);Check(at.Size<=before && float.IsFinite(at.Edge),"it only gets smaller");before=at.Size;}
    }
    Check(OpeningPath.Fade(o,0).In==0 && OpeningPath.Fade(o,1)==(1,1) && OpeningPath.Fade(o,o.Over).Out<.001,$"{o.Id}: fades in and out");
    Check(o.Hit<o.Free && o.Free<=o.End && o.Arrives>o.Land && o.Arrives<o.End,$"{o.Id}: a click leads to its last part, and then clicks go through");
    Check(OpeningPath.Air(o,o.Free+.5f)>.99 || o.Jumps || o.Glass,$"{o.Id}: the desktop is seen when clicks go through");
    Check(OpeningPath.Cover(o,0)==1 && OpeningPath.Cover(o,o.Whole)==1 && OpeningPath.Cover(o,o.Over)<.001 && OpeningPath.Whole(o,0) && OpeningPath.Whole(o,o.End) && !OpeningPath.Whole(o,o.Hit),$"{o.Id}: the glass begins and ends whole");
}
// Displays beside each other
{
    OpeningPath.Display[] three=[new(-1920,100,1920,1080,1),new(0,0,2560,1440,1.25),new(2560,-60,1920,1200,1)];
    var v=OpeningPath.Views(three,1);
    var middle=v[1].At(1280,720);Check(Math.Abs(middle.X)<1e-4 && Math.Abs(middle.Y)<1e-4,"the middle of the main display is the middle of the picture");
    Check(Math.Abs(v[1].At(0,0).Y-1)<1e-4 && Math.Abs(v[1].At(0,1440).Y+1)<1e-4,"the main display is two high");
    Check(Math.Abs(v[0].At(1920,0).X-v[1].At(0,0).X)<1e-3 && Math.Abs(v[2].At(0,0).X-v[1].At(2560,0).X)<1e-3,"the picture goes on at the shared edges");
    Check(v[0].StepX>v[1].StepX && Math.Abs(v[0].StepX/v[1].StepX-1.25)<1e-3,"the same size for the eye on displays with another scale");
    float side=OpeningPath.Side(v,three,1);Check(side is >2.5f and <3.6f,"the middle of the side displays: "+side);
    var one=OpeningPath.Views([new(0,0,1920,1080,1)],0);Check(Math.Abs(OpeningPath.Side(one,[new(0,0,1920,1080,1)],0)-1.102)<.02,"one display: "+OpeningPath.Side(one,[new(0,0,1920,1080,1)],0));
    var tall=OpeningPath.Views([new(0,0,1080,1920,1)],0);Check(tall[0].At(1080,0).X<1,"a display on its side fits the whole circle: "+tall[0].At(1080,0).X);
}

// How much of the graphics card
{
    Check(OpeningPace.Every(60,false)==1 && OpeningPace.Every(75,false)==1 && OpeningPace.Every(144,false)==2 && OpeningPace.Every(165,false)==3 && OpeningPace.Every(240,false)==4 && OpeningPace.Every(0,false)==1 && OpeningPace.Every(1,false)==1,"never more than 75 pictures a second");
    Check(OpeningPace.Every(60,true)==1 && OpeningPace.Every(144,true)==2 && OpeningPace.Every(240,true)==2 && OpeningPace.Every(300,true)==3,"up to 125 when the card has room");
    double[] beside=[.34,.34];OpeningPace.Rate Pick(int hertz,double cost,bool ai=false)=>OpeningPace.Choose(hertz,cost,beside,ai);
    Check(Pick(240,.5)==new OpeningPace.Rate(2,true) && Pick(240,1.5)==new OpeningPace.Rate(2,false) && Pick(240,2.4)==new OpeningPace.Rate(4,true) && Pick(240,3)==new OpeningPace.Rate(4,false) && Pick(240,30)==new OpeningPace.Rate(4,false),"as often as a quarter of the card allows");
    Check(Pick(240,.5,true)==new OpeningPace.Rate(4,false) && Pick(60,.5,true).Every==1,"never fewer than 60 while the AI needs the card");
    foreach(int hertz in new[]{60,144,240,300})foreach(double cost in new[]{.3,.9,1.6,2.2,3}){var r=Pick(hertz,cost);if(cost<=OpeningPace.Budget(hertz/(double)OpeningPace.Every(hertz,false),beside))Check(cost*hertz/r.Every*(1+.68*(r.SidesToo?1:.5))<=250.01,$"{hertz} Hz, {cost} ms: within a quarter");}
    {
        // The processor comes around up to 3 ms late, and twice a picture is left out.
        var shake=new Random(5);var beat=new OpeningPace.Beat();double at=0,last=0,worst=0;const double one=1/240d;
        for(int n=0;n<900;n++){at+=2*one*(n is 300 or 600?2:1);double t=beat.Next(at+shake.NextDouble()*.003,2,240);if(n>60 && n is not (300 or 600))worst=Math.Max(worst,Math.Abs(t-last-2*one));last=t;Check(Math.Abs(t-at)<.006,"the film stays with the clock");}
        Check(worst<.0004,"even steps although the processor trembles: "+worst*1000+" ms");
        beat=new();beat.Next(0,1,60);Check(beat.Next(2,1,60)==2,"goes on after a long stop");
    }
    Check(OpeningPace.Sharp(1920,1080,true)==1 && OpeningPace.Sharp(3840,2160,true)==.5 && OpeningPace.Sharp(1080,1920,false)<.6 && OpeningPace.Sharp(800,600,false)==1,"no more pixels than one can see");
    Check(Enumerable.Range(0,8).All(n=>OpeningPace.Turn(n,0,false)!=OpeningPace.Turn(n,1,false) && OpeningPace.Turn(n,0,true) && OpeningPace.Turn(n,0,false,true)),"the side displays take turns");
    double budget=OpeningPace.Budget(60,[.34,.34]);Check(Math.Abs(budget*60*(1+.34)-250)<.01 && budget is >3 and <3.2,"all displays together stay within a quarter: "+budget);
    Check(OpeningPace.Begin(0,0,false)==OpeningPace.How.Whole && OpeningPace.Begin(.1,.9,false)==OpeningPace.How.Gentle && OpeningPace.Begin(.5,.9,false)==OpeningPace.How.Short && OpeningPace.Begin(0,0,true)==OpeningPace.How.Short,"whole, gentle or short");
    (string,double)[] seen=[("pid_10_luid_0x00000000_0x0000AB12_phys_0_eng_0_engtype_3D",30),("pid_11_luid_0x00000000_0x0000AB12_phys_0_eng_0_engtype_3D",25),("pid_12_luid_0x00000000_0x0000AB12_phys_0_eng_5_engtype_Compute_0",60),
        ("pid_7_luid_0x00000000_0x0000AB12_phys_0_eng_0_engtype_3D",90),("pid_10_luid_0x00000000_0x0000FFFF_phys_0_eng_0_engtype_3D",99),("pid_10_luid_0x00000000_0x0000AB12_phys_0_eng_3_engtype_VideoDecode",99),("pid_10_luid_0x00000000_0x0000ab12_phys_0_eng_1_engtype_Copy",99),("_Total",99),("pid_x",9)];
    var use=OpeningPace.Read(seen,"luid_0x00000000_0x0000AB12",7,id=>id==12);
    Check(Math.Abs(use.Others-.55)<1e-9 && Math.Abs(use.Engine-.60)<1e-9,"others and the AI apart, without this program, films and copies: "+use);
    Check(OpeningPace.Read([],"",7,_=>false)==(0,0),"nothing to count");
    foreach(var o in Openings.All)Check(o.Stands>o.Hit && o.Stands<=o.Land && o.ShortFrom>o.Hit && o.Over-o.ShortFrom<3,$"{o.Id}: a short version: {o.Stands}, {o.Over-o.ShortFrom:0.0} s");
    var whole=new short[96000*2];Array.Fill(whole,(short)1000);var tail=OpeningScore.Tail(whole,1);Check(tail.Length==96000 && tail[0]==0 && tail[^1]==1000 && OpeningScore.Tail(whole,9).Length==0,"the end of the sound");
}

// Sounds
foreach(var o in Openings.All){
    var clock=Stopwatch.StartNew();var pcm=OpeningScore.Render(o);double ms=clock.Elapsed.TotalMilliseconds;
    double Loud(double a,double b){double s=0;int n=0;for(int i=(int)(a*48000)*2;i<Math.Min(pcm.Length,(int)(b*48000)*2);i++,n++)s+=(double)pcm[i]*pcm[i];return Math.Sqrt(s/Math.Max(1,n))/32768;}
    int peak=pcm.Max(v=>Math.Abs((int)v));
    Console.WriteLine($"  {o.Id}: {pcm.Length/96000.0:0.0} s made in {ms:0} ms, peak {peak/32768.0:0.00}, before {Loud(o.Hit-.12,o.Hit-.03):0.000}, hit {Loud(o.Hit,o.Hit+.25):0.000}, end {Loud(o.Over+.9,o.Over+1.05):0.0000}");
    Check(peak is >8000 and <31000,$"{o.Id}: loud enough and never clipped: {peak}");
    Check(Loud(o.Hit,o.Hit+.25)>2*Loud(o.Hit-.12,o.Hit-.03),$"{o.Id}: a breath of quiet before the hit");
    Check(Loud(o.Over+.9,o.Over+1.05)<.01 && pcm[^1]==0 && pcm[^2]==0,$"{o.Id}: ends in silence");
    Check(pcm.AsSpan().SequenceEqual(OpeningScore.Render(o)),$"{o.Id}: the same every time");
    if(save!=null)Wav(o.Id,pcm);
}
foreach(var m in Openings.Menus)foreach(var moment in Enum.GetValues<OpeningScore.MenuMoment>()){
    var pcm=OpeningScore.Render(m,moment);
    Check((pcm==null)==(moment==OpeningScore.MenuMoment.Hide),$"{m.Id} {moment}: a sound except when it hides");
    if(pcm==null)continue;
    int peak=pcm.Max(v=>Math.Abs((int)v));Check(peak is >1200 and <24000 && pcm[^1]==0,$"{m.Id} {moment}: soft and short: {peak}");
    if(save!=null)Wav(m.Id+"-"+moment.ToString().ToLowerInvariant(),pcm);
}
void Wav(string name,short[] pcm){
    Directory.CreateDirectory(save!);using var w=new BinaryWriter(File.Create(Path.Combine(save!,name+".wav")));
    w.Write("RIFF"u8);w.Write(36+pcm.Length*2);w.Write("WAVEfmt "u8);w.Write(16);w.Write((short)1);w.Write((short)2);w.Write(48000);w.Write(192000);w.Write((short)4);w.Write((short)16);w.Write("data"u8);w.Write(pcm.Length*2);foreach(short v in pcm)w.Write(v);
}

Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
