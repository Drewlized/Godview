using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;

// .NET runs this before the program's own Main when DOTNET_STARTUP_HOOKS names it. It puts the test's own small server in the
// place of the local AI, so the test decides what "the AI" answers. No check on a request, a press or a yes is touched.
internal class StartupHook{
    public static void Initialize(){
        string? place=Environment.GetEnvironmentVariable("GODVIEW_TEST_ANSWERS"),said=Environment.GetEnvironmentVariable("GODVIEW_TEST_SAID");if(string.IsNullOrEmpty(said))return;
        // Children of the program, such as Explorer, start as usual.
        Environment.SetEnvironmentVariable("DOTNET_STARTUP_HOOKS",null);
        if(Environment.GetCommandLineArgs().Length>1)return; // "Quit" and the like only talk to the running program.
        // Errors inside the program, also those it handles itself. The test prints them when something didn't work.
        int faults=0;
        AppDomain.CurrentDomain.FirstChanceException+=(_,e)=>{
            if(Interlocked.Increment(ref faults)>400)return;
            try{
                string at="";foreach(var f in new StackTrace(1,false).GetFrames())if(f.GetMethod() is {} m && m.DeclaringType?.FullName?.StartsWith("DrewOrbit")==true){at=m.DeclaringType.Name+"."+m.Name;break;}
                lock(typeof(StartupHook))File.AppendAllText(said+".faults",$"{DateTime.Now:HH:mm:ss.fff} fault {e.Exception.GetType().Name} in {at}: {e.Exception.Message[..Math.Min(120,e.Exception.Message.Length)].Replace('\n',' ')}\n");
            }catch(IOException){}
        };
        // When Windows last saw input, and what the program counted as its own while its box is open. The test prints it when something didn't work.
        new Thread(()=>{
            object? hold=null;Type? kind=null;Window? main=null;uint was=0,counted=0;bool open=false;
            void Note(string s){try{lock(typeof(StartupHook))File.AppendAllText(said+".faults",$"{DateTime.Now:HH:mm:ss.fff} input: {s}\n");}catch(IOException){}}
            uint Last(){var i=new LastInput{Size=8};return GetLastInputInfo(ref i)?i.Time:0;}
            for(;;Thread.Sleep(5))try{
                if(hold==null){
                    Thread.Sleep(200);if(Application.Current is not {} program)continue;
                    program.Dispatcher.Invoke(()=>main=program.MainWindow);if(main?.GetType().Name!="Popup")continue;
                    hold=main.GetType().Assembly.GetType("DrewOrbit.Desktop")!.GetField("Typing",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;kind=hold.GetType();
                    main.Dispatcher.Invoke(()=>{
                        foreach(var (e,name) in new[]{(UIElement.PreviewKeyDownEvent,"down"),(UIElement.PreviewKeyUpEvent,"up")})
                            main.AddHandler(e,new System.Windows.Input.KeyEventHandler((_,k)=>{if((bool)kind.GetProperty("Holding",All)!.GetValue(hold)!)Note($"key {name} {k.Key} at {unchecked((uint)k.Timestamp)}, Windows says {Last()}, counted {kind.GetField("until",All)!.GetValue(hold)}");}),true);
                    });
                }
                bool now=(bool)kind!.GetProperty("Holding",All)!.GetValue(hold)!;uint at=Last(),until=(uint)kind.GetField("until",All)!.GetValue(hold)!;
                if(now!=open || now && (at!=was || until!=counted))Note($"holding {now}, Windows says {at}, counted {until}, front {GetForegroundWindow()}, chord {kind.GetField("chord",All)!.GetValue(hold)}");
                open=now;was=at;counted=until;
            }catch(Exception e) when(e is TaskCanceledException or InvalidOperationException){return;}
        }){IsBackground=true}.Start();
        // This computer has no camera. A picture that the test made stands for one, and the test hears when it goes on and off.
        // Without that picture the program looks for a real camera, as it always does.
        new Thread(()=>{
            for(;;Thread.Sleep(100))if(AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("DrewOrbit.PaperLook")).FirstOrDefault(t=>t!=null) is {} kind){
                var field=kind.GetField("Eye",BindingFlags.Static|BindingFlags.NonPublic)!;string paper=said+".paper.png",seen=said+".camera";
                var real=(Func<CancellationToken,Task<(Func<CancellationToken,Task<System.Drawing.Bitmap>>,Func<ValueTask>)>>)field.GetValue(null)!;
                Func<CancellationToken,Task<(Func<CancellationToken,Task<System.Drawing.Bitmap>>,Func<ValueTask>)>> made=async token=>{
                    if(!File.Exists(paper))return await real(token);
                    File.AppendAllText(seen,"on\n");
                    return (_=>{using var file=new System.Drawing.Bitmap(paper);File.AppendAllText(seen,"look\n");return Task.FromResult(new System.Drawing.Bitmap(file));},()=>{File.AppendAllText(seen,"off\n");return default;});
                };
                field.SetValue(null,made);return;
            }
        }){IsBackground=true}.Start();
        // What the program answers, for the test to read. Its floating answer is a picture without words for other programs.
        new Thread(()=>{
            Window? main=null;string was="?",bar="?";bool seen=false;
            for(;;Thread.Sleep(60))try{
                var program=Application.Current;if(program==null)continue;
                string now=was;
                program.Dispatcher.Invoke(()=>{main??=program.MainWindow;if((main?.FindName("Answer") as System.Windows.Controls.TextBox)?.Text is string text)now=text;});
                string line=bar;bool there=seen;
                program.Dispatcher.Invoke(()=>{
                    if(main!=null)there=IsWindowVisible(new System.Windows.Interop.WindowInteropHelper(main).Handle);
                    if((main?.FindName("PillText") as System.Windows.Controls.TextBlock)?.Text is string t)line=t;
                    // This computer has no microphone. The program is told that one is on, without any sound: only the switch is tried.
                    if(File.Exists(said+".listen") && main?.GetType().Name=="Popup"){File.Delete(said+".listen");main.GetType().GetField("live",All)!.SetValue(main,new CancellationTokenSource());main.GetType().GetField("micMuted",All)!.SetValue(main,false);}
                });
                if(there!=seen)File.AppendAllText(said+".times",$"{DateTime.Now:HH:mm:ss.fff} window {(there?"shown":"hidden")}\n");seen=there;
                if(line!=bar || now!=was)File.AppendAllText(said+".times",$"{DateTime.Now:HH:mm:ss.fff} bar “{line}” answer “{now[..Math.Min(70,now.Length)].Replace('\n',' ')}”\n");
                if(line!=bar){File.AppendAllText(said+".bar",line+"\n");bar=line;}
                if(now!=was){File.WriteAllText(said+".new",now);File.Move(said+".new",said,true);was=now;}
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}catch(Exception e) when(e is TaskCanceledException or InvalidOperationException){return;}
        }){IsBackground=true}.Start();
        if(string.IsNullOrEmpty(place))return;
        new Thread(()=>{
            string log=Path.Combine(Path.GetTempPath(),"answers-log.txt");void Note(string s){try{File.AppendAllText(log,s+"\n");}catch(IOException){}}
            object? brain=null;Process? engine=null;string last="";
            for(;;Thread.Sleep(150))try{
                if(brain==null){
                    var program=Application.Current;if(program==null)continue;
                    program.Dispatcher.Invoke(()=>{if(program.MainWindow is {} w && w.GetType().Name=="Popup")brain=w.GetType().GetField("brain",All)?.GetValue(w);});
                    if(brain==null)continue;
                    Note("found the AI part");
                }
                var kind=brain.GetType();object gate=kind.GetField("lifecycle",All)!.GetValue(brain)!;
                var start=(Task?)kind.GetField("startup",All)!.GetValue(brain);
                if((bool)kind.GetProperty("Ready",All)!.GetValue(brain)! || start is {IsCompleted:false})continue;
                string why=start?.Exception?.GetBaseException().Message??"not started";if(why!=last)Note("replaced: "+(last=why));
                if(engine is not {HasExited:false})engine=Process.Start(new ProcessStartInfo("ping.exe","-n 3000 127.0.0.1"){UseShellExecute=false,CreateNoWindow=true});
                lock(gate){
                    kind.GetField("process",All)!.SetValue(brain,engine);
                    kind.GetField("client",All)!.SetValue(brain,new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=new Uri(place)});
                    kind.GetProperty("ActiveModel",All)!.SetValue(brain,"4B");if(Environment.GetEnvironmentVariable("ORBIT_DIRECT_PRESSES")=="1")kind.GetProperty("Backend",All)!.SetValue(brain,"made up"); // Names are only asked about on a graphics card.
                    kind.GetField("startup",All)!.SetValue(brain,Task.CompletedTask);
                }
            }catch(Exception e){Note(e.ToString());if(e is TaskCanceledException)return;}
        }){IsBackground=true}.Start();
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    struct LastInput{public uint Size,Time;}
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint GetForegroundWindow();
    const BindingFlags All=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
}
