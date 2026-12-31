using System.Drawing;
using System.Text;
using System.Windows.Automation;
using DrewOrbit;

// Runs the real rule for Chrome's own small windows on made-up window lists.
int passed=0;
void Check(bool ok,string what){if(!ok)throw new Exception("FAIL "+what);passed++;}
var link=new AutomationElement{BoundingRectangle=new(20,1000,300,30)};
var middle=new Point(170,1015);
Win Bubble(int x,int y,int w,int h)=>new(2,new(x,y,w,h));
Point Ask(params Win[] above){Desktop.Z=above.Append(new Win(1,new(0,0,1920,1032)){Owner=1}).ToArray();return Desktop.BesideBubble(1,link,middle);}
bool Free(Point p)=>p!=middle && link.BoundingRectangle.Contains(p.X,p.Y) && Desktop.Top(p)==1;

Check(Ask()==middle,"nothing above keeps the usual point");
Check(Free(Ask(Bubble(0,1008,220,24))),"address bubble over the left part");
Check(Free(Ask(Bubble(0,1012,500,20))),"address bubble over the lower part");
Check(Ask(Bubble(0,990,500,42))==middle,"a fully hidden link keeps its point, so it is refused");
Check(Ask(Bubble(0,1002,500,30))==middle,"a sliver is too little to use");
var b=Bubble(0,1008,220,24);
Check(Ask(b with{Ex=0})==middle,"a window that takes clicks is a real cover");
Check(Ask(b with{Pid=8})==middle,"another program's window is a real cover");
Check(Ask(b with{Owner=2})==middle,"another Chrome window is a real cover");
Check(Ask(b with{Style=0x00C00000})==middle,"a window with a title bar is a real cover");
Check(Ask(b with{Kind="Other"})==middle,"only Chrome's own kind of window counts");
Check(Ask(b,new(3,new(0,900,1920,132)){Pid=8})==middle,"another program under the bubble still covers the free part");
Desktop.Blocked=true;Check(Ask(b)==middle,"something on the page still covers the free part");Desktop.Blocked=false;
Desktop.IsBrowser=false;Check(Ask(b)==middle,"other apps are unchanged");Desktop.IsBrowser=true;
foreach(var p in Desktop.FreeParts(new(-900,10,300,30),new(-800,0,60,60)))Check(new Rectangle(-900,10,300,30).Contains(p) && !new Rectangle(-800,0,60,60).Contains(p),"left display");
Console.WriteLine($"PASS {passed} browser bubble checks");

record Win(nint H,Rectangle R){public uint Pid{get;init;}=9;public nint Owner{get;init;}=1;public int Ex{get;init;}=0x20;public int Style{get;init;}public string Kind{get;init;}="Chrome_WidgetWin_1";}
namespace System.Windows{public readonly record struct Rect(double Left,double Top,double Width,double Height){public double Right=>Left+Width;public double Bottom=>Top+Height;public bool IsEmpty=>Width<=0;public bool Contains(double x,double y)=>x>=Left&&x<Right&&y>=Top&&y<Bottom;}}
namespace System.Windows.Automation{public class AutomationElement{public AutomationElement Current=>this;public Rect BoundingRectangle;}}
namespace DrewOrbit{
public static partial class Desktop{
    internal static Win[] Z=[];internal static bool Blocked,IsBrowser=true;
    internal static nint Top(Point p)=>Z.FirstOrDefault(w=>w.R.Contains(p))?.H??0;
    static Win W(nint h)=>Z.First(w=>w.H==h);
    static nint TopAt(Point p)=>Top(p);
    static bool QtMenu(nint top)=>false;
    static bool LooseMenu(nint h,nint top)=>false;
    static nint GetAncestor(nint h,uint kind)=>h!=0&&kind==3?W(h).Owner:h;
    static bool IsWindowVisible(nint h)=>true;static int NativeStyle(nint h,int i)=>i==-20?W(h).Ex:W(h).Style;
    static uint GetWindowThreadProcessId(nint h,out uint pid){pid=W(h).Pid;return 1;}
    static int GetClassName(nint h,StringBuilder s,int n){s.Append(W(h).Kind);return 1;}
    static Rectangle Bounds(nint h)=>W(h).R;static bool Browser(nint h)=>IsBrowser;
    internal static bool Receives(AutomationElement e,Point p)=>!Blocked;
}}

internal static class FastDesk{internal static nint OwnerOf(nint top)=>0;}
