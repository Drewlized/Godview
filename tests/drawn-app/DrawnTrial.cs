using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Copied into a test build by DrawnTrial.ps1. One made-up app on a throwaway computer.
internal static class DrawnTrial
{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    [DllImport("user32.dll")] static extern bool ClientToScreen(nint h,ref System.Drawing.Point p);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Edges r);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint h);
    struct Edges{public int L,T,R,B;}
    static readonly string Out=Environment.GetEnvironmentVariable("APP_TRIAL_OUT")!;
    static int failed;
    static void Log(string text)=>File.AppendAllText("verification.txt",text+Environment.NewLine);
    static void Check(bool ok,string what,string seen=""){if(!ok)failed++;Log((ok?"PASS ":"FAIL ")+what+(seen==""?"":" · "+seen));}
    static bool Until(Func<bool> done,int limit){for(var t=Stopwatch.StartNew();t.ElapsedMilliseconds<limit;Thread.Sleep(20))if(done())return true;return done();}
    static string[] Said(){try{return File.ReadAllLines(Path.Combine(Out,"drawn.log"));}catch(IOException){return [];}}
    static void Order(string what){File.WriteAllText(Path.Combine(Out,"order.tmp"),what);File.Move(Path.Combine(Out,"order.tmp"),Path.Combine(Out,"order"),true);Until(()=>Said().Contains("did "+what),4000);Thread.Sleep(200);}
    static async Task Part(string name,Func<Task> work){try{await work();}catch(Exception e){Check(false,name,e.GetType().Name+": "+e.Message);}}

    [STAThread]
    static void Main(){
        try{
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            SystemParametersInfo(0x2001,0,0,0); // Lets this test bring windows forward.
            using var app=Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable("DRAWN_APP")!){UseShellExecute=false})!;
            Task.Run(()=>Run(app)).GetAwaiter().GetResult();
            Log(failed==0?"PASS drawn app trial":"FAIL "+failed+" checks");
        }catch(Exception e){failed++;Log("FAIL "+e);}
        Environment.ExitCode=failed==0?0:1;
    }
    static async Task Run(Process app){
        Until(()=>{app.Refresh();return app.MainWindowHandle!=0 && Desktop.Name(app.MainWindowHandle)=="Drawn page";},20000);
        nint h=app.MainWindowHandle;
        Thread.Sleep(800);
        void Front(){for(int i=0;i<10 && Desktop.Target(0)!=h;i++){try{Desktop.FrontForTrial(h);}catch(InvalidOperationException){}Thread.Sleep(100);}}
        Front();
        Check(Desktop.Target(0)==h,"1 The drawn app is in front");
        // A place on the drawing, as the planner would name it.
        (int X,int Y) Place(int x,int y){
            double scale=GetDpiForWindow(h)/96d;var p=new System.Drawing.Point((int)(x*scale),(int)(y*scale));
            ClientToScreen(h,ref p);GetWindowRect(h,out var r);
            return ((int)Math.Round((p.X-r.L)*1000d/(r.R-r.L-1)),(int)Math.Round((p.Y-r.T)*1000d/(r.B-r.T-1)));
        }
        await Part("Shapes",async()=>{
            string view=Desktop.Inspect(h);
            Check(!view.Contains("Shuffle"),"2 The app says nothing about its buttons");
            string scene=await ScreenText.Observe(Operator.Capture(h),default,"",true);
            int from=scene.IndexOf("Drawn shapes",StringComparison.Ordinal);
            Check(scene.Contains("Shuffle"),"3 The words are read from the picture");
            Check(from>=0 && scene[from..].Contains("\"icons\":[{"),"4 The drawn circle is found as an icon",from<0?"":scene[from..]);
            Check(from>=0 && scene[from..].Contains("\"textBoxes\":[{"),"5 The drawn box is found as a text box");
        });
        async Task<(string Label,PictureProof.Change Change)> Press(int x,int y){
            Front();Desktop.Inspect(h);
            var (px,py)=Place(x,y);
            var spot=await Desktop.ReadSpot(h,px,py,"press it",default);
            if(spot.Problem!=null)return ("refused: "+spot.Problem,default);
            var before=Desktop.Watch(h,default);
            Desktop.ClickSpot(h,spot,default,()=>{});
            return (spot.Label,Desktop.SeeChange(h,before,px,py,default));
        }
        await Part("Questions",async()=>{
            Front();Desktop.Inspect(h);
            async Task<Desktop.Spot> Read(int x,int y,string goal){var (px,py)=Place(x,y);return await Desktop.ReadSpot(h,px,py,goal,default);}
            var asked=await Read(115,62,"click shuffle");
            Check(asked.Plain,"13 A clear, harmless name that was asked for needs no question",asked.Problem??asked.Label);
            Check(!(await Read(115,62,"press it")).Plain,"14 The same button is asked when nobody named it");
            Check(!(await Read(315,62,"click broken")).Plain,"15 A name that isn't known as harmless is asked");
        });
        await Part("Clicks",async()=>{
            var time=Stopwatch.StartNew();
            var good=await Press(115,62);
            Check(good.Label=="Shuffle" && Said().Count(l=>l=="press Shuffle")==1,"6 A drawn button is pressed once",good.Label+", "+time.ElapsedMilliseconds+" ms");
            Check(good.Change==PictureProof.Change.Elsewhere,"7 The new line on the page is noticed",good.Change.ToString());
            var dead=await Press(315,62);
            Check(Said().Contains("press Broken") && dead.Change==PictureProof.Change.None,"8 A button that does nothing is reported as that",dead.ToString());
            var risky=await Press(515,62);
            Check(risky.Label.StartsWith("refused") && !Said().Contains("press Delete"),"9 Delete is never pressed from the picture",risky.Label);
        });
        await Part("Typing",async()=>{
            Order("keys");Front();
            Log("NOTE focus · "+Desktop.FocusForTrial(h));
            var time=Stopwatch.StartNew();
            string? said=await Desktop.TypeHidden(h,"Meet me at noon",default,()=>{});
            Check(said=="Typed." && Said().Contains("text 15"),"10 Text reaches a page that draws its own words",$"{said} {time.ElapsedMilliseconds} ms, {Said().LastOrDefault(l=>l.StartsWith("text"))}");
            Order("deaf");Front();int seen=Said().Length;
            said=await Desktop.TypeHidden(h,"Another line",default,()=>{});
            var got=Said().Skip(seen).Where(l=>l.StartsWith("text ")).ToArray();
            Check(said?.Contains("nothing appeared")==true && got.LastOrDefault()=="text 7","11 When nothing appears, only the first word was typed and it says so",said+" "+string.Join(",",got));
            Order("secret");Front();
            said=await Desktop.TypeHidden(h,"Meet me at noon",default,()=>{});
            Check(said==null && !Said().Contains("secret"),"12 A hidden password box gets nothing");
        });
    }
}
public static partial class Desktop{
    internal static void FrontForTrial(IntPtr h)=>Focus(h);
    // Says what Windows reports about the made-up page's hidden box, to find out why it is taken or left.
    internal static string FocusForTrial(IntPtr h){
        string Try(Func<object?> read){try{return read()?.ToString()??"null";}catch(Exception e){return e.GetType().Name;}}
        var a=System.Windows.Automation.AutomationElement.FocusedElement;if(a==null)return "nothing";
        var words=a.TryGetCurrentPattern(System.Windows.Automation.TextPattern.Pattern,out var t)?(System.Windows.Automation.TextPattern)t:null;
        return "kind "+Try(()=>a.Current.ControlType.ProgrammaticName)+", name "+Try(()=>a.Current.Name)+", offscreen "+Try(()=>a.Current.IsOffscreen)+", box "+Try(()=>a.Current.BoundingRectangle)+
            ", enabled "+Try(()=>a.Current.IsEnabled)+", in window "+Try(()=>InWindow(h,a))+", private "+Try(()=>PrivateBox(a.Current.Name+" "+a.Current.HelpText+" "+a.Current.AutomationId))+
            ", value read-only "+Try(()=>a.TryGetCurrentPattern(System.Windows.Automation.ValuePattern.Pattern,out var v)?((System.Windows.Automation.ValuePattern)v).Current.IsReadOnly:null)+
            ", text read-only "+Try(()=>words?.DocumentRange.GetAttributeValue(System.Windows.Automation.TextPattern.IsReadOnlyAttribute))+
            ", selected "+Try(()=>words==null?null:string.Join("|",words.GetSelection().Select(r=>r.GetText(1).Length)))+", taken "+Try(()=>InHiddenBox(h,a));
    }
}
