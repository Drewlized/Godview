// Dictates made-up speech into the real app on a person's own PC and counts the wrong words.
// It uses a separate test copy, a window of its own and a browser window with an empty profile of its own.
// It never opens a microphone, plays nothing, closes only what it started, and stops when somebody uses the PC.
//   DictationPc prepare <src folder> <scratch folder> [--hosted]
//   DictationPc models <app folder>      copies the four speech models of the installed app, which only gets read
//   DictationPc run <app folder> <sound folder> [--now] [--short] [--idle seconds]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    static int Main(string[] args){
        if(args.Length>=3 && args[0]=="prepare")return Prepare(args[1],args[2],args.Contains("--hosted"));
        if(args.Length>=3 && args[0]=="run")return new Run(Path.GetFullPath(args[1]),Path.GetFullPath(args[2]),args).All();
        if(args.Length>=2 && args[0]=="models")return Models(args[1]);
        Console.WriteLine("prepare <src> <scratch> | models <app> | run <app> <sound> [--now] [--short] [--idle seconds]");return 2;
    }
    // A copy of the source with made-up sound in place of every microphone. Each change must fit exactly once.
    static int Prepare(string src,string to,bool hosted){
        Directory.CreateDirectory(to);
        foreach(string f in Directory.GetFiles(src))File.Copy(f,Path.Combine(to,Path.GetFileName(f)),true);
        foreach(string d in Directory.GetDirectories(src).Where(x=>Path.GetFileName(x) is not ("bin" or "obj")))Copy(d,Path.Combine(to,Path.GetFileName(d)));
        string Read(string f)=>File.ReadAllText(Path.Combine(to,f));void Save(string f,string s)=>File.WriteAllText(Path.Combine(to,f),s,new UTF8Encoding(false));
        void Once(string f,string old,string now){string s=Read(f);if(s.Split(old).Length!=2)throw new InvalidOperationException($"“{old}” is {s.Split(old).Length-1} times in {f}");Save(f,s.Replace(old,now));}
        void Enter(string f,string head,string code){string s=Read(f);if(s.Split(head).Length!=2)throw new InvalidOperationException($"“{head}” is {s.Split(head).Length-1} times in {f}");int at=s.IndexOf('{',s.IndexOf(head,StringComparison.Ordinal)+head.Length);Save(f,s[..(at+1)]+code+s[(at+1)..]);}
        File.Copy(Path.Combine(src,"..","tests","dictation-spoken","TrialHook.cs.txt"),Path.Combine(to,"TrialHook.cs"),true);
        foreach(string f in Directory.GetFiles(to,"*.cs").Select(x=>Path.GetFileName(x)!).Where(x=>x!="TrialHook.cs")){
            string s=Read(f),now=Regex.Replace(s,@"\bnew WaveInEvent\b|\bWaveInEvent(?=\? )",m=>m.Value.Replace("WaveInEvent","TrialMic"));if(now!=s)Save(f,now);
        }
        // The installed app may stay open. This copy has no microphone that they could share.
        Once("Edition.cs","if(!Test || !Mutex","if(Test || !Mutex");
        // Nothing of this copy may use the graphics card.
        Save("DrewOrbit.csproj",Regex.Replace(Read("DrewOrbit.csproj"),"(?m)^.*Whisper\\.net\\.Runtime\\.Vulkan.*\\r?\\n",""));
        Enter("Popup.cs","[STAThread] static void Main(string[] args)","if(TrialHook.InstallOnly())return;");
        Enter("Live.cs","void OnWords(string words,bool final,float[] samples,CancellationToken token)","TrialHook.Add(final?\"live-final\":\"live\",words);");
        Enter("Popup.cs","async void Run(string? text,","TrialHook.Add(\"run\",(fromMic?\"mic \":\"typed \")+text);");
        if(hosted){ // GitHub's computers have no ordinary windows. Never on a person's PC.
            Once("Desktop.cs","out int elevated,4,out _) && elevated==0","out int elevated,4,out _) && elevated>=0");
            Once("WindowReason.cs","elevated!=0?Refusal.Administrator","elevated<0?Refusal.Administrator");
        }
        int mics=Directory.GetFiles(to,"*.cs").Sum(f=>Regex.Matches(File.ReadAllText(f),@"\bnew (?:WaveInEvent|WasapiCapture)\b").Count);
        if(mics>0)throw new InvalidOperationException("A microphone is still opened somewhere.");
        Console.WriteLine("prepared");return 0;
    }
    static int Models(string app){
        string from=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Drew Orbit","Models","voice"),to=Path.Combine(app,"LocalProfile","Drew Orbit","Models","voice");
        Directory.CreateDirectory(to);
        foreach(string f in new[]{"ggml-silero-v6.2.0.bin","ggml-tiny.en.bin"})if(File.Exists(Path.Combine(from,f)))File.Copy(Path.Combine(from,f),Path.Combine(to,f),true);else{Console.WriteLine("Missing: "+f);return 1;}
        foreach(string d in new[]{"parakeet","stream"})if(Directory.Exists(Path.Combine(from,d)))Copy(Path.Combine(from,d),Path.Combine(to,d));else{Console.WriteLine("Missing: "+d);return 1;}
        Console.WriteLine("models copied");return 0;
    }
    static void Copy(string from,string to){Directory.CreateDirectory(to);foreach(string f in Directory.GetFiles(from))File.Copy(f,Path.Combine(to,Path.GetFileName(f)),true);foreach(string d in Directory.GetDirectories(from))Copy(d,Path.Combine(to,Path.GetFileName(d)));}
}

sealed class Used(string why):Exception(why);

sealed class Run(string app,string sound,string[] args)
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint how,nuint extra);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Last l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder b,int most);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    delegate bool Each(nint h,nint x);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint x);
    struct Last{public uint Size,At;}
    readonly HttpClient web=new(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromSeconds(10)};
    int hook,page;readonly List<Process> started=new();readonly HashSet<uint> mine=new();
    readonly StringBuilder report=new();volatile string? used;volatile bool watching;int good,bad;
    Form form=null!;TextBox own=null!;string pageText="";long pageCount;int sent;volatile bool clear;
    void Say(string s){Console.WriteLine(s);lock(report)report.AppendLine(s);}
    void Check(bool ok,string name,string seen=""){if(ok)good++;else bad++;Say((ok?"PASS ":"FAIL ")+name+(seen==""?"":" · "+seen));}
    static int Port(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();int p=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();return p;}
    JsonElement Hook(string path,byte[]? body=null){
        using var r=body==null?web.GetAsync($"http://127.0.0.1:{hook}{path}").Result:web.PostAsync($"http://127.0.0.1:{hook}{path}",new ByteArrayContent(body)).Result;
        return JsonDocument.Parse(r.Content.ReadAsStringAsync().Result).RootElement;
    }
    void Rest(double seconds){for(long end=Environment.TickCount64+(long)(seconds*1000);Environment.TickCount64<end;Thread.Sleep(40))if(used is {} why)throw new Used(why);}
    static string Title(nint h){var b=new StringBuilder(400);GetWindowText(h,b,400);return b.ToString();}
    static uint Pid(nint h){GetWindowThreadProcessId(h,out uint p);return p;}
    nint Find(Func<nint,bool> fits,int seconds){
        for(long end=Environment.TickCount64+seconds*1000;Environment.TickCount64<end;Rest(.2)){nint found=0;EnumWindows((h,_)=>{if(IsWindowVisible(h) && fits(h))found=h;return found==0;},0);if(found!=0)return found;}
        return 0;
    }
    bool Front(nint h){
        for(int i=0;i<15;i++){if(GetForegroundWindow()==h)return true;keybd_event(0x87,0,0,0);keybd_event(0x87,0,2,0);SetForegroundWindow(h);Thread.Sleep(100);}
        return GetForegroundWindow()==h;
    }

    internal int All(){
        string work=Path.Combine(Path.GetTempPath(),"godview-dictation-"+Guid.NewGuid().ToString("N")[..8]);Directory.CreateDirectory(work);
        Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;used="Ctrl+C";};
        try{
            // Not while somebody works here.
            int idle=args.Contains("--now")?0:int.TryParse(args.SkipWhile(x=>x!="--idle").Skip(1).FirstOrDefault(),out int n)?n:180;
            if(idle>0)Console.WriteLine($"Waiting until nobody has used the PC for {idle} seconds. Ctrl+C ends this.");
            for(;idle>0;Rest(2)){var l=new Last{Size=8};GetLastInputInfo(ref l);if(unchecked((uint)Environment.TickCount-l.At)>=idle*1000 && GetForegroundWindow()!=0)break;}
            var begun=new Last{Size=8};GetLastInputInfo(ref begun);Start(work);
            var since=new Last{Size=8};GetLastInputInfo(ref since);if(idle>0 && since.At!=begun.At)throw new Used("somebody used the PC while the test was starting");
            Dictate();
        }catch(Exception e)when((e as AggregateException)?.InnerException is Used || e is Used){Say("STOPPED "+(e is Used?e.Message:e.InnerException!.Message)+". What is above still counts.");}
        catch(Exception e){Check(false,"the test itself",e.GetType().Name+": "+e.Message);}
        finally{
            watching=false;
            try{Hook("/quit"," "u8.ToArray());Thread.Sleep(1500);}catch(Exception){}
            foreach(var p in started)try{if(!p.HasExited)p.Kill(true);p.WaitForExit(5000);}catch(Exception){}
            try{form?.Invoke(form.Close);}catch(Exception){}
            for(int i=0;i<5;i++)try{Directory.Delete(work,true);break;}catch(Exception){Thread.Sleep(800);}
        }
        Say($"{good} passed, {bad} failed");
        File.WriteAllText("dictation-result.txt",report.ToString());Console.WriteLine("The result is in "+Path.GetFullPath("dictation-result.txt"));
        return bad>0?1:0;
    }
    void Start(string work){
        hook=Port();page=Port();
        var shown=new ManualResetEventSlim();
        var ui=new Thread(()=>{
            form=new Form{Text="Dictation test window",ClientSize=new(780,420),StartPosition=FormStartPosition.Manual,Location=new(60,60)};
            own=new TextBox{Multiline=true,AcceptsReturn=true,Dock=DockStyle.Fill,Font=new("Segoe UI",12),AccessibleName="Test text"};
            form.Controls.Add(own);form.Shown+=(_,_)=>shown.Set();Application.Run(form);
        }){IsBackground=true};ui.SetApartmentState(ApartmentState.STA);ui.Start();shown.Wait(10000);
        new Thread(Page){IsBackground=true}.Start();
        var g=new ProcessStartInfo(Path.Combine(app,"DrewOrbit.exe")){WorkingDirectory=app,UseShellExecute=false};g.Environment["GODVIEW_TRIAL_PORT"]=hook.ToString();
        var god=Process.Start(g)!;started.Add(god);
        bool ready=false;for(int i=0;i<400 && !ready;i++){Rest(.3);if(god.HasExited)throw new InvalidOperationException("The test copy closed itself");try{ready=Hook("/state?since=0").GetProperty("ready").GetBoolean();}catch(Exception e)when(e is not Used){}}
        if(!ready)throw new TimeoutException("The test copy did not open");
        Rest(2);Hook("/listen"," "u8.ToArray());
        bool hears=false;for(int i=0;i<300 && !hears;i++){Rest(.3);hears=Log().Any(x=>x.Contains("can hear after"));}
        if(!hears)throw new TimeoutException("The test copy does not listen. Are the four speech models there?");
        string? browser=new[]{@"%ProgramFiles%\Google\Chrome\Application\chrome.exe",@"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe",@"%LocalAppData%\Google\Chrome\Application\chrome.exe",@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe"}.Select(Environment.ExpandEnvironmentVariables).FirstOrDefault(File.Exists);
        if(browser!=null){
            started.Add(Process.Start(new ProcessStartInfo(browser,$"--user-data-dir=\"{Path.Combine(work,"profile")}\" --no-first-run --no-default-browser-check --disable-sync --disable-extensions --mute-audio --disable-search-engine-choice-screen --window-position=60,60 --window-size=900,640 --app=http://127.0.0.1:{page}/"){UseShellExecute=false})!);
            browserWindow=Find(h=>Title(h).StartsWith("Dictation page"),40);if(browserWindow==0)Say("SKIP the web text box: no browser window");else Say("browser: "+Path.GetFileNameWithoutExtension(browser));
        }else Say("SKIP the web text box: neither Chrome nor Edge is here");
        foreach(var p in started)mine.Add((uint)p.Id);mine.Add((uint)Environment.ProcessId);if(browserWindow!=0)mine.Add(Pid(browserWindow));
        Say($"computer: {Environment.ProcessorCount} threads, Windows {Environment.OSVersion.Version}");
        // Another window in front means that somebody uses the PC. Then everything ends at once.
        watching=true;
        watcher=new Thread(()=>{int other=0;while(watching){nint h=GetForegroundWindow();other=h!=0 && mine.Contains(Pid(h))?0:other+1;if(other>=(h==0?60:8)){used=h==0?"the screen is locked or off":"another window came in front";break;}Thread.Sleep(50);}}){IsBackground=true};
    }
    Thread watcher=null!;nint browserWindow;
    // A page that only this program serves. It tells what stands in its text box, and whether it was sent.
    void Page(){
        const string html="""
<!doctype html><meta charset=utf-8><title>Dictation page</title><form><textarea id=t aria-label=Message autofocus style='width:95%;height:420px;font:16px sans-serif'></textarea><button>Send</button></form><script>
const t=document.getElementById('t');let sent=0,n=0,busy=false,more=false;
const tell=async()=>{more=true;if(busy)return;busy=true;while(more){more=false;try{const r=await fetch('/',{method:'POST',body:JSON.stringify({text:t.value,sent,n:++n})});if(await r.text()=='clear'){t.value='';t.focus();more=true}}catch(e){more=true;await new Promise(r=>setTimeout(r,100))}}busy=false};
t.focus();t.addEventListener('input',tell);setInterval(tell,300);addEventListener('submit',e=>{e.preventDefault();sent++;tell()});addEventListener('keydown',e=>{if(e.key=='Enter'&&!e.shiftKey){sent++;tell()}})</script>
""";
        var l=new TcpListener(IPAddress.Loopback,page);l.Start(64);
        while(true){
            var c=l.AcceptTcpClient();
            ThreadPool.QueueUserWorkItem(_=>{using(c)try{
                var s=c.GetStream();string Line(){var b=new List<byte>();int x;while((x=s.ReadByte())>=0 && x!='\n')if(x!='\r')b.Add((byte)x);return Encoding.UTF8.GetString(b.ToArray());}
                string first=Line(),line;int length=0;while((line=Line())!="")if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))length=int.Parse(line[15..]);
                string answer=html,kind="text/html; charset=utf-8";
                if(first.StartsWith("POST")){
                    var body=new byte[length];s.ReadExactly(body);var j=JsonDocument.Parse(body).RootElement;answer="";kind="text/plain";
                    lock(report)if(j.GetProperty("n").GetInt64()>pageCount){pageCount=j.GetProperty("n").GetInt64();pageText=j.GetProperty("text").GetString()!;sent=j.GetProperty("sent").GetInt32();if(clear){clear=false;answer="clear";}}
                }
                var data=Encoding.UTF8.GetBytes(answer);s.Write(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: {kind}\r\nContent-Length: {data.Length}\r\nConnection: close\r\n\r\n"));s.Write(data);
            }catch(Exception){}});
        }
    }
    string[] Log()=>Hook("/state?since=0").GetProperty("view").GetProperty("log").EnumerateArray().Select(x=>x.GetString()!).ToArray();
    readonly HashSet<string> kept=new();
    int Seen(string what){foreach(string l in Log())kept.Add(l);return kept.Count(x=>x.Contains("dictated writing "+what));}
    List<(long At,string Kind,string Text)> Events(int since)=>Hook("/state?since="+since).GetProperty("events").EnumerateArray().Select(e=>(e[1].GetInt64(),e[2].GetString()!,e[3].GetString()!)).ToList();
    int Count()=>Hook("/state?since=0").GetProperty("events").GetArrayLength();
    void Speak(string name,double after=1.2){
        int mark=Count();Hook("/say?id="+name,File.ReadAllBytes(Path.Combine(sound,name+".raw")));
        while(!Events(mark).Any(e=>e.Kind=="speech-end"))Rest(.05);
        Rest(after);
    }
    bool Until(Func<bool> done,double seconds){for(long end=Environment.TickCount64+(long)(seconds*1000);Environment.TickCount64<end;Rest(.1))if(done())return true;return done();}
    static string[] Plain(string t)=>Regex.Split(Regex.Replace(t.ToLowerInvariant().Replace('’','\''),@"[.:](?!\w)|[^\w'$%@.:]+"," ").Trim(),@"\s+");
    static string[] Exact(string t)=>Regex.Split(t.Replace("\n"," ⏎ ").Trim(),@"\s+");
    static int Wrong(string[] a,string[] b){
        var d=Enumerable.Range(0,b.Length+1).ToArray();
        for(int i=1;i<=a.Length;i++){int p=d[0];d[0]=i;for(int j=1;j<=b.Length;j++){int up=d[j];d[j]=Math.Min(Math.Min(up,d[j-1])+1,p+(a[i-1]==b[j-1]?0:1));p=up;}}
        return d[^1];
    }
    void Dictate(){
        var cases=JsonDocument.Parse(File.ReadAllText(Path.Combine(sound,"cases.json"))).RootElement.EnumerateArray().Select(c=>(Id:c.GetProperty("id").GetString()!,Voice:c.GetProperty("voice").GetInt32()%2==1?3:16,Want:c.GetProperty("want").GetString()!)).ToArray();
        bool small=args.Contains("--short");
        string Own()=>form.Invoke(()=>own.Text.Replace("\r\n","\n"));string Web(){lock(report)return pageText;}
        void EmptyOwn(){form.Invoke(()=>{own.Clear();own.Focus();});}
        void EmptyWeb(){lock(report)clear=true;Until(()=>!clear && Web()=="",5);}
        if(!Front(form.Handle))throw new Used("Windows did not let the test window come in front");
        watcher.Start();
        foreach(var (where,window,read,empty,many) in new (string,nint,Func<string>,Action,int)[]{("Own window",form.Handle,Own,EmptyOwn,small?1:3),("Web text box",browserWindow,Web,EmptyWeb,small?2:8)}){
            if(window==0)continue;
            int wrong=0,of=0,marks=0,ofMarks=0;
            foreach(var c in cases.Take(many)){
                Front(window);empty();Rest(.5);int mark=Count(),began=Seen("began"),ended=Seen("ended");
                Speak("start-"+c.Voice,0);if(!Until(()=>Seen("began")>began,20)){Check(false,$"{where}, {c.Id}: starts");Hook("/reset"," "u8.ToArray());Hook("/listen"," "u8.ToArray());continue;}
                Rest(.5);int m=Count();Hook("/say?id=x",File.ReadAllBytes(Path.Combine(sound,c.Id+".raw")));
                long start=0,first=0,before=0,longest=0;string last="";
                while(true){
                    var ev=Events(m);string now=read();long t=Environment.TickCount64;
                    if(start==0)start=ev.FirstOrDefault(e=>e.Kind=="speech-start").At;
                    if(now!=last){if(now!="" && first==0)first=t-start;if(before!=0)longest=Math.Max(longest,t-before);before=t;last=now;}
                    if(ev.Any(e=>e.Kind=="speech-end"))break;
                    Rest(.08);
                }
                var clock=Stopwatch.StartNew();Speak("stop-"+c.Voice,0);bool stops=Until(()=>Seen("ended")>ended,60);double after=clock.Elapsed.TotalSeconds;
                string got=read();for(int still=0;still<10;still++){Rest(.2);if(read()!=got){got=read();still=0;}}
                got=got.TrimEnd('\n');var a=Plain(c.Want);int e1=Wrong(a,Plain(got)),e2=Wrong(Exact(c.Want),Exact(got));wrong+=e1;of+=a.Length;marks+=e2;ofMarks+=Exact(c.Want).Length;
                var all=Events(mark);int runs=all.Count(e=>e.Kind=="run");
                Say($"DICTATED {where}, {c.Id}: {e1} of {a.Length} words wrong, {e2} with marks and capitals, first letters after {first/1000.0:0.0} s, longest wait {longest/1000.0:0.0} s, finished {after:0.0} s after the last word");
                Say("   "+got.Replace("\n","⏎"));foreach(var l in all.Where(e=>e.Kind=="lock"))Say("   kept what stands there: "+l.Text.Replace("\n","⏎"));
                Check(e1<=a.Length*.1 && runs==1,$"{where}, {c.Id}");Check(stops,$"{where}, {c.Id}: stops");
            }
            Say($"TOTAL {where}: {wrong} of {of} words wrong ({100.0*wrong/Math.Max(1,of):0.0} %), {marks} of {ofMarks} with marks and capitals");
        }
        Front(form.Handle);EmptyOwn();Rest(.5);int b=Seen("began");Speak("answer-3",0);Until(()=>Seen("began")>b,20);Rest(2);string one=Own();Speak("seven-3",8);string two=Own();
        Check(one is "I'm coming at six." or "I am coming at six." && two==one.Replace("six","seven"),"answer him that I'm coming at six; no, I meant at seven",$"[{one}] [{two}]");
        Check(sent==0,"nothing was sent",sent.ToString());
        var ms=kept.Select(x=>Regex.Match(x,@"dictated part read in (\d+)ms")).Where(x=>x.Success).Select(x=>int.Parse(x.Groups[1].Value)).Order().ToArray();
        if(ms.Length>0)Say($"reading one part took {ms[ms.Length/2]} ms in the middle and {ms[^1]} ms at most");
    }
}
