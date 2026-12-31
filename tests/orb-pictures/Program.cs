using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrewOrbit;

// Draws every orb in every state and checks the pictures.
//   dotnet run --project tests/orb-pictures                       with the graphics card
//   dotnet run --project tests/orb-pictures -- --software         without one
//   ... -- --save <folder>                                        keeps one picture sheet for each orb
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
bool software=args.Contains("--software");
string? save=args.SkipWhile(a=>a!="--save").Skip(1).FirstOrDefault();
const int W=476,H=306;
Thread run=new(Run);run.SetApartmentState(ApartmentState.STA);run.Start();run.Join();
Console.WriteLine(failed==0?$"PASS {passed} orb pictures":$"{failed} failed, {passed} passed");
return failed==0?0:1;

void Run(){
    // name, level, listening, thinking, speaking, review, asleep, heat, blink, look x, look y, held
    var states=new (string Name,float[] V)[]{
        ("idle",[0,0,0,0,0,0,0,0,0,0,0]),("listening",[.6f,1,0,0,0,0,0,0,0,0,0]),("thinking",[0,0,1,0,0,0,0,0,0,0,0]),
        ("speaking",[.7f,0,0,1,0,0,0,0,0,0,0]),("asks",[0,0,0,0,1,0,0,0,0,0,0]),("asleep",[0,0,0,0,0,1,0,0,0,0,0]),
        ("serious",[0,0,0,0,0,0,1,0,0,0,0]),("dragged",[0,0,0,0,0,0,0,0,0,0,1])};
    foreach(var look in OrbLooks.All){
        var watch=Stopwatch.StartNew();
        using var ready=new ManualResetEventSlim();
        if(OrbLooks.Own(look.Design) && !Gpu.Ready(look.Design,ready.Set))Check(ready.Wait(60000),look.Name+": program read in time");
        long read=watch.ElapsedMilliseconds;
        try{
            using var gpu=new Gpu(W,H,software);
            var sheet=new List<byte[]>();byte[]? idle=null;
            byte[] Draw(float[] v,float floating,float t=7.3f){
                var target=new WriteableBitmap(W,H,96,96,PixelFormats.Pbgra32,null);
                gpu.Render(target,stackalloc float[]{t,v[0],v[1],v[2],v[3],v[4],16*look.Design,floating,W,H,0,1,v[10],v[10]*.6f,v[10]*-.3f,v[6],v[8],v[9],v[7],v[5]});
                var data=new byte[W*H*4];target.CopyPixels(data,W*4,0);return data;
            }
            Draw(states[0].V,1);watch.Restart();
            foreach(var (name,v) in states){
                var data=Draw(v,1);sheet.Add(data);
                int lit=0,loud=0,wrong=0;
                for(int i=0;i<data.Length;i+=4){
                    int a=data[i+3],top=Math.Max(data[i],Math.Max(data[i+1],data[i+2]));
                    if(top>24)lit++;if(top>250)loud++;if(top>a+1)wrong++;
                }
                Check(lit>W*H*(name=="asleep"?.003:.012),$"{look.Name}, {name}: {lit} lit points");
                if(OrbLooks.Own(look.Design))Check(loud<W*H*.12,$"{look.Name}, {name}: {loud} burnt-out points");
                Check(wrong==0,$"{look.Name}, {name}: {wrong} points brighter than their cover");
                Check(data[3]==0 && data[W*4-1]==0 && data[^1]==0,$"{look.Name}, {name}: clear corners");
                if(idle==null)idle=data;
                else if(name!="asleep" || OrbLooks.Own(look.Design))Check(Apart(idle,data)>.25,$"{look.Name}, {name}: looks different from idle ({Apart(idle,data):0.00})");
            }
            double each=watch.Elapsed.TotalMilliseconds/states.Length;
            var solid=Draw(states[0].V,0);
            Check(solid[0]==0 && solid[1]==0 && solid[2]==0 && solid[3]==255,look.Name+": solid black around it in the window");
            Check(Apart(idle!,Draw(states[0].V,1,7.9f))>.05,look.Name+": moves");
            if(look.Design==OrbLooks.StarCloud){
                // At 14.286 and 16.667 seconds a part of its table moves on. Nothing may jump there.
                double Step(float t)=>Apart(Draw(states[0].V,1,t),Draw(states[0].V,1,t+.01f));
                double usual=Step(12.5f);
                Check(Step(14.281f)<usual*2 && Step(16.662f)<usual*2 && Step(100000f/7-.005f)<usual*3,$"the star cloud flows on where its table moves ({usual:0.000}, {Step(14.281f):0.000}, {Step(16.662f):0.000})");
            }
            if(look.Design==OrbLooks.Eye){
                float[] with(int i,float x){var v=(float[])states[0].V.Clone();v[i]=x;return v;}
                var left=Draw(with(8,-1),1);var right=Draw(with(8,1),1);var shut=Draw(with(7,1),1);
                Check(Middle(right)-Middle(left)>20,$"the eye follows the mouse ({Middle(left):0} to {Middle(right):0})");
                Check(Sum(shut)<Sum(idle!)*.55,"the eye closes when it blinks");
                sheet.Add(left);sheet.Add(shut);
            }
            Console.WriteLine($"{look.Name,-11} read {read,5} ms, one picture {each:0.0} ms");
            // Without waiting, and with another orb on the same device in between, the pictures are the same.
            using(var other=new Gpu(230,148,software)){
                float[] Of(int design)=>[7.3f,0,0,0,0,0,16*design,1,W,H,0,1,0,0,0,0,0,0,0,0];
                var elsewhere=new WriteableBitmap(230,148,96,96,PixelFormats.Pbgra32,null);
                var target=new WriteableBitmap(W,H,96,96,PixelFormats.Pbgra32,null);
                gpu.Begin(Of(look.Design));other.Render(elsewhere,Of((look.Design+1)%17));
                Check(gpu.Waiting==1,look.Name+": one picture on its way");
                var clock=Stopwatch.StartNew();bool came=false;
                while(!came && clock.ElapsedMilliseconds<5000){came=gpu.Collect(target);if(!came)Thread.Sleep(1);}
                var data=new byte[W*H*4];target.CopyPixels(data,W*4,0);
                Check(came && gpu.Waiting==0 && data.AsSpan().SequenceEqual(idle!),look.Name+": the same picture without waiting");
                Check(!gpu.Collect(target),look.Name+": nothing more to fetch");
                gpu.Begin(Of(look.Design));gpu.Begin(Of(look.Design));
                bool full=false;try{gpu.Begin(Of(look.Design));}catch(InvalidOperationException){full=true;}
                Check(full && gpu.Collect(target,true) && gpu.Waiting==0,look.Name+": never more than two on their way");
            }
            if(save!=null)Save(look.Id,sheet);
        }catch(Exception e){Check(false,look.Name+": "+e.GetType().Name+" "+e.Message.Split('\n')[0]);}
    }
}
static double Apart(byte[] a,byte[] b){long d=0;for(int i=0;i<a.Length;i++)d+=Math.Abs(a[i]-b[i]);return (double)d/a.Length;}
static double Sum(byte[] a){long d=0;for(int i=0;i<a.Length;i+=4)d+=a[i+1];return d;}
// Where the dark pupil's bright ring is, left to right.
static double Middle(byte[] a){double s=0,n=0;for(int y=H/3;y<H*2/3;y++)for(int x=0;x<W;x++){int i=(y*W+x)*4;double g=Math.Max(0,a[i+1]-110);s+=g*x;n+=g;}return n==0?0:s/n;}
void Save(string name,List<byte[]> sheet){
    Directory.CreateDirectory(save!);
    int n=sheet.Count,cols=5,rows=(n+cols-1)/cols;var all=new byte[W*cols*H*rows*4];
    for(int i=3;i<all.Length;i+=4)all[i]=255;
    for(int k=0;k<n;k++)for(int y=0;y<H;y++)Array.Copy(sheet[k],y*W*4,all,((k/cols*H+y)*W*cols+k%cols*W)*4,W*4);
    for(int i=3;i<all.Length;i+=4)all[i]=255;
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(BitmapSource.Create(W*cols,H*rows,96,96,PixelFormats.Bgra32,null,all,W*cols*4)));
    using var file=File.Create(Path.Combine(save!,"orb-"+name+".png"));png.Save(file);
}
