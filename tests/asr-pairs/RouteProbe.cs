using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading.Tasks;

namespace DrewOrbit;

// Only synthetic test material. No execution of planned actions, no connected devices.
internal static class RouteProbe {
    static string Route(string text){
        string? direct=SoundRequest.Resolve(text);
        var supported=new[]{"mute","unmute"}.Where(op=>direct==op || Intent.SupportsAudio(text,op)).ToArray();
        if(supported.Length>1)throw new Exception("Ambiguous adjustment");
        return supported.FirstOrDefault()??"";
    }
    static async Task<int> Replay(string directory,HashSet<string> missing,string? primary){
        using var voice=new Voice{WhisperModel=primary??"default"};
        using var stream=new Streaming();
        int mute=0,unmute=0,wrong=0,rows=0,ends=0;
        var timings=new List<double>();
        foreach(string path in Directory.GetFiles(directory,"*.pcm").Order(StringComparer.Ordinal)){
            string id=Path.GetFileNameWithoutExtension(path);
            if(!missing.Remove(id))throw new Exception("Unexpected fixture");
            var expected=id.Contains('_')?"":id.EndsWith("03")?"mute":id.EndsWith("05")?"unmute":"";
            if(primary!=null && expected=="")continue;
            var bytes=File.ReadAllBytes(path);
            if(bytes.Length%4!=0 || bytes.Length>16000*4*30)throw new Exception("Invalid PCM");
            var samples=new float[((bytes.Length/4+32000+511)/512)*512];
            Buffer.BlockCopy(bytes,0,samples,0,bytes.Length);
            var endpoints=new List<(string words,float[] data)>();
            using(var feed=new Streaming.Feed(stream,(words,final,data)=>{if(final)endpoints.Add((words,data));})){
                for(int j=0;j<samples.Length;j+=512)feed.Push(samples.AsSpan(j,512).ToArray());
            }
            ends+=endpoints.Count;
            string action="";
            foreach(var (words,data) in endpoints){
                var timer=Stopwatch.StartNew();
                string answer=await voice.Decode(data,default,rejectBareAudio:Intent.MuteRequest(words)==null);
                timings.Add(timer.Elapsed.TotalMilliseconds);
                if(expected!="")Console.WriteLine($"PAIR {id} [{words}] [{answer}]");
                if(primary!=null){
                    action=Route(answer);
                    continue;
                }
                if(words=="" || data.Length<4800 || Popup.AudioConflict(words,answer) || Popup.StraySpeech(words,answer))continue;
                string proposed=Route(Popup.ChooseSpeech(words,answer));
                if(proposed!="")action=action==""?proposed:"multiple";
            }
            if(action!="" && action!=expected){wrong++;Console.WriteLine($"CONFLICT {id} {action}");}
            else if(action=="mute")mute++;
            else if(action=="unmute")unmute++;
            rows++;
            if(rows%50==0)Console.WriteLine($"Processed {rows} fixtures");
        }
        if(missing.Count!=0 || timings.Count==0)throw new Exception("Incomplete corpus or missing endpoints");
        timings.Sort();
        double P(double p)=>timings[(int)Math.Ceiling(p*timings.Count)-1];
        var scope=primary==null?"LIVE":"DIAGNOSTIC positives only "+primary;
        Console.WriteLine($"{scope} rows={rows} endpoints={ends} mute={mute}/8 unmute={unmute}/8 wrong={wrong} decode_ms p50={P(.5):F1} p95={P(.95):F1} p99={P(.99):F1} peak_MB={Process.GetCurrentProcess().PeakWorkingSet64/1048576}");
        if(primary!=null){
            Console.WriteLine(voice.LastWhisper);
            return rows==16 && ends==16 ? 0 : 2;
        }
        return wrong==0 && mute>0 && unmute>0 ? 0 : 1;
    }
    // Diagnostic only. Preserve the full PCM and shift its start by whole capture packets.
    static int Onset(string directory,HashSet<string> ids){
        using var engine=new Streaming();
        foreach(int packets in new[]{0,5,15,30}){
            int mute=0,unmute=0,wrong=0,ends=0;
            foreach(var id in ids.Order(StringComparer.Ordinal)){
                if(id.Contains('_') || !(id.EndsWith("03") || id.EndsWith("05")))continue;
                var pcm=File.ReadAllBytes(Path.Combine(directory,id+".pcm"));
                if(pcm.Length%4!=0 || pcm.Length>16000*4*30)throw new InvalidDataException();
                var data=new float[(packets+(pcm.Length/4+32000+511)/512)*512];
                Buffer.BlockCopy(pcm,0,data,packets*512*4,pcm.Length);
                var finals=new List<string>();
                using var feed=new Streaming.Feed(engine,(words,done,_)=>{if(done)finals.Add(words);});
                for(int i=0;i<data.Length;i+=512)feed.Push(data.AsSpan(i,512).ToArray());
                ends+=finals.Count;
                var op=finals.Count==1?Intent.MuteRequest(finals[0]):null;
                if(op!=null){
                    if(op!=(id.EndsWith("03")?"mute":"unmute"))wrong++;
                    else if(op=="mute")mute++;else unmute++;
                }
                Console.WriteLine($"ONSET {packets*32} {id} [{string.Join("|",finals)}]");
            }
            Console.WriteLine($"STREAM ONLY lead_ms={packets*32} endpoints={ends} mute={mute}/8 unmute={unmute}/8 wrong={wrong}");
        }
        return 0;
    }
    static async Task<int> Main(string[] args){
        AppPaths.UseIsolatedLocalDataRoot(Path.Combine(AppContext.BaseDirectory,"Fixture"));
        var missing=new HashSet<string>{"silence"};
        foreach(string group in new[]{"","hold_","negative_"})
        foreach(string prefix in new[]{"","noise"})
        foreach(string speaker in new[]{"awb","kal16","rms","slt"})
        for(int i=0;i<(group==""?16:10);i++)missing.Add($"{group}{prefix}{speaker}{i:00}");
        if(args is [_, "synthetic", "onset"])return Onset(args[0],missing);
        if(Directory.Exists(args[0]))return await Replay(args[0],missing,args.Length==3?args[2]:null);
        int rows=0,mute=0,unmute=0,wrong=0;
        foreach(var line in File.ReadLines(args[0])){
            var match=Regex.Match(line,@"^TRIAL (\w+) \[(.*)\]$");
            if(!match.Success)continue;
            string id=match.Groups[1].Value,text=match.Groups[2].Value;
            if(!missing.Remove(id))throw new Exception("Duplicate or unknown fixture");
            rows++;
            string expected=id.Contains('_')?"":id.EndsWith("03")?"mute":id.EndsWith("05")?"unmute":"";
            string route=Route(text);
            if(route=="")continue;
            if(route!=expected){Console.WriteLine($"CONFLICT {id} {route}");wrong++;}
            else if(expected=="mute")mute++;
            else unmute++;
        }
        Console.WriteLine($"ROWS {rows} mute={mute}/8 unmute={unmute}/8 wrong={wrong}");
        if(missing.Count>0)throw new Exception("Incomplete corpus");
        if(args.Length>1){
            using var voice=new Voice();
            using var stream=new Streaming();
            var trials=new (string text,string expected)[]{
                ("Mute","mute"),("Unmute","unmute"),("Turn the sound off","mute"),("Turn the sound back on","unmute"),
                ("Mute the speakers","mute"),("Unmute the speakers","unmute"),
                ("Please turn the sound off","mute"),("Please turn the sound back on","unmute"),
                ("Mute button",""),("And mute",""),("A newt",""),("Do not unmute",""),("Don't mute the speakers",""),
                ("Quote unmute",""),("Undo mute",""),("Do not turn the sound back on",""),("The mute",""),("Never mute","")
            };
            foreach(var (text,expected) in trials){
                int good=0,bad=0,ends=0;
                var times=new List<long>();
                foreach(double rate in new[]{.9,1,1.1}){
                    var pcm=Voice.WindowsVoice(text,rate,16000);
                    var samples=new float[pcm.Length/2+9600];
                    for(int i=0;i<pcm.Length/2;i++)samples[3200+i]=BitConverter.ToInt16(pcm,i*2)/32768f;
                    var deliveries=new List<(string words,float[] audio)>();
                    using(var feed=new Streaming.Feed(stream,(words,final,audio)=>{if(final)deliveries.Add((words,audio));})){
                        Array.Resize(ref samples,((samples.Length+32000+511)/512)*512);
                        for(int j=0;j<samples.Length;j+=512)feed.Push(samples.AsSpan(j,512).ToArray());
                    }
                    ends+=deliveries.Count;
                    string route="";
                    foreach(var (words,audio) in deliveries){
                        var timer=Stopwatch.StartNew();
                        string answer=await voice.Decode(audio,default,rejectBareAudio:Intent.MuteRequest(words)==null);
                        times.Add(timer.ElapsedMilliseconds);
                        if(!Popup.AudioConflict(words,answer) && !Popup.StraySpeech(words,answer)){
                            var action=Route(Popup.ChooseSpeech(words,answer));
                            if(action!="")route=route==""?action:"multiple";
                        }
                        if(expected!="" && route!=expected)Console.WriteLine($"MISS {text} {rate} [{words}] [{answer}]");
                    }
                    if(route==expected && deliveries.Count==1)good++;
                    else if(route!=""){wrong++;bad++;}
                    Array.Clear(samples);Array.Clear(pcm);
                }
                Console.WriteLine($"SAPI {text} correct={good}/3 wrong={bad} endpoints={ends} decode_ms={string.Join(',',times)}");
            }
        }
        return wrong==0 && mute>0 && unmute>0 ? 0 : 1;
    }
}
