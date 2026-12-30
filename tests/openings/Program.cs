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
Means(K.Start,"none","no opening","no opening please","turn off the opening","turn the opening off","disable the opening animation","don't show the opening","don't play the opening anymore","stop the opening","change the opening to none","no intro","skip the opening from now on");
Means(K.Start,"mix","surprise me with openings","surprise me with the opening","a different opening each time","use a different opening every time","a random opening","change the opening to something different every time","change the opening to a surprise","mix the openings","change the opening to a random one each time");
Means(K.Play,"","play the opening","show me the opening","play the opening again","Play the opening.","can you play the intro","run the opening animation","watch the opening","preview the opening");
Means(K.Play,"rings","play the rings opening","show me the rings opening","preview the rings opening","play the opening rings");
Means(K.Menu,"line","change the menu style to light line","change the menu style to the light line","use the light line menu style","set the menu animation to light line","use light line for the menu style","menu style light line","change the menu style to line");
Means(K.Menu,"circle","change the menu style to the circle","use the circle menu style","switch the menu style to circle");
Means(K.Menu,"weave","change the menu style to threads","use the threads menu style");
Means(K.Menu,"none","no menu style","no menu animation","turn off the menu animation","turn the menu effects off","change the menu style to none");
Means(K.Menu,"mix","surprise me with menu styles","surprise me with the menu style","a different menu style each time","change the menu style to a different one every time","mix the menu styles");
Means(K.Sound,"off","turn off the opening sounds","turn the menu sounds off","mute the opening","no opening sound","opening and menu sounds off","turn off the sound of the opening","turn off the opening and menu sounds");
Means(K.Sound,"on","turn on the opening sounds","turn the menu sounds back on","opening sounds on","turn on the opening and menu sounds");
Means(K.ListStarts,"","what openings are there","which openings do you have","list the openings");
Means(K.ListMenus,"","what menu styles are there","which menu styles do you have?");
Means(K.UnknownStart,"","change the opening to the dragon","change the opening");
Means(K.UnknownMenu,"","change the menu style to the dragon","change the menu style");
Nothing("open the menu","close the menu","open the start menu","show me the menu","change the style","make it bigger","change the opening hours to nine","what are the opening hours","when is the opening","play the opening of the movie","play the opening song","what is the opening","open the rings","play the rings","use threads","skip the intro of this video","read the opening paragraph","change the opening sentence to hello","open the file menu","no","","turn off the sound","stop","what's on the menu",
    "type change the opening to the rings","search for opening styles","what do you think of the opening","the grand opening","change the title of the opening to the rings","remind me about the opening","delete the menu","the menu","opening","play the opening theme","is there an opening on friday");
foreach(var o in Openings.Offered)foreach(var q in new[]{$"change the opening to {o.Title}",$"use {o.Title} opening",$"play {o.Title} opening"})Check(OpeningRequest.Read(q)?.Value==o.Id,"its own name works: "+q+" "+OpeningRequest.Read(q));
foreach(var m in Openings.OfferedMenus)foreach(var q in new[]{$"change the menu style to {m.Title}",$"use the {m.Title} menu style".Replace("the The","the")})Check(OpeningRequest.Read(q)==new OpeningRequest.Ask(K.Menu,m.Id),"its own name works: "+q+" "+OpeningRequest.Read(q));
// The floating answer has its own "change the style".
foreach(var q in new[]{"change the menu style to threads","use the circle menu style","no opening"})Check(ReplyChange.Read(q,false,false)==null,"the floating answer leaves this alone: "+q);
foreach(K kind in Enum.GetValues<K>()){
    foreach(var value in kind switch{K.Start=>[..Openings.Offered.Select(o=>o.Id),"none","mix"],K.Menu=>[..Openings.OfferedMenus.Select(o=>o.Id),"none","mix"],K.Sound=>new[]{"on","off"},_=>[""]}){
        string words=OpeningRequest.Reply(new(kind,value),new());
        Check(kind==K.Play || words.Length>10 && !words.Contains("  ") && !words.Contains(" .") && words[^1] is '.',$"an answer for {kind} {value}: {words}");
    }
}

// The saved choice
{
    var normal=new OpeningChoice();
    Check(normal is {Start:"threads",Menu:"line",Sound:true},"the normal choice is The threads, Light line and sound");
    Check(OpeningChoice.Checked(null)==normal,"nothing saved gives the normal choice");
    Check(OpeningChoice.Checked(new("dragon","dragon",false,"dragon"))==normal with{Sound=false},"unknown names give the normal ones and keep the rest");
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
    Check(Openings.All.Select(o=>o.Id).Distinct().Count()==Openings.All.Length && Openings.Menus.Select(o=>o.Id).Distinct().Count()==Openings.Menus.Length,"every name is used once");
}

// The way to the small bar
foreach(var o in Openings.All){
    Check(o.Hit<o.Name && o.Name<o.Land && o.Land<o.End && o.End<9,$"{o.Id}: the moments are in order");
    foreach(var (x,y,r) in new[]{(0f,.88f,.075f),(-1.2f,.6f,.05f),(1.6f,-.9f,.1f)}){
        var start=OpeningPath.Land(o,o.Land-.01f,x,y,r,4);var end=OpeningPath.Land(o,o.End,x,y,r,4);
        Check(start is {X:0,Y:0,Size:1},$"{o.Id}: still in the middle before it lands");
        Check(Math.Abs(end.X-x)<.001 && Math.Abs(end.Y-y)<.001 && Math.Abs(end.Size*(o.Mode<0?.6:.7)-r)<.001,$"{o.Id}: ends on the circle of the small bar: {end}");
        float before=9;for(float t=o.Land;t<=o.End;t+=.02f){var at=OpeningPath.Land(o,t,x,y,r,4);Check(at.Size<=before && float.IsFinite(at.Edge),"it only gets smaller");before=at.Size;}
    }
    Check(OpeningPath.Fade(o,0).In==0 && OpeningPath.Fade(o,1)==(1,1) && OpeningPath.Fade(o,o.Over).Out<.001,$"{o.Id}: fades in and out");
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
