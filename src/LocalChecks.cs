#if GODVIEW_LOCAL
using System;
using System.IO;
using System.Diagnostics;
using System.Threading;

namespace DrewOrbit;

public partial class Popup
{
    static void RunLocalChecks(string[] args)
    {
        using var gate=new Mutex(true,Unique+".setup",out bool first);
        if(!first){Environment.ExitCode=2;return;}
        if(args.Contains("--prepare-local")){
            Directory.CreateDirectory(Folder);
            using var log=new StreamWriter(Path.Combine(Folder,"setup.log"),false){AutoFlush=true};
            using var limit=new CancellationTokenSource(TimeSpan.FromMinutes(15));
            foreach(var id in new[]{"llama-runtime-vulkan","zipformer-en","kokoro-int8","parakeet"}){
                try{
                    log.WriteLine("Checking "+id);
                    if(id=="llama-runtime-vulkan")ModelInstaller.InstallEngineRuntimeAsync(null,limit.Token).GetAwaiter().GetResult();
                    else ModelInstaller.InstallComponentAsync(id,null,limit.Token).GetAwaiter().GetResult();
                    log.WriteLine("Installed "+id);
                }catch(Exception e){log.WriteLine(e.Message);Environment.ExitCode=1;}
            }
            return;
        }
        Directory.CreateDirectory(Folder);
        using var report=new StreamWriter(Path.Combine(Folder,"verification.log"),false){AutoFlush=true};
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));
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
                    report.WriteLine($"{id} {sw.ElapsedMilliseconds}ms {transcript}");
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
