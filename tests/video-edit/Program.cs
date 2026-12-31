using System.Diagnostics;
using System.Globalization;
using DrewOrbit;

// dotnet run                               the rules alone
// dotnet run -- render <ffmpeg folder>     also makes real videos from a clip that it makes itself
// dotnet run -- pc                         for a Windows PC: gets the video tool the way GODVIEW does, then "render", then the speed
CultureInfo.CurrentCulture=new("de-DE"); // Numbers must not follow the PC's language.
int bad=0,all=0;
void Is(bool ok,string what){all++;if(!ok){bad++;Console.WriteLine("FAILED: "+what);}}
string Said(string q)=>EditWords.Read(q) is {} w?string.Join(" + ",w.Select(x=>x.Do+(x.On?"":" off")+(x.Text!=""?" "+x.Text:"")+(x.Amount!=0?" @"+x.Amount.ToString(CultureInfo.InvariantCulture):"")+(x.For!=0?" for "+x.For.ToString(CultureInfo.InvariantCulture):""))):"-";
void Reads(string q,string wanted)=>Is(Said(q)==wanted,$"“{q}” is {Said(q)}, wanted {wanted}");

Reads("cut the silences","Cut");Reads("Can you cut out the pauses in this video?","Cut");Reads("remove the dead air please","Cut");
Reads("make it punchier","Look punchy");Reads("Make this video calmer.","Look calm");Reads("make it more energetic","Look hype");
Reads("add captions","Captions");Reads("put subtitles on it","Captions");Reads("add some captions to this video","Captions");Reads("caption this video","Captions");
Reads("remove the captions","Captions off");Reads("get rid of the title","Title off");Reads("take out the zooms","Zooms off");
Reads("put this music under it","Music");Reads("add this song to the video","Music");Reads("put this track in the background","Music");Reads("remove the music","Music off");
Reads("make the music quieter","MusicLevel @5");Reads("turn up the music in the video","MusicLevel @-5");
Reads("shorter","Shorter");Reads("make it a bit shorter","Shorter");Reads("make it tighter","Shorter");Reads("tighten it up","Shorter");
Reads("add a title that says My first build","Title My first build");
Reads("add a title that says \"Cut, then paste\"","Title Cut, then paste");
Reads("add a title that says Salt and Pepper","Title Salt and Pepper");
Reads("put a big title on this video that says Welcome back for 5 seconds","Title Welcome back for 5");
Reads("add a title saying Thanks for watching at the end","Title Thanks for watching @-1");
Reads("add a title that says Step two at 12 seconds","Title Step two @12");
Reads("add a title that says Hello for the first three seconds","Title Hello for 3");
Reads("cut the silences and add captions","Cut + Captions");
Reads("cut the silences, add a title that says My build, and add captions","Cut + Title My build + Captions");
Reads("make it punchier, add captions and put this music under it","Look punchy + Captions + Music");
Reads("add a title that says Hello and add captions","Title Hello + Captions");
Reads("add captions and a title that says Hello there","Captions + Title Hello there");
Reads("cut the silences then make it shorter","Cut + Shorter");
// Somebody else's, talk, or half of it unknown.
foreach(string q in new[]{"","make it","cut this","cut the grass","cut the first 10 seconds of this video","add a title","add a title and make it blue","how do I add captions?","should I cut the silences?","captions are great","add captions and send it to Mom",
    "cut the silences and delete the original","put this under it","play some music","play this song","turn up the music","make the text shorter","make this email shorter","make it louder","turn on captions","turn on live captions","turn off captions","subtitles","add this song to my playlist",
    "remove this song from my playlist","make it","make the font bigger","zoom in","zoom out","put it back","add music to my cart","make a title","delete the music folder","delete the video","remove the video","shorter emails are better","I made it shorter","cut the silences and cut the silences","make it a pdf","add a title that says Hello and then send it to Sam"})
    Is(EditWords.Read(q)==null,$"“{q}” was taken as {Said(q)}");

// Which file.
EditWish[] W(string q)=>EditWords.Read(q)!;
string Pick(string q,string[]? chosen,string? now,EditPick.Screen player=EditPick.Screen.None,bool fresh=true)=>EditPick.Make(W(q),chosen,now,player,fresh) is not {} p?"-":p.Ask!=""?"ask":p.Video+(p.Song==""?"":" + "+p.Song);
Is(Pick("cut the silences",["a.mp4"],null)=="a.mp4","one chosen");
Is(Pick("cut the silences",[],null)=="ask","none chosen");
Is(Pick("make it shorter",[],null)=="-","a loose wish without a video is not ours");
Is(Pick("make it shorter",["letter.docx"],"b.mp4")=="-","a letter is chosen");
Is(Pick("make it shorter",null,"b.mp4",EditPick.Screen.Edited)=="b.mp4","the last one is playing");
Is(Pick("make it shorter",null,"b.mp4")=="-","another program is in front");
Is(Pick("cut the silences",null,null,EditPick.Screen.Edited)=="-","a player without an edit");
Is(Pick("make it shorter",[],"b.mp4")=="b.mp4","back in the folder");
Is(Pick("put this music under it",["a.mp4","s.mp3"],null)=="a.mp4 + s.mp3","both chosen");
Is(Pick("put this music under it",["s.mp3"],"b.mp4")=="b.mp4 + s.mp3","song for the last one");
Is(Pick("put this music under it",["s.mp3"],null)=="ask" && Pick("put this music under it",["a.mp4"],null)=="ask","song or video missing");
Is(Pick("cut the silences",["a.mp4","b.mp4"],null)=="ask","two videos");
Is(Pick("remove the music",["s.mp3"],"b.mp4")=="-","a song alone is a file, not an edit");

foreach(string q in new[]{"play my song in the background","play music in the background","play some music in the background","put some music in the background","can you play this song in the background?"}){
    Is(Pick(q,[],null)=="-" && Pick(q,["a.mp4"],null)=="-" && Pick(q,["s.mp3"],"b.mp4")=="-" && Pick(q,null,"b.mp4",EditPick.Screen.Edited)=="-","“"+q+"” is a wish to hear it");
    Is(Pick(q,["a.mp4","s.mp3"],null)=="a.mp4 + s.mp3","“"+q+"” with both chosen");
}
Is(Pick("play this song under the video",[],null)=="ask","a named video counts with play too");
Is(EditWords.Read("show subtitles")==null && EditWords.Read("show the captions")==null && EditWords.Read("show a title that says Hello")==null,"show is not an edit");
foreach(string q in new[]{"remove the subtitles","turn the music down","make the song quieter","make it shorter"}){
    Is(Pick(q,null,"b.mp4",EditPick.Screen.Other)=="-","another video is playing: "+q);
    Is(Pick(q,null,"b.mp4",EditPick.Screen.Unnamed,false)=="-","a player without a name, later: "+q);
    Is(Pick(q,null,"b.mp4",EditPick.Screen.Unnamed)=="b.mp4" && Pick(q,null,"b.mp4",EditPick.Screen.Edited,false)=="b.mp4","the edit is playing: "+q);
}
Is(Pick("cut the silences",null,"b.mp4",EditPick.Screen.Other)=="ask","another video is playing, so the person shows which one");
string[] versions=[Path.Combine("x","clip.mp4"),Path.Combine("x","clip (edited).mp4")];
Is(EditPick.Shows("clip (edited).mp4 - VLC media player",versions)==EditPick.Screen.Edited && EditPick.Shows("Clip - Photos",versions)==EditPick.Screen.Edited,"the title names the edit");
Is(EditPick.Shows("my clips.mp4 - VLC media player",versions)==EditPick.Screen.Other && EditPick.Shows("Holiday.mkv - mpv",versions)==EditPick.Screen.Other && EditPick.Shows("?",versions)==EditPick.Screen.Other,"the title names another video");
Is(EditPick.Shows("Media Player",versions)==EditPick.Screen.Unnamed && EditPick.Shows("",versions)==EditPick.Screen.Unnamed,"the title names nothing");

// The list.
var e0=new VideoEdit("a.mp4");
var e1=EditList.With(e0,W("cut the silences"))!;
Is(e1.Cut && EditList.With(e1,W("cut the silences"))==null,"the same wish twice changes nothing");
var e2=EditList.With(e1,W("make it shorter"))!;
Is(e2.Quiet<e1.Quiet && e2.Keep<e1.Keep,"shorter tightens");
var e3=EditList.With(EditList.With(e0,W("add a title that says One"))!,W("make it punchier"))!;
Is(e3.Zooms && e3.Cut && !e3.FindTitle && e3.Titles.Length==1,"a look keeps the title that was given");
Is(EditList.With(e0,W("make it punchier"))!.FindTitle,"a look wants a title");
Is(EditList.With(e3,W("add a title that says Two"))!.Titles is [{Text:"Two"}],"a new title at the same place takes over");
Is(EditList.With(e3,W("add a title that says Bye at the end"))!.Titles.Length==2,"a title at another place is added");
Is(EditList.With(e3,W("remove the title"))!.Titles.Length==0,"title off");

// Numbers.
var pauses=new List<(double From,double To)>{(0,1),(3,5),(9,10)};
var keeps=FilmPlan.Keeps(pauses,e1,10,30);
Is(keeps.Count==2 && Math.Abs(FilmPlan.Length(keeps,30,1)-6.6)<.1,"kept "+string.Join(' ',keeps)+" "+FilmPlan.Length(keeps,30,1));
Is(FilmPlan.Moved(0,keeps,30,1)==0 && Math.Abs(FilmPlan.Moved(5,keeps,30,1)-2.45)<.05 && FilmPlan.Moved(99,keeps,30,1)<=FilmPlan.Length(keeps,30,1)+1e-9,"times move with the cuts");
var many=Enumerable.Range(0,1200).Select(i=>(From:i*3+1.0,To:i*3+2.0+(i%7)*.1)).ToList();
Is(FilmPlan.Keeps(many,e1,3600,30).Count<=FilmPlan.MostShots/2+1 && FilmPlan.Keeps(many,e1,3600,30).Count>700,"very many pauses");
var shots=FilmPlan.Shots(keeps,null,e1 with{Look="hype",Zooms=true},30);
Is(shots.Sum(s=>s.Frames)==keeps.Sum(k=>k.To-k.From) && shots.Zip(shots.Skip(1)).All(p=>p.First.To<=p.Second.From) && shots.Any(s=>s.Zoom==1.2) && shots.Any(s=>s.Zoom==1),"shots cover all that stays");
Is(FilmPlan.Shots(FilmPlan.Keeps(many,e1,3600,30),null,e1 with{Look="hype",Zooms=true},30).Count<=FilmPlan.MostShots+1,"an hour of fast shots");
SpokenWord[] talk=[new("Hello",1),new("um,",1.4),new("this",1.6),new("is",1.8),new("my",2),new("build.",2.2),new("Now",5.2),new("look",5.5)];
var lines=FilmPlan.Lines(talk,keeps,e1,30,false);
Is(lines.Select(l=>l.Text).SequenceEqual(["Hello this is my build.","Now look"]) && lines[0].To<=lines[1].From,"captions "+string.Join('|',lines));
Is(FilmPlan.Lines(talk,keeps,e1,30,true).All(l=>l.Text.Length<=20),"upright captions are short");
string drawn=FilmPlan.Drawn(e3 with{Titles=[new("{\\an5}Bad\\N",0,2)]},lines,1280,720,6,"X");
Is(drawn.Contains("(/an5)Bad/N") && !drawn.Contains("0,00"),"words can't bring orders, numbers stay plain");
Is(FilmPlan.Gain(-20,-10,18)==-28 && FilmPlan.Gain(-100,-10,18)==-8,"music level");
Is(FilmPlan.Chunks(16000*50,[(9,9.4),(18,18.2),(33,33.4)],20) is var ch && ch[0].From==0 && ch[^1].To==16000*50 && ch.All(c=>c.To-c.From<=16000*20) && ch.Zip(ch.Skip(1)).All(p=>p.First.To==p.Second.From),"speech pieces");
Is(FilmPlan.Checked("Building Desk",[new("I'm",0),new("building",1),new("desks",2)])=="Building Desk","a title of said words") ;
Is(FilmPlan.Checked("Amazing Rocket",[new("building",1)])==null && FilmPlan.Checked("One",[new("one",1)])==null,"an invented title doesn't count");

if(args is ["render",var tools,..])await Render(tools);
if(args is ["pc",..]){
    Console.WriteLine(await VideoTool.Ready(default) is null?"Getting the video tool…":"The video tool is there already.");
    string got=await VideoTool.Ready(default)??await VideoTool.Get(_=>{},default);
    Is(File.Exists(Path.Combine(got,"LICENSE.txt")),"the license lies beside the tool");
    await Render(got);await Speed(got);
}
Console.WriteLine($"{all-bad} of {all} passed");
return bad;

async Task<string> Run(string tools,string name,params string[] a){
    var s=new ProcessStartInfo(Path.Combine(tools,OperatingSystem.IsWindows()?name+".exe":name)){RedirectStandardError=true,RedirectStandardOutput=true,CreateNoWindow=true};foreach(string x in a)s.ArgumentList.Add(x);
    using var p=Process.Start(s)!;var err=p.StandardError.ReadToEndAsync();string o=await p.StandardOutput.ReadToEndAsync();await p.WaitForExitAsync();
    if(p.ExitCode!=0)throw new(name+" "+await err);return o+await err;
}
// How long one minute of video takes, at the usual sizes. The numbers go back, they don't fail.
async Task Speed(string tools)
{
    string dir=Directory.CreateTempSubdirectory("video-edit-test-").FullName;
    try{
        foreach(var (size,fps) in new[]{("1920x1080",60),("3840x2160",30)}){
            string clip=Path.Combine(dir,size+".mp4");
            await Run(tools,"ffmpeg","-v","error","-f","lavfi","-i",$"testsrc2=s={size}:r={fps}:d=60","-f","lavfi","-i","aevalsrc='0.3*sin(2*PI*180*t)*lt(mod(t,4),2.6)+0.0004*(random(0)-0.5)':s=48000:d=60","-c:v","libopenh264","-b:v","12M","-pix_fmt","yuv420p","-c:a","aac",clip);
            foreach(string q in new[]{"cut the silences","make it punchier and add a title that says Speed test","make it calmer"}){
                var chain=new EditChain(clip);var t=Stopwatch.StartNew();
                var r=await VideoEditor.Make(chain,EditList.With(chain.Now,W(q))!,false,tools,new());
                Console.WriteLine($"SPEED {size} {fps} fps, 60 s, \"{q}\": {t.Elapsed.TotalSeconds:0.0} s with {r.Encoder}{(r.Ok?"":" FAILED: "+r.Say)}");Is(r.Ok,"speed "+size);
            }
        }
    }finally{Directory.Delete(dir,true);}
}
async Task Render(string tools)
{
    string dir=Directory.CreateTempSubdirectory("video-edit-test-").FullName;
    string At(string n)=>Path.Combine(dir,n);
    Task<string> Ff(string name,params string[] a)=>Run(tools,name,a);
    try{
        // Three "sentences" of a wavering tone with two pauses of 1.6 seconds, over a soft hiss, and a picture that counts.
        const string talkSound="aevalsrc='(0.28*sin(2*PI*180*t)*(0.55+0.45*sin(2*PI*4*t))*(between(t,0.5,3)+between(t,4.6,7)+between(t,8.6,11))+0.0006*(random(0)-0.5))':s=48000:d=12";
        await Ff("ffmpeg","-v","error","-f","lavfi","-i","testsrc2=s=640x360:r=30:d=12","-f","lavfi","-i",talkSound,"-c:v","libopenh264","-b:v","2M","-pix_fmt","yuv420p","-c:a","aac","-shortest",At("clip one's, [x].mp4"));
        await Ff("ffmpeg","-v","error","-f","lavfi","-i","aevalsrc='0.5*sin(2*PI*880*t)':s=44100:d=3",At("song.wav"));
        await Ff("ffmpeg","-v","error","-f","lavfi","-i","testsrc2=s=360x640:r=25:d=5","-c:v","libopenh264","-pix_fmt","yuv420p",At("tall.mp4"));
        string clip=At("clip one's, [x].mp4"),before=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(clip)));
        var chain=new EditChain(clip);int heard=0;
        var mind=new EditMind((s,_)=>{heard++;return Task.FromResult(new List<SpokenWord>{new("Building",.6),new("a",.9),new("desk",1.1),new("with",1.4),new("two",1.7),new("old",1.9),new("doors",2.2),new("today.",2.5)});},20,(_,_)=>Task.FromResult<string?>("building a desk"));
        async Task<EditResult> Do(string q,string song=""){
            var w=W(q);var next=EditList.With(chain.Now,w,song)!;var t=Stopwatch.StartNew();
            var r=await VideoEditor.Make(chain,next,w.Any(x=>x.Do==EditDo.Shorter),tools,mind);
            Console.WriteLine($"  {q}: {r.Say} [{r.Encoder}, {t.Elapsed.TotalSeconds:0.0} s]");
            if(r.Ok)chain.Versions.Add((r.Edit!,r.File!,r.Seconds));
            return r;
        }
        var a=await Do("cut the silences");
        Is(a.Ok && a.Seconds is >8 and <9.6,"pauses gone, "+a.Seconds);
        var b=await Do("make it shorter");
        Is(b.Ok && b.Seconds<a.Seconds*.985,"shorter, "+b.Seconds);
        for(int i=0;i<6 && (await Do("make it shorter")).Ok;i++);
        Is(chain.Versions[^1].Edit.Speed<=EditList.FastestSpeed && !(await Do("make it shorter")).Ok,"shorter comes to an end");
        chain.Versions.RemoveRange(1,chain.Versions.Count-1);
        var c=await Do("make it punchier, add captions and put this music under it",At("song.wav"));
        Is(c.Ok && c.Edit!.Titles is [{Text:"Building a desk"}] && c.Edit.Zooms && c.Edit.Music!="","a look with everything");
        int once=heard;
        var d=await Do("make the music quieter");
        Is(d.Ok && heard==once,"what was heard is used again");
        var f=await Do("make it calmer");Is(f.Ok,"calm");
        // Sound and picture keep together: the tone starts again right after each cut in both.
        string info=await Ff("ffprobe","-v","error","-show_entries","stream=codec_type,duration","-of","csv=p=0",c.File!);
        var ends=info.Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(l=>double.Parse(l.Split(',')[1],CultureInfo.InvariantCulture)).ToArray();
        Is(ends.Length==2 && Math.Abs(ends[0]-ends[1])<.06,"picture and sound are equally long: "+info.Trim());
        Is(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(clip)))==before,"the original is unchanged");
        Is(Directory.GetFiles(dir,"*.part").Length==0,"nothing half done is left");
        chain=new(At("tall.mp4"));
        Is(!(await Do("cut the silences")).Ok,"no sound, no pauses");
        Is((await Do("add a title that says Look at this")).Ok,"a title on a video without sound");
        Is((await Do("put this music under it",At("song.wav"))) is {Ok:true},"music under a video without sound");
        File.WriteAllText(At("fake.mp4"),"#EXTM3U\nhttp://example.com/x.ts\n");chain=new(At("fake.mp4"));
        Is(!(await Do("add captions")).Ok,"a list dressed up as a video");
        chain=new(clip);using var stop=new CancellationTokenSource(700);
        var s=await VideoEditor.Make(chain,EditList.With(chain.Now,W("make it calmer"))!,false,tools,mind,null,stop.Token);
        Is(!s.Ok && s.Say.StartsWith("I stopped"),"stop: "+s.Say);
        if(args.Length>2)foreach(string made in Directory.GetFiles(dir))File.Copy(made,Path.Combine(args[2],Path.GetFileName(made)),true);
    }finally{Directory.Delete(dir,true);}
}

namespace DrewOrbit
{
    // Stand-ins, so that this program needs nothing else of GODVIEW. The real download goes on after a break and is tested with the models.
    static class ModelStore{internal static string Root=>Path.Combine(Path.GetTempPath(),"godview-video-check");}
    static class ModelInstaller{
        internal sealed record Progress(string Item,long Completed,long Total,string Stage="Downloading");
        internal static async Task InstallRemoteFileAsync(string id,string file,long bytes,string sha256,string url,string destination,Action<Progress>? report,CancellationToken ct){
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            using var web=new HttpClient{Timeout=TimeSpan.FromMinutes(20)};
            await using(var to=File.Create(destination))await (await web.GetStreamAsync(url,ct)).CopyToAsync(to,ct);
            await using var s=File.OpenRead(destination);
            if(s.Length!=bytes || !Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(s,ct)).Equals(sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("The download is not the pinned file.");
        }
    }
}
