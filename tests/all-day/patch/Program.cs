using System.Text.RegularExpressions;

// Makes the copy of the app that AllDay.ps1 runs. It is a program and not part of that script, so that Linux
// can check every replacement and build the copy too. Without a folder it only checks.
string here=AppContext.BaseDirectory;
while(!Directory.Exists(Path.Combine(here,"src")) || !Directory.Exists(Path.Combine(here,"tests")))here=Path.GetDirectoryName(here)??throw new Exception("Run this inside the repository.");
string tests=Path.Combine(here,"tests","all-day");
var files=Directory.GetFiles(Path.Combine(here,"src")).ToDictionary(f=>Path.GetFileName(f)!);
var code=files.Where(f=>f.Key.EndsWith(".cs")).ToDictionary(f=>f.Key,f=>File.ReadAllText(f.Value));

// Every replacement must match exactly once, so a renamed call fails loudly instead of running for real.
int At(string file,string old){
    int at=code[file].IndexOf(old,StringComparison.Ordinal);
    return at>=0 && code[file].IndexOf(old,at+1,StringComparison.Ordinal)<0?at:throw new Exception($"Update the all-day test: '{old}' in {file}");
}
void Once(string file,string old,string now){int at=At(file,old);code[file]=code[file][..at]+now+code[file][(at+old.Length)..];}
void Stub(string file,string signature,string body){
    int at=At(file,signature),open=code[file].IndexOf('{',at+signature.Length);
    if(Regex.IsMatch(code[file][at..open],"=>|;"))throw new Exception("Not a block body: "+signature);
    code[file]=code[file].Insert(open+1," if(Day.On){"+body+"} ");
}

// The day begins where the normal startup ends. Everything before it is the shipped startup.
Once("Popup.cs","    if(args.Contains(\"--virtual-pointer-target\"))","    if(Day.Took(args))return;\n    if(args.Contains(\"--virtual-pointer-target\"))");
var end=Regex.Matches(code["Popup.cs"],@"(\r?\n    \}\r?\n    async Task Prepare\(\))");
if(end.Count!=1)throw new Exception("Update the all-day test: the end of the startup");
code["Popup.cs"]=code["Popup.cs"].Insert(end[0].Groups[1].Index,"_=DayStart();");

// Made-up microphone and speech models. Capture, sentence ends, delivery and every check after it are shipped code.
foreach(string file in new[]{"Streaming.cs","Voice.cs"})code[file]=code[file].Replace("using var mic=new WaveInEvent{","using var mic=new DayMic{").Replace("using var mic = new WaveInEvent {","using var mic = new DayMic {");
At("Streaming.cs","new DayMic{");At("Voice.cs","new DayMic {");
Once("Streaming.cs","using NAudio.Wave;","using NAudio.Wave;\nusing OnlineRecognizer=DrewOrbit.DayRecognizer;\nusing OnlineStream=DrewOrbit.DayStream;");
foreach(string file in new[]{"StopEar.cs","EchoCompare.cs","LiveGlideEar.cs"})Once(file,"using SherpaOnnx;","using SherpaOnnx;\nusing OnlineRecognizer=DrewOrbit.DayRecognizer;\nusing OnlineStream=DrewOrbit.DayStream;");
Stub("Streaming.cs","public Streaming()","decoder=new();return;");
Stub("Voice.cs","public Endpoint()","vad=null!;detector=null!;return;");
Once("Voice.cs","detector.DetectSpeech(data.Length>32000?data[^32000..]:data)","Day.Speech(data)");
Once("Voice.cs","detector.DetectSpeech(samples.AsSpan(start, count - start))","Day.Speech(samples.AsSpan(start, count - start))");
Once("Voice.cs","detector.Dispose(); vad.Dispose();","");
Stub("Voice.cs","internal async Task<string> Decode(float[] data, CancellationToken ct)","return await Day.Decode(ct);");
Stub("Voice.cs","public async Task SpeakAsync(","await Task.CompletedTask;throw new InvalidOperationException(\"This day has no speaker.\");");
Stub("Preferences.cs","bool MissingSpeech()","return false;");
// The reading of other programs' sound still runs. A computer without a sound device only has no answer to it.
Stub("VoiceTrust.cs","internal static bool Within(long ms)","return false;");

// Tiny made-up model files. The checks and the locks on them are real.
Once("ModelSafety.cs","internal static long PinnedBytes(string name)=>name switch{","internal static long PinnedBytes(string name)=>Day.Models.Contains(name)?Day.ModelBytes:name switch{");
Stub("ModelSafety.cs","static Dictionary<string,(string hash,string url)> Pinned()","return Day.Pinned();");
// The graphics pause lasts minutes to hours, so its clock can be moved.
Once("GraphicsGuard.cs","static readonly GraphicsPause pause=new(TimeProvider.System);","internal static readonly GraphicsPause pause=new(Day.Time);");

// Nothing else is started or changed on this computer.
Stub("Intent.cs","public string Launch(string utterance=\"\")","if(Kind!=\"app\" || !Apps.TakeEarly(Value))Day.Act(\"open:\"+Value);return \"Opening \"+Value+\".\";");
Stub("Apps.cs","static void Launch(string exactName)","Day.Act(\"open:\"+exactName);return;");
Stub("Actions.cs","private static void Open(string path)","Day.Act(\"path:\"+path);return;");
Once("Actions.cs","public static void Apply(string? mode, int percent) =>","public static void Apply(string? mode, int percent) { Day.Act(\"volume:\"+mode+percent); } static void Unused(string? mode, int percent) =>");
Stub("Actions.cs","public static Reply Read()","return new(\"System volume is \"+Day.Acted+\".\");");
Stub("Actions.cs","internal static int Current()","return 50;");
Stub("WorkDisplay.cs","internal static async Task<string> PositionLaunch(","await Task.CompletedTask;return \"\";");
// A hidden desktop has no pointer and no last input to read.
Stub("Presence.cs","internal static Activity Measure()","if(Day.Hidden)return new(1000,new Point(5,5),0);");
foreach(string file in code.Keys){
    var s=code[file].Replace("Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)","System.IO.Path.GetFullPath(\"profile\")");
    if(file!="Brain.cs")s=Regex.Replace(s,@"(?<![\w.])(?:System\.Diagnostics\.)?Process\.Start\(","Day.NoStart(");
    code[file]=s;
}
if(args.Length==0){Console.WriteLine("PASS every replacement matches this version of the app");return 0;}
string work=Path.GetFullPath(args[0]);
if(Directory.Exists(work) && Directory.EnumerateFileSystemEntries(work).Any())throw new Exception("The folder is not empty: "+work);
Directory.CreateDirectory(work);
foreach(var (name,path) in files)if(code.TryGetValue(name,out var text))File.WriteAllText(Path.Combine(work,name),text);else File.Copy(path,Path.Combine(work,name));
foreach(string name in new[]{"AllDay.cs","Idle.cs","WorkDay.cs","Day.cs","Verdict.cs","Meter.cs","StandIn.cs"})File.Copy(Path.Combine(tests,name),Path.Combine(work,name));
Console.WriteLine("Copied to "+work);
return 0;
