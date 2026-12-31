using System.Runtime.InteropServices;
namespace DrewOrbit;
// Requests and stops in one long recording, with everything that listens at once: the usual reader, the listener for a stop
// over other voices (OVER=0 leaves it out) and the one behind the PC's own sound (ECHO=1). Each recording is name.f32
// (microphone, 16 kHz), name.pc (what the PC plays, if anything) and name.txt with "start|end|stop or req|words".
// A task runs from two seconds before each stop until it is stopped or two seconds have passed. So a second stop, or one
// that nobody said, shows. A usual stop closes the microphone in the app. Here it opens again at once, with everything that
// listens begun anew. A stop over the room leaves it open.
partial class Popup{
    static void Together(string folder){
        bool over=Environment.GetEnvironmentVariable("OVER")!="0",removes=Environment.GetEnvironmentVariable("ECHO")=="1",show=Environment.GetEnvironmentVariable("SHOW")=="1";
        float usual=float.Parse(Environment.GetEnvironmentVariable("USUAL")??"0.056",System.Globalization.CultureInfo.InvariantCulture);
        var only=(Environment.GetEnvironmentVariable("ONLY")??"").Split(',',StringSplitOptions.RemoveEmptyEntries);
        Voice.PrepareFinalWords().Wait();
        float[] Read(string f)=>MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(f)).ToArray();
        foreach(var file in Directory.GetFiles(folder,"*.f32").Order()){
            string name=Path.GetFileNameWithoutExtension(file);if(only.Length>0 && !only.Contains(name))continue;
            var x=Read(file);
            // MIC=0.1 is a microphone at a tenth of its level. The converter's own noise stays.
            if(Environment.GetEnvironmentVariable("MIC") is {} set){float mics=float.Parse(set,System.Globalization.CultureInfo.InvariantCulture);var hiss=new Random(3);for(int i=0;i<x.Length;i++)x[i]=MathF.Round((x[i]*mics+(float)(hiss.NextDouble()*2-1)*.000026f)*32767)/32767;}
            string pc=file[..^4]+".pc";float[]? plays=File.Exists(pc)?Read(pc):null;Other=plays!=null;
            var marks=File.ReadAllLines(file[..^4]+".txt").Select(l=>l.Split('|')).Select(f=>(From:int.Parse(f[0]),To:int.Parse(f[1]),Stop:f[2]=="stop",Words:f[3])).ToArray();
            var p=new Popup();var mic=new CancellationTokenSource();p.live=mic;var token=mic.Token;
            var clean=new MicrophoneFilter(voice.OutputReference);engine.Level=new AutoLevel(usual){SetLow=Environment.GetEnvironmentVariable("SETLOW")!="0"};engine.Exact.Shown=null;engine.Lost=null;
            engine.OverRoom?.Dispose();engine.OverRoom=over?Voice.MakeRoomStop():null;
            var room=removes?new RoomSound():null;var echo=room==null?null:new EchoGuard(voice.OutputReference,room,()=>true,()=>0);
            var ear=echo==null?null:Ear();StopEar Ear()=>new((SherpaOnnx.OnlineRecognizer)typeof(Streaming).GetField("decoder",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(engine)!);var once=new StopEar.Once();var random=new Random(7);
            var did=new List<(int At,string What,string How)>();int now=0,seen=0;const long Start=1_000_000;int given=0;string by="usual";
            RoomStop.Wanted=()=>p.session!=null && p.mode is 2 or 3;
            RoomStop.Said=()=>desk.Post(_=>{if(p.session!=null){p.StopOverRoom();did.Add((now,"STOP","room"));}},null);
            StopEar.Wanted=()=>p.session!=null && p.mode is 2 or 3 or 4;
            RoomStop.Log=null;Streaming.Feed.Ignored=null;
            void Give(string words,bool final,float[] samples){if(final && Environment.GetEnvironmentVariable("LIVE")=="1")p.Steps.Add("live: "+words);if(final && Environment.GetEnvironmentVariable("DUMP") is {Length:>0} dump)File.WriteAllBytes($"{dump}/{name}.{now/16000.0:000.0}.f32",MemoryMarshal.AsBytes(samples.AsSpan()).ToArray());var stamp=p.StampDelivery();bool half=Streaming.Half,stopped=Streaming.Stopped;var open=token;desk.Post(_=>{if(open.IsCancellationRequested)return;if(stopped)p.roomStopped=Now;p.DeliverWords(stamp,words,final,samples,open,half:half);},null);}
            Streaming.Feed Open()=>new(engine,(words,final,samples)=>{if(ear!=null && !once.Main(words,final,Clock.Now))return;Give(words,final,samples);},
                samples=>{var stamp=p.StampDelivery();desk.Post(_=>{if(p.AcceptDelivery(stamp,token))p.EarlyDecode(samples!,token);},null);});
            var feed=Open();
            void Settle(string how){
                by=how;desk.Settle(()=>p.decoding>0 || p.decodeLock.CurrentCount==0 || p.speakerPending>0);
                bool closed=p.live==null || p.Ran.Skip(seen).Contains("STOP");
                foreach(var ran in p.Ran.Skip(seen))did.Add((now,ran,by));
                // An unclear stop ends the task as well, and closes the microphone like a clear one. Here it opens again at once.
                if(closed){
                    if(!p.Ran.Skip(seen).Contains("STOP"))did.Add((now,"STOP",by+" unclear"));
                    mic.Cancel();mic=new();p.live=mic;token=mic.Token;p.heard="";feed.Dispose();feed=Open();once=new();engine.OverRoom?.Forget();
                    if(echo!=null){echo=new(voice.OutputReference,room,()=>true,()=>0);ear!.Dispose();ear=Ear();}
                }
                seen=p.Ran.Count;
            }
            var watch=System.Diagnostics.Stopwatch.StartNew();
            for(int at=0;at+512<=x.Length;at+=512){
                now=at;
                bool runs=marks.Any(m=>m.Stop && at>=m.From-32000 && at<m.To+32000 && !did.Any(d=>d.What=="STOP" && d.At>=m.From-32000 && d.At<=at));
                if(runs && p.session==null){p.session=new();p.mode=2;}else if(!runs && p.session!=null)p.EndTurn();
                Clock.Now+=32;
                while(room!=null && plays!=null && given+160<=at+512-random.Next(400)){room.Add(Start+given,plays.AsSpan(given,160));given+=160;}
                var block=x[at..(at+512)];
                bool removed=echo?.Process(block,new(0,Start+at+512+random.Next(96)))==true;
                engine.Level.Apply(block,echo?.Playing==true);
                clean.Process(block,removed?0:voice.OutputReference.Position);feed.Removing=removed && echo!.Playing;feed.Push(block);
                engine.OverRoom?.Reading.Wait();Settle("usual");
                if(ear!=null && ear.Push(echo!.Open,echo.Played,echo.Playing) is {} && once.Ear(Clock.Now)){feed.StoppedBeside();if(p.session!=null){p.StopOverRoom(true);did.Add((now,"STOP","ear"));}Settle("usual");}
            }
            feed.Dispose();ear?.Dispose();
            var used=new HashSet<int>();int stops=0,said=0,requests=0,asked=0;var how=new List<string>();var missed=new List<string>();
            foreach(var m in marks){
                int at=m.Stop?did.FindIndex(d=>d.What=="STOP" && d.At>=m.From-1000 && d.At<m.To+32000):did.FindIndex(d=>d.At>=m.From && d.At<m.To+48000 && (Right(m.Words,d.What) || Wrong(m.Words,d.What)==0));
                if(m.Stop)said++;else asked++;
                if(at<0){missed.Add((m.Stop?"(stop) ":"")+m.Words);continue;}
                used.Add(at);if(m.Stop){stops++;how.Add(did[at].How);}else requests++;
            }
            var extra=did.Where((_,i)=>!used.Contains(i)).ToArray();
            // Words of a request that were heard wrong are one thing, something nobody said is another.
            if(Environment.GetEnvironmentVariable("ALL")=="1")foreach(var d in did)Console.WriteLine($"   did {d.At/16000.0:F1} {d.How}: {d.What}");if(Environment.GetEnvironmentVariable("ALL")=="1")Console.WriteLine("   steps "+string.Join("\n      ",p.Steps));
            int twice=extra.Count(d=>d.What=="STOP"),wrong=extra.Count(d=>d.What!="STOP" && marks.Any(m=>!m.Stop && d.At>=m.From && d.At<m.To+48000)),nobody=extra.Length-twice-wrong;
            Console.WriteLine($"{name,-13} OVER={(over?1:0)} ECHO={(removes?1:0)} requests {requests,2}/{asked} stops {stops,2}/{said} ({string.Join(", ",how.GroupBy(h=>h).OrderBy(g=>g.Key).Select(g=>g.Count()+" "+g.Key))}) stops nobody said {twice}, misheard requests {wrong}, other words taken {nobody}; {watch.ElapsedMilliseconds*512.0/x.Length:F0} ms each");
            if(show){Console.WriteLine("   missed: "+string.Join(" / ",missed));foreach(var d in extra)Console.WriteLine($"   extra {d.At/16000.0:F1} {d.How}: {d.What}");}
        }
    }
}
