using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace DrewOrbit;

/// <summary>What happened. File is only set after our own look at the finished file.</summary>
internal sealed record VideoResult(bool Done,string Say,string? File=null);
/// <summary>A plain sentence for the person; the job stops.</summary>
internal sealed class VideoTrouble(string say):Exception(say);

/// <summary>Small jobs on one video file with the ffmpeg and melt that come with Shotcut. The file itself is only read; the result is a new file beside it.</summary>
internal static class VideoJobs
{
    internal static bool On=>Environment.GetEnvironmentVariable("ORBIT_CREATIVE")!="0";
    /// <summary>The Shotcut folder. Only the tests set it.</summary>
    internal static string? ShotcutFolder{get;set;}
    const long MostBytes=20L<<30;const double MostSeconds=4*3600;
    // Only real video containers, and only from the disk: a play list dressed up as a video could otherwise fetch other files or pages.
    internal static readonly string[] Safe=["-protocol_whitelist","file","-format_whitelist","mov,mp4,m4a,3gp,3g2,mj2,matroska,webm,avi,mpegts,mpeg,asf,flv,ogg"];
    internal sealed record Clip(string Path,double Seconds,int Width,int Height,double Aspect,int Video,string Codec,string Rate,int Sounds,string SoundCodec,bool Hdr,string Container)
    {
        internal double Frames=>double.Parse(Rate.Split('/')[0],CultureInfo.InvariantCulture)/double.Parse(Rate.Split('/')[1],CultureInfo.InvariantCulture);
    }

    internal static async Task<VideoResult> Run(VideoRequest job,string file,string? second=null,CancellationToken stop=default)
    {
        if(!On)return new(false,"Creative jobs are switched off.");
        try{return await Task.Run(()=>Work(job,file,second,stop),stop).ConfigureAwait(false);}
        catch(OperationCanceledException){return new(false,"I stopped. Your video is unchanged.");}
        catch(VideoTrouble e){return new(false,e.Message);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or System.ComponentModel.Win32Exception or FormatException){return new(false,"That didn't work. Your video is unchanged.");}
    }

    static async Task<VideoResult> Work(VideoRequest job,string file,string? second,CancellationToken stop)
    {
        if(job.Blender)throw new VideoTrouble("That is a job for Blender.");
        Check(job);
        string tools=Shotcut()??throw new VideoTrouble("Shotcut isn't installed. I need it for video jobs.");
        using var hold=Hold(file,"video",MostBytes);
        using var hold2=job.Kind==VideoKind.Join?Hold(second??throw new VideoTrouble("I need two videos to join."),"second video",MostBytes):null;
        using var work=new VideoFolder();
        var clip=await Probe(tools,file,work,stop);
        var other=job.Kind==VideoKind.Join?await Probe(tools,second!,work,stop):null;
        double length=clip.Seconds;
        if(job.Kind is VideoKind.CutStart or VideoKind.CutEnd&&job.Amount>=length-.05||job.Kind==VideoKind.Keep&&job.From>=length-.05||job.Kind==VideoKind.Picture&&job.Amount>=length)throw new VideoTrouble($"This video is only {Say(length)} long.");
        if(job.Kind is VideoKind.Mute or VideoKind.Volume&&clip.Sounds==0)throw new VideoTrouble("This video has no sound.");
        double from=job.Kind switch{VideoKind.CutStart=>job.Amount,VideoKind.Keep=>job.From,_=>0},to=job.Kind switch{VideoKind.CutEnd=>length-job.Amount,VideoKind.Keep=>Math.Min(job.To,length),_=>length};
        if(other!=null&&clip.Hdr!=other.Hdr)throw new VideoTrouble("One of these videos is HDR and the other isn't, so joining them would spoil the colours.");
        double expected=job.Kind switch{VideoKind.Speed=>length/job.Amount,VideoKind.Join=>length+other!.Seconds,_=>to-from};
        var (width,height)=Shape(job.Kind,clip);
        if(job.Format=="mlt"){
            string project=work.At("project.mlt");
            Project(job,clip,other,project,from,to,width,height);
            await Tool(Program(tools,"melt"),[project,"in=1","out=1","-consumer","avformat:"+work.At("look.png"),"f=image2","vcodec=png","update=1","an=1","real_time=-1"],work,TimeSpan.FromMinutes(3),stop);
            if(!File.Exists(work.At("look.png"))||VideoPng.Look(work.At("look.png")) is not {} seen||seen.Width!=width||seen.Height!=height)throw new VideoTrouble("Shotcut couldn't read the project I made, so I threw it away.");
            return new(true,"I made a Shotcut project. Your video is unchanged.",Finish(project,file,Label(job),".mlt"));
        }
        string made=work.At(job.Kind==VideoKind.Picture?"out.png":"out.mp4");
        if(job.Kind==VideoKind.Title)await TitlePicture(tools,job.Text,width,height,work,stop);
        try{if(new DriveInfo(Path.GetPathRoot(work.Path)!).AvailableFreeSpace<hold.Length+(200L<<20))throw new VideoTrouble("There isn't enough free space on the disk for this.");}catch(ArgumentException){}
        await Tool(Program(tools,"ffmpeg"),Arguments(job,clip,other,from,to,width,height,made,work),work,TimeSpan.FromMinutes(3)+TimeSpan.FromSeconds(Math.Min(4*3600,20*(length+(other?.Seconds??0))/Math.Min(1,job.Kind==VideoKind.Speed?job.Amount:1))),stop);
        if(job.Kind==VideoKind.Picture){
            if(VideoPng.Look(made) is not {} look||look.Width!=width||look.Height!=height)throw new VideoTrouble("The picture didn't come out right, so I threw it away.");
            return new(true,$"I saved the picture at {Say(job.Amount)}.",Finish(made,file,Label(job),".png"));
        }
        var done=await Probe(tools,made,work,stop);
        double frame=1/Math.Max(1,Math.Min(clip.Frames,other?.Frames??clip.Frames));
        if(Math.Abs(done.Seconds-expected)>.12+2*frame*Math.Max(1,job.Kind==VideoKind.Speed?1/job.Amount:1)||done.Width!=width||done.Height!=height||(done.Sounds>0)!=(job.Kind!=VideoKind.Mute&&(clip.Sounds>0||other?.Sounds>0)))throw new VideoTrouble("The finished video didn't pass my check, so I threw it away. Your video is unchanged.");
        // Both ends have to play without an error.
        foreach(string[] part in new[]{new[]{"-t","2"},["-sseof","-2"]})
            if((await Tool(Program(tools,"ffmpeg"),["-nostdin","-hide_banner","-v","error",..Safe,..part,"-i",made,"-f","null","-"],work,TimeSpan.FromMinutes(5),stop)).Trim()!="")throw new VideoTrouble("The finished video didn't play cleanly, so I threw it away. Your video is unchanged.");
        return new(true,job.Kind==VideoKind.Join?$"I joined them into one video of {Say(done.Seconds)}.":$"Done. The new video is {Say(done.Seconds)} long, and yours is unchanged.",Finish(made,file,Label(job),".mp4"));
    }

    static void Check(VideoRequest job)
    {
        static bool In(double v,double low,double high)=>double.IsFinite(v)&&v>=low&&v<=high;
        bool fine=job.Format is "" or "mlt"&&job.Kind switch{
            VideoKind.CutStart or VideoKind.CutEnd=>In(job.Amount,.04,MostSeconds),VideoKind.Picture=>In(job.Amount,0,MostSeconds)&&job.Format=="",
            VideoKind.Keep=>In(job.From,0,MostSeconds)&&In(job.To,job.From+.04,86400),VideoKind.Volume=>In(job.Amount,.1,4),VideoKind.Speed=>In(job.Amount,.25,4)&&job.Format=="",
            VideoKind.Brightness=>In(job.Amount,.4,2.5),VideoKind.Title=>In(job.Amount,.5,600)&&PlainText(job.Text),VideoKind.Mp4=>job.Format=="",_=>true};
        if(!fine)throw new VideoTrouble("I can't do that with this video.");
    }
    internal static bool PlainText(string text)=>text.Trim().Length is >0 and <=80&&text.EnumerateRunes().All(r=>Rune.GetUnicodeCategory(r) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.OtherNotAssigned)&&r!=Rune.ReplacementChar);

    static (int,int) Shape(VideoKind kind,Clip c)
    {
        int width=(int)Math.Round(c.Width*c.Aspect),height=c.Height;
        if(kind==VideoKind.Picture)return (width,height);
        if(kind==VideoKind.Square)width=height=Math.Min(width,height);
        if(kind==VideoKind.Upright){if(width*16>height*9)width=height*9/16;else height=width*16/9;}
        return kind is VideoKind.Mute or VideoKind.Volume or VideoKind.Mp4&&Copies(c)?(width,height):(width&~1,height&~1);
    }
    // The pictures stay exactly as they were where the job doesn't touch them.
    static bool Copies(Clip c)=>c.Aspect==1&&c.Codec is "h264" or "hevc" or "av1"&&(c.Container.StartsWith("mov",StringComparison.Ordinal)||c.Container.StartsWith("matroska",StringComparison.Ordinal));
    static string N(double value)=>value.ToString("0.######",CultureInfo.InvariantCulture);

    static List<string> Arguments(VideoRequest job,Clip clip,Clip? other,double from,double to,int width,int height,string made,VideoFolder work)
    {
        List<string> a=["-nostdin","-hide_banner","-v","error","-n"];
        if(from>0||job.Kind==VideoKind.Picture)a.AddRange(["-ss",N(job.Kind==VideoKind.Picture?job.Amount:from)]);
        if(from>0||to<clip.Seconds)a.AddRange(["-t",N(to-from)]);
        a.AddRange([..Safe,"-i",clip.Path]);
        int across=(int)Math.Round(clip.Width*clip.Aspect),down=clip.Height;
        string square=clip.Aspect==1?"":$"scale={across}:{down},setsar=1,",fit=(width,height)==(across,down)?"":$"crop={width}:{height}:{(across-width)/2}:{(down-height)/2},";
        if(job.Kind==VideoKind.Picture){a.AddRange(["-map",$"0:{clip.Video}","-vf",square+"format=rgb24","-frames:v","1","-update","1",made]);return a;}
        List<string> video=["-c:v","libx264","-preset","medium","-crf","18","-pix_fmt","yuv420p"];
        // Phones film in HDR; eight bits would wash it out.
        if(clip.Hdr)video=["-c:v","libx265","-preset","medium","-crf","20","-pix_fmt","yuv420p10le","-tag:v","hvc1","-x265-params","log-level=error"];
        List<string> exact=["-fps_mode","vfr","-enc_time_base","1:90000","-video_track_timescale","90000"],sound=["-c:a","aac","-b:a","192k"],end=["-map_chapters","-1","-sn","-dn","-movflags","+faststart",made];
        if(job.Kind==VideoKind.Join){
            a.AddRange([..Safe,"-i",other!.Path]);
            string rate=clip.Frames>60?"60":clip.Rate,graph="";bool heard=clip.Sounds>0||other.Sounds>0;
            foreach(var (c,i) in new[]{(clip,0),(other,1)}){
                string shape=c.Aspect==1?"":$"scale={(int)Math.Round(c.Width*c.Aspect)}:{c.Height},setsar=1,";
                graph+=$"[{i}:{c.Video}]{shape}scale={width}:{height}:force_original_aspect_ratio=decrease:force_divisible_by=2,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2,setsar=1,fps={rate}[v{i}];";
                // Sound is made exactly as long as its own pictures, so the second clip stays in step.
                if(heard)graph+=(c.Sounds>0?$"[{i}:a:0]aresample=48000:async=1:first_pts=0,":"anullsrc=r=48000:cl=stereo,")+$"aformat=sample_fmts=fltp:channel_layouts=stereo,apad,atrim=0:{N(c.Seconds)}[a{i}];";
            }
            graph+=heard?"[v0][a0][v1][a1]concat=n=2:v=1:a=1[v][a]":"[v0][v1]concat=n=2:v=1:a=0[v]";
            a.AddRange(["-filter_complex",graph,"-map","[v]",..heard?(string[])["-map","[a]",..sound]:[],..video,"-video_track_timescale","90000",..end]);
            return a;
        }
        bool copy=job.Kind is VideoKind.Mute or VideoKind.Volume or VideoKind.Mp4&&Copies(clip);
        string change=job.Kind switch{
            VideoKind.Speed=>$"setpts=PTS/{N(job.Amount)},"+(job.Amount>1?$"fps={(clip.Frames>60?"60":clip.Rate)},":""),
            VideoKind.Brightness=>$"eq=gamma={N(job.Amount)},",_=>""};
        if(job.Kind==VideoKind.Title){
            a.AddRange(["-loop","1","-framerate","25","-t",N(job.Amount),"-protocol_whitelist","file","-f","image2","-pattern_type","none","-i",work.At("title.png")]);
            a.AddRange(["-filter_complex",$"[0:{clip.Video}]{square}{fit}null[b];[1:v]format=rgba[t];[b][t]overlay=0:0:eof_action=pass:enable='lt(t,{N(job.Amount)})'[v]","-map","[v]"]);
        }else a.AddRange(["-map",$"0:{clip.Video}"]);
        if(job.Kind==VideoKind.Mute)a.Add("-an");
        else if(clip.Sounds>0){
            a.AddRange(["-map","0:a"]);
            string heard=job.Kind switch{VideoKind.Speed=>job.Amount<.5?$"atempo=0.5,atempo={N(job.Amount/.5)}":$"atempo={N(job.Amount)}",
                // The limiter keeps loud parts from cracking.
                VideoKind.Volume=>$"volume={N(job.Amount)}"+(job.Amount>1?",alimiter=limit=0.95:level=disabled":""),_=>""};
            if(heard!="")a.AddRange(["-filter:a",heard]);
            a.AddRange(heard==""&&from==0&&to==clip.Seconds&&clip.SoundCodec=="aac"?["-c:a","copy"]:sound);
        }
        if(copy){a.AddRange(["-c:v","copy"]);if(clip.Codec=="hevc")a.AddRange(["-tag:v","hvc1"]);}
        else{if(job.Kind!=VideoKind.Title)a.AddRange(["-filter:v",square+fit+change+"null"]);a.AddRange([..video,..exact]);}
        a.AddRange(end);
        return a;
    }

    static async Task TitlePicture(string tools,string text,int width,int height,VideoFolder work,CancellationToken stop)
    {
        // Shotcut's ffmpeg has no text filter, so melt draws the title on an empty picture.
        string page=work.At("title.mlt"),picture=work.At("title.png");
        using(var x=XmlWriter.Create(page,new(){Indent=true})){
            x.WriteStartElement("mlt");Profile(x,width,height,"25/1");
            x.WriteStartElement("producer");x.WriteAttributeString("id","title");x.WriteAttributeString("in","0");x.WriteAttributeString("out","0");
            Set(x,("mlt_service","color"),("resource","#00000000"),("mlt_image_format","rgba"));
            x.WriteStartElement("filter");Set(x,[("mlt_service","qtext"),..TitleLook(text,width,height)]);
            x.WriteEndDocument();
        }
        await Tool(Program(tools,"melt"),[page,"-consumer","avformat:"+picture,"f=image2","vcodec=png","pix_fmt=rgba","mlt_image_format=rgba","update=1","an=1","real_time=-1"],work,TimeSpan.FromMinutes(1),stop);
        if(!File.Exists(picture)||VideoPng.Look(picture) is not {} seen||seen.Clear is <.3 or >.9995)throw new VideoTrouble("I couldn't draw the title. Your video is unchanged.");
    }
    static (string,string)[] TitleLook(string text,int width,int height)
    {
        // Lines of about equal length, at most 26 letters where the words allow it.
        var lines=new List<string>{""};
        foreach(string word in text.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries))if(lines[^1]==""||lines[^1].Length+word.Length<26)lines[^1]=(lines[^1]+" "+word).Trim();else lines.Add(word);
        int size=(int)Math.Max(10,Math.Min(height/9.0,Math.Min(width*.84/(lines.Max(l=>l.Length)*.68),height*.8/(lines.Count*1.4))));
        return [("argument",string.Join('\n',lines)),("geometry",$"{width*6/100} {height*8/100} {width*88/100} {height*84/100} 1"),("family","Segoe UI"),("size",size.ToString(CultureInfo.InvariantCulture)),("weight","700"),("fgcolour","#ffffffff"),("bgcolour","#00000000"),("olcolour","#ff000000"),("outline",Math.Max(1,size/14).ToString(CultureInfo.InvariantCulture)),("halign","center"),("valign","middle")];
    }

    static void Profile(XmlWriter x,int width,int height,string rate)
    {
        x.WriteStartElement("profile");
        foreach(var (name,value) in new[]{("description","automatic"),("width",$"{width}"),("height",$"{height}"),("progressive","1"),("sample_aspect_num","1"),("sample_aspect_den","1"),("display_aspect_num",$"{width}"),("display_aspect_den",$"{height}"),("frame_rate_num",rate.Split('/')[0]),("frame_rate_den",rate.Split('/')[1]),("colorspace","709")})x.WriteAttributeString(name,value);
        x.WriteEndElement();
    }
    static void Set(XmlWriter x,params (string Name,string Value)[] values)
    {
        foreach(var (name,value) in values){x.WriteStartElement("property");x.WriteAttributeString("name",name);x.WriteString(value);x.WriteEndElement();}
    }
    // The same job as a project that Shotcut opens with its time line filled. A changed speed is left out: its sound came 0.13 seconds late.
    static void Project(VideoRequest job,Clip clip,Clip? other,string path,double from,double to,int width,int height)
    {
        var parts=(other==null?new[]{clip}:[clip,other]).Select(c=>(Clip:c,Length:Math.Max(2,(int)Math.Round(c.Seconds*clip.Frames)))).ToArray();
        int first=(int)Math.Round(from*clip.Frames),last=job.Kind is VideoKind.Keep or VideoKind.CutEnd or VideoKind.CutStart?Math.Min(parts[0].Length,(int)Math.Round(to*clip.Frames))-1:parts[0].Length-1;
        int all=last-first+1+(other==null?0:parts[1].Length);
        using var x=XmlWriter.Create(path,new(){Indent=true,Encoding=new UTF8Encoding(false)});
        void Start(string name,params (string,string)[] with){x.WriteStartElement(name);foreach(var (n,v) in with)x.WriteAttributeString(n,v);}
        x.WriteStartDocument();Start("mlt",("LC_NUMERIC","C"),("producer","main_bin"),("title","Shotcut"));Profile(x,width,height,clip.Rate);
        Start("playlist",("id","main_bin"));Set(x,("xml_retain","1"));x.WriteEndElement();
        Start("producer",("id","black"),("in","0"),("out",$"{all-1}"));Set(x,("length",$"{all}"),("eof","pause"),("resource","0"),("aspect_ratio","1"),("mlt_service","color"),("mlt_image_format","rgba"),("set.test_audio","0"));x.WriteEndElement();
        Start("playlist",("id","background"));Start("entry",("producer","black"),("in","0"),("out",$"{all-1}"));x.WriteEndElement();x.WriteEndElement();
        for(int i=0;i<parts.Length;i++){
            Start("producer",("id",$"clip{i}"),("in","0"),("out",$"{parts[i].Length-1}"));
            Set(x,("length",$"{parts[i].Length}"),("eof","pause"),("resource",parts[i].Clip.Path),("mlt_service","avformat-novalidate"),("shotcut:caption",Path.GetFileName(parts[i].Clip.Path)));
            void Filter(params (string,string)[] with){Start("filter",("id","change"));Set(x,with);x.WriteEndElement();}
            if(job.Kind is VideoKind.Square or VideoKind.Upright)Filter(("mlt_service","crop"),("shotcut:filter","crop"),("center","1"),("center_bias","0"),("left","0"),("right","0"),("top","0"),("bottom","0"));
            if(job.Kind==VideoKind.Mute)Filter(("mlt_service","volume"),("shotcut:filter","muteVolume"),("gain","0"));
            if(job.Kind==VideoKind.Volume)Filter(("mlt_service","volume"),("shotcut:filter","audioGain"),("window","75"),("max_gain","20dB"),("level",N(20*Math.Log10(job.Amount))));
            if(job.Kind==VideoKind.Brightness)Filter(("mlt_service","lift_gamma_gain"),("shotcut:filter","movitLiftGammaGain"),("lift_r","0"),("lift_g","0"),("lift_b","0"),("gamma_r",N(job.Amount)),("gamma_g",N(job.Amount)),("gamma_b",N(job.Amount)),("gain_r","1"),("gain_g","1"),("gain_b","1"));
            if(job.Kind==VideoKind.Title){
                Start("filter",("id","title"),("in","0"),("out",$"{Math.Clamp((int)Math.Round(job.Amount*clip.Frames)-1,0,parts[0].Length-1)}"));
                // This one reads #words# as commands, so the sign is escaped.
                Set(x,[("mlt_service","dynamictext"),("shotcut:filter","dynamicText"),("shotcut:usePointSize","1"),("style","normal"),..TitleLook(job.Text,width,height).Select(p=>p.Item1=="argument"?(p.Item1,p.Item2.Replace("\\","\\\\").Replace("#","\\#")):p)]);x.WriteEndElement();
            }
            x.WriteEndElement();
        }
        Start("playlist",("id","playlist0"));Set(x,("shotcut:video","1"),("shotcut:name","V1"));
        Start("entry",("producer","clip0"),("in",$"{first}"),("out",$"{last}"));x.WriteEndElement();
        if(other!=null){Start("entry",("producer","clip1"),("in","0"),("out",$"{parts[1].Length-1}"));x.WriteEndElement();}
        x.WriteEndElement();
        Start("tractor",("id","tractor0"),("in","0"),("out",$"{all-1}"));Set(x,("shotcut","1"),("shotcut:projectAudioChannels","2"),("shotcut:projectFolder","0"));
        Start("track",("producer","background"));x.WriteEndElement();Start("track",("producer","playlist0"));x.WriteEndElement();
        Start("transition",("id","transition0"));Set(x,("a_track","0"),("b_track","1"),("mlt_service","mix"),("always_active","1"),("sum","1"));x.WriteEndElement();
        Start("transition",("id","transition1"));Set(x,("a_track","0"),("b_track","1"),("mlt_service","qtblend"),("compositing","0"),("distort","0"),("rotate_center","0"),("threads","0"),("disable","1"));
        x.WriteEndDocument();
    }

    internal static async Task<Clip> Probe(string tools,string path,VideoFolder work,CancellationToken stop)
    {
        string said;
        try{said=await Tool(Program(tools,"ffprobe"),["-v","quiet",..Safe,"-of","json","-show_format","-show_streams",path],work,TimeSpan.FromMinutes(1),stop);}
        catch(VideoTrouble){throw new VideoTrouble($"I can't open {Path.GetFileName(path)} as a video.");}
        using var json=JsonDocument.Parse(said);
        static string S(JsonElement e,string name)=>e.TryGetProperty(name,out var v)?v.ToString():"";
        static double D(string text)=>double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out double v)&&double.IsFinite(v)?v:0;
        var streams=json.RootElement.TryGetProperty("streams",out var all)?all.EnumerateArray().ToArray():[];
        var video=streams.FirstOrDefault(s=>S(s,"codec_type")=="video"&&!(s.TryGetProperty("disposition",out var d)&&S(d,"attached_pic")=="1"));
        if(video.ValueKind!=JsonValueKind.Object||!json.RootElement.TryGetProperty("format",out var format))throw new VideoTrouble($"There is no picture track in {Path.GetFileName(path)}.");
        var sounds=streams.Where(s=>S(s,"codec_type")=="audio").ToArray();
        int width=(int)D(S(video,"width")),height=(int)D(S(video,"height"));
        double seconds=D(S(format,"duration")),turn=video.TryGetProperty("side_data_list",out var side)?side.EnumerateArray().Select(s=>D(S(s,"rotation"))).FirstOrDefault(r=>r!=0):0,aspect=1;
        if(S(video,"sample_aspect_ratio").Split(':') is [var up,var under]&&D(up)>0&&D(under)>0)aspect=D(up)/D(under);
        if(Math.Abs(turn)%180==90){(width,height)=(height,width);aspect=1/aspect;}
        if(width is <16 or >8192||height is <16 or >8192||aspect is <.1 or >10)throw new VideoTrouble("I can't work with a video of this size.");
        if(seconds<=0)throw new VideoTrouble("I can't tell how long this video is, so I left it alone.");
        if(seconds>MostSeconds)throw new VideoTrouble("This video is longer than four hours. That is too long for me.");
        string rate=S(video,"avg_frame_rate");
        if(rate.Split('/') is not [var top,var bottom]||!long.TryParse(top,NumberStyles.None,CultureInfo.InvariantCulture,out long t)||!long.TryParse(bottom,NumberStyles.None,CultureInfo.InvariantCulture,out long b)||t<=0||b<=0||(double)t/b is <1 or >1000)(t,b)=(30,1);
        return new(path,seconds,width,height,aspect,(int)D(S(video,"index")),S(video,"codec_name"),$"{t}/{b}",sounds.Length,sounds.Length>0&&sounds.All(s=>S(s,"codec_name")=="aac")?"aac":"",S(video,"color_transfer") is "smpte2084" or "arib-std-b67",S(format,"format_name"));
    }

    static string Label(VideoRequest job)=>job.Kind switch{VideoKind.CutStart=>"start cut",VideoKind.CutEnd=>"end cut",VideoKind.Keep=>"part",VideoKind.Square=>"square",VideoKind.Upright=>"upright",VideoKind.Mute=>"no sound",VideoKind.Volume=>job.Amount>=1?"louder":"quieter",
        VideoKind.Speed=>job.Amount>=1?"faster":"slower",VideoKind.Title=>"title",VideoKind.Brightness=>job.Amount>=1?"brighter":"darker",VideoKind.Picture=>"picture",VideoKind.Join=>"joined",_=>""};
    internal static string Say(double seconds)=>seconds<90?$"{Math.Round(seconds,1).ToString(CultureInfo.InvariantCulture)} seconds":$"{(int)Math.Round(seconds)/60} minutes {(int)Math.Round(seconds)%60} seconds";

    // Held open so that nothing changes the file while it is being read.
    internal static FileStream Hold(string file,string what,long most)
    {
        if(!Path.IsPathFullyQualified(file)||file.StartsWith(@"\\",StringComparison.Ordinal)||file.StartsWith("//",StringComparison.Ordinal)||file.Any(char.IsControl))throw new VideoTrouble($"I can only use a {what} on this computer.");
        if(!File.Exists(file))throw new VideoTrouble($"I can't find that {what}.");
        FileStream held;
        try{held=new(file,FileMode.Open,FileAccess.Read,FileShare.Read);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){throw new VideoTrouble($"I can't open that {what}. Another program may still be using it.");}
        if(held.Length==0||held.Length>most){held.Dispose();throw new VideoTrouble(held.Length==0?$"That {what} is empty.":$"That {what} is too big for me.");}
        return held;
    }
    /// <summary>Puts the finished file beside the original under a name that is still free.</summary>
    internal static string Finish(string made,string original,string label,string ending)
    {
        string folder=Path.GetDirectoryName(original)!,stem=Path.GetFileNameWithoutExtension(original);
        if(stem.Length>120)stem=stem[..120].TrimEnd();
        string part=Path.Combine(folder,".godview-"+Guid.NewGuid().ToString("N")+".part");
        try{
            File.Copy(made,part,false);
            for(int i=1;i<1000;i++){
                string name=Path.Combine(folder,stem+(label==""?"":$" ({label})")+(i==1?"":$" {i}")+ending);
                if(File.Exists(name)||Directory.Exists(name))continue;
                try{File.Move(part,name,false);return name;}catch(IOException)when(File.Exists(name)){}
            }
            throw new VideoTrouble("There are too many copies with that name already.");
        }catch(Exception e)when(e is UnauthorizedAccessException or DirectoryNotFoundException){throw new VideoTrouble("I can't save a new file in that folder.");}
        finally{try{File.Delete(part);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}
    }

    static string? Shotcut()
    {
        IEnumerable<string> places=ShotcutFolder!=null?[ShotcutFolder]:OperatingSystem.IsWindows()?[
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Shotcut"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Shotcut")]:[];
        return places.FirstOrDefault(p=>File.Exists(Program(p,"melt"))&&File.Exists(Program(p,"ffmpeg"))&&File.Exists(Program(p,"ffprobe")));
    }
    internal static string Program(string folder,string name)=>Path.Combine(folder,OperatingSystem.IsWindows()?name+".exe":name);

    /// <summary>Runs one program without a shell or a window. Its words come back; a failure is a plain sentence.</summary>
    internal static async Task<string> Tool(string program,IEnumerable<string> arguments,VideoFolder work,TimeSpan limit,CancellationToken stop,Action<ProcessStartInfo>? more=null)
    {
        var start=new ProcessStartInfo(program){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,WorkingDirectory=work.Path};
        foreach(string a in arguments)start.ArgumentList.Add(a);
        // Nothing the person set for these programs elsewhere may steer them here.
        foreach(string name in start.Environment.Keys.Where(k=>new[]{"FF","AV_","MLT_","BLENDER_","PYTHON","OCIO","CYCLES_","LADSPA","FREI0R"}.Any(p=>k.StartsWith(p,StringComparison.OrdinalIgnoreCase))).ToArray())start.Environment.Remove(name);
        start.Environment["TEMP"]=start.Environment["TMP"]=start.Environment["TMPDIR"]=work.Path;
        more?.Invoke(start);
        using var run=Process.Start(start)??throw new VideoTrouble("The program didn't start.");
        if(OperatingSystem.IsWindows())EngineJob.Bind(run);
        using var timer=CancellationTokenSource.CreateLinkedTokenSource(stop);timer.CancelAfter(limit);
        try{
            run.StandardInput.Close();
            var said=Words(run.StandardOutput);var wrong=Words(run.StandardError);
            await run.WaitForExitAsync(timer.Token).ConfigureAwait(false);
            string text=await said.WaitAsync(timer.Token).ConfigureAwait(false),error=await wrong.WaitAsync(timer.Token).ConfigureAwait(false);
            LastError=error;
            if(run.ExitCode!=0)throw new VideoTrouble((Path.GetFileNameWithoutExtension(program)=="blender"?"Blender":"Shotcut's tools")+" couldn't do this. Your file is unchanged.");
            return text+(Path.GetFileNameWithoutExtension(program)=="ffmpeg"?error:"");
        }catch(OperationCanceledException){
            stop.ThrowIfCancellationRequested();
            throw new VideoTrouble("This took too long, so I stopped. Your file is unchanged.");
        }finally{
            // Only our own program and what it started. The folder can be cleared once it is gone.
            try{if(!run.HasExited){run.Kill(true);run.WaitForExit(5000);}}catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException){}
        }
    }
    /// <summary>For the tests only: what the last program complained about.</summary>
    internal static string LastError="";
    static async Task<string> Words(StreamReader from)
    {
        var kept=new StringBuilder();var piece=new char[4096];
        for(int n;(n=await from.ReadAsync(piece).ConfigureAwait(false))>0;)if(kept.Length<1<<20)kept.Append(piece,0,n);
        return kept.ToString();
    }
}

/// <summary>A new private folder that goes away with the job.</summary>
internal sealed class VideoFolder:IDisposable
{
    internal string Path{get;}=Directory.CreateTempSubdirectory("godview-video-").FullName;
    internal string At(string name)=>System.IO.Path.Combine(Path,name);
    public void Dispose()
    {
        for(int i=0;i<5;i++)try{Directory.Delete(Path,true);return;}catch(DirectoryNotFoundException){return;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){Thread.Sleep(200);}
    }
}
