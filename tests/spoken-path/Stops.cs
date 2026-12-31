using System.Runtime.InteropServices;
namespace DrewOrbit;
// Long recordings with a TV that never pauses, while a task runs. Each has a .f32 file (16 kHz) and a .txt file with
// "start end name" in samples for everything that is said over it. Counts what ends the task, and when.
// OVER=0 leaves the listener for a stop over other voices out. USUAL is the person's usual loudness.
partial class Popup{
    long roomStopped=long.MinValue/2;int stoppedAt;
    static void Stops(string folder){
        bool apart=Environment.GetEnvironmentVariable("NEXT")=="1";
        bool over=Environment.GetEnvironmentVariable("OVER")!="0";
        float usual=float.Parse(Environment.GetEnvironmentVariable("USUAL")??"0.056",System.Globalization.CultureInfo.InvariantCulture);
        int part=int.Parse(Environment.GetEnvironmentVariable("PART")??"0"),parts=int.Parse(Environment.GetEnvironmentVariable("PARTS")??"1");
        Voice.PrepareFinalWords().Wait();
        foreach(var file in Directory.GetFiles(folder,"*.f32").Order().Where((_,i)=>i%parts==part)){
            var x=MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(file)).ToArray();
            var marks=File.ReadAllLines(file[..^4]+".txt").Select(l=>l.Split(' ')).Select(f=>(From:int.Parse(f[0]),To:int.Parse(f[1]),Name:f[2])).ToArray();
            var p=new Popup();var mic=new CancellationTokenSource();p.live=mic;var token=mic.Token;
            var clean=new MicrophoneFilter(voice.OutputReference);engine.Level=new AutoLevel(usual){SetLow=Environment.GetEnvironmentVariable("SETLOW")!="0"};engine.Exact.Shown=null;engine.Lost=null;
            engine.OverRoom?.Dispose();engine.OverRoom=over?Voice.MakeRoomStop():null;
            var ends=new List<(int At,string How)>();int now=0,seen=0;long quietUntil=0;
            RoomStop.Wanted=()=>p.session!=null && p.mode is 2 or 3;
            RoomStop.Said=()=>desk.Post(_=>{if(p.session!=null){p.StopOverRoom();p.Steps.Add($"=== {now/16000.0:F2} over");ends.Add((now,"over"));}},null);
            RoomStop.Log=what=>desk.Post(_=>p.Steps.Add(what),null);
            Streaming.Feed.Ignored=null;
            using var feed=new Streaming.Feed(engine,(words,final,samples)=>{var stamp=p.StampDelivery();bool half=Streaming.Half;desk.Post(_=>p.DeliverWords(stamp,words,final,samples,token,half:half),null);},
                samples=>{var stamp=p.StampDelivery();desk.Post(_=>{if(p.AcceptDelivery(stamp,token))p.EarlyDecode(samples!,token);},null);});
            for(int at=0;at+512<=x.Length;at+=512){
                now=at;
                // A task runs all the time. The next one starts a second after the last one was stopped, or with NEXT=1
                // two seconds before the next stop. Then a stop in between has nothing to end, and is the last one once more.
                if(p.session==null && at>quietUntil && (!apart || marks.Any(m=>at>=m.From-32000 && at<m.From))){p.session=new();p.mode=2;}
                var block=x[at..(at+512)];Clock.Now+=32;engine.Level.Apply(block);
                clean.Process(block,voice.OutputReference.Position);feed.Push(block);
                engine.OverRoom?.Reading.Wait();
                desk.Settle(()=>p.decoding>0 || p.decodeLock.CurrentCount==0 || p.speakerPending>0);
                if(p.live==null)p.live=mic;
                foreach(var ran in p.Ran.Skip(seen))if(ran=="STOP"){ends.Add((at,"usual"));p.Steps.Add($"=== {at/16000.0:F2} usual");}
                seen=p.Ran.Count;
                if(ends.Count>0 && p.session==null && quietUntil<ends[^1].At)quietUntil=ends[^1].At+16000;
            }
            int hit=0,early=0;var late=new List<int>();var used=new HashSet<int>();var missed=new List<string>();
            foreach(var m in marks){
                int e=ends.FindIndex(e=>e.At>=m.From-1000 && e.At<m.To+32000);
                if(e<0){missed.Add(m.Name);continue;}
                hit++;used.Add(e);late.Add((ends[e].At-m.To)/16);if(ends[e].How=="over")early++;
            }
            if(Environment.GetEnvironmentVariable("SHOW")=="1"){foreach(var m in marks)Console.WriteLine($"{m.From/16000.0:F2}-{m.To/16000.0:F2} {m.Name}");foreach(var e in ends)Console.WriteLine($"   {e.At/16000.0:F2} {e.How}");}
            late.Sort();
            Console.WriteLine($"{Path.GetFileNameWithoutExtension(file),-22} ended {hit,2}/{marks.Length} ({early} over the room), {(late.Count>0?late[late.Count/2]:0)} ms after the word; at other times {ends.Count-used.Count} in {x.Length/960000.0:F1} min; other requests {p.Ran.Count(r=>r!="STOP")}; missed {string.Join(",",missed)}");
        }
    }
}
