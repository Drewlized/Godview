using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SherpaOnnx;

// Compare live speech models with the settings used by src/Streaming.cs.
// Score live captions separately from the optional paired full-utterance pass.
// Neither path measures endpointing, speaker checks or actual action dispatch.
if(args is ["--self-test"]){SelfTest();return;}
var inputs=JsonSerializer.Deserialize<Input[]>(File.ReadAllText(Path.Combine(args[0],"inputs.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
var results=new Dictionary<string,List<Result>>();
foreach(string folder in args[1..].TakeWhile(x=>x!="--final")){
    string At(string start)=>Directory.GetFiles(folder,start+"*.onnx").OrderBy(x=>x.Contains("int8")?0:1).First();
    var cfg=new OnlineRecognizerConfig();
    cfg.ModelConfig.Transducer.Encoder=At("encoder");
    cfg.ModelConfig.Transducer.Decoder=At("decoder");
    // The app loads the full-precision joiner for the current model.
    cfg.ModelConfig.Transducer.Joiner=Directory.GetFiles(folder,"joiner*.onnx").OrderBy(x=>x.Contains("int8")?1:0).First();
    cfg.ModelConfig.Tokens=Path.Combine(folder,"tokens.txt");
    cfg.ModelConfig.NumThreads=3;
    var loading=Stopwatch.StartNew();
    using var decoder=new OnlineRecognizer(cfg);
    string name=Path.GetFileName(folder);
    Console.WriteLine($"{name}: loaded in {loading.ElapsedMilliseconds} ms");
    var list=results[name]=new();
    foreach(var input in inputs){
        float[] audio=Wave(Path.Combine(args[0],input.File));
        using var stream=decoder.CreateStream();
        var clock=new Stopwatch();
        string text="";double changed=0,slowest=0;
        // One second of silence lets both models flush their look-ahead.
        for(int at=0;at<audio.Length+16000;at+=512){
            var block=new float[512];
            if(at<audio.Length)Array.Copy(audio,at,block,0,Math.Min(512,audio.Length-at));
            double before=clock.Elapsed.TotalMilliseconds;
            clock.Start();
            stream.AcceptWaveform(16000,block);
            while(decoder.IsReady(stream))decoder.Decode(stream);
            string now=decoder.GetResult(stream).Text.Trim();
            clock.Stop();
            slowest=Math.Max(slowest,clock.Elapsed.TotalMilliseconds-before);
            if(now!=text){text=now;changed=(at+512)/16.0;}
        }
        list.Add(new(input.Kind,input.Text,text,audio.Length/16000.0,clock.Elapsed.TotalSeconds,changed-audio.Length/16.0,slowest));
    }
}
foreach(var (name,list) in results)foreach(var group in list.GroupBy(x=>x.Kind)){
    var rows=group.ToArray();
    int words=rows.Sum(x=>Words(x.Expected).Length),errors=rows.Sum(x=>Distance(Words(x.Expected),Words(x.Heard)));
    // Marker loss can affect refusals and corrections. Dispatch is measured separately.
    int negative=rows.Count(x=>Negative(x.Expected)),lost=rows.Count(x=>Negative(x.Expected) && !Negative(x.Heard));
    var exactRows=rows.Where(x=>Exact(x.Expected,x.Heard) && !string.IsNullOrWhiteSpace(x.Heard)).ToArray();
    // Lag measures the audio offset of the last text change, not dispatch or wall time.
    // Empty output previously contributed minus the entire clip length.
    Console.WriteLine($"RESULT {name} {group.Key}: clips={rows.Length} word_errors={errors}/{words} ({100.0*errors/words:0.00}%) "+
        $"exact={rows.Count(x=>Exact(x.Expected,x.Heard))} empty={rows.Count(x=>x.Heard=="")} lost_negation={lost}/{negative} "+
        $"decode_wall_per_fed_second={rows.Sum(x=>x.Compute)/rows.Sum(x=>FedSeconds(x.Audio)):0.000} exact_timed={exactRows.Length} "+
        $"exact_last_change_ms_from_end_p50={Offset(exactRows,.5)} p95={Offset(exactRows,.95)} slowest_block_ms_p95={Percentile(rows.Select(x=>x.Slowest),.95):0}");
}
if(Array.IndexOf(args,"--final") is int flag && flag>=0){
    string Model(string name)=>Path.Combine(args[flag+1],name);
    var options=new OfflineRecognizerConfig();
    options.ModelConfig.Transducer.Encoder=Model("encoder.int8.onnx");
    options.ModelConfig.Transducer.Decoder=Model("decoder.int8.onnx");
    options.ModelConfig.Transducer.Joiner=Model("joiner.int8.onnx");
    options.ModelConfig.ModelType="nemo_transducer";
    options.ModelConfig.Tokens=Model("tokens.txt");
    options.ModelConfig.NumThreads=5;
    options.ModelConfig.Provider="cpu";
    using var finalDecoder=new OfflineRecognizer(options);
    // Reuse each independent final for both live models. Pair by corpus index,
    // since identical prompts occur for different speakers and noise conditions.
    var negatives=Enumerable.Range(0,inputs.Length).Where(i=>Negative(inputs[i].Text)).ToArray();
    if(negatives.Length==0 || results.Count==0)throw new InvalidDataException("No paired negatives");
    var finals=new Dictionary<int,string>();
    var controls=Enumerable.Range(0,inputs.Length).Where(i=>ControlPrompt(inputs[i].Kind,inputs[i].Text)).ToArray();
    foreach(int i in negatives.Concat(controls)){
        using var finalStream=finalDecoder.CreateStream();
        finalStream.AcceptWaveform(16000,Wave(Path.Combine(args[0],inputs[i].File)));
        finalDecoder.Decode(finalStream);
        finals.Add(i,finalStream.Result.Text.Trim());
    }
    // Keep the original array layout and preserve the independent reading for replay.
    // An absent pair means untested. An empty final is an observed decoder result.
    foreach(var live in results.Values)
        foreach(int i in negatives)live[i]=Pair(live[i],i,finals[i]);
    foreach(var (model,live) in results){
        foreach(int i in controls)live[i]=PairControl(live[i],i,finals[i]);
        foreach(var group in controls.GroupBy(i=>inputs[i].Text)){
            var ids=group.ToArray();
            Console.WriteLine($"CONTROL {model} {group.Key} n={ids.Length} live_exact={ids.Count(i=>Exact(inputs[i].Text,live[i].Heard))} "+
                $"live_empty={ids.Count(i=>live[i].Heard.Length==0)} final_exact={ids.Count(i=>live[i].Control!.Exact)} "+
                $"final_empty={ids.Count(i=>finals[i].Length==0)} both_wrong={ids.Count(i=>!Exact(inputs[i].Text,live[i].Heard) && !live[i].Control!.Exact)}");
        }
    }
    foreach(var (model,live) in results)
    foreach(var group in negatives.GroupBy(i=>inputs[i].Kind)){
        var indices=group.ToArray();
        var lost=indices.Where(i=>!Negative(live[i].Heard)).ToArray();
        int recovered=lost.Count(i=>Negative(finals[i]));
        int lostOnlyFinal=indices.Count(i=>Negative(live[i].Heard) && !Negative(finals[i]));
        Console.WriteLine($"PAIRED {model} {group.Key} negatives={indices.Length} live_lost={lost.Length} recovered={recovered} "+
            $"recovered_exact={lost.Count(i=>Exact(inputs[i].Text,finals[i]))} both_lost={lost.Length-recovered} "+
            $"final_only_lost={lostOnlyFinal} final_empty={indices.Count(i=>string.IsNullOrWhiteSpace(finals[i]))}");
    }
}
File.WriteAllText("stream-compare.json",JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
foreach(var (name,list) in results)foreach(var x in list.Where(x=>x.Kind!="human" && !Exact(x.Expected,x.Heard)))
    Console.WriteLine($"MISS {name} {x.Kind}: {x.Expected} => {x.Heard}");

static bool ControlPrompt(string kind,string text)=>(kind is "command" or "babble") &&
    (text is "stop" or "wait stop" or "cancel that" or "mute" or "unmute" or
        "actually make it the fourth one" or "hold on I meant the last one");
static Result PairControl(Result live,int index,string final)=>live with {
    Control=new ControlReading(index,final,Exact(live.Expected,final))
};
static double FedSeconds(double audio)=>Math.Ceiling((Math.Round(audio*16000)+16000)/512.0)*.032;
static string Offset(Result[] exactRows,double p)=>exactRows.Length==0?"NA":
    Percentile(exactRows.Select(x=>x.Lag),p).ToString("0",System.Globalization.CultureInfo.InvariantCulture);
static double Percentile(IEnumerable<double> values,double p){var v=values.Order().ToArray();return v[Math.Max(0,(int)Math.Ceiling(v.Length*p)-1)];}
static string[] Words(string text){
    text=text.ToLowerInvariant().Replace('’','\'').Replace("don't","do not").Replace("you tube","youtube").Replace("note pad","notepad").Replace("ok ","okay ");
    text=Regex.Replace(text,@"\bmr\.?(?= )","mister");text=Regex.Replace(text,@"\bmrs\.?(?= )","missus");
    return Regex.Matches(text,@"[a-z0-9']+").Select(m=>m.Value.Trim('\'')).Where(x=>x!="").ToArray();
}
static bool Exact(string reference,string heard)=>Words(reference).SequenceEqual(Words(heard));
static Result Pair(Result live,int index,string final)=>live with {
    Paired=new FullReading(index,final,!Negative(live.Heard),!Negative(final),Exact(live.Expected,final))
};
static bool Negative(string text)=>Words(text).Any(x=>x is "not" or "never" or "no");
static int Distance(string[] a,string[] b){
    var row=Enumerable.Range(0,b.Length+1).ToArray();
    for(int i=1;i<=a.Length;i++){
        int corner=row[0];row[0]=i;
        for(int j=1;j<=b.Length;j++){int above=row[j];row[j]=Math.Min(Math.Min(row[j],row[j-1])+1,corner+(a[i-1]==b[j-1]?0:1));corner=above;}
    }
    return row[^1];
}
static float[] Wave(string path){
    var data=File.ReadAllBytes(path);
    if(BitConverter.ToInt16(data,22)!=1 || BitConverter.ToInt32(data,24)!=16000 || BitConverter.ToInt16(data,34)!=16)throw new InvalidDataException(path);
    int at=12;while(System.Text.Encoding.ASCII.GetString(data,at,4)!="data")at+=8+BitConverter.ToInt32(data,at+4);
    int size=BitConverter.ToInt32(data,at+4);var audio=new float[size/2];
    for(int i=0;i<audio.Length;i++)audio[i]=BitConverter.ToInt16(data,at+8+i*2)/32768f;
    return audio;
}
static void SelfTest(){
    void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
    Check(Distance(Words("open the second tab"),Words("OPEN SECOND TAB"))==1,"one missing word");
    Check(Distance(Words("Go back."),Words("go back"))==0,"case and punctuation ignored");
    Check(Distance(Words("a b c"),Words(""))==3 && Distance(Words(""),Words("a"))==1,"empty text");
    Check(Exact("open YouTube","OPEN YOU TUBE"),"split brand name");
    Check(!Exact("do not click send","DO NOT CLICKS END") && !Exact("tab 1 2","tab 12"),"preserve action and number boundaries");
    var live=new Result("command","don't close this tab","close this tab",1,0,0,0);
    var paired=new[]{live,Pair(live,3,""),Pair(live,7,"Do not close this tab.")};
    var saved=JsonSerializer.Deserialize<Result[]>(JsonSerializer.Serialize(paired))!;
    Check(!JsonSerializer.Serialize(live).Contains("Paired") && saved[0].Paired==null &&
        saved[1].Paired==new FullReading(3,"",true,true,false) &&
        saved[2].Paired==new FullReading(7,"Do not close this tab.",true,false,true),
        "repeated references retain distinct clip indices, empty finals and recovered wording");
    Check(Pair(live with { Heard="do not close" },1,"close").Paired==new FullReading(1,"close",false,true,false),
        "only final lost the marker");
    Check(Negative("Don't close this tab") && !Negative("note this now"),"negation");
    var unmute=live with {Expected="unmute",Heard="mute"};
    var control=JsonSerializer.Deserialize<Result>(JsonSerializer.Serialize(PairControl(unmute,9,"Unmute.")))!;
    Check(control.Control==new ControlReading(9,"Unmute.",true) && control.Paired==null &&
        PairControl(unmute,10,"").Control==new ControlReading(10,"",false) &&
        !JsonSerializer.Serialize(live).Contains("Control"),"positive controls are separate from refusals");
    Check(ControlPrompt("command","stop") && ControlPrompt("babble","hold on I meant the last one") &&
        !ControlPrompt("human","stop") && !ControlPrompt("command","do not unmute"),"control scope");
    Check(Offset([],.95)=="NA" && Offset([unmute with {Heard="unmute",Lag=-12}],.5)=="-12" &&
        Math.Abs(FedSeconds(1)-2.016)<.000001,"empty timing samples and padded blocks");
    Check(Percentile([3,1,2],.5)==2 && Percentile([1,2,3,4],.95)==4,"nearest rank");
}
record Input(string File,string Text,string Kind);
record Result(string Kind,string Expected,string Heard,double Audio,double Compute,double Lag,double Slowest){
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public FullReading? Paired {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ControlReading? Control {get;init;}
}
record ControlReading(int ClipIndex,string Heard,bool Exact);
record FullReading(int ClipIndex,string Heard,bool LiveLost,bool FinalLost,bool Exact);
