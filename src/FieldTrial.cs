using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
namespace DrewOrbit;
public partial class Popup {
    static bool fieldMode;
    async Task TypedPaint(){
        using var log=new StreamWriter("typed-paint.txt"){AutoFlush=true};
        live=null;
        try{
            Input.Text="Open Paint and draw a blue circle";
            log.WriteLine(Input.Text);var timer=Stopwatch.StartNew();
            TalkClick(Talk,new());
            while(session!=null && timer.ElapsedMilliseconds<14000 && mode!=4)await Task.Delay(30);
            lock(turnLog)foreach(string line in turnLog)log.WriteLine(line);
            log.WriteLine($"{timer.ElapsedMilliseconds}ms "+Answer.Text);
            if(session!=null || !Answer.Text.StartsWith("Opened circle in Paint") || consent!=null)throw new Exception("Unverified Paint result");
            log.WriteLine("PASS typed input to Paint, no review");
        }catch(Exception e){log.WriteLine("FAIL "+e.Message);Environment.ExitCode=1;}
    }
    internal async Task<string> Replay(string words,IntPtr h,Action<string> log,bool interrupt){
        return await Dispatcher.InvokeAsync(async ()=>{
            if(!fieldMode||live==null||Desktop.Target(0)!=h)throw new Exception("Unexpected application.");
            previous=h;lock(turnLog)turnLog.Clear();
            OnWords(words,true,Array.Empty<float>(),live.Token);
            var owner=session;
            if(interrupt && owner!=null){
                OnWords("and the",false,Array.Empty<float>(),live.Token);
                if(owner!=session)throw new Exception("False interruption");
                OnWords("yeah",true,Array.Empty<float>(),live.Token);log("continued through partial and backchannel");
            }
            for(int i=0;i<340 && session!=null;i++){
                if(mode==4)throw new Exception("Unexpected review");
                await Task.Delay(50);
            }
            lock(turnLog)foreach(var line in turnLog)log(line);
            if(session!=null)throw new TimeoutException();
            return Answer.Text;
        }).Task.Unwrap();
    }
}
internal static class FieldTrial {
    static IntPtr Find(Process p){p.Refresh();return p.MainWindowHandle;}
    internal static async Task Run(Popup app){
        using var log=new StreamWriter("field.txt"){AutoFlush=true};
        var timer=Stopwatch.StartNew();
        void Log(string s)=>log.WriteLine(timer.ElapsedMilliseconds+"ms "+s);
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(125));
        var ct=cts.Token;
        try{
            using var v=new Voice();using var online=new Streaming();
            var scripts=new[]{"Open Facebook","Go back","Open the Facebook result for Google Play","Go back","Open the Facebook Wikipedia result","Search Wikipedia for Justin Bieber","Open Paint and draw a circle","Search Google for Justin Bieber","Show me a picture of him"};
            string[] requests=new string[scripts.Length];
            for(int i=0;i<scripts.Length;i++){
                using var bytes=new MemoryStream();v.GenerateKokoro(scripts[i],i%2==1?2:0,1,(b,n)=>bytes.Write(b,0,n),ct);
                bytes.Position=0;using var raw=new RawSourceWaveStream(bytes,new WaveFormat(24000,16,1));var reader=new WdlResamplingSampleProvider(raw.ToSampleProvider(),16000);
                var samples=new float[160000];int length=reader.Read(samples,4800,125000)+4800;
                float[] audio=[];int first=0,offset=0,ends=0;
                using var feed=new Streaming.Feed(online,(s,done,b)=>{if(first==0)first=offset/16;if(done){audio=b;ends++;}});
                for(;offset<length+30000;offset+=512)feed.Push(samples.AsSpan(offset,512).ToArray());
                if(ends!=1)throw new Exception("endpoint count "+ends);
                requests[i]=await v.Decode(audio,ct);Log($"speech {i} partial at audio {first}ms endpoint gap {(audio.Length-length)/16}ms final {requests[i]}");
            }
            var profile=Path.Combine(Path.GetTempPath(),"Godview-trial-"+Guid.NewGuid().ToString("N"));
            var info=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Google\Chrome\Application\chrome.exe"),$"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check --mute-audio --disable-background-networking --disable-sync --force-renderer-accessibility --window-size=1240,860 https://www.google.com/search?q=Facebook&hl=en"){UseShellExecute=false};
            using var browser=Process.Start(info)!;
            try{
                IntPtr h=0;
                for(int i=0;i<70;i++){await Task.Delay(200,ct);h=Find(browser);if(h!=0 && Desktop.Name(h).Contains("Google Search"))break;}
                await Task.Delay(1250,ct);
                for(int i=0;i<5;i++){
                    if(h==0||browser.HasExited||Find(browser)!=h)throw new Exception("Test browser handle changed");
                    if(Desktop.Target(0)!=h){
                        Log("focus changed; waiting without sending input");
                        for(int tick=0;tick<10 && Desktop.Target(0)!=h;tick++)await Task.Delay(100,ct);
                        if(Desktop.Target(0)!=h)throw new Exception("Lost test window focus");
                    }
                    var goal=Desktop.NavigationGoal(requests[i],Desktop.Name(h));
                    if(goal==null||goal!=Desktop.NavigationGoal(scripts[i],Desktop.Name(h)))throw new Exception("Unexpected route "+goal);
                    Log("route "+goal);var reply=await app.Replay(requests[i],h,Log,i==0);Log(reply);
                    if(!reply.StartsWith("Showing "))throw new Exception("Unverified step "+i);
                    await Task.Delay(900,ct);
                }
                var term=Desktop.WikiTerm(requests[5],true);
                if(term?.ToLowerInvariant()!="justin bieber"||Desktop.Target(0)!=h)throw new Exception("Wiki route");
                Log(await app.Replay(requests[5],h,Log,false));Log(Desktop.Name(h));
                if(!Desktop.Name(h).Contains("Justin Bieber"))throw new Exception("Unexpected article");
                Log("PASS 6 verified UI turns");
                for(int i=7;i<=8;i++){
                    await Task.Delay(850,ct);if(Find(browser)!=h||Desktop.Target(0)!=h)throw new Exception("Unexpected focus");
                    var query=Desktop.WebGoal(requests[i],Desktop.Name(h));if(query==null || !query.Value.text.Equals("Justin Bieber",StringComparison.OrdinalIgnoreCase))throw new Exception("Query mismatch");
                    var result=await app.Replay(requests[i],h,Log,false);Log(result);if(!result.StartsWith("Showing Google"))throw new Exception("Unverified search");
                }Log("PASS image results visible");
            }catch(Exception e){Log("browser "+e.Message);Environment.ExitCode=1;return;}
            finally{if(!browser.HasExited)browser.CloseMainWindow();}
            if(Environment.GetEnvironmentVariable("ORBIT_BROWSER_ONLY")=="1")return;
            var shape=Desktop.PaintGoal(requests[6]);if(shape!="circle")throw new Exception("Shape route");
            Log(await app.Replay(requests[6],Desktop.Target(0),Log,false));
            var paint=Desktop.Target(0);
            if(!Desktop.Name(paint).Contains("Godview circle"))throw new Exception("Paint changed");
            string path=Path.GetFullPath("paint-shot.png");
            Log(Desktop.Shot("take a screenshot of the active window",paint,ct,path));
            Log("end");
        }catch(Exception e){Log(e.ToString());}
    }
}
