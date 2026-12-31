using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>What the editor borrows from the rest of GODVIEW. Listen: the speech model on this PC. Title: the AI model on this PC.</summary>
internal sealed record EditMind(Func<float[],CancellationToken,Task<List<SpokenWord>>>? Listen=null,double Piece=20,Func<string,CancellationToken,Task<string?>>? Title=null);
internal sealed record EditResult(bool Ok,string Say,string? File=null,VideoEdit? Edit=null,double Seconds=0,string Encoder="");

/// <summary>The versions made from one video, newest last. In memory only; the files stay where they are.</summary>
internal sealed class EditChain(string source)
{
    internal string Source=>source;
    internal readonly List<(VideoEdit Edit,string File,double Seconds)> Versions=[];
    internal long Used=Environment.TickCount64;
    internal VideoEdit Now=>Versions.Count>0?Versions[^1].Edit:new(source);
    internal string File=>Versions.Count>0?Versions[^1].File:source;
    internal bool Has(string file)=>file.Equals(source,StringComparison.OrdinalIgnoreCase) || Versions.Any(v=>v.File.Equals(file,StringComparison.OrdinalIgnoreCase));
    // Listening to an hour of speech takes a while, so the next version uses what was heard.
    internal (long Bytes,DateTime Time) Heard;internal float[]? Sound;internal List<SpokenWord>? Words;
}

/// <summary>Which video and which song a wish is about, from the words and the chosen files alone.</summary>
internal sealed record EditPick(string? Video=null,string Song="",string Ask="")
{
    static bool Clip(string f)=>Path.GetExtension(f).ToLowerInvariant() is ".mp4" or ".mov" or ".m4v" or ".mkv" or ".webm" or ".avi" or ".wmv" or ".flv" or ".ts" or ".mts" or ".m2ts" or ".mpg" or ".mpeg" or ".ogv" or ".3gp";
    /// <summary>Which video a player in front shows, as far as its title tells. None: no player. Edited: a version of the last edit. Unnamed: the title is only the player's own name.</summary>
    internal enum Screen{None,Edited,Unnamed,Other}
    internal static Screen Shows(string title,IEnumerable<string> versions)
    {
        string t=title.Trim();
        if(versions.Select(Path.GetFileNameWithoutExtension).Any(n=>!string.IsNullOrEmpty(n) && Regex.IsMatch(t,$@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(n)}(?![\p{{L}}\p{{N}}])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)))return Screen.Edited;
        return t.ToLowerInvariant() is "" or "media player" or "vlc media player" or "windows media player" or "photos" or "movies & tv" or "films & tv" or "mpv" or "no file - mpv" or "mpc-hc" or "mpc-be" or "media player classic home cinema" or "potplayer"?Screen.Unnamed:Screen.Other;
    }
    /// <summary>
    /// Null: the wish is about something else, and today's route goes on. Chosen is null when File Explorer is not in front.
    /// Now is the video that was edited last, null when that is long ago. Fresh: it was made only a few minutes ago.
    /// </summary>
    internal static EditPick? Make(EditWish[] wishes,string[]? chosen,string? now,Screen player,bool fresh)
    {
        var music=wishes.FirstOrDefault(w=>w.Do==EditDo.Music && w.On);bool song=music!=null,loose=wishes.All(w=>w.Loose);
        const string both="Choose the video and the song together in one folder, then ask again.";
        // "Play music in the background" is about hearing it, unless both files lie there chosen.
        if(music is {Loose:true} && !(chosen is {Length:2} && chosen.Any(Clip) && chosen.Any(VideoEditor.Song)))return null;
        if(chosen==null){
            if(player==Screen.None || now==null)return null;
            // The old edit must not change because of a wish about another video that is playing.
            if(player==Screen.Other)return loose?null:new(Ask:"Click the video in its folder once, then ask again.");
            if(player==Screen.Unnamed && loose && !fresh)return null;
            return song?new(Ask:both):new(now);
        }
        var clips=chosen.Where(Clip).ToArray();var songs=chosen.Where(VideoEditor.Song).ToArray();
        if(clips.Length+songs.Length!=chosen.Length)return null;
        if(clips.Length>1)return loose?null:new(Ask:"Choose just one video in this folder, then ask again.");
        string? video=clips.Length==1?clips[0]:now;
        if(song)return songs.Length==1 && video!=null?new(video,songs[0]):new(Ask:both);
        if(songs.Length>0 && clips.Length==0)return null;
        return video!=null?new(video):loose?null:new(Ask:"Click the video in this folder once, then ask again.");
    }
}

/// <summary>Makes a new video from an edit list with ffmpeg. The original is only read, and nothing leaves this PC.</summary>
internal static class VideoEditor
{
    internal const double MostSeconds=3600;const long MostBytes=60L<<30;
    static readonly string[] Songs=["-protocol_whitelist","file","-format_whitelist","mp3,wav,flac,aac,ogg,mov,mp4,m4a,3gp,3g2,mj2,asf,aiff"];
    internal static bool Song(string f)=>Path.GetExtension(f).ToLowerInvariant() is ".mp3" or ".wav" or ".flac" or ".aac" or ".ogg" or ".opus" or ".m4a" or ".wma" or ".aif" or ".aiff";
    static string N(double v)=>v.ToString("0.######",CultureInfo.InvariantCulture);

    internal static async Task<EditResult> Make(EditChain chain,VideoEdit edit,bool shorter,string tools,EditMind mind,Action<string>? tell=null,CancellationToken stop=default)
    {
        try{return await Task.Run(()=>Work(chain,edit,shorter,tools,mind,tell??(_=>{}),stop),stop).ConfigureAwait(false);}
        catch(OperationCanceledException){return new(false,"I stopped. Your video is unchanged.");}
        catch(VideoTrouble e){return new(false,e.Message.StartsWith("Shotcut",StringComparison.Ordinal)?"The video tool couldn’t do this. Your video is unchanged.":e.Message);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or System.ComponentModel.Win32Exception or FormatException){return new(false,"That didn’t work. Your video is unchanged.");}
    }

    static async Task<EditResult> Work(EditChain chain,VideoEdit e,bool shorter,string tools,EditMind mind,Action<string> tell,CancellationToken stop)
    {
        using var hold=VideoJobs.Hold(e.Source,"video",MostBytes);
        using var hold2=e.Music==""?null:VideoJobs.Hold(e.Music,"song",2L<<30);
        using var work=new VideoFolder();
        string ffmpeg=VideoJobs.Program(tools,"ffmpeg");
        var clip=await VideoJobs.Probe(tools,e.Source,work,stop);
        if(clip.Seconds>MostSeconds)throw new VideoTrouble("This video is longer than an hour. That is too long for me to edit in one go.");
        var stamp=(hold.Length,File.GetLastWriteTimeUtc(e.Source));
        if(chain.Heard!=stamp){chain.Heard=stamp;chain.Sound=null;chain.Words=null;}
        var notes=new List<string>();

        if(clip.Sounds>0 && chain.Sound==null && (e.Cut || e.Captions || e.FindTitle || e.Zooms || e.Music!="")){
            tell("Listening to your video…");
            chain.Sound=await Sound(ffmpeg,VideoJobs.Safe,e.Source,clip.Seconds,work,stop);
        }
        float[] sound=clip.Sounds>0?chain.Sound??[]:[];
        bool talks=FilmPlan.Loud(sound)>-55;
        var breaths=talks?CutPauses.Find(sound,.14):null;
        var pauses=e.Cut && talks?CutPauses.Find(sound,e.Quiet):null;
        if(e.Cut && pauses==null){
            string why=!talks?"There is no speech in this video, so there are no pauses to cut.":"The background is about as loud as the voice, so I can’t tell where the pauses are.";
            if(Plain(e))throw new VideoTrouble(why+" I made no new video.");
            notes.Add(why);
        }

        // Frames at one steady rate. Phones and screen recorders change theirs all the time.
        string rate=clip.Frames>60?"60":clip.Rate;double fps=clip.Frames>60?60:clip.Frames;
        double length=sound.Length>0?Math.Min(clip.Seconds,Math.Max(sound.Length/(double)CutPauses.Rate,clip.Seconds-.5)):clip.Seconds;
        var keeps=FilmPlan.Keeps(pauses,e,length,fps);
        double seconds=FilmPlan.Length(keeps,fps,e.Speed);
        if(shorter && chain.Versions.Count>0 && chain.Versions[^1].Seconds is var before && seconds>before*.98){
            e=e with{Speed=Math.Min(EditList.FastestSpeed,Math.Round(e.Speed*1.08,3))};
            seconds=FilmPlan.Length(keeps,fps,e.Speed);
            if(seconds>before*.985)throw new VideoTrouble("That is as short as I can make it without losing what is said. I made no new video.");
        }
        if(keeps.Count==1 && keeps[0].From==0 && e.Speed==1 && seconds>length-.1 && pauses!=null){
            if(Plain(e))throw new VideoTrouble("I found no long pauses in this video, so I made no new one.");
            notes.Add("There were no long pauses to cut.");
        }
        if(keeps.Count>=FilmPlan.MostShots/2)notes.Add($"There were more than {FilmPlan.MostShots/2} pauses, so I cut only the longest ones.");
        if(seconds<.5)throw new VideoTrouble("Nothing would be left of this video, so I made no new one.");

        List<SpokenWord> words=[];
        if(talks && (e.Captions || e.FindTitle)){
            if(mind.Listen==null){if(e.Captions)throw new VideoTrouble("The speech model isn’t ready yet, so I can’t write captions. I made no new video.");}
            else if(chain.Words!=null)words=chain.Words;
            else{
                // A title only needs the beginning.
                var part=e.Captions?sound:sound[..Math.Min(sound.Length,120*CutPauses.Rate)];
                var pieces=FilmPlan.Chunks(part.Length,breaths,mind.Piece);
                for(int i=0;i<pieces.Count;i++){
                    stop.ThrowIfCancellationRequested();
                    if(e.Captions && i%5==0)tell($"Writing down what is said, {100*i/pieces.Count}%…");
                    var (f,t)=pieces[i];
                    words.AddRange(FilmPlan.Placed(await mind.Listen(part[f..t],stop),f/(double)CutPauses.Rate,t/(double)CutPauses.Rate));
                }
                if(e.Captions)chain.Words=words;
            }
        }
        if(e.Captions && words.Count==0){
            if(Plain(e with{Captions=false}) && !e.Cut)throw new VideoTrouble("I heard no words in this video, so there is nothing to write as captions. I made no new video.");
            notes.Add("I heard no words, so there are no captions.");
        }
        if(e.FindTitle){
            string? made=null;
            if(words.Count>=8 && mind.Title!=null)
                try{made=FilmPlan.Checked(await mind.Title(string.Join(' ',words.Take(300).Select(w=>w.Text)),stop),words);}
                catch(Exception x)when(x is not OperationCanceledException || !stop.IsCancellationRequested){}
            e=e with{FindTitle=false,Titles=made==null?[]:[new(made,0,EditLook.Of(e.Look).Title)]};
            if(made!=null)notes.Add($"I called it “{made}”.");
        }

        var shots=FilmPlan.Shots(keeps,breaths,e,fps);
        int width=(int)Math.Round(clip.Width*clip.Aspect),height=clip.Height;double large=Math.Min(1,3840.0/Math.Max(width,height));
        width=(int)Math.Round(width*large/2)*2;height=(int)Math.Round(height*large/2)*2;
        var lines=e.Captions?FilmPlan.Lines(words,keeps,e,fps,height>width):[];
        bool drawn=lines.Count>0 || e.Titles.Length>0;
        if(drawn)await File.WriteAllTextAsync(work.At("words.ass"),FilmPlan.Drawn(e,lines,width,height,seconds,OperatingSystem.IsWindows()?"Segoe UI":"DejaVu Sans"),new UTF8Encoding(false),stop);
        double gain=0;
        if(e.Music!=""){
            float[] song;
            try{song=await Sound(ffmpeg,Songs,e.Music,180,work,stop);}catch(VideoTrouble){throw new VideoTrouble($"I can’t play {Path.GetFileName(e.Music)}, so I made no new video.");}
            if(FilmPlan.Loud(song)<=-90)throw new VideoTrouble($"{Path.GetFileName(e.Music)} is silent, so I made no new video.");
            gain=FilmPlan.Gain(talks?FilmPlan.Loud(sound):-100,FilmPlan.Loud(song),e.Under);
        }
        await File.WriteAllTextAsync(work.At("graph.txt"),FilmPlan.Graph(e,keeps,shots,clip.Video,(clip.Width,clip.Height),(width,height),rate,fps,clip.Sounds>0,clip.Hdr,drawn,gain,seconds),new UTF8Encoding(false),stop);

        string made2=work.At("out.mp4");
        try{if(new DriveInfo(Path.GetPathRoot(work.Path)!).AvailableFreeSpace<Math.Min(hold.Length*2,(long)(seconds*6_000_000))+(300L<<20))throw new VideoTrouble("There isn’t enough free space on the disk for this.");}catch(ArgumentException){}
        tell($"Making the new video, about {VideoJobs.Say(seconds)} long…");
        var limit=TimeSpan.FromMinutes(3)+TimeSpan.FromSeconds(20*clip.Seconds);
        string coder="";
        foreach(string name in await Encoders(ffmpeg,work,stop)){
            // A card can pass the short trial and still refuse this size, so the next one gets a turn.
            foreach(bool help in new[]{true,false}){
                try{
                    File.Delete(made2);
                    await VideoJobs.Tool(ffmpeg,["-nostdin","-hide_banner","-v","error","-n",..help?(string[])["-hwaccel","auto"]:[],..VideoJobs.Safe,"-i",e.Source,
                        ..e.Music==""?(string[])[]:["-stream_loop","-1",..Songs,"-i",e.Music],"-/filter_complex","graph.txt","-map","[v]",..clip.Sounds>0 || e.Music!=""?(string[])["-map","[a]","-c:a","aac","-b:a","192k"]:[],
                        ..Coder(name,width,height,fps),"-video_track_timescale","90000","-map_metadata","-1","-map_chapters","-1","-sn","-dn","-movflags","+faststart",made2],work,limit,stop);
                    coder=name;break;
                }catch(VideoTrouble x)when(x.Message.StartsWith("Shotcut",StringComparison.Ordinal)){}
            }
            if(coder!="")break;
        }
        if(coder=="")throw new VideoTrouble("The video tool couldn’t do this. Your video is unchanged.");

        tell("Checking the new video…");
        var done=await VideoJobs.Probe(tools,made2,work,stop);
        if(Math.Abs(done.Seconds-seconds)>.15+3/fps || done.Width!=width || done.Height!=height || done.Sounds>0!=(clip.Sounds>0 || e.Music!=""))throw new VideoTrouble("The new video didn’t pass my check, so I threw it away. Your video is unchanged.");
        foreach(string[] part in new[]{new[]{"-t","2"},["-sseof","-2"]})
            if((await VideoJobs.Tool(ffmpeg,["-nostdin","-hide_banner","-v","error",..VideoJobs.Safe,..part,"-i",made2,"-f","null","-"],work,TimeSpan.FromMinutes(5),stop)).Trim()!="")throw new VideoTrouble("The new video didn’t play cleanly, so I threw it away. Your video is unchanged.");
        string file=VideoJobs.Finish(made2,e.Source,"edited",".mp4");
        string say=$"Done: {EditList.Says(e)}. It is {VideoJobs.Say(done.Seconds)} long"+(clip.Seconds-done.Seconds>.3?$" instead of {VideoJobs.Say(clip.Seconds)}":"")+", and your original is unchanged."+(notes.Count>0?" "+string.Join(' ',notes):"");
        return new(true,say,file,e,done.Seconds,coder);
    }
    // Only the pauses were asked for, so without any there is nothing to make.
    static bool Plain(VideoEdit e)=>!e.Zooms && !e.Captions && !e.FindTitle && e.Titles.Length==0 && e.Music=="" && e.Speed==1;

    static async Task<float[]> Sound(string ffmpeg,string[] safe,string file,double most,VideoFolder work,CancellationToken stop)
    {
        string wav=work.At("sound.wav");
        File.Delete(wav);
        await VideoJobs.Tool(ffmpeg,["-nostdin","-hide_banner","-v","error","-n",..safe,"-i",file,"-map","0:a:0","-vn","-af","aresample=16000:async=1:first_pts=0","-t",N(most),"-ac","1","-c:a","pcm_s16le","-f","wav",wav],work,TimeSpan.FromMinutes(10),stop);
        return CutWav.Read(await File.ReadAllBytesAsync(wav,stop))??throw new VideoTrouble("I couldn’t read the sound of this video. It is unchanged.");
    }

    static string[]? working;
    /// <summary>The graphics card first, then what Windows brings, then a plain one. Each has to prove itself on a tiny video once.</summary>
    static async Task<string[]> Encoders(string ffmpeg,VideoFolder work,CancellationToken stop)
    {
        if(Volatile.Read(ref working) is {} known)return known;
        var good=new List<string>();
        foreach(string name in OperatingSystem.IsWindows()?(string[])["h264_nvenc","h264_amf","h264_qsv","h264_mf","libopenh264"]:["h264_nvenc","libopenh264"]){
            // One from the card and one without it are enough.
            if(good.Count>0 && name is "h264_amf" or "h264_qsv")continue;
            if(good.Contains("h264_mf"))continue;
            try{
                string trial=work.At("trial-"+name+".mp4");
                await VideoJobs.Tool(ffmpeg,["-nostdin","-hide_banner","-v","error","-n","-f","lavfi","-i","color=c=gray:s=640x360:r=30:d=0.3",..Coder(name,640,360,30),trial],work,TimeSpan.FromSeconds(30),stop);
                if(new FileInfo(trial) is {Exists:true,Length:>200})good.Add(name);
            }catch(VideoTrouble){}
        }
        if(good.Count==0)throw new VideoTrouble("No video encoder works on this PC, so I made no new video.");
        return working=[..good];
    }
    internal static string[] Coder(string name,int width,int height,double fps)
    {
        string bits=((long)Math.Clamp(width*(double)height*fps*.16,1_500_000,60_000_000)).ToString(CultureInfo.InvariantCulture);
        return ["-c:v",name,..name switch{
            "h264_nvenc"=>(string[])["-preset","p5","-tune","hq","-rc","vbr","-cq","19","-b:v","0","-spatial-aq","1"],
            "h264_amf"=>["-quality","quality","-rc","cqp","-qp_i","19","-qp_p","21"],
            "h264_qsv"=>["-preset","medium","-global_quality","20"],
            _=>["-b:v",bits]},"-pix_fmt",name is "h264_qsv" or "h264_mf"?"nv12":"yuv420p"];
    }
}
