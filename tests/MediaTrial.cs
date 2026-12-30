using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal static class MediaProbe
{
    internal static IntPtr Window;
    internal static Process NoStart(object info)=>throw new InvalidOperationException("The trial never starts another program: "+info);
}

public partial class Popup
{
    async Task MediaFlow()
    {
        using var log=new StreamWriter("verification.txt"){AutoFlush=true};
        int failed=0,passed=0;
        void Is(bool ok,string name){log.WriteLine((ok?"PASS ":"FAIL ")+name+" · “"+Answer.Text+"”"+(ok?"":$" mode {mode}"));if(ok)passed++;else failed++;}
        string root=Environment.GetEnvironmentVariable("MEDIA_FILES")!;bool missing=Environment.GetEnvironmentVariable("MEDIA_PHASE")=="missing";
        string At(string name)=>Path.Combine(root,name);
        string Hash(string f)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)));
        var originals=Directory.GetFiles(root).ToDictionary(f=>f,Hash);
        string[] New()=>Directory.GetFiles(root).Except(originals.Keys).ToArray();
        bool Untouched()=>originals.All(o=>File.Exists(o.Key) && Hash(o.Key)==o.Value);
        CancellationTokenSource mic=new();
        async Task Idle(int seconds=240){
            long limit=Environment.TickCount64+seconds*1000;int quiet=0;
            while(quiet<4 && Environment.TickCount64<limit){await Task.Delay(25);quiet=session==null && pendingTurns.Count==0 && speakerPending==0?quiet+1:0;}
            if(quiet<4)log.WriteLine("NOTE a request was still open in mode "+mode);
        }
        void Say(string words){issuedAt=0;DeliverWords(StampDelivery(),words,true,[],mic.Token);}
        void Fresh(){
            StopSession();EndTurn();ResetTurns();ClearQueuedSpeech();ForgetWindowsTurn();
            mic.Cancel();mic=new();live=mic;previous=MediaProbe.Window;Answer.Text="";
            recent=lastLive=earlyDone=echo="";issuedAt=echoEnd=0;negativeUntil=0;pendingChoice=null;lastSpoken=null;standby=false;Navigate.IsChecked=true;
        }
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;
        dynamic? View(){foreach(dynamic? w in shell.Windows())if(w!=null)try{if(string.Equals((string)w.Document.Folder.Self.Path,root,StringComparison.OrdinalIgnoreCase)){MediaProbe.Window=new IntPtr(Convert.ToInt64(w.HWND));return w.Document;}}catch(Exception e) when(e is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or System.Runtime.InteropServices.COMException){}return null;}
        // Chosen like a person would, and read back with GODVIEW's own reader before anything is asked.
        async Task Pick(params string[] names){
            for(int attempt=0;attempt<30;attempt++){
                dynamic view=View()??throw new InvalidOperationException("the folder is not open");
                dynamic chosen=view.SelectedItems();for(int i=(int)chosen.Count-1;i>=0;i--)view.SelectItem(chosen.Item(i),0);
                foreach(string n in names)if(view.Folder.ParseName(n) is {} item)view.SelectItem(item,1);
                await Task.Delay(300);
                var now=Desktop.ChosenFiles(MediaProbe.Window);
                if(now!=null && now.Select(p=>Path.GetFileName(p)!).Order().SequenceEqual(names.Order(),StringComparer.OrdinalIgnoreCase))return;
            }
            throw new InvalidOperationException("File Explorer did not choose "+string.Join(", ",names));
        }
        // One spoken sentence. Whatever it made is judged and taken away again.
        async Task Turn(string[] chosen,string words,string what,Func<string[],bool> right){
            try{
                Fresh();await Pick(chosen);var clock=Stopwatch.StartNew();
                Say(words);await Idle();
                var made=New();bool ok=right(made) && Untouched();
                Is(ok,$"{what}: “{words}” [{string.Join(", ",chosen)}] made [{string.Join(", ",made.Select(Path.GetFileName))}] in {clock.Elapsed.TotalSeconds:0.0} s, originals {(Untouched()?"unchanged":"CHANGED")}");
                foreach(string f in made)File.Delete(f);
            }catch(InvalidOperationException e){failed++;log.WriteLine("FAIL "+what+" "+e.Message);}
        }
        (int W,int H,double Light,int Clear) Picture(string f){using var b=new System.Drawing.Bitmap(f);double sum=0;int clear=0,n=0;for(int x=2;x<b.Width;x+=9)for(int y=2;y<b.Height;y+=9){var c=b.GetPixel(x,y);n++;if(c.A<20)clear++;sum+=c.GetBrightness();}return (b.Width,b.Height,sum/n,clear*100/n);}
        bool One(string[] made,string ending)=>made.Length==1 && made[0].EndsWith(ending,StringComparison.OrdinalIgnoreCase) && new FileInfo(made[0]).Length>500;
        bool Said(params string[] words)=>words.All(w=>Answer.Text.Contains(w,StringComparison.OrdinalIgnoreCase)) && !Answer.Text.Contains('\n');
        // Length and size come from Shotcut's own ffprobe, not from the job.
        (double Seconds,string Size) Video(string f){
            using var p=Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable("MEDIA_PROBE")!){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true,ArgumentList={"-v","error","-select_streams","v:0","-show_entries","stream=width,height:format=duration","-of","csv=p=0",f}})!;
            var t=p.StandardOutput.ReadToEnd().ReplaceLineEndings("\n").Trim().Split('\n');p.WaitForExit();
            return (double.Parse(t[^1],System.Globalization.CultureInfo.InvariantCulture),t[0].Trim().Trim(','));
        }
        try{
            using(Process.Start(new ProcessStartInfo("explorer.exe","\""+root+"\""){UseShellExecute=false})){}
            for(int i=0;i<120 && View()==null;i++)await Task.Delay(250);
            if(View()==null)throw new InvalidOperationException("File Explorer did not open the test folder");
            if(missing){
                await Turn(["cat.png"],"Make this picture brighter.","GIMP is missing",m=>m.Length==0 && Said("GIMP","isn't installed"));
                await Turn(["film.mp4"],"Make this video square.","Shotcut is missing",m=>m.Length==0 && Said("Shotcut","isn't installed"));
                await Turn(["room.blend"],"Render this Blender file.","Blender is missing",m=>m.Length==0 && Said("Blender","isn't installed"));
            }else{
                double light=Picture(At("cat.png")).Light;
                await Turn(["cat.png"],"Make this picture brighter.","brighter",m=>One(m,".png") && Picture(m[0]).Light>light+.02);
                await Turn(["cat.png"],"Hey, can you make it black and white, please?","black and white",m=>One(m,".png"));
                await Turn(["cat.png"],"Crop this picture to a square.","square",m=>One(m,".png") && Picture(m[0]) is {W:400,H:400});
                await Turn(["ball.png"],"Remove the background from this picture.","background",m=>One(m,".png") && Picture(m[0]).Clear>40);
                await Turn(["cat.png"],"Save this picture as a JPEG.","jpg",m=>One(m,".jpg"));
                await Turn(["film.mp4"],"Cut the first two seconds.","cut",m=>One(m,".mp4") && Math.Abs(Video(m[0]).Seconds-6)<.1);
                await Turn(["film.mp4"],"Make this video square.","square video",m=>One(m,".mp4") && Video(m[0]).Size=="360,360");
                await Turn(["film.mp4","second.mp4"],"Join these two videos.","join",m=>One(m,".mp4") && Math.Abs(Video(m[0]).Seconds-12)<.2);
                await Turn(["room.blend"],"Render this Blender file.","Blender picture",m=>One(m,".png"));
                await Turn([],"Make this picture brighter.","nothing chosen",m=>m.Length==0 && Said("Click the picture"));
                await Turn(["cat.png","ball.png"],"Make this picture brighter.","two chosen",m=>m.Length==0 && Said("just one"));
                await Turn(["notes.txt"],"Remove the background from this picture.","a text file chosen",m=>m.Length==0 && Said("Click the picture"));
                await Turn(["cat.png"],"Don't make this picture brighter.","a no",m=>m.Length==0);
                await Turn(["cat.png"],"Make this picture brighter and scrap that.","taken back",m=>m.Length==0);
                string pictures=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);Directory.CreateDirectory(pictures);
                string[] Titles()=>Directory.GetFiles(pictures,"*.png",SearchOption.AllDirectories);var before=Titles();
                Fresh();Say("Make a 3D title saying Hello.");await Idle();var titles=Titles().Except(before).ToArray();
                Is(titles.Length==1 && Untouched() && New().Length==0,"3D title made ["+string.Join(", ",titles.Select(Path.GetFileName))+"]");
                // Stopped in the middle: nothing half finished stays.
                Fresh();await Pick("room.blend");Say("Make a turntable video of this Blender file.");
                await Task.Delay(4000);bool busy=session!=null;Say("Stop.");await Idle(30);await Task.Delay(1500);
                Is(busy && New().Length==0 && Untouched() && Process.GetProcessesByName("blender").Length==0,"stop in the middle of a Blender video: it was "+(busy?"busy":"NOT busy")+", files left "+New().Length);
            }
            Is(Untouched(),"all originals are the same byte for byte: "+originals.Count);
        }catch(Exception e){failed++;log.WriteLine("FAIL trial "+e);}
        log.WriteLine($"Passed {passed}, failed {failed}");
        if(failed>0)Environment.ExitCode=1;
        log.WriteLine("END OF MEDIA TRIAL");
    }
}
