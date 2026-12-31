using System.Diagnostics;
using System.Text.RegularExpressions;
namespace DrewOrbit;
// From a spoken word to that word in the bar. The recordings run at their real speed through the app's own
// sentence detection, readers and bar text. When a word was spoken comes from one reading of the whole recording.
static class WordSpeed{
    // SLOW=2 plays everything at half speed and halves the times. That is what a PC reading twice as fast would show.
    static readonly double Slow=double.TryParse(Environment.GetEnvironmentVariable("SLOW"),out var n) && n>=1?n:1;
    static double Ms(Stopwatch clock)=>clock.Elapsed.TotalMilliseconds/Slow;
    static string[] Bare(string t)=>Regex.Replace(t.ToLowerInvariant().Replace('’','\''),@"[^\p{L}\p{N}' ]+"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries);
    // The words of a whole recording, and when the last piece of each was heard, in milliseconds.
    static List<(string Word,double At)> Spoken(float[] pcm){
        var (_,tokens,times)=Voice.ReadSoFar(pcm);var list=new List<(string,double)>();string word="";double at=0;
        void Flush(){foreach(var w in Bare(word))list.Add((w,at));word="";}
        for(int i=0;i<tokens.Length;i++){if(tokens[i].Length>0 && tokens[i][0] is ' ' or '▁')Flush();word+=tokens[i].Replace('▁',' ');if(Bare(tokens[i]).Length>0)at=times[i]*1000+80;}
        Flush();return list;
    }
    internal static void Run(Streaming engine,string folder,string file){
        int part=int.Parse(Environment.GetEnvironmentVariable("PART")??"0"),parts=int.Parse(Environment.GetEnvironmentVariable("PARTS")??"12");
        ExactWords.Wanted=null;if(Slow>1)ExactWords.Clock=()=>(long)(Environment.TickCount64/Slow);using var log=new StreamWriter(file);
        var rows=File.ReadAllLines(Path.Combine(folder,"words.tsv")).Skip(1).Select(r=>r.Split('\t')[0]).Where((_,i)=>i%parts==part).ToArray();
        var delays=new List<double>();var firsts=new List<double>();var reads=new List<double>();int never=0,words=0,wrong=0,shownWords=0,edits=0;
        float[] warm=new float[32000];Voice.ReadSoFar(warm);
        foreach(string name in rows){
            string path=new[]{Path.Combine(folder,"clips",name),Path.Combine(folder,name)}.First(File.Exists);
            var raw=File.ReadAllBytes(path);var pcm=new float[(raw.Length-44)/2];for(int i=0;i<pcm.Length;i++)pcm[i]=BitConverter.ToInt16(raw,44+i*2)/32768f;
            if(pcm.Length>16000*12)continue;
            var spoken=Spoken(pcm);if(spoken.Count<2)continue;
            var story=new BarStory();var gate=new object();var shown=new List<(double At,string[] Words)>();var clock=new Stopwatch();const int lead=9600;
            void Show(string text,bool careful,bool whole){lock(gate){double t=Ms(clock);story.Hear(text,(long)t,careful,whole);var v=story.Show(new((long)t,0,true,false,"",false),null);shown.Add((t-lead/16d,v is {Tail:true} b?Bare(b.Title):[]));}}
            // The app reads the sentence at the first real pause and shows that too, unless the person talks on.
            int turn=0;Task early=Task.CompletedTask;void Pause(float[]? samples){int mine=Interlocked.Increment(ref turn);if(samples!=null)early=Task.Run(()=>{string text=Voice.FinalSpeech(samples,default);if(mine==Volatile.Read(ref turn) && text!="")Show(text,true,true);});}
            engine.Exact.Shown=w=>Show(w,true,false);var starts=new List<int>();if(Environment.GetEnvironmentVariable("STARTS")!=null)ExactWords.Wanted=()=>{starts.Add((int)(Ms(clock)-lead/16d));return true;};double end=double.NaN;
            using(var feed=new Streaming.Feed(engine,(w,final,samples)=>{if(final && double.IsNaN(end))end=Ms(clock)-lead/16d;},Pause)){
                clock.Start();var random=new Random(1);
                for(int at=0,n=0;at<lead+pcm.Length+24000;at+=512,n++){
                    var block=new float[512];for(int i=0;i<512;i++){int k=at+i-lead;block[i]=(k>=0 && k<pcm.Length?pcm[k]:0)+(random.NextSingle()*2-1)*.0004f;}
                    double wait=(n+1)*32-Ms(clock);if(wait>0)Thread.Sleep((int)Math.Ceiling(wait*Slow)); // A packet comes when it is full.
                    feed.Push(block);
                }
                try{engine.Exact.Reading?.Wait();early.Wait();}catch(AggregateException){}
            }
            // Every word: the first moment from which on it stands at its place.
            for(int k=0;k<spoken.Count;k++){
                words++;double? seen=null;
                foreach(var s in shown){if(s.Words.Length>k && s.Words[k]==spoken[k].Word)seen??=s.At;}
                if(seen is {} t){delays.Add(t-spoken[k].At);if(k==0)firsts.Add(t-spoken[k].At);log.WriteLine($"{name}\t{k}\t{spoken[k].Word}\t{spoken[k].At:0}\t{t:0}\t{t-spoken[k].At:0}");}
                else{never++;log.WriteLine($"{name}\t{k}\t{spoken[k].Word}\t{spoken[k].At:0}\t-\t-");}
            }
            string[] before=[];foreach(var s in shown){for(int k=0;k<s.Words.Length;k++)if(k>=before.Length || before[k]!=s.Words[k]){shownWords++;if(k<before.Length)edits++;if(k>=spoken.Count || spoken[k].Word!=s.Words[k])wrong++;}before=s.Words;}
            log.WriteLine($"#\t{name}\tend {end:0}\t{string.Join(" | ",shown.Select(s=>$"{s.At:0}:{string.Join(' ',s.Words)}"))}");if(starts.Count>0)log.WriteLine($"@\t{name}\tspoken {spoken[0].At:0}\t{string.Join(' ',starts.Take(8))}");log.Flush();
            var w0=Stopwatch.StartNew();Voice.ReadSoFar(pcm);reads.Add(w0.Elapsed.TotalMilliseconds/(pcm.Length/16000d));
        }
        static string Of(List<double> v){v.Sort();return v.Count==0?"-":$"median {v[v.Count/2]:0} ms, 9 of 10 within {v[(int)(v.Count*.9)]:0} ms, slowest {v[^1]:0} ms";}
        Console.WriteLine($"{rows.Length} recordings, {words} words. A word: {Of(delays)}. The first word: {Of(firsts)}. Not before the end: {never}. Shown words {shownWords}, not in the last reading {wrong}, replaced on screen {edits}. Reading takes {Of(reads)} for a second of speech.");
    }
}
// How long the careful reader takes for the last 1, 2 and 4 seconds, by processor threads.
static class ThreadTable{
    internal static void Run(string folder){
        string name=File.ReadAllLines(Path.Combine(folder,"words.tsv")).Skip(1).Select(r=>r.Split('\t')[0]).First();
        var raw=File.ReadAllBytes(Path.Combine(folder,"clips",name));var sound=new float[64000];for(int i=0;i<sound.Length;i++)sound[i]=BitConverter.ToInt16(raw,44+i%((raw.Length-44)/2)*2)/32768f;
        string F(string file)=>ModelStore.VoiceAsset(Path.Combine("parakeet",file));int most=Environment.ProcessorCount;
        foreach(int threads in new[]{1,2,3,4,5,6,8,10,12,16}.Where(n=>n<=most)){
            var cfg=new SherpaOnnx.OfflineRecognizerConfig();
            cfg.ModelConfig.Transducer.Encoder=F("encoder.int8.onnx");cfg.ModelConfig.Transducer.Decoder=F("decoder.int8.onnx");cfg.ModelConfig.Transducer.Joiner=F("joiner.int8.onnx");
            cfg.ModelConfig.ModelType="nemo_transducer";cfg.ModelConfig.Tokens=F("tokens.txt");cfg.ModelConfig.NumThreads=threads;cfg.ModelConfig.Provider="cpu";
            using var reader=new SherpaOnnx.OfflineRecognizer(cfg);var line=$"{threads} threads:";
            foreach(int seconds in new[]{1,1,2,4}){
                var times=new List<double>();
                for(int n=0;n<6;n++){var w=Stopwatch.StartNew();using var stream=reader.CreateStream();stream.AcceptWaveform(16000,sound[..(16000*seconds)]);reader.Decode(stream);_=stream.Result.Text;times.Add(w.Elapsed.TotalMilliseconds);}
                times.Sort();line+=$" {seconds} s in {times[2]:0} ms,";
            }
            Console.WriteLine(line.TrimEnd(',').Replace(": 1 s in "+line.Split(" 1 s in ")[1].Split(' ')[0]+" ms,",":"));
        }
    }
}
static class Program{
    // word-speed <folder with words.tsv and clips> <result file>, or word-speed <folder> threads. The app's speech models
    // are found where the app keeps them, or in the folder "voice" beside the program. PART and PARTS split the recordings.
    // GODVIEW_DATA names another data folder, such as LocalProfile beside a test copy. Nothing is written there.
    static void Main(string[] args){if(Environment.GetEnvironmentVariable("GODVIEW_DATA") is {Length:>0} data)AppPaths.UseIsolatedLocalDataRoot(data);if(args[1]=="threads")ThreadTable.Run(args[0]);else WordSpeed.Run(new Streaming(),args[0],args[1]);Environment.Exit(0);}
}
