using System.Diagnostics;
using DrewOrbit;
using SherpaOnnx;

// How long after a word is said does the movement change? Computer voices say the words, GODVIEW's live speech model hears them in the
// same small pieces as from a microphone, and the rules decide.
//   dotnet run -c Release -- <folder of the live speech model> <folder of the Kokoro voices>
if(args[0]=="stops"){Stops.Run(args[1],args[2],args[3],int.Parse(args[4]),int.Parse(args[5]),args.Length>6?args[6]:null);Stops.Cost();return;}
bool make=args[0]=="make";if(make)args=args[1..];
string stream=args[0],kokoro=args[1];
var tts=new OfflineTtsConfig();
tts.Model.Kokoro.Model=Path.Combine(kokoro,"model.int8.onnx");tts.Model.Kokoro.Voices=Path.Combine(kokoro,"voices.bin");tts.Model.Kokoro.Tokens=Path.Combine(kokoro,"tokens.txt");
tts.Model.Kokoro.DataDir=Path.Combine(kokoro,"espeak-ng-data");tts.Model.Kokoro.Lexicon=Path.Combine(kokoro,"lexicon-us-en.txt");tts.Model.NumThreads=4;
if(make)tts.Model.NumThreads=1;
using var speak=new OfflineTts(tts);
if(make){Stops.Make(speak,args[2],int.Parse(args[3]),int.Parse(args[4]));return;}
string One(string part)=>Directory.GetFiles(stream,part+"*.onnx").OrderByDescending(f=>f.Contains("int8")).First();
var c=new OnlineRecognizerConfig();
c.ModelConfig.Transducer.Encoder=One("encoder");c.ModelConfig.Transducer.Decoder=One("decoder");c.ModelConfig.Transducer.Joiner=One("joiner");c.ModelConfig.Tokens=Path.Combine(stream,"tokens.txt");
c.ModelConfig.NumThreads=3;c.EnableEndpoint=1;c.Rule1MinTrailingSilence=2.2f;c.Rule2MinTrailingSilence=.43f;c.Rule3MinUtteranceLength=24;
using var hear=new OnlineRecognizer(c);
var random=new Random(5);const int Piece=512; // 32 ms, as from the microphone.
// American and British voices, women and men.
int[] voices=args.Length>2?args[2].Split(',').Select(int.Parse).ToArray():[0,2,3,6,9,11,12,16,18,20,21,23,26,27];
var words=new(string Kind,string Said)[]{("scroll","faster"),("scroll","slower"),("scroll","a bit faster"),("scroll","slow down"),("scroll","go back a little"),("scroll","wait"),("scroll","keep going"),("scroll","stop"),
    ("slider","a bit more"),("slider","back a little"),("slider","too far"),("slider","that looks right"),("volume","quieter"),("zoom","zoom out")};
// Somebody reads aloud or talks to someone else: args are the folders, the voices, "talk" and a file with one sentence a line.
if(args.Length>4 && args[3]=="talk"){
    int n=0,moved=0,left=0,ended=0;
    foreach(string line in File.ReadLines(args[4]).Where(l=>l.Trim()!="")){
        int voice=voices[n%voices.Length];n++;
        var made=speak.Generate(line,1f,voice);var clip=Resample(made.Samples,made.SampleRate);
        var sound=new float[16000+clip.Length+24000];for(int i=0;i<sound.Length;i++)sound[i]=(float)((random.NextDouble()-.5)*.002);
        for(int i=0;i<clip.Length;i++)sound[16000+i]+=clip[i]*.5f;
        using var s=hear.CreateStream();string last="";var quick=new QuickWord(hear);var join=new GlideWords("scroll");
        GlideSteer? state=null;bool changed=false,stops=false;string by="";
        void Told(string? told,bool whole){
            if(told==null || stops)return;
            state=GlideSteer.Read(told,whole,"scroll");
            if(state is {} g && g!=GlideSteer.Nothing){changed=true;by=told;stops=g.Stop;}
        }
        for(int i=0;i+Piece<=sound.Length;i+=Piece){
            s.AcceptWaveform(16000,sound[i..(i+Piece)]);while(hear.IsReady(s))hear.Decode(s);
            string text=hear.GetResult(s).Text.Trim();
            foreach(string soon in quick.Push(sound[i..(i+Piece)]))Told(join.Take(soon,false,true),false);
            if(text!="" && text!=last){last=text;Told(join.Take(text,false,false),false);}
            if(hear.IsEndpoint(s)){if(last!="")Told(join.Take(last,true,false),true);if(state is {} f && f!=GlideSteer.Nothing && !stops)left++;state=null;last="";hear.Reset(s);}
        }
        if(changed)moved++;if(stops)ended++;
        if(changed)Console.WriteLine($"   {(stops?"stopped":"changed")} by \"{by}\": {line}");
    }
    Console.WriteLine($"{n} sentences of other talk: {moved} changed something for a moment, {left} left a change, {ended} stopped it.");
    return;
}
var all=new List<double>();int right=0,tried=0;
foreach(var (kind,said) in words){
    if(args.Length>3 && !args[3].Split(',').Contains(said))continue;
    var after=new List<double>();var start=new List<double>();var wrong=new List<string>();int early=0;
    var want=GlideSteer.Read(said,true,kind)!;
    foreach(int voice in voices){
        var made=speak.Generate(said+".",1f,voice);var clip=Resample(made.Samples,made.SampleRate);
        // Where the voice really begins and ends.
        float loud=clip.Max(Math.Abs)*.04f;int a=Array.FindIndex(clip,v=>Math.Abs(v)>loud),b=Array.FindLastIndex(clip,v=>Math.Abs(v)>loud);
        var sound=new float[16000+clip.Length+24000];for(int i=0;i<sound.Length;i++)sound[i]=(float)((random.NextDouble()-.5)*.002);
        for(int i=0;i<clip.Length;i++)sound[16000+i]+=clip[i]*.5f;
        using var s=hear.CreateStream();string last="";var quick=new QuickWord(hear);var join=new GlideWords(kind);double at=-1;bool other=false;
        for(int i=0;i+Piece<=sound.Length;i+=Piece){
            long t=Stopwatch.GetTimestamp();s.AcceptWaveform(16000,sound[i..(i+Piece)]);
            while(hear.IsReady(s))hear.Decode(s);
            string text=hear.GetResult(s).Text.Trim();
            // Both ways, joined as the app does it.
            string? soon=quick.Push(sound[i..(i+Piece)]).LastOrDefault(),told=soon==null?null:join.Take(soon,false,true);
            if(Environment.GetEnvironmentVariable("SHOW")!=null && (soon!=null || text!=last))Console.WriteLine($"   {voice} {(i+Piece-16000-b)/16} ms {(soon!=null?"QUICK "+soon:"")} | {text}");
            if(told==null && text!="" && text!=last){last=text;told=join.Take(text,false,false);}
                        if(told==null)continue;
            var got=GlideSteer.Read(told,soon!=null,kind);
            double now=(i+Piece)/16.0+Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            if(got==want){if(at<0)at=now;}else{at=-1;if(got is {} g && g!=GlideSteer.Nothing)other=true;}
        }
        tried++;
        if(at<0){wrong.Add(last.ToLowerInvariant());continue;}
        right++;if(other)early++;
        double end=at-(16000+b)/16.0;after.Add(end);start.Add(at-(16000+a)/16.0);all.Add(end);
    }
    after.Sort();start.Sort();
    Console.WriteLine($"{kind,-7}{said,-18} right {after.Count}/{voices.Length}, after the word ended: middle {after[after.Count/2],4:0} ms, longest {after[^1],4:0} ms, after it began: {start[start.Count/2],4:0} ms{(early>0?$", something else first {early} times":"")}{(wrong.Count>0?", heard: "+string.Join(" / ",wrong.Distinct()):"")}");
}
all.Sort();Console.WriteLine($"{right} of {tried} understood. After the last word ended: middle {all[all.Count/2]:0} ms, 95% within {all[(int)(all.Count*.95)]:0} ms, longest {all[^1]:0} ms. The movement follows within 16 ms.");
static float[] Resample(float[] x,int rate){
    var y=new float[(int)((long)x.Length*16000/rate)];
    for(int i=0;i<y.Length;i++){double p=(double)i*rate/16000;int k=(int)p;y[i]=k+1<x.Length?(float)(x[k]+(x[k+1]-x[k])*(p-k)):x[^1];}
    return y;
}
