// A page of boxes behind the same calls the app makes. No Windows, browser or screen.
// FromPoint answers like Chromium: the last result first, the truth from the next call on.
namespace System.Windows{
public readonly record struct Point(double X,double Y);
public readonly record struct Rect(double Left,double Top,double Width,double Height){
    public double Right=>Left+Width;public double Bottom=>Top+Height;public bool IsEmpty=>Width<=0;
    public bool Contains(double x,double y)=>x>=Left&&x<=Right&&y>=Top&&y<=Bottom;}
}
namespace System.Windows.Automation{
using DrewOrbit;
public enum ControlType{Button,Hyperlink,Text,Image,Document,Group,Pane,MenuItem,MenuBar,Window,ComboBox,SplitButton,CheckBox,RadioButton,Edit,TabItem,ListItem,Custom,Menu}
public enum TreeScope{Descendants}
public class ElementNotAvailableException:Exception{}
public class Condition{public static Condition TrueCondition=new();} public class PropertyCondition(object id,object value):Condition{public object Id=id,Value=value;} public class AndCondition(params Condition[] all):Condition{public Condition[] All=all;}
public class InvokePattern{public static object Pattern=new();}
public static class Automation{public static bool Compare(AutomationElement? a,AutomationElement? b)=>ReferenceEquals(a,b);}
public class AutomationElement{
    public static object IsDialogProperty=new(),IsOffscreenProperty=new(),ControlTypeProperty=new(),NameProperty=new();
    public AutomationElement Current=>this;
    public string FrameworkId="Chrome";public Rect[] Gaps=[];public string Name="",HelpText="",Url="",ClassName="";public int ProcessId;public bool IsEnabled=true,IsOffscreen,IsPassword,IsKeyboardFocusable,Dialog,Solid,PassThrough,Hidden,NoInvoke;public int Z;
    public ControlType ControlType=ControlType.Group;public Rect BoundingRectangle;
    public AutomationElement? Up;public List<AutomationElement> Kids=new();
    readonly int id=++count;static int count;
    public int[] GetRuntimeId()=>[id];
    public AutomationElement Add(AutomationElement kid){kid.Up=this;Kids.Add(kid);return this;}
    public bool TryGetCurrentPattern(object p,out object v){v=this;return !NoInvoke;}
    // Only asked in a program with a toolbar window of its own. A page never gets there.
    public int NativeWindowHandle;public static AutomationElement FromHandle(nint h)=>Desktop.Page;public IEnumerable<AutomationElement> FindAll(TreeScope s,Condition c)=>All().Skip(1);public bool TryGetClickablePoint(out Point p){p=default;return false;}
    public AutomationElement? FindFirst(TreeScope s,Condition c)=>All().Skip(1).FirstOrDefault(x=>x.Dialog&&!x.IsOffscreen);
    public IEnumerable<AutomationElement> All()=>Kids.SelectMany(k=>k.All()).Prepend(this);
    internal static AutomationElement? Truth(double x,double y){
        AutomationElement? top=null;
        foreach(var e in Desktop.Page.All())if(!e.PassThrough&&!e.Gaps.Any(g=>g.Contains(x,y))&&!e.IsOffscreen&&e.BoundingRectangle.Contains(x,y)&&(top==null||e.Z>=top.Z))top=e;
        while(top is {Hidden:true})top=top.Up; // Left out of the tree: the browser answers with a container.
        return top;
    }
    // The guess knows only the boxes. It sees no gap between two lines.
    static AutomationElement? Guess(double x,double y)=>Desktop.Page.All().Where(e=>!e.IsOffscreen&&e.BoundingRectangle.Contains(x,y)).LastOrDefault();
    internal static bool Guessing;
    static AutomationElement? last;
    public static int Asked;
    public static void Settle(AutomationElement? e)=>last=e;
    public static AutomationElement? FromPoint(Point p){
        Asked++;
        var answer=last!=null&&last.BoundingRectangle.Contains(p.X,p.Y)?last:Guessing?Guess(p.X,p.Y):Truth(p.X,p.Y);
        last=Truth(p.X,p.Y);
        Desktop.OnAsk?.Invoke(Asked);
        return answer;
    }
}
public class TreeWalker{public static TreeWalker RawViewWalker=new(),ControlViewWalker=RawViewWalker;
    public AutomationElement? GetParent(AutomationElement e)=>e.Up;
    public AutomationElement? GetFirstChild(AutomationElement e)=>e.Kids.FirstOrDefault(k=>!k.Hidden);
    public AutomationElement? GetNextSibling(AutomationElement e)=>e.Up?.Kids.SkipWhile(k=>k!=e).Skip(1).FirstOrDefault(k=>!k.Hidden);}
}
namespace System.Drawing.Imaging{public enum PixelFormat{Format24bppRgb} public enum ImageLockMode{ReadOnly} public class BitmapData{public nint Scan0;public int Stride;}}
namespace System.Drawing{
using System.Drawing.Imaging;using DrewOrbit;using System.Windows.Automation;
public sealed class Bitmap(int w,int h,PixelFormat f):IDisposable{
    public static int Open;public int Width=w,Height=h;public Size Size=new(w,h);public string Words="";nint memory=New();static nint New(){Open++;return 0;}
    public BitmapData LockBits(Rectangle r,ImageLockMode m,PixelFormat p){memory=Runtime.InteropServices.Marshal.AllocHGlobal(Width*3*Height);
        Runtime.InteropServices.Marshal.Copy(Enumerable.Repeat((byte)Words.Sum(c=>c),Width*3*Height).ToArray(),0,memory,Width*3*Height);return new(){Scan0=memory,Stride=Width*3};}
    public void UnlockBits(BitmapData b)=>Runtime.InteropServices.Marshal.FreeHGlobal(memory);
    public void Dispose()=>Open--;}
public sealed class Graphics:IDisposable{Bitmap b=null!;public static Graphics FromImage(Bitmap b)=>new(){b=b};public void Dispose(){}
    public void CopyFromScreen(Point from,Point to,Size s){double x=from.X+s.Width/2,y=from.Y+s.Height/2;
        var solid=Desktop.Page.All().Where(e=>e.Solid&&!e.IsOffscreen&&e.BoundingRectangle.Contains(x,y)).MaxBy(e=>e.Z);
        b.Words=solid!=null?solid.Name:Desktop.OnScreen;}}
}
namespace DrewOrbit{
using System.Drawing;using System.Windows.Automation;
enum StopReason{TargetChanged}
internal static class FastDesk{internal static bool TipOnly(nint h)=>false;}
public static partial class Desktop{
    static InvalidOperationException Error(string s,StopReason r=default)=>new(s);
    static nint GetAncestor(nint h,uint kind)=>h;static uint GetDpiForWindow(nint h)=>96;static bool PopupOf(nint owner,nint h)=>false;
    static void NoteInFront(System.Drawing.Point p){} // Only for the log.
    internal static AutomationElement Page=new();internal static string OnScreen="";internal static Rectangle Foreign;internal static Action<int>? OnAsk;internal static int Reads;
    internal static bool Browser(nint h)=>true;internal static bool InWindow(nint h,AutomationElement e)=>true;
    static bool Sensitive(string s)=>s.Contains("password");static bool LastingEffect(string s)=>s.StartsWith("Delete");static bool UnclearCommand(string k,string s)=>false;
    static string Val(AutomationElement e)=>e.Url;static AutomationElement WebPage(nint h)=>Page;
    static Rectangle Bounds(nint h)=>new(0,0,1000,800);
    static nint TopAt(Point p)=>Foreign.Contains(p)?2:1;
    // Nothing on this page is a toolbar of File Explorer.
    static string ProcessName(uint pid)=>"browser";static nint WindowFromPoint(Point p)=>TopAt(p);static void GetClassName(nint h,StringBuilder name,int most){}
}
// GODVIEW's own small bar never lies over this page.
internal static class OwnBar{internal static nint Over(Point p)=>0;internal static bool StepAside(nint bar)=>false;}
internal static class DetailReader{internal readonly record struct Result(string Text);
    internal static Task<Result> Read(Bitmap b,string label,CancellationToken t,bool detail){Desktop.Reads++;return Task.FromResult(new Result(b.Words));}}
}
