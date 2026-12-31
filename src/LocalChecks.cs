#if GODVIEW_LOCAL
using System;
using System.IO;
using System.Diagnostics;
using System.Threading;

namespace DrewOrbit;

public partial class Popup
{
    static async System.Threading.Tasks.Task ServeTestPage(System.Net.Sockets.TcpClient client,CancellationToken token)
    {
        using(client)try{
            var stream=client.GetStream();
            using var reader=new StreamReader(stream);
            var request=await reader.ReadLineAsync(token);
            var name=request switch{
                "GET /OrbitAmber HTTP/1.1"=>"OrbitAmber",
                "GET /OrbitCobalt HTTP/1.1"=>"OrbitCobalt",
                _=>"Unknown"
            };
            while(await reader.ReadLineAsync(token) is {Length:>0}){}
            var body=$"<title>{name}</title><h1>{name}</h1>";
            var response=$"HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}";
            await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(response),token);
        }catch(IOException){}catch(OperationCanceledException){}
    }

    static void RunLocalChecks(string[] args)
    {
        using var gate=new Mutex(true,Unique,out bool first);
        if(!first){Environment.ExitCode=2;return;}
        Directory.CreateDirectory(Folder);
        if(args.Contains("--local-browser")){
            using var log=new StreamWriter(Path.Combine(Folder,"browser.log"),false){AutoFlush=true};
            string root=Path.Combine(Folder,"test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var chrome=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Google\Chrome\Application\chrome.exe")){UseShellExecute=false};
            foreach(var option in new[]{"--user-data-dir="+Path.Combine(root,"profile"),"--no-first-run","--no-default-browser-check","--disable-sync","--disable-background-networking","--force-renderer-accessibility","--new-window"})
                chrome.ArgumentList.Add(option);
            using var server=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
            server.Start();
            int port=((System.Net.IPEndPoint)server.LocalEndpoint).Port;
            using var lifetime=new CancellationTokenSource(TimeSpan.FromMinutes(1));
            var serve=System.Threading.Tasks.Task.Run(async ()=>{
                try{
                    while(!lifetime.IsCancellationRequested){
                        var client=await server.AcceptTcpClientAsync(lifetime.Token);
                        _=ServeTestPage(client,lifetime.Token);
                    }
                }catch(OperationCanceledException){}catch(ObjectDisposedException){}
            });
            foreach(var name in new[]{"OrbitAmber","OrbitCobalt"})
                chrome.ArgumentList.Add($"http://127.0.0.1:{port}/{name}");
            using var browser=Process.Start(chrome)!;
            try{
                string Title(){browser.Refresh();return browser.MainWindowTitle;}
                if(!SpinWait.SpinUntil(()=>Title().StartsWith("Orbit"),15000))throw new Exception("Fixture not visible");
                System.Threading.Thread.Sleep(1800);
                var h=browser.MainWindowHandle;
                var original=Title();
                if(!original.StartsWith("OrbitAmber") && !original.StartsWith("OrbitCobalt"))throw new Exception("Unexpected page");
                using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20));
                Desktop.Focus(h);
                var placement=Desktop.Place(h,"primary display",stop.Token);
                log.WriteLine(placement);
                if(!placement.StartsWith("Already on display") && !placement.StartsWith("Moved to display"))Environment.ExitCode=1;
                var second=original.StartsWith("OrbitAmber");
                var sample=Desktop.Measure();
                var quiet=Stopwatch.StartNew();
                while(quiet.ElapsedMilliseconds<700){
                    System.Threading.Thread.Sleep(50);
                    stop.Token.ThrowIfCancellationRequested();
                    var next=Desktop.Measure();
                    if(!sample.Same(next)){sample=next;quiet.Restart();}
                }
                if(sample.Window!=h)throw new Exception("Fixture lost focus");
                var result=Desktop.ChooseTab(h,second?2:1,stop.Token);
                log.WriteLine(result);
                if(!SpinWait.SpinUntil(()=>Title().StartsWith(second?"OrbitCobalt":"OrbitAmber"),3000))throw new Exception("Tab did not change");
                string current=Title();
                log.WriteLine(Desktop.ChooseTab(h,9,stop.Token));
                System.Threading.Thread.Sleep(400);
                if(Title()!=current)throw new Exception("Nonexistent tab changed selection");
                log.WriteLine("Verified tab change and missing-tab refusal");
            }catch(Exception e){log.WriteLine(e);Environment.ExitCode=1;}
            finally{lifetime.Cancel();serve.GetAwaiter().GetResult();if(!browser.HasExited){browser.CloseMainWindow();if(!browser.WaitForExit(5000))log.WriteLine("Fixture browser still running");}}
            log.WriteLine("Exit "+Environment.ExitCode);
            return;
        }
        if(args.Contains("--local-large")){
            using var log=new StreamWriter(Path.Combine(Folder,"large.log"),false){AutoFlush=true};
            foreach(var model in new[]{"27B","8B",ModelSafety.Qwen4}){
                using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(5));
                var watch=Stopwatch.StartNew();
                log.WriteLine("Starting "+model);
                try{
                    using var engine=new Brain{Model=model};
                    var result=engine.Ask("Calculate 13 plus 16. Respond only with digits.",null,_=>{},deadline.Token).GetAwaiter().GetResult();
                    bool ok=engine.ActiveModel==model && result.Trim().TrimEnd('.')=="29";
                    log.WriteLine($"{model} backend={engine.Backend} correct={ok} elapsed={watch.ElapsedMilliseconds}ms");
                    log.WriteLine(engine.UsageHint());if(!ok)Environment.ExitCode=1;
                }catch(Exception e){log.WriteLine(e);Environment.ExitCode=1;}
            }
            log.WriteLine("Exit "+Environment.ExitCode);
            return;
        }
        if(args.Contains("--local-audio")){
            using var log=new StreamWriter(Path.Combine(Folder,"physical.log"),false){AutoFlush=true};
            using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(25));
            try{
                using var voice=new Voice();
                AudioSetup.Restore(voice);
                int Device(bool input)=>voice.ResolveDevice!.Invoke(input,input?voice.InputDevice:voice.OutputDevice);
                int microphone=Device(true),speakers=Device(false);
                void Check(){
                    if(Device(true)!=microphone || Device(false)!=speakers)throw new IOException("Audio endpoint changed");
                }
                Check();
                voice.SpeakAsync("Microphone test. After I finish, say the sky is blue.",_=>{},deadline.Token).GetAwaiter().GetResult();
                var evidence=AudioHardwareCheck.Run(voice.ListenAsync,
                    (level,ct)=>voice.SpeakAsync(AudioHardwareCheck.Playback,level,ct),
                    Check,log.WriteLine,deadline.Token).GetAwaiter().GetResult();
                log.WriteLine(evidence);
            }catch(Exception e){log.WriteLine(e.GetType().Name+" "+e.Message);Environment.ExitCode=1;}
            log.WriteLine("Exit "+Environment.ExitCode);
            return;
        }
        if(args.Contains("--prepare-local")){
            Directory.CreateDirectory(Folder);
            using var log=new StreamWriter(Path.Combine(Folder,"setup.log"),false){AutoFlush=true};
            using var limit=new CancellationTokenSource(TimeSpan.FromMinutes(15));
            foreach(var id in new[]{"llama-runtime-vulkan","zipformer-en","kokoro-int8","parakeet",ModelInstaller.Hush}){
                try{
                    log.WriteLine("Checking "+id);
                    if(id=="llama-runtime-vulkan")ModelInstaller.InstallEngineRuntimeAsync(null,limit.Token).GetAwaiter().GetResult();
                    else ModelInstaller.InstallComponentAsync(id,null,limit.Token).GetAwaiter().GetResult();
                    log.WriteLine("Installed "+id);
                }catch(Exception e){log.WriteLine(e);Environment.ExitCode=1;}
            }
            return;
        }
        Directory.CreateDirectory(Folder);
        using var report=new StreamWriter(Path.Combine(Folder,"verification.log"),false){AutoFlush=true};
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        if(AdapterBudget.Limit(4096,2048)!=2048 || AdapterBudget.Limit(0,8192)!=0 ||
            AdapterBudget.Limit(null,1024)!=1024 || AdapterBudget.Limit(2048,null)!=2048 ||
            AdapterBudget.Limit(null,null)!=null){
            report.WriteLine("Invalid device budget");
            Environment.ExitCode=1;
            return;
        }
        report.WriteLine("PASS conservative device budgets");
        try{
            using var voice=new Voice();
            foreach(var phrase in new[]{"Please open the blue folder on my computer.","The weather is sunny today."}){
                using var pcm=new MemoryStream();
                voice.GenerateKokoro(phrase,0,1,(data,count)=>pcm.Write(data,0,count),timeout.Token);
                var bytes=pcm.ToArray();
                report.WriteLine($"Kokoro {bytes.Length} bytes");
                // Convert 24 kHz signed PCM to 16 kHz with silence on both sides.
                var audio=new float[bytes.Length/3+6400];
                for(int j=0;j+5<bytes.Length;j+=6){
                    int k=3200+j/3;
                    audio[k]=(2*BitConverter.ToInt16(bytes,j)+BitConverter.ToInt16(bytes,j+2))/98304f;
                    audio[k+1]=(BitConverter.ToInt16(bytes,j+2)+2*BitConverter.ToInt16(bytes,j+4))/98304f;
                }
                foreach(var id in new[]{"default","tiny.en","small.en","large-v3-turbo"}){
                    var sw=Stopwatch.StartNew();
                    AudioSetup.CheckRecognizerConfig(voice,id,"en");
                    var transcript=voice.Decode(audio,timeout.Token).GetAwaiter().GetResult();
                    report.WriteLine($"{id} {sw.ElapsedMilliseconds}ms {Whisper.net.LibraryLoader.RuntimeOptions.LoadedLibrary} {transcript}");
                    if(id=="large-v3-turbo"){
                        report.WriteLine(voice.LastWhisper);
                        for(int sample=0;sample<3;sample++){
                            var repeated=voice.Decode(audio,timeout.Token).GetAwaiter().GetResult();
                            report.WriteLine(voice.LastWhisper);
                            if(repeated!=transcript)Environment.ExitCode=1;
                        }
                    }
                    if(!transcript.Trim().TrimEnd('.').Equals(phrase.TrimEnd('.'),StringComparison.OrdinalIgnoreCase))Environment.ExitCode=1;
                }
            }
        }catch(Exception e){report.WriteLine(e);Environment.ExitCode=1;}
        try{
            using var local=new Brain{Model="2B"};
            var reply=local.Ask("What is seven plus five? Reply with digits only.",null,_=>{},timeout.Token).GetAwaiter().GetResult();
            report.WriteLine(local.ActiveModel+" "+reply);
            if(local.ActiveModel!="2B" || reply.Trim().TrimEnd('.')!="12")Environment.ExitCode=1;
        }catch(Exception e){report.WriteLine(e);Environment.ExitCode=1;}
        try{
            // A synthetic JPEG exercises the real projector without capturing a desktop.
            using var image=new System.Drawing.Bitmap(512,384);
            using(var graphics=System.Drawing.Graphics.FromImage(image)){
                graphics.Clear(System.Drawing.Color.White);
                graphics.FillRectangle(System.Drawing.Brushes.Blue,128,64,256,256);
            }
            using var jpeg=new MemoryStream();
            image.Save(jpeg,System.Drawing.Imaging.ImageFormat.Jpeg);
            using var vision=new Brain{Model="4B"};
            var color=vision.Ask("What color is the square? Answer with the color only.",
                Convert.ToBase64String(jpeg.ToArray()),_=>{},timeout.Token).GetAwaiter().GetResult();
            report.WriteLine(vision.ActiveModel+" "+color);
            if(vision.ActiveModel!="4B" || !color.Trim().TrimEnd('.').Equals("blue",StringComparison.OrdinalIgnoreCase))
                Environment.ExitCode=1;
        }catch(Exception e){report.WriteLine(e);Environment.ExitCode=1;}
        report.WriteLine("Exit "+Environment.ExitCode);
    }
}
#endif
