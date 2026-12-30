using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using DrewOrbit;

// Runs every video and Blender job on made-up files and measures the finished files.
// Linux: xvfb-run -a env ORBIT_CREATIVE=1 VIDEO_TOOLS=/usr/bin BLENDER=/usr/bin/blender dotnet run -c Release [words|video|blender]
CultureInfo.CurrentCulture=new("de-DE"); // Commas in numbers must not reach the programs.
int wrong=0;string only=args.FirstOrDefault()??"";
void Say(string job,bool good,string detail){if(!good)wrong++;Console.WriteLine($"RESULT\t{job}\t{(good?"PROVEN":"WRONG")}\t{detail.ReplaceLineEndings(" ")}");}
string F(double v)=>v.ToString("0.###",CultureInfo.InvariantCulture);

if(only is "" or "words"){
    int good=0;var bad=new List<string>();
    void Same(string text,VideoRequest? want){if(Equals(VideoWords.Read(text),want))good++;else bad.Add($"{text} => {VideoWords.Read(text)}");}
    Same("cut the first ten seconds",new(VideoKind.CutStart,10));Same("Please cut off the first 2.5 seconds of this video.",new(VideoKind.CutStart,2.5));
    Same("trim twenty-five seconds off the end of this clip",new(VideoKind.CutEnd,25));Same("Can you remove the last minute and a half?",null);
    Same("remove the last one and a half minutes",new(VideoKind.CutEnd,90));Same("cut the last half a minute of my video",new(VideoKind.CutEnd,30));
    Same("keep from 0:05 to 1:10",new(VideoKind.Keep,0,5,70));Same("keep from 5 to 10 seconds",new(VideoKind.Keep,0,5,10));Same("keep only the first 20 seconds of this video",new(VideoKind.Keep,0,0,20));
    Same("trim this video from ten seconds to one minute and five seconds",new(VideoKind.Keep,0,10,65));Same("keep from 10 seconds to 5 seconds",null);Same("cut from 5 seconds to 10 seconds",null);
    Same("make this video square",new(VideoKind.Square));Same("make an upright version of this video",new(VideoKind.Upright));Same("crop this clip to 9:16",new(VideoKind.Upright));
    Same("remove the sound from this video",new(VideoKind.Mute));Same("mute this video",null);Same("mute",null);Same("turn it up",null);Same("make this video louder",new(VideoKind.Volume,1.6));Same("make this video twice as loud",new(VideoKind.Volume,2));
    Same("make this video twice as fast",new(VideoKind.Speed,2));Same("slow this video down",new(VideoKind.Speed,.5));Same("slow down this video",new(VideoKind.Speed,.5));Same("make this video half the speed",new(VideoKind.Speed,.5));Same("make this video 1.5x faster",new(VideoKind.Speed,1.5));Same("make this video 50 times faster",null);
    Same("make this video brighter",new(VideoKind.Brightness,1.3));Same("make this picture brighter",null);Same("make it brighter",null);
    Same("save this video as an mp4",new(VideoKind.Mp4));Same("take a picture out of this video at 0:05",new(VideoKind.Picture,5));Same("join these two clips",new(VideoKind.Join));
    Same("add the title Our Holiday for the first five seconds",new(VideoKind.Title,5,Text:"Our Holiday"));Same("add a title saying “Mum & Dad” to this video",new(VideoKind.Title,4,Text:"Mum & Dad"));Same("add a title Hello",null);Same("add the title Hello and then email it to Bob for the first five seconds",null);
    Same("cut the first ten seconds as a Shotcut project",new(VideoKind.CutStart,10,Format:"mlt"));
    Same("cut the first ten seconds and upload it",null);Same("don't cut the first ten seconds",null);Same("how do I cut the first ten seconds",null);Same("cut the first ten pages",null);Same("cut the first ten seconds of this song",null);Same("delete the last video",null);Same("delete this video",null);
    Same("render this blend file",new(VideoKind.BlendPicture));Same("render this blender scene in 1920 by 1080",new(VideoKind.BlendPicture,Width:1920,Height:1080));Same("export this blend file as stl",new(VideoKind.BlendExport,Format:"stl"));Same("make a turntable of this blend file",new(VideoKind.BlendTurntable,4));
    Same("make a 3D title saying GODVIEW",new(VideoKind.BlendTitle,Text:"GODVIEW"));Same("open blender",null);Same("save this blend file",null);Same("make this blend file",null);
    Say("words",bad.Count==0,$"{good} right"+string.Concat(bad.Select(b=>" | "+b)));
}

Environment.SetEnvironmentVariable("ORBIT_CREATIVE",null);
if((await VideoJobs.Run(new(VideoKind.Square),"/x.mp4")).Say is var off)Say("off by default",off=="Creative jobs are switched off.",off);
Environment.SetEnvironmentVariable("ORBIT_CREATIVE","1");
string tools=Environment.GetEnvironmentVariable("VIDEO_TOOLS")??new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Shotcut"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Shotcut")}.OrderByDescending(Directory.Exists).First();
if(Environment.GetEnvironmentVariable("VIDEO_TOOLS")!=null)VideoJobs.ShotcutFolder=tools;
string Exe(string name)=>Path.Combine(tools,OperatingSystem.IsWindows()?name+".exe":name);
string place=Environment.GetEnvironmentVariable("CREATIVE_OUT")??Path.Combine(Path.GetTempPath(),"creative-video");
if(Directory.Exists(place))Directory.Delete(place,true);
string dir=Directory.CreateDirectory(Path.Combine(place,"My videos; $(x) 'é' %d & more")).FullName;
int leftBefore=Directory.GetDirectories(Path.GetTempPath(),"godview-video-*").Length;

(byte[] Out,string Err) Go(string exe,params string[] a){
    var s=new ProcessStartInfo(exe){RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=place};foreach(var x in a)s.ArgumentList.Add(x);
    using var p=Process.Start(s)!;var err=p.StandardError.ReadToEndAsync();var m=new MemoryStream();p.StandardOutput.BaseStream.CopyTo(m);p.WaitForExit();return (m.ToArray(),err.Result);
}
void Make(string name,string size,string rate,double seconds,bool sound,params string[] codec){
    // Left half: a number that changes with every frame. Right half: white from 5.0 to 5.2 seconds, just when the beep sounds.
    string[] a=["-v","error","-y","-f","lavfi","-i",$"color=black:s={size}:r={rate}:d={F(seconds)},format=gray,geq=lum='if(lt(X,W/2),30+10*mod(N,20),if(between(T,4.999,5.199),235,16))',format=yuv420p"];
    if(sound)a=[..a,"-f","lavfi","-i",$"aevalsrc='if(between(t,5,5.2),0.3*sin(2*PI*1000*t),0)':s=48000:d={F(seconds)}"];
    var (_,e)=Go(Exe("ffmpeg"),[..a,..codec,Path.Combine(dir,name)]);if(e.Trim()!="")Console.WriteLine("make "+name+": "+e.Trim());
}
// When the flash starts, when the beep starts and ends, and the number on the first frame.
(double Flash,double Beep,double End,int First,double Loud) Measure(string file){
    var v=Go(Exe("ffmpeg"),"-v","error","-i",file,"-map","0:v:0","-vf","fps=200:start_time=0,crop=iw/8:ih/4:iw*0.75:ih/2,scale=2:2,format=gray","-f","rawvideo","-").Out;
    var n=Go(Exe("ffmpeg"),"-v","error","-i",file,"-map","0:v:0","-vf","crop=iw/8:ih/4:iw*0.25:ih/2,scale=2:2,format=gray","-frames:v","1","-f","rawvideo","-").Out;
    var s=Go(Exe("ffmpeg"),"-v","error","-i",file,"-map","0:a:0?","-ac","1","-ar","8000","-f","s16le","-").Out;
    double flash=-1,beep=-1,end=-1,loud=0;
    for(int i=0;i<v.Length/4;i++)if(v[i*4]>120){flash=i/200d;break;}
    for(int i=0;i<s.Length/2;i++){double x=Math.Abs(BitConverter.ToInt16(s,i*2)/32768d);loud=Math.Max(loud,x);if(x>.05){if(beep<0)beep=i/8000d;if(end<0||i/8000d-end<.05)end=i/8000d;}}
    return (flash,beep,end,n.Length>0?(int)Math.Round((n[0]-30)/10d):-1,loud);
}
string Probe(string file,string what)=>System.Text.Encoding.UTF8.GetString(Go(Exe("ffprobe"),"-v","error","-show_entries",what,"-of","csv=p=0",file).Out).Trim().ReplaceLineEndings(" ");
double Length(string file)=>double.TryParse(Probe(file,"format=duration"),CultureInfo.InvariantCulture,out double v)?v:-1;
string Hash(string file)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
string Grid(VideoPng p)=>$"{p.Width}x{p.Height} grid "+string.Join(' ',Enumerable.Range(0,16).Select(i=>$"{p.Grid[i,0]:0},{p.Grid[i,1]:0},{p.Grid[i,2]:0}"));
VideoPng Frame(string file,double at){string png=Path.Combine(place,"frame.png");File.Delete(png);Go(Exe("ffmpeg"),"-v","error","-y","-ss",F(at),"-i",file,"-frames:v","1","-update","1","-pix_fmt","rgb24",png);return VideoPng.Look(png)??new(0,0,new double[16,4],0,0,0);}

if(only is "" or "video"){
    string[] h264=["-c:v","libx264","-preset","veryfast","-crf","14","-c:a","aac"];
    Make("holiday.mp4","640x360","30",12,true,h264);Make("other.mkv","480x640","25",7,true,"-c:v","libx264","-preset","veryfast","-c:a","libopus");
    Make("silent.webm","321x241","24",7,false,"-c:v","libvpx","-b:v","2M");Make("tv.mkv","720x576","30000/1001",8,true,"-vf","setsar=16/11","-c:v","libx264","-preset","veryfast","-c:a","libmp3lame");
    string film=Path.Combine(dir,"holiday.mp4"),mkv=Path.Combine(dir,"other.mkv"),webm=Path.Combine(dir,"silent.webm"),tv=Path.Combine(dir,"tv.mkv"),phone=Path.Combine(dir,"phone.mp4"),two=Path.Combine(dir,"two tracks.mkv"),hdr=Path.Combine(dir,"hdr.mov");
    Go(Exe("ffmpeg"),"-v","error","-y","-display_rotation","90","-i",film,"-c","copy",phone);
    Go(Exe("ffmpeg"),"-v","error","-y","-i",film,"-map","0:v","-map","0:a","-map","0:a","-c","copy",two);
    Go(Exe("ffmpeg"),"-v","error","-y","-i",film,"-t","6","-vf","format=yuv420p10le,setparams=color_primaries=bt2020:color_trc=arib-std-b67:colorspace=bt2020nc","-c:v","libx265","-preset","ultrafast","-x265-params","log-level=error","-tag:v","hvc1","-c:a","aac",hdr);
    var before=new[]{film,mkv,webm,tv,phone,two,hdr}.ToDictionary(f=>f,Hash);
    async Task Job(string name,VideoRequest job,string file,double length,double flash,int first,string size,Func<string,(bool,string)>? more=null,string? second=null){
        var clock=Stopwatch.StartNew();var r=await VideoJobs.Run(job,file,second);
        if(!r.Done){Say(name,false,r.Say+" / "+VideoJobs.LastError);return;}
        var m=Measure(r.File!);double long_=Length(r.File!);string is_=Probe(r.File!,"stream=codec_name,width,height,pix_fmt");
        bool sound=m.Beep>=0||job.Kind==VideoKind.Mute||file==webm;
        bool good=Math.Abs(long_-length)<.06&&(double.IsNaN(flash)||Math.Abs(m.Flash-flash)<.02)&&sound&&(m.Beep<0||double.IsNaN(flash)||Math.Abs(m.Beep-m.Flash)<.035||job.Kind==VideoKind.Speed&&Math.Abs(m.End-m.Flash-.2/job.Amount)<.035)&&(first<0||m.First==first)&&is_.Contains(size);
        var (fine,also)=more?.Invoke(r.File!)??(true,"");
        Say(name,good&&fine,$"{Path.GetFileName(r.File)} {F(long_)}s flash {F(m.Flash)} beep {F(m.Beep)} to {F(m.End)} first frame {m.First} peak {F(m.Loud)} {is_} {also} ({F(clock.Elapsed.TotalSeconds)}s)");
    }
    await Job("cut first",new(VideoKind.CutStart,3.5),film,8.5,1.5,105%20,"640,360");
    await Job("cut last",new(VideoKind.CutEnd,2),film,10,5,0,"640,360");
    await Job("keep",new(VideoKind.Keep,0,4.1,7),film,2.9,.9,123%20,"640,360");
    await Job("keep from mkv",new(VideoKind.Keep,0,2,6),mkv,4,3,50%20,"480,640");
    await Job("square",new(VideoKind.Square),film,12,5,-1,"360,360",f=>(true,Grid(Frame(f,5.1))));
    await Job("upright",new(VideoKind.Upright),film,12,5,-1,"202,360");
    await Job("square from pixels that are not",new(VideoKind.Square),tv,8.02,5.0175,-1,"576,576");
    await Job("phone turned",new(VideoKind.CutStart,1),phone,11,double.NaN,-1,"360,640",f=>{var p=Frame(f,4.1);double top=p.Grid[1,0],low=p.Grid[13,0];return (Math.Abs(top-low)>40,Grid(p));});
    await Job("no sound",new(VideoKind.Mute),film,12,5,0,"640,360",f=>(!Probe(f,"stream=codec_type").Contains("audio"),"streams "+Probe(f,"stream=codec_type")));
    await Job("louder",new(VideoKind.Volume,2),film,12,5,0,"640,360",f=>(Measure(f).Loud is >.5 and <.7,"from "+F(Measure(film).Loud)));
    await Job("quieter",new(VideoKind.Volume,.5),film,12,5,0,"640,360",f=>(Measure(f).Loud is >.12 and <.19,"from "+F(Measure(film).Loud)));
    await Job("faster",new(VideoKind.Speed,2),film,6,2.5,0,"640,360");
    await Job("slower",new(VideoKind.Speed,.5),film,24,10,0,"640,360");
    await Job("much slower",new(VideoKind.Speed,.4),film,30,12.5,0,"640,360");
    await Job("title",new(VideoKind.Title,3,Text:"Żółć & 100% #timecode# %{pts} our holiday"),film,12,5,-1,"640,360",f=>{var on=Frame(f,1.5);var gone=Frame(f,3.1);double white=on.Grid[6,0]-Frame(film,1.5).Grid[6,0],later=Math.Abs(gone.Grid[6,0]-Frame(film,3.1).Grid[6,0]);File.Copy(Path.Combine(place,"frame.png"),Path.Combine(place,"after.png"),true);Frame(f,1.5);File.Copy(Path.Combine(place,"frame.png"),Path.Combine(place,"title.png"),true);return (white>8&&later<3,$"title adds {F(white)}, after it {F(later)}");});
    await Job("brighter",new(VideoKind.Brightness,1.5),film,12,5,-1,"640,360",f=>{double a=Frame(film,.2).Grid[0,0],b=Frame(f,.2).Grid[0,0];return (b>a+15,$"{F(a)} to {F(b)}");});
    await Job("save as mp4 (copied)",new(VideoKind.Mp4),mkv,7,5,0,"480,640");
    await Job("save as mp4 (made again, odd size, silent)",new(VideoKind.Mp4),webm,7,5,0,"320,240");
    await Job("cut with two sound tracks",new(VideoKind.CutStart,2),two,10.01,3.01,60%20,"640,360",f=>(Probe(f,"stream=codec_type").Split("audio").Length==3,Probe(f,"stream=codec_type")));
    await Job("cut hdr",new(VideoKind.CutStart,1),hdr,5,4,-1,"640,360",f=>(Probe(f,"stream=color_transfer,pix_fmt").Contains("yuv420p10le,arib-std-b67"),Probe(f,"stream=color_transfer")));
    await Job("join",new(VideoKind.Join),film,19,5,0,"640,360",f=>{var cut=Path.Combine(place,"tail.mkv");Go(Exe("ffmpeg"),"-v","error","-y","-ss","12","-i",f,"-c:v","ffv1","-c:a","pcm_s16le",cut);var m=Measure(cut);var p=Frame(f,17.1);return (Math.Abs(m.Beep-5)<.03,$"second beep at {F(12+m.Beep)}, flash shows {Grid(p)}");},mkv);
    await Job("join with a silent one first",new(VideoKind.Join),webm,19,double.NaN,0,"320,240",f=>{var cut=Path.Combine(place,"tail2.mkv");Go(Exe("ffmpeg"),"-v","error","-y","-ss","7","-i",f,"-c:v","ffv1","-c:a","pcm_s16le",cut);var m=Measure(cut);return (Math.Abs(m.Beep-5)<.05&&Math.Abs(m.Flash-5)<.05,$"later flash {F(7+m.Flash)} beep {F(7+m.Beep)}");},film);
    var pic=await VideoJobs.Run(new(VideoKind.Picture,5.1),film);var shot=pic.Done?VideoPng.Look(pic.File!):null;
    Say("picture at 5.1",shot!=null&&shot.Grid[7,0]>200&&Math.Round((shot.Grid[4,0]-30)/10)==153%20,$"{pic.Say} {(shot==null?VideoJobs.LastError:Grid(shot))}");
    foreach(var (name,job,length,flash) in new (string,VideoRequest,double,double)[]{("cut first",new(VideoKind.CutStart,3.5,Format:"mlt"),8.5,1.5),("keep",new(VideoKind.Keep,0,4,7,Format:"mlt"),3,1),("square",new(VideoKind.Square,Format:"mlt"),12,5),("no sound",new(VideoKind.Mute,Format:"mlt"),12,5),("louder",new(VideoKind.Volume,2,Format:"mlt"),12,5),("title",new(VideoKind.Title,3,Text:"Our #1 holiday",Format:"mlt"),12,5),("brighter",new(VideoKind.Brightness,1.5,Format:"mlt"),12,5),("join",new(VideoKind.Join,Format:"mlt"),19,5)}){
        var r=await VideoJobs.Run(job,film,mkv);
        if(!r.Done){Say("project "+name,false,r.Say+" / "+VideoJobs.LastError);continue;}
        string played=Path.Combine(place,"project "+name+".mp4");File.Copy(r.File!,Path.Combine(place,"played.mlt"),true);Go(Exe("melt"),Path.Combine(place,"played.mlt"),"-consumer","avformat:"+played,"vcodec=libx264","acodec=aac","crf=15","real_time=-1");
        var m=Measure(played);bool quiet=job.Kind==VideoKind.Mute;
        string more="";bool fine=true;
        if(name=="brighter"){double a=Frame(film,.2).Grid[0,0],b=Frame(played,.2).Grid[0,0];fine=b>a+15;more=$" {F(a)} to {F(b)}";}
        if(name=="title"){double a=Frame(film,1.5).Grid[6,0],b=Frame(played,1.5).Grid[6,0];fine=b>a+5;File.Copy(Path.Combine(place,"frame.png"),Path.Combine(place,"project title.png"),true);more=$" title adds {F(b-a)}";}
        if(name=="louder"){fine=m.Loud is >.4 and <.45;}
        if(name=="square"){fine=Probe(played,"stream=width,height").StartsWith("360,360");}
        Say("project "+name,fine&&Math.Abs(Length(played)-length)<.09&&Math.Abs(m.Flash-flash)<.045&&(quiet?m.Loud<.01:Math.Abs(m.Beep-m.Flash)<.06),$"{Path.GetFileName(r.File)} played by melt: {F(Length(played))}s flash {F(m.Flash)} beep {F(m.Beep)} peak {F(m.Loud)}{more}");
    }
    // Refusals and safety.
    async Task No(string name,VideoRequest job,string file,string has){int n=Directory.GetFiles(dir).Length;var r=await VideoJobs.Run(job,file);Say(name,!r.Done&&r.Say.Contains(has)&&Directory.GetFiles(dir).Length==n,r.Say);}
    string text=Path.Combine(dir,"text.mp4"),list=Path.Combine(dir,"list.mp4"),concat=Path.Combine(dir,"concat.mp4");
    File.WriteAllText(text,"not a video");File.WriteAllText(list,"#EXTM3U\n#EXT-X-TARGETDURATION:9\n#EXTINF:9,\nhttp://127.0.0.1:9/x.ts\n#EXT-X-ENDLIST\n");File.WriteAllText(concat,"ffconcat version 1.0\nfile other.mkv\n");
    await No("not a video",new(VideoKind.Square),text,"can't open");await No("play list dressed as mp4",new(VideoKind.Square),list,"can't open");await No("file list dressed as mp4",new(VideoKind.Square),concat,"can't open");
    await No("longer than the video",new(VideoKind.CutStart,60),film,"only 12 seconds");await No("no sound to change",new(VideoKind.Volume,2),webm,"no sound");await No("wild speed",new(VideoKind.Speed,1000),film,"can't do");await No("project with another speed",new(VideoKind.Speed,2,Format:"mlt"),film,"can't do");await No("line break in a title",new(VideoKind.Title,3,Text:"a\nb"),film,"can't do");await No("missing file",new(VideoKind.Square),film+"x","can't find");
    int files=Directory.GetFiles(dir).Length;using(var stop=new CancellationTokenSource(700)){var clock=Stopwatch.StartNew();var r=await VideoJobs.Run(new(VideoKind.Speed,.25),film,stop:stop.Token);Say("stop",!r.Done&&r.Say.StartsWith("I stopped")&&clock.Elapsed.TotalSeconds<3&&Directory.GetFiles(dir).Length==files,$"{r.Say} after {F(clock.Elapsed.TotalSeconds)}s");}
    var again=await VideoJobs.Run(new(VideoKind.Mute),film);Say("name already used",again.File?.EndsWith("holiday (no sound) 2.mp4")==true,Path.GetFileName(again.File)??again.Say);
    Say("originals unchanged",before.All(p=>Hash(p.Key)==p.Value),$"{before.Count} files compared by SHA-256");
    VideoJobs.ShotcutFolder=place;await No("Shotcut missing",new(VideoKind.Square),film,"Shotcut isn't installed");VideoJobs.ShotcutFolder=Environment.GetEnvironmentVariable("VIDEO_TOOLS");
}

if(only is "" or "blender"){
    if(Environment.GetEnvironmentVariable("BLENDER") is {} set)BlenderJobs.BlenderProgram=set;
    string blender=Environment.GetEnvironmentVariable("BLENDER")??Directory.GetFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Blender Foundation"),"blender.exe",SearchOption.AllDirectories)[0];
    Environment.SetEnvironmentVariable("SCENES",dir);
    string scenes=Path.Combine(AppContext.BaseDirectory,"../../../make-scenes.py");
    var made=Go(blender,"--background","--factory-startup","--python-exit-code","1","--python",Path.GetFullPath(scenes));
    string cube=Path.Combine(dir,"red cube.blend"),code=Path.Combine(dir,"carries code.blend");
    if(!File.Exists(Path.Combine(dir,"network.blend"))){Say("made-up scenes",false,made.Err+System.Text.Encoding.UTF8.GetString(made.Out));}
    else{
        string[] Marks()=>[..Directory.GetFileSystemEntries(dir,"marker*").Select(f=>Path.GetFileName(f)!)];
        void Clear(){foreach(var f in Directory.GetFiles(dir,"marker*"))File.Delete(f);foreach(var f in Directory.GetDirectories(dir,"marker*"))Directory.Delete(f,true);}
        Clear();var before=Directory.GetFiles(dir,"*.blend").ToDictionary(f=>f,Hash);
        Go(blender,"--background","--factory-startup","--enable-autoexec",code,"--render-output",Path.Combine(place,"unsafe"),"--render-frame","1");
        Say("control: the bad file does act without our care",Marks().Length>=2,string.Join(' ',Marks())+(Marks().Length>=3?"":" (its output node wrote nothing here even without our care, so that part is not shown)"));Clear();
        async Task<VideoResult> Job(string name,VideoRequest job,string file,Func<string,(bool,string)> look){var clock=Stopwatch.StartNew();var r=await BlenderJobs.Run(job,file,place);if(!r.Done && OperatingSystem.IsWindows() && name.Contains("carries code") && VideoJobs.LastError.Contains("WGL_ARB"))Console.WriteLine($"RESULT\t{name}\tOPEN\tThis computer has no graphics card, and Blender needs one for the effects in this file.");else if(!r.Done)Say(name,false,r.Say+" / "+VideoJobs.LastError);else{var (good,detail)=look(r.File!);Say(name,good,$"{r.Say} {Path.GetFileName(r.File)} {detail} ({F(clock.Elapsed.TotalSeconds)}s)");}return r;}
        (bool,string) Red(string f){var p=VideoPng.Look(f)!;return (p.Grid[5,0]>p.Grid[5,1]*1.5&&p.Grid[5,0]>60,Grid(p));}
        await Job("blend picture",new(VideoKind.BlendPicture),cube,Red);
        await Job("blend picture in another size",new(VideoKind.BlendPicture,Width:400,Height:400),Path.Combine(dir,"red cube plain.blend"),f=>(VideoPng.Look(f)!.Width==400&&Red(f).Item1,Grid(VideoPng.Look(f)!)));
        await Job("picture of a file that carries code",new(VideoKind.BlendPicture),code,Red);
        Say("its code and its writer never acted",Marks().Length==0,Marks().Length==0?"no marks":string.Join(' ',Marks()));
        await Job("stl",new(VideoKind.BlendExport,Format:"stl"),cube,f=>(new FileInfo(f).Length==84+50*12,new FileInfo(f).Length+" bytes, 12 triangles"));
        await Job("obj",new(VideoKind.BlendExport,Format:"obj"),cube,f=>(File.ReadLines(f).Count(l=>l.StartsWith("v "))==8,File.ReadLines(f).Count(l=>l.StartsWith("v "))+" points "+File.ReadLines(f).Count(l=>l.StartsWith("f "))+" faces"));
        await Job("glb",new(VideoKind.BlendExport,Format:"glb"),cube,f=>(System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(f)).Contains("\"red\""),new FileInfo(f).Length+" bytes with its red material"));
        await Job("turntable",new(VideoKind.BlendTurntable,1,Width:320,Height:180),cube,f=>{var a=Frame(f,.02);var b=Frame(f,.13);double moved=Enumerable.Range(0,16).Sum(i=>Math.Abs(a.Grid[i,0]-b.Grid[i,0]));return (a.Width==320&&Math.Abs(Length(f)-1)<.05&&moved>5&&a.Grid[5,0]>a.Grid[5,1]*1.5,$"{F(Length(f))}s, difference between two moments {F(moved)}, {Grid(a)}");});
        await Job("3D title",new(VideoKind.BlendTitle,Text:"Our café holiday; 'x' {y}",Width:800,Height:450),cube,f=>{var p=VideoPng.Look(f)!;return (p.Clear>.4&&p.Solid>.03,$"clear {F(p.Clear)} solid {F(p.Solid)} {Grid(p)}");});
        async Task No(string name,VideoRequest job,string file,string has){var r=await BlenderJobs.Run(job,file,place);Say(name,!r.Done&&r.Say.Contains(has),r.Say);}
        await No("3D title with letters that are missing",new(VideoKind.BlendTitle,Text:"Our \ud83c\udf34 \u0f40",Width:320,Height:180),cube,"plain letters");
        await No("no camera",new(VideoKind.BlendPicture),Path.Combine(dir,"no camera.blend"),"no camera");await No("network path",new(VideoKind.BlendPicture),Path.Combine(dir,"network.blend"),"another computer");
        File.WriteAllText(Path.Combine(dir,"bad.blend"),"nothing");await No("not a Blender file",new(VideoKind.BlendPicture),Path.Combine(dir,"bad.blend"),"can't open");
        Say("Blender files unchanged",before.All(p=>Hash(p.Key)==p.Value),before.Count+" files");
    }
}
int left=Directory.GetDirectories(Path.GetTempPath(),"godview-video-*").Length;Say("temporary folders gone",left==leftBefore&&Directory.GetFiles(dir,".godview*").Length==0,$"{left-leftBefore} left");
Console.WriteLine($"{wrong} wrong");Console.WriteLine("END creative");
return wrong==0?0:1;
