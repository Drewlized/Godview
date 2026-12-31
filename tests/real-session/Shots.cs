using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.Storage.Streams;

// "Put a picture of this chart in my reply" and "record this for three seconds and attach it", with made-up pages in the
// real Edge. The page that gets the file reports its name and size to this program, and nothing else leaves the computer.
static partial class Program{
    // Red above, blue below, a white square that moves from left to right. The page around it is yellow.
    const string Results="""
        <!doctype html><meta charset=utf-8><title>Quarterly results</title><body style="font:20px sans-serif;margin:0;background:#ffff00">
        <h1 style="margin:20px">Quarterly results</h1><canvas id=c role=img aria-label="Revenue chart" width=600 height=360 style="margin-left:60px;display:block">chart</canvas><p style="margin:20px">Sold more tulips.
        <script>const g=c.getContext('2d');function draw(t){g.fillStyle='#ff0000';g.fillRect(0,0,600,180);g.fillStyle='#0000ff';g.fillRect(0,180,600,180);g.fillStyle='#ffffff';g.fillRect((t/8)%560,160,40,40);requestAnimationFrame(draw)}draw(0)</script>
        """;
    static bool Near(Color a,Color b)=>Math.Abs(a.R-b.R)<70 && Math.Abs(a.G-b.G)<70 && Math.Abs(a.B-b.B)<70;
    static readonly Color red=Color.Red,blue=Color.Blue,yellow=Color.Yellow;
    static int Middle(Bitmap b){double sum=0;int n=0;int y=b.Height/2;for(int x=0;x<b.Width;x++)if(Near(b.GetPixel(x,y),Color.White)){sum+=x;n++;}return n==0?-1:(int)(sum/n);}
    static void Shots(){
        UsualFolders();
        string pictures=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!,"Pictures");
        string[] Kept()=>Directory.EnumerateFiles(pictures,"*",SearchOption.AllDirectories).Order().ToArray();
        pages["/reply"]=("Re: Garden - Gmail",pages["/mail"].Body);
        using var site=Serve();
        const string path=@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";string profile=Path.Combine(Path.GetTempPath(),"shots-edge");
        File.WriteAllText(Path.Combine(Path.GetTempPath(),"results.html"),Results);
        nint Open(string address,string title,string place){
            Process.Start(new ProcessStartInfo(path,$"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check --disable-features=msEdgeFirstRunExperience --new-window --window-size=900,800 --window-position={place} {address}"){UseShellExecute=false});
            if(!Until(()=>Titled(title)!=0,20000)){Photo("no-page");throw new Exception("Edge did not show "+title);}
            Thread.Sleep(2500);return Titled(title);
        }
        nint results=Open(new Uri(Path.Combine(Path.GetTempPath(),"results.html")).AbsoluteUri,"Quarterly results","20,40"),reply=Open("http://localhost:8317/reply","Re: Garden","960,40");
        string Got()=>string.Join("; ",news.ToArray());
        string sent="";void Keep(){string s=News();if(s.Contains("SENT"))sent+=s;}
        string[] Try(nint front,string words,string what,string answer="yes"){
            Keep();var before=Kept();Ask(front,words);string asked=Said("Should I attach",20000);Thread.Sleep(700);if(what=="a clip")Photo("clip-shown");
            bool good=asked.Contains("Should I attach") && asked.Contains("Quarterly results") && asked.Contains("Re: Garden");
            Check(good && Got()=="" && Kept().Length==before.Length,$"{what}: “{words}” shows it, asks first and keeps nothing yet: “{asked}”");Photo("asked");
            if(!good){Say("  "+Reason());return [];}
            Ask(front,answer);
            if(answer!="yes"){Thread.Sleep(3500);Check(Got()=="" && Kept().Length==before.Length,$"{what}: after “{answer}” nothing is attached or kept: “{Words("Answer")}”");return [];}
            bool ok=Until(()=>Got().Contains("got "),20000);string said=Said("I attached",9000);
            Check(ok && said.Contains("I attached"),$"{what}: after “yes” it is there: “{Got()}”. It says “{said}”");Photo("attached");
            if(!ok)Say("  "+Reason());CloseChooser();
            return Kept().Except(before).ToArray();
        }
        void Chart(string[] made,string what){
            if(made is not [var file]){Check(false,$"{what}: one picture is kept, not {made.Length}");return;}
            Check(Got().Contains(Path.GetFileName(file)+" "+new FileInfo(file).Length),$"{what}: the page got the whole picture that is in Pictures");
            using var b=new Bitmap(file);
            Check(b.Width is >560 and <1300 && Math.Abs(b.Width*360d/600-b.Height)<20,$"{what}: only the chart is in it, {b.Width} x {b.Height}");
            Check(Near(b.GetPixel(b.Width/2,b.Height/5),red) && Near(b.GetPixel(b.Width/2,b.Height*4/5),blue) && Near(b.GetPixel(5,5),red),$"{what}: red above and blue below, up to the edge");
        }
        Chart(Try(results,"put a picture of this chart in my reply","looking at the chart"),"looking at the chart");
        Chart(Try(reply,"attach a screenshot of the revenue chart in the quarterly results to this email","writing the reply"),"writing the reply");
        Try(results,"put a picture of this chart in my reply","a no","no");
        var all=Try(reply,"take a screenshot of the quarterly results window and attach it here","the whole window");
        if(all is [var page]){using var b=new Bitmap(page);int yellows=0;for(int x=20;x<b.Width-20;x+=10)if(Near(b.GetPixel(x,b.Height-60),yellow))yellows++;Check(b.Width>600 && b.Height>500 && yellows>20,$"the whole window is in it, {b.Width} x {b.Height}, {yellows} yellow points");}
        else Check(false,"the whole window: one picture is kept");
        var clip=Try(results,"record this chart for three seconds and attach it to my reply","a clip");
        if(clip is [var film]){
            Check(film.EndsWith(".mp4") && Got().Contains(Path.GetFileName(film)),"the clip is a video, "+new FileInfo(film).Length+" bytes");
            var composition=new MediaComposition();var seen=MediaClip.CreateFromFileAsync(StorageFile.GetFileFromPathAsync(film).AsTask().Result).AsTask().Result;composition.Clips.Add(seen);
            var size=seen.GetVideoEncodingProperties();
            Check(seen.OriginalDuration.TotalSeconds is >2.6 and <3.5,$"it lasts {seen.OriginalDuration.TotalSeconds:0.00} seconds, {size.Width} x {size.Height}");
            var places=new List<int>();
            foreach(double at in new[]{.3,.9,1.5,2.1,2.7}){
                using var s=composition.GetThumbnailAsync(TimeSpan.FromSeconds(at),(int)size.Width,(int)size.Height,VideoFramePrecision.NearestFrame).AsTask().Result.AsStreamForRead();
                using var b=new Bitmap(s);if(at==.3){Check(Near(b.GetPixel(b.Width/2,b.Height/5),red) && Near(b.GetPixel(b.Width/2,b.Height*4/5),blue),"it is the right way up");Log(b);}
                places.Add(Middle(b));
            }
            Check(places.Distinct().Count()>=4,"the square moves in it: "+string.Join(", ",places));
        }else Check(false,"a clip: one video is kept");
        Ask(results,"record this for forty seconds and attach it to my reply");Check(Said("up to",6000).Contains("15 seconds"),"a clip that is too long is refused: “"+Words("Answer")+"”");
        // Another page that comes and goes while it records. Nothing of that clip may be kept or shown.
        File.WriteAllText(Path.Combine(Path.GetTempPath(),"clock.html"),"<!doctype html><meta charset=utf-8><title>Garden clock</title><body style='background:#00ff00'><script>setInterval(()=>{document.title='Flower bank';document.body.style.background='#ff00ff';setTimeout(()=>{document.title='Garden clock';document.body.style.background='#00ff00'},900)},5000)</script>");
        nint moving=Open(new Uri(Path.Combine(Path.GetTempPath(),"clock.html")).AbsoluteUri,"Garden clock","60,80");var had=Kept();
        Ask(moving,"record this for eight seconds and attach it to my reply");string changed=Said("changed while I recorded",20000);
        Check(changed.Contains("kept nothing") && Kept().Length==had.Length,"a page that changes ends the clip: “"+changed+"”");PostMessage(moving,0x0010,0,0);
        // Not something on the screen, so it isn't looked for among the windows.
        Ask(reply,"put a picture of the Eiffel tower in this email");Thread.Sleep(6000);
        Check(!Words("Answer").Contains("open windows") && Kept().Length==had.Length,"a picture of something else goes on to the others: “"+Words("Answer")+"”");
        Keep();Check(sent=="","Send was never pressed "+sent);
        foreach(nint h in new[]{results,reply})PostMessage(h,0x0010,0,0);Thread.Sleep(1000);
    }
}
