using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using WF=System.Windows.Forms;

namespace DrewOrbit;

// Copied into a test build by IconPress.ps1. The window is made up and draws its icons itself, so Windows knows no names for them.
// The AI model is made up too: every icon has its own colour, and MadeUpModel looks for that colour in the picture it is given.
// So the way from the picture to the pressed pixel is real, and what a real model would recognize is not tested here.
static class IconPress{
    internal static readonly (string Name,Color Ink)[] Inks=[("moon",Color.FromArgb(200,30,30)),("bug",Color.FromArgb(20,150,40)),("star",Color.FromArgb(30,60,210)),
        ("trash can",Color.FromArgb(200,30,200)),("flag",Color.FromArgb(0,160,170)),("house",Color.FromArgb(120,70,20)),("gear",Color.FromArgb(230,130,0))];
    static readonly string Out=Environment.GetEnvironmentVariable("ICON_PRESS_OUT")!;
    static string Orders=>Path.Combine(Out,"orders.txt");
    static string Heard=>Path.Combine(Out,"heard.txt");
    static readonly bool Wide=Environment.GetEnvironmentVariable("ICON_PRESS_WIDE")=="1";
    static int failed;
    internal static void Check(bool ok,string what,string seen=""){if(!ok)failed++;Console.WriteLine((ok?"PASS ":"FAIL ")+what+(seen==""?"":" · "+seen));}
    static string[] Lines(string file){try{return File.ReadAllLines(file);}catch(IOException){return [];}}
    static bool Until(Func<bool> done,int limit){for(var t=Stopwatch.StartNew();t.ElapsedMilliseconds<limit;Thread.Sleep(20))if(done())return true;return done();}
    internal static void Order(string what){int n=Lines(Heard).Count(l=>l=="did "+what);File.AppendAllText(Orders,what+"\n");if(!Until(()=>Lines(Heard).Count(l=>l=="did "+what)>n,4000))throw new Exception("The made-up window didn't "+what);Thread.Sleep(150);}
    internal static Point Where=>Lines(Heard).LastOrDefault(l=>l.StartsWith("at "))?.Split(' ') is [_,var x,var y]?new(int.Parse(x),int.Parse(y)):default;
    internal static string[] Pressed()=>Lines(Heard).Where(l=>l.StartsWith("press ")).Select(l=>l[6..]).ToArray();

    [STAThread]
    static int Main(string[] args){
        if(args is ["window"]){WF.Application.Run(new Drawn(Orders,Heard));return 0;}
        try{
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            SystemParametersInfo(0x2001,0,0,0); // Lets this test bring its window forward.
            if(args is ["hints",..])return RealHints.Run(args[1..]);
            if(args.Contains("--verify-typed-paint")){Popup.RunIconRequests();Console.WriteLine(failed==0?"PASS icon requests":"FAIL "+failed+" checks");return failed==0?0:1;}
            using var app=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"window"){UseShellExecute=false})!;
            try{Task.Run(()=>Run(app)).GetAwaiter().GetResult();}finally{app.Kill();}
        }catch(Exception e){failed++;Console.WriteLine("FAIL "+e);}
        Console.WriteLine(failed==0?"PASS icon press":"FAIL "+failed+" checks");
        return failed==0?0:1;
    }
    static async Task Part(string name,Func<Task> work){try{await work();}catch(Exception e){Check(false,name,e.GetType().Name+": "+e.Message);}}
    static async Task Run(Process app){
        if(!Until(()=>{app.Refresh();return app.MainWindowHandle!=0;},20000))throw new Exception("no window");
        nint h=app.MainWindowHandle;Thread.Sleep(600);
        void Front(){for(int i=0;i<10 && Desktop.Target(0)!=h;i++){try{Desktop.FrontForTest(h);}catch(InvalidOperationException){}Thread.Sleep(100);}}
        Front();Check(Desktop.Target(0)==h,"The made-up window is in front");
        if(Wide){using var all=new Bitmap(new MemoryStream(Convert.FromBase64String(Operator.Capture(h,true))));Check(SpotFinder.Parts(all.Width,all.Height).Length>1,"The window is wide enough to be shown in parts",all.Size.ToString());}
        var brain=(Brain)RuntimeHelpers.GetUninitializedObject(typeof(Brain));
        async Task<Proposal?> Find(string goal){Front();SmallIcon.Forget();Desktop.InspectFor(h,goal,out var seen);return await SmallIcon.Find(brain,h,goal,Operator.Capture(h),seen,default);}
        async Task<string> Press(Proposal plan,string goal,Action? between=null){
            var spot=await Desktop.ReadSpot(h,plan.X,plan.Y,goal,default);
            if(spot.Problem!=null)return "refused: "+spot.Problem;
            if(!Desktop.StillShows(plan.Image!,spot))return "changed";
            between?.Invoke();
            try{Desktop.ClickSpot(h,spot,default,()=>{});}catch(InvalidOperationException e){return "stopped: "+e.Message;}
            Thread.Sleep(120);return "pressed";
        }
        foreach(string name in new[]{"moon","bug","flag","house","gear"})await Part(name,async()=>{
            string goal=$"click the {name} icon";int before=Pressed().Length;
            var clock=Stopwatch.StartNew();var plan=await Find(goal);long found=clock.ElapsedMilliseconds;
            if(plan is not {Action:"click",Sure:true}){Check(false,"Found the "+name,plan?.ToString()??"nothing");return;}
            clock.Restart();string how=await Press(plan,goal);
            Check(how=="pressed" && Pressed().Skip(before).SequenceEqual([name]),$"The {name} is found and pressed once",$"{how}, heard: {string.Join(",",Pressed().Skip(before))}, {found} ms to find without the model, {clock.ElapsedMilliseconds} ms to press");
        });
        await Part("Where the mouse is",()=>{
            WF.Cursor.Position=new Point(30,30);return Task.CompletedTask;});
        await Part("Twins",async()=>{var plan=await Find("click the star icon");Check(plan is {Action:"click",Sure:false,Seen:"star icon"},"Two stars: it asks",plan?.Action+" sure "+plan?.Sure);});
        await Part("Lasting",async()=>{var plan=await Find("click the trash can icon");Check(plan is null or {Sure:false},"The trash can is never pressed without a question",plan==null?"goes the ordinary way":"asks");});
        await Part("Missing",async()=>{var plan=await Find("click the rocket icon");Check(plan is {Action:"stop"},"An icon that isn't there is not pressed",plan?.Value??"");});
        await Part("Mixed up",async()=>{
            string goal="click the moon icon";int before=Pressed().Length;MadeUpModel.Mixes=("moon","gear");
            try{var plan=await Find(goal);string how=plan is {Action:"click"}?await Press(plan,goal):plan?.Value??"nothing";
                Check(how=="pressed" && Pressed().Skip(before).SequenceEqual(["moon"]),"It pointed at the gear first, saw that it is no moon, and found the moon with a second guess",how);}
            finally{MadeUpModel.Mixes=null;}});
        await Part("Changed before",async()=>{
            string goal="click the moon icon";int before=Pressed().Length;var plan=(await Find(goal))!;Order("swap");
            string how=await Press(plan,goal);Check(how=="changed" && Pressed().Length==before,"Another icon took its place while it was judged: nothing pressed",how);Order("swap");});
        await Part("Changed late",async()=>{
            string goal="click the moon icon";int before=Pressed().Length;var plan=(await Find(goal))!;
            string how=await Press(plan,goal,()=>Order("swap"));Check(how.StartsWith("stopped") && Pressed().Length==before,"Another icon took its place right before the press: nothing pressed",how);Order("swap");});
        await Part("Covered",async()=>{
            string goal="click the moon icon";int before=Pressed().Length;var plan=(await Find(goal))!;
            string how=await Press(plan,goal,()=>Order("cover"));Check(how.StartsWith("stopped") && Pressed().Length==before,"Another window lies over the icon: nothing pressed",how);Order("uncover");});
        await Part("Beside a risky word",async()=>{
            Order("risky");string goal="click the moon icon";int before=Pressed().Length;var plan=(await Find(goal))!;
            string how=await Press(plan,goal);Check(how.StartsWith("refused") && Pressed().Length==before,"The word Delete beside the icon: nothing pressed",how);Order("calm");});
        await Part("Another model",async()=>{
            var model=typeof(Brain).GetProperty(nameof(Brain.ActiveModel))!;string goal="click the moon icon";Front();
            Desktop.InspectFor(h,goal,out var seen);string image=Operator.Capture(h);SmallIcon.Forget();
            async Task<int> Asks(string name){model.SetValue(brain,name);int n=MadeUpModel.Asked;await SmallIcon.Find(brain,h,goal,image,seen,default);return MadeUpModel.Asked-n;}
            int first=await Asks("4B"),same=await Asks("4B"),other=await Asks("8B"),none=await Asks("");
            Check(first>0 && same==0 && other==first && none>=first, // Without a model even the same question within one search is asked again.
               "The same picture is asked again when another model is loaded, or none",$"{first}, {same}, {other}, {none} questions");SmallIcon.Forget();});
        await Part("Words that change during the glide",async()=>{
            string goal="click the moon icon";int before=Pressed().Length;var plan=(await Find(goal))!;string how;
            // Right after the second reading, and too far away for the small patch around the icon.
            Took.Listener=step=>{if(step=="spot read again")Order("late");};
            try{how=await Press(plan,goal);}finally{Took.Listener=null;}
            Check(how.StartsWith("stopped") && Pressed().Length==before,"The word Password shows up beside it while the arrow is on its way: nothing pressed",how);Order("early");});
        await Part("Other words that change during the glide",async()=>{
            string goal="click the moon icon";int before=Pressed().Length;var plan=(await Find(goal))!;string how;var steps=new List<string>();
            Took.Listener=step=>{steps.Add(step);if(step=="spot read again")Order("news");};
            try{how=await Press(plan,goal);}finally{Took.Listener=null;}
            Check(how=="pressed" && steps.Contains("read once more") && Pressed().Skip(before).SequenceEqual(["moon"]),"Harmless words change on the way: read once more, then pressed",how);Order("early");});
        await Part("Again",async()=>{
            string goal="click the moon icon";int before=Pressed().Length;WF.Cursor.Position=new Point(40,40);var plan=(await Find(goal))!;string how=await Press(plan,goal);
            Check(how=="pressed" && Pressed().Skip(before).SequenceEqual(["moon"]),"Afterwards the same icon is pressed again",how);
            Check(Math.Abs(WF.Cursor.Position.X-40)<=1 && Math.Abs(WF.Cursor.Position.Y-40)<=1,"The mouse is back where it was",WF.Cursor.Position.ToString());});
    }
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);

    sealed class Drawn:WF.Form{
        readonly string orders,heard;readonly WF.Form cover=new(){FormBorderStyle=WF.FormBorderStyle.None,TopMost=true,ShowInTaskbar=false,StartPosition=WF.FormStartPosition.Manual,BackColor=Color.Beige};
        readonly WF.ToolTip tip=new(){InitialDelay=400,ReshowDelay=300};
        static readonly bool Timed=Environment.GetEnvironmentVariable("ICON_SPEED")=="1";
        static readonly Rectangle Library=new(700,560,70,24);
        bool swapped,risky,open;string aside="";int done;
        (string Name,Rectangle Box)[] Icons=>[(swapped?"house":"moon",new(612,84,20,20)),("bug",new(644,84,20,20)),("flag",new(676,84,20,20)),(swapped?"moon":"house",new(12,300,20,20)),
            ("gear",new(ClientSize.Width-34,ClientSize.Height-34,20,20)),("star",new(300,420,20,20)),("star",new(Wide?ClientSize.Width-300:300,460,20,20)),("star",new(300,500,20,20)),("trash can",new(900,84,20,20))];
        internal Drawn(string orders,string heard){
            this.orders=orders;this.heard=heard;Text="Made-up drawing";StartPosition=WF.FormStartPosition.Manual;var area=WF.Screen.PrimaryScreen!.WorkingArea;
            Bounds=Wide?area:new(area.X+60,area.Y+60,Math.Min(1700,area.Width-90),Math.Min(900,area.Height-90));BackColor=Color.WhiteSmoke;DoubleBuffered=true;ResizeRedraw=true;
            MouseMove+=(_,e)=>{string says=Icons.FirstOrDefault(i=>i.Box.Contains(e.Location)).Name switch{"flag" => "Flag Tool: Marks a place","bug" => "Delete layer","house" => "Build house","" or null => "",var other=>"Some tool"};if(says!=tip.GetToolTip(this))tip.SetToolTip(this,says);};
            if(Timed)foreach(var (says,i) in new[]{"Preview","Bold","Export","Zoom level"}.Select((s,i)=>(s,i))){
                var button=new WF.Button{Text=says,Bounds=new(60+i*130,180,120,32)};button.Click+=(_,_)=>{Say("press "+says.ToLowerInvariant());open=!open;Invalidate();};Controls.Add(button);
            }
            var timer=new WF.Timer{Interval=40,Enabled=true};timer.Tick+=(_,_)=>Listen();
        }
        void Say(string text){
            // The test may be reading the file in that moment.
            for(int i=0;;i++)try{File.AppendAllText(heard,text+"\n");return;}catch(IOException) when(i<20){Thread.Sleep(10);}
        }
        void Listen(){
            foreach(string line in Lines(orders).Skip(done).ToArray()){
                done++;
                if(line=="swap")swapped=!swapped;if(line=="risky")risky=true;if(line=="calm")risky=false;if(line is "late" or "news" or "early")aside=line=="late"?"Password":line=="news"?"Holiday":"";
                if(line=="cover"){cover.Bounds=RectangleToScreen(new(580,60,160,80));cover.Show(this);}
                if(line=="uncover")cover.Hide();
                Refresh();Say("did "+line);
            }
        }
        protected override void OnPaint(WF.PaintEventArgs e){
            var g=e.Graphics;g.Clear(BackColor);using var line=new Pen(Color.Silver);g.DrawRectangle(line,40,60,ClientSize.Width-90,64);
            foreach(var (name,box) in Icons){using var ink=new SolidBrush(Inks.First(i=>i.Name==name).Ink);g.FillEllipse(ink,box);g.FillRectangle(Brushes.White,box.X+8,box.Y+8,4,4);}
            if(open)g.FillRectangle(Brushes.LightSteelBlue,500,250,300,200); // What an icon opens, so a press can be seen.
            // Rows with a word, so that one of several can be picked by what stands beside it.
            for(int i=0;i<3;i++)g.DrawString(new[]{"Report","Letter","Invoice"}[i],new Font("Segoe UI",11),Brushes.Black,120,420+i*40);
            if(Timed)g.DrawString("Library",new Font("Segoe UI",11),Brushes.Black,Library.Location);
            if(aside!="")g.DrawString(aside,new Font("Segoe UI",11),Brushes.Black,430,82);
            if(risky)g.DrawString("Delete",new Font("Segoe UI",11),Brushes.Black,566-14,82);
        }
        protected override void OnMouseDown(WF.MouseEventArgs e){var (on,at)=Icons.FirstOrDefault(i=>i.Box.Contains(e.Location));if(on==null && Timed && Library.Contains(e.Location))on="library";Say($"at {at.X} {at.Y}\npress {on??"nothing"}");if(on!=null){open=!open;Invalidate();}}
    }
}
static class MadeUpModel{
    internal static bool Odd; // Its own name for the icon doesn't fit what was asked.
    internal static string? Says; // What it calls every icon, when a test sets it.
    internal static (string Asked,string First)? Mixes; // It takes one icon for another as long as it sees that other one.
    static Color? Ink(string text)=>IconPress.Inks.Where(i=>text.Contains(i.Name,StringComparison.OrdinalIgnoreCase)).Select(i=>(Color?)i.Ink).FirstOrDefault();
    static bool Near(Color a,Color b)=>Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)<48;
    static readonly Dictionary<string,string> known=[];
    // For the time measurement every answer takes as long as on a graphics card, about: 300 ms with a picture, 120 without.
    internal static int Asked;
    internal static async Task<string> Answer(string question,string? picture,string grammar){
        Interlocked.Increment(ref Asked);
        if(Environment.GetEnvironmentVariable("ICON_SPEED")!="1")return await Look(question,picture,grammar);
        string key=question+grammar+picture;string? answer;lock(known)known.TryGetValue(key,out answer);
        if(answer==null){answer=await Task.Run(()=>Look(question,picture,grammar));lock(known)known[key]=answer;}
        await Task.Delay(picture==null?120:300);return answer;
    }
    static Task<string> Look(string question,string? picture,string grammar){
        if(picture==null)return Task.FromResult(grammar==SmallIcon.YesNo?(Odd?"no":Says!=null || IconPress.Inks.Any(i=>Regex.Matches(question,Regex.Escape(i.Name)).Count>1)?"yes":"no"):"none");
        using var bytes=new MemoryStream(Convert.FromBase64String(picture));using var all=new Bitmap(bytes);
        if(grammar.Contains("point_2d")){
            if(Mixes is {} mix && question.Contains(mix.Asked) && Look(question.Replace(mix.Asked,mix.First),picture,grammar).Result is var wrong && wrong!="none")return Task.FromResult(wrong);
            if(Ink(question) is not {} ink)return Task.FromResult("none");
            // The topmost blob of that colour, as a model would name one of several.
            var points=new List<Point>();
            for(int y=0;y<all.Height;y++)for(int x=0;x<all.Width;x++)if(Near(all.GetPixel(x,y),ink))points.Add(new(x,y));
            if(points.Count<20)return Task.FromResult("none");
            // Single stray pixels of that colour, such as the edge of another icon, don't count.
            double reach=Math.Max(26,all.Width/30d);List<Point> blob=[];
            foreach(var first in points){blob=points.Where(p=>Math.Abs(p.X-first.X)<reach && p.Y-first.Y>=0 && p.Y-first.Y<reach).ToList();if(blob.Count>=60)break;}
            if(blob.Count<60)return Task.FromResult("none");
            return Task.FromResult($"{{\"point_2d\": [{(int)Math.Round(blob.Average(p=>p.X)*1000/(all.Width-1))}, {(int)Math.Round(blob.Average(p=>p.Y)*1000/(all.Height-1))}]}}");
        }
        if(Says!=null)return Task.FromResult(Says);
        var most=IconPress.Inks.Select(i=>{int n=0;for(int y=0;y<all.Height;y+=3)for(int x=0;x<all.Width;x+=3)if(Near(all.GetPixel(x,y),i.Ink))n++;return (i.Name,n);}).MaxBy(i=>i.n);
        return Task.FromResult(most.n>20?most.Name+" icon":"Blank");
    }
}
public static partial class Desktop{internal static void FrontForTest(IntPtr h)=>Focus(h);internal static System.Drawing.Rectangle BoundsForTest(IntPtr h)=>Bounds(h);}
