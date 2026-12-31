using System.Text.RegularExpressions;

// Makes the copy of the app that StartSteps.ps1 starts. It writes down when each step of the start was reached.
// A program of its own, so that Linux can check every replacement too. Without a folder it only checks.
string here=AppContext.BaseDirectory;
while(!Directory.Exists(Path.Combine(here,"src")) || !Directory.Exists(Path.Combine(here,"tests")))here=Path.GetDirectoryName(here)??throw new Exception("Run this inside the repository.");
string source=args.Length>1?Path.GetFullPath(args[1]):Path.Combine(here,"src");
var files=Directory.GetFiles(source).ToDictionary(f=>Path.GetFileName(f)!);
var code=files.Where(f=>f.Key.EndsWith(".cs")).ToDictionary(f=>f.Key,f=>File.ReadAllText(f.Value).Replace("\r\n","\n"));

// Every replacement must match exactly once, so a renamed call fails loudly.
int At(string file,string old){
    int at=code[file].IndexOf(old,StringComparison.Ordinal);
    return at>=0 && code[file].IndexOf(old,at+1,StringComparison.Ordinal)<0?at:throw new Exception($"Update the start test: '{old}' in {file}");
}
void Once(string file,string old,string now){int at=At(file,old);code[file]=code[file][..at]+now+code[file][(at+old.Length)..];}
void Stub(string file,string signature,string body){
    int at=At(file,signature),open=code[file].IndexOf('{',at+signature.Length);
    if(Regex.IsMatch(code[file][at..open],"=>|;"))throw new Exception("Not a block body: "+signature);
    code[file]=code[file].Insert(open+1,body);
}
// A mark after every finished line of the method.
void Lines(string file,string signature,string name){
    int at=At(file,signature),end=code[file].IndexOf("\n    }\n",at,StringComparison.Ordinal);
    var lines=code[file][at..end].Split('\n');
    for(int i=1;i<lines.Length;i++){
        string s=lines[i],next=i+1<lines.Length?lines[i+1].TrimStart():"";
        if(!Regex.IsMatch(s,@"^        (?! |\{)") || !Regex.IsMatch(s,@";(?: ?//[^""]*)?$") || Regex.IsMatch(s,@"^        (?:return|using|throw)\b") || next.StartsWith("else") || next.StartsWith("{"))continue;
        string what=Regex.Replace(s.Trim(),@"[""\\]","'");if(what.Length>46)what=what[..46];
        int comment=s.LastIndexOf("; //",StringComparison.Ordinal);
        lines[i]=(comment>=0?s[..(comment+1)]:s)+$"StartSteps.At(\"{name}: {what}\");";
    }
    code[file]=code[file][..at]+string.Join('\n',lines)+code[file][end..];
}
Lines("Popup.cs","[STAThread] static void Main(string[] args)","main");
Lines("Popup.cs","    public Popup()\n","window");
Lines("Popup.cs","    async void Start(object sender,RoutedEventArgs args)","start");
Lines("Preferences.cs","    void Restore()\n","settings");
Once("Popup.cs","    if(args.Contains(\"--virtual-pointer-target\"))","    if(StartSteps.Took(args))return;\n    if(args.Contains(\"--virtual-pointer-target\"))");
var ends=Regex.Matches(code["Popup.cs"],@"(\n    \}\n    async Task Prepare\(\))");
if(ends.Count!=1)throw new Exception("Update the start test: the end of the start");
code["Popup.cs"]=code["Popup.cs"].Insert(ends[0].Groups[1].Index,"StepsBegin();");
Once("Streaming.cs","        decoder=new OnlineRecognizer(cfg);\n","        StartSteps.At(\"reader: begins to read its model\");decoder=new OnlineRecognizer(cfg);StartSteps.At(\"reader: ready\");\n");

// A made-up microphone that says one sentence. Everything behind it is the real app with the real speech models.
foreach(string file in new[]{"Streaming.cs","Voice.cs"})code[file]=code[file].Replace("using var mic=new WaveInEvent{","using var mic=new StepsMic{").Replace("using var mic = new WaveInEvent {","using var mic = new StepsMic {");
At("Streaming.cs","new StepsMic{");At("Voice.cs","new StepsMic {");
Stub("VoiceTrust.cs","internal static bool Within(long ms)","if(StartSteps.On)return false;");
Stub("Popup.cs","    void Thread(string question,string answer)","StartSteps.At(\"request: the answer is known\");");
// Its own settings and its own name. Models are only read.
Once("AppPaths.cs","internal static string Models => Home.Models;","internal static string Models => StartSteps.Models ?? Home.Models;");
Once("Edition.cs","@\"Local\\DrewOrbit.Main.2026\"","@\"Local\\Godview.StartSteps\"");
// No program is started, and no sound is played.
Stub("Intent.cs","public string Launch(string utterance=\"\")","if(StartSteps.On){StartSteps.At(\"request: opens \"+Value);return \"Opening \"+Value+\".\";}");
Stub("Apps.cs","static void Launch(string exactName)","if(StartSteps.On){StartSteps.At(\"request: opens \"+exactName);return;}");
Stub("Voice.cs","public async Task SpeakAsync(","if(StartSteps.On){await Task.CompletedTask;return;} ");
foreach(string file in code.Keys)if(file!="Brain.cs")code[file]=Regex.Replace(code[file],@"(?<![\w.])(?:System\.Diagnostics\.)?Process\.Start\(","StartSteps.NoStart(");
// On somebody's own PC nothing of it may reach Windows: no key, no icon near the clock, no list on the taskbar.
code["Popup.cs"]=Regex.Replace(code["Popup.cs"],@"(?<!extern bool )\bRegisterHotKey\(","!StartSteps.Quiet && RegisterHotKey(");
// The older order of the start made the icon in Start.
if(code.ContainsKey("StartOrder.cs"))Once("StartOrder.cs","made.Visible=true;","made.Visible=!StartSteps.Quiet;");
else Once("Popup.cs","Text=Edition.Name,Visible=true,","Text=Edition.Name,Visible=!StartSteps.Quiet,");
// No AI model and no engine there: this test is about the start, and the graphics card is left alone.
Stub("Brain.cs","    Task Ensure(string? wanted)","if(StartSteps.Quiet)return Task.FromException(new IOException(\"The start test has no engine.\"));");
if(code["Brain.cs"].Contains("internal async Task CheckAhead()"))Stub("Brain.cs","internal async Task CheckAhead()","if(StartSteps.Quiet)return;");
Once("Live.cs","list.Apply();","if(!StartSteps.Quiet)list.Apply();");
Once("Live.cs","JumpList.SetJumpList(Application.Current,list);","if(!StartSteps.Quiet)JumpList.SetJumpList(Application.Current,list);");
if(args.Length==0){Console.WriteLine("PASS every replacement matches this version of the app");return 0;}
string work=Path.GetFullPath(args[0]);
if(Directory.Exists(work) && Directory.EnumerateFileSystemEntries(work).Any())throw new Exception("The folder is not empty: "+work);
Directory.CreateDirectory(work);
foreach(var (name,path) in files)if(code.TryGetValue(name,out var text))File.WriteAllText(Path.Combine(work,name),text);else File.Copy(path,Path.Combine(work,name));
Directory.CreateDirectory(Path.Combine(work,"skills"));
foreach(string file in Directory.GetFiles(Path.Combine(source,"skills")))File.Copy(file,Path.Combine(work,"skills",Path.GetFileName(file)));
foreach(string name in new[]{"Steps.cs","Control.cs"})File.Copy(Path.Combine(here,"tests","start-up",name),Path.Combine(work,name));
Console.WriteLine("Copied to "+work);
return 0;
