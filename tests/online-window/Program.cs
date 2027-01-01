using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Automation;

// No Windows references, real pixels, input, credentials, or transport.
namespace DrewOrbit {
    public static partial class Desktop {
        static int passed,copies;
        static void Assert(bool ok,string name){
            if(!ok)throw new Exception(name);
            Console.WriteLine("PASS "+name);passed++;
        }
        static async Task Main(){
            var normal=new AutomationElement{Name="Private messages"};
            var code=new AutomationElement{AutomationId="verificationCode"};
            var password=new AutomationElement{IsPassword=true};
            shared.Children=[normal];
            Task<string?> Take(bool display=false)=>SharedWindow(1,display,default);
            Assert(await Take()=="AQ==" && copies==1 && Graphics.Copies==0,"one fresh requested window only");
            shared.Children=[normal,password];
            Assert(await Take()==null && copies==1,"nonfocused password prevents capture");
            shared.Children=[code];
            Assert(await Take()==null && copies==1,"visible code field prevents capture");
            shared.Children=[normal,new(){IsPassword=true,IsOffscreen=true}];
            Assert(await Take()!=null && copies==2,"hidden credential field does not block ordinary content");
            shared.Children=[];
            Assert(await Take()==null && copies==2,"empty accessibility tree fails closed");
            shared.Children=[normal];during=()=>shared.Children=[code];
            Assert(await Take()==null && copies==3,"code field appearing during capture discards frame");
            shared.Children=[normal];during=()=>title="Changed";
            Assert(await Take()==null && copies==4,"changed target discards frame");
            during=null;DetailReader.Words="Verification code";
            Assert(await Take()==null && copies==5,"drawn verification label blocks release");
            DetailReader.Words="";
            Assert(await Take()==null,"unreadable picture fails closed");
            DetailReader.Words="Private mail and account overview";
            Assert(await Take()!=null,"private mail alone is eligible");
            other.Children=[password];
            Assert(await Take(true)==null && Graphics.Copies==0,"visible password elsewhere blocks whole display");
            Assert(await Take()!=null && Graphics.Copies==0,"other window is outside single-window scope");
            other.Children=[normal];
            Assert(await Take(true)=="Ag==" && Graphics.Copies==1 && masked.Contains(Bounds(3)),"explicit display captures once and masks assistant");
            during=()=>other.Children=[code];
            Assert(await Take(true)==null && Graphics.Copies==2,"late code in another window blocks display release");
            during=null;other.Children=[normal];guarded=true;
            Assert(await Take(true)==null && Graphics.Copies==2,"uninspectable protected window prevents display capture");
            guarded=false;browser=true;
            Assert(await Take()==null,"browser chrome alone cannot verify page");
            shared.Children=[new(){ControlType=ControlType.Document},normal];
            Assert(await Take()!=null,"browser with accessible document can share");
            browser=false;shared.Failure=true;
            Assert(await Take()==null,"provider exception blocks release");
            Assert(await SharedWindow(0,true,default)==null,"missing target never broadens scope");
            using var canceled=new CancellationTokenSource();canceled.Cancel();
            try{await SharedWindow(1,false,canceled.Token);throw new Exception("ignored cancellation");}
            catch(OperationCanceledException){Assert(true,"cancellation propagated");}
            Console.WriteLine($"{passed} passed");
        }

        internal static Action? during;
        internal static AutomationElement shared=new(),other=new();
        static readonly object ownerGate=new();
        static string title="Private mail";
        static Rectangle[] masked=[];
        record Monitor(Rectangle Bounds);
        static Monitor[] Monitors()=>[new(new(0,0,800,600)),new(new(800,0,800,600))];
        static Monitor Dominant(Monitor[] layout,Rectangle bounds)=>layout[0];
        static Rectangle Bounds(nint h)=>new((int)h*100,100,90,90);
        static bool GetWindowRect(nint h,out Rectangle r){r=Bounds(h);return true;}
        static bool Viewable(nint h)=>h is 1 or 2;
        static bool browser,guarded;
        static bool Browser(nint h)=>browser;
        static string Name(nint h)=>title;
        static uint Check(nint h,bool reading)=>999999;
        static nint[] WindowsInOrder()=>[3,1,2];
        static bool IsWindowVisible(nint h)=>true;
        static bool IsIconic(nint h)=>false;
        static int DwmGetWindowAttribute(nint h,int attr,out int cloaked,int size){cloaked=0;return 0;}
        static ScreenMask.Pane Pane(nint h)=>new(Bounds(h),guarded && h==2,[Bounds(h)]);
        static nint GetShellWindow()=>0;
        static string AutomationClass(nint h)=>"Example";
        static void Blacken(Graphics g,Rectangle[] parts)=>masked=parts;
        record Snapshot(nint Window,uint Process,string Title,Rectangle Area,string Image);
        static Snapshot CaptureMoment(nint h){
            copies++;var before=new Snapshot(h,Check(h,true),title,Bounds(h),"AQ==");during?.Invoke();return before;
        }
        static bool Current(Snapshot s)=>s.Title==title;
        static uint GetWindowThreadProcessId(nint h,out uint pid){pid=h==3?(uint)Environment.ProcessId:999999;return 1;}
        struct FocusInfo{public int Size;public nint Focus;}
        static bool GetGUIThreadInfo(uint t,ref FocusInfo info){info.Focus=0;return false;}
        static nint GetAncestor(nint h,int flag)=>h;
        static nint GetForegroundWindow()=>1;
        static bool InWindow(nint h,AutomationElement field)=>true;
    }
    static class DetailReader{
        internal static string Words="Mail";
        internal record Result(string Text);
        internal static Task<Result> Read(Bitmap bitmap,string label,CancellationToken ct)=>Task.FromResult(new Result(Words));
    }
    static class OwnOverlay{internal static IDisposable LeaveOut()=>new MemoryStream();}
    static class HiddenCover{internal static void Settle(){}}
    static class ScreenSecrets{internal static readonly Regex Name=new("password|verification code",RegexOptions.IgnoreCase);}
}
namespace System.Drawing {
    sealed class Bitmap:IDisposable{
        internal Bitmap(Stream s){}
        internal Bitmap(int w,int h,object format){}
        internal void Save(Stream s,object format)=>s.WriteByte(2);
        public void Dispose(){}
    }
    sealed class Graphics:IDisposable{
        internal static int Copies;
        internal static Graphics FromImage(Bitmap b)=>new();
        internal void CopyFromScreen(Point source,Point dest,Size size){
            if(source!=Point.Empty || size!=new Size(800,600))throw new Exception("wrong monitor");
            Copies++;DrewOrbit.Desktop.during?.Invoke();
        }
        public void Dispose(){}
    }
}
namespace System.Drawing.Imaging{
    static class ImageFormat{internal static object Jpeg=>new();}
    static class PixelFormat{internal static object Format24bppRgb=>new();}
}
namespace System.Windows.Automation {
    enum TreeScope{Children,Descendants}
    enum ControlType{Edit,ComboBox,Spinner,Document,Group}
    class Condition{internal static Condition TrueCondition=>new();}
    class PropertyCondition:Condition{internal PropertyCondition(object prop,object value){}}
    class OrCondition:Condition{internal OrCondition(params Condition[] filters){}}
    class ElementNotAvailableException:Exception;
    class TreeWalker{
        internal static TreeWalker ControlViewWalker=>new();
        internal AutomationElement? GetParent(AutomationElement field)=>null;
    }
    class AutomationElement {
        internal static object HasKeyboardFocusProperty=>new();
        internal static object ControlTypeProperty=>new();
        internal static object IsPasswordProperty=>new();
        internal static AutomationElement? FocusedElement=>null;
        internal static AutomationElement FromHandle(nint h)=>h==1?DrewOrbit.Desktop.shared:DrewOrbit.Desktop.other;
        internal AutomationElement Current=>this;
        internal AutomationElement? LabeledBy=>null;
        internal AutomationElement[] Children=[];
        internal bool IsPassword,IsOffscreen,Failure,IsEnabled=true;
        internal string Name="",AutomationId="",HelpText="";
        internal ControlType ControlType=ControlType.Edit;
        internal AutomationElement? FindFirst(TreeScope scope,Condition where)=>Children.FirstOrDefault();
        internal AutomationElement[] FindAll(TreeScope scope,Condition where)=>Failure?throw new ElementNotAvailableException():Children;
    }
}
