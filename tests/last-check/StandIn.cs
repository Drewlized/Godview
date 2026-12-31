// Scripted windows, input and UI Automation. Nothing here touches Windows, a mouse or a real app.
// Every UI Automation read runs World.Read, so a test can let something happen at any one of them.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using DrewOrbit;

static class World{
    internal const nint App=10,Page=11,Other=20;
    internal static Rectangle Box;
    internal static DrewOrbit.Monitor[] Screens=[];
    internal static Rectangle? Cover;       // Another app, always on top.
    internal static bool Browser,Held,Verified,SwapPage,VoiceStop;
    internal static uint At;
    internal static Point Mouse;
    internal static nint Front;
    internal static string Process="";
    internal static AutomationElement Root=new();
    internal static List<string> Sent=[];
    internal static int Reads,Trigger;
    internal static Action? Event;
    internal static CancellationTokenSource Stop=new();
    internal static int From;               // How many actions have to be sent before something happens.
    internal static void Read(){if(Sent.Count==From && ++Reads==Trigger)Event?.Invoke();}
    internal static void Ready(){if(VoiceStop)throw new InvalidOperationException("I stopped before sending input while checking your interruption.");}
    internal static nint Under(Point p)=>Cover?.Contains(p)==true?Other:!Box.Contains(p) || !Screens.Any(s=>s.Bounds.Contains(p))?0:Browser && !SwapPage?Page:App;
}
namespace System.Windows{
    public readonly record struct Point(double X,double Y);
    public readonly record struct Rect(double Left,double Top,double Width,double Height){
        public static readonly Rect Empty=new(0,0,-1,-1);
        public double X=>Left;public double Y=>Top;public double Right=>Left+Width;public double Bottom=>Top+Height;public bool IsEmpty=>Width<=0;
        public bool Contains(double x,double y)=>x>=Left&&x<=Right&&y>=Top&&y<=Bottom;
        public static Rect Intersect(Rect a,Rect b){double l=Math.Max(a.Left,b.Left),t=Math.Max(a.Top,b.Top);return new(l,t,Math.Min(a.Right,b.Right)-l,Math.Min(a.Bottom,b.Bottom)-t);}
    }
}
namespace System.Windows.Automation{
    public sealed class ControlType(string name){
        public string ProgrammaticName=>"ControlType."+name;
        public static readonly ControlType Document=new("Document"),CheckBox=new("CheckBox"),RadioButton=new("RadioButton"),Edit=new("Edit"),Group=new("Group"),Pane=new("Pane"),Custom=new("Custom"),TabItem=new("TabItem"),ListItem=new("ListItem"),TreeItem=new("TreeItem"),MenuBar=new("MenuBar"),MenuItem=new("MenuItem"),Menu=new("Menu"),Button=new("Button"),
            Hyperlink=new("Hyperlink"),Text=new("Text"),Image=new("Image"),Window=new("Window"),ComboBox=new("ComboBox"),SplitButton=new("SplitButton"),
            Header=new("Header"),HeaderItem=new("HeaderItem"),Table=new("Table"),DataGrid=new("DataGrid"),DataItem=new("DataItem"),Spinner=new("Spinner");
    }
    public enum AutomationHeadingLevel{None,Level1}
    public class NotCondition(Condition c):Condition{internal override bool Is(AutomationElement e)=>!c.Is(e);}
    public class ScrollItemPattern(AutomationElement item){
        public static readonly object Pattern="Into";
        // Like many programs: only until the first line shows at the lower edge.
        public void ScrollIntoView(){
            World.Sent.Add("into");var page=World.Root.All().First(e=>e.Scrolls);
            page.MoveBy(item.Area.Top-(page.Area.Bottom-40));
        }
    }
    public class TextPattern{
        public static readonly object Pattern="Text";public Text.TextPatternRange DocumentRange=>new();
    }
    public enum TreeScope{Element,Descendants,Subtree}
    public enum AutomationElementMode{None,Full}
    public enum ScrollAmount{LargeDecrement,SmallDecrement,NoAmount,LargeIncrement,SmallIncrement}
    public class ElementNotAvailableException:Exception{}
    public class Condition{public static readonly Condition TrueCondition=new();internal virtual bool Is(AutomationElement e)=>true;}
    public class PropertyCondition(object id,object value):Condition{internal override bool Is(AutomationElement e)=>Equals(e.Get(id),value);}
    public class AndCondition(params Condition[] all):Condition{internal override bool Is(AutomationElement e)=>all.All(c=>c.Is(e));}
    public class OrCondition(params Condition[] all):Condition{internal override bool Is(AutomationElement e)=>all.Any(c=>c.Is(e));}
    public class CacheRequest:IDisposable{public TreeScope TreeScope;public AutomationElementMode AutomationElementMode;public void Add(object p){} public IDisposable Activate()=>this;public void Dispose(){}}
    public static class Automation{public static bool Compare(AutomationElement? a,AutomationElement? b)=>ReferenceEquals(a,b);}
    public class AutomationElementCollection(List<AutomationElement> all):IEnumerable{public int Count=>all.Count;public AutomationElement this[int i]=>all[i];public IEnumerator GetEnumerator()=>all.GetEnumerator();}
    public class InvokePattern{public static readonly object Pattern="Press";}
    public class TreeWalker{
        public static readonly TreeWalker RawViewWalker=new(),ControlViewWalker=new();
        public AutomationElement? GetParent(AutomationElement e){World.Read();return e.Up;}
        public AutomationElement? GetFirstChild(AutomationElement e)=>null;
        public AutomationElement? GetNextSibling(AutomationElement e)=>null;
    }
    public class ScrollPattern(AutomationElement owner){
        public static readonly object Pattern="Scroll",VerticalScrollPercentProperty="V",HorizontalScrollPercentProperty="H",VerticalViewSizeProperty="VS",HorizontalViewSizeProperty="HS",VerticallyScrollableProperty="VA",HorizontallyScrollableProperty="HA";
        public ScrollPattern Current{get{World.Read();return this;}}
        public bool HorizontallyScrollable=>false;public bool VerticallyScrollable=>true;
        public double HorizontalScrollPercent=>0;public double VerticalScrollPercent=>owner.Percent;public double HorizontalViewSize=>100;public double VerticalViewSize=>20;
        void Go(){World.Sent.Add("scroll");owner.Percent=50;}
        public void SetScrollPercent(double h,double v){World.Sent.Add("scroll");owner.MoveBy((v-owner.Percent)/100*owner.Area.Height*4);}
        public const double NoScroll=-1;
        public void Scroll(ScrollAmount h,ScrollAmount v)=>Go();
    }
    public class SelectionItemPattern(AutomationElement owner){
        public static readonly object Pattern="Select",IsSelectedProperty="Sel";
        public SelectionItemPattern Current{get{World.Read();return this;}}
        public bool IsSelected=>owner.Selected;
        public void Select(){World.Sent.Add("tab "+owner.Label);foreach(var t in World.Root.All())t.Selected=false;owner.Selected=true;}
    }
    public class AutomationElement{
        public static readonly object NameProperty="Name",IsOffscreenProperty="Off",IsEnabledProperty="On",BoundingRectangleProperty="Box",ControlTypeProperty="Type",
            IsScrollPatternAvailableProperty="CanScroll",IsPasswordProperty="Secret",HeadingLevelProperty="Level",IsTextPatternAvailableProperty="HasText",PositionInSetProperty="Pos",SizeOfSetProperty="Size";
        static int count;readonly int id=++count;
        public AutomationElement? Up;public List<AutomationElement> Kids=[];
        public string Label="";public bool Selected,Scrolls,Off,Disabled;public double Percent=20;public nint Handle;
        public ControlType Kind=ControlType.Pane;public Rect Area;
        public AutomationElement Current{get{World.Read();return this;}}
        public AutomationElement Cached=>this;
        public string Name=>Label;public bool IsOffscreen=>Off;public bool IsEnabled=>!Disabled;public Rect BoundingRectangle=>Area;public ControlType ControlType=>Kind;
        public int NativeWindowHandle=>(int)Handle;public string AutomationId=>"a"+id;
        public bool IsPassword=>false;public bool IsKeyboardFocusable=>false;public string FrameworkId=>"";public string ClassName=>"";public int ProcessId=>1;public static AutomationElement? FocusedElement=>null;public void SetFocus(){}
        public int[] GetRuntimeId()=>[id];
        public AutomationElement Add(params AutomationElement[] kids){foreach(var k in kids){k.Up=this;Kids.Add(k);}return this;}
        public IEnumerable<AutomationElement> All()=>Kids.SelectMany(k=>k.All()).Prepend(this);
        public bool Heads;
        // What is shown is a fifth of the page, so the page is five times as high as its window.
        internal void MoveBy(double by){Percent=Math.Clamp(Percent+by/(Area.Height*4)*100,0,100);foreach(var k in Kids){k.Area=k.Area with{Top=k.Area.Top-by};k.Off=k.Area.Top>=Area.Bottom || k.Area.Bottom<=Area.Top;}}
        internal object? Get(object p)=>p switch{"Secret"=>false,"HasText"=>false,"Level"=>Heads?AutomationHeadingLevel.Level1:AutomationHeadingLevel.None,"Name"=>Label,"Off"=>Off,"On"=>!Disabled,"Box"=>Area,"Type"=>Kind,"CanScroll"=>Scrolls,"Sel"=>Selected,"VA"=>Scrolls,"HA"=>false,
            "V"=>Percent,"VS"=>20.0,"H"=>0.0,"HS"=>100.0,_=>null};
        public object? GetCachedPropertyValue(object p,bool ignore=false)=>Get(p);
        public object? GetCurrentPropertyValue(object p){World.Read();return Get(p);}
        public AutomationElement GetUpdatedCache(CacheRequest c){World.Read();return this;}
        public bool TryGetClickablePoint(out Point p){World.Read();p=default;return false;}
        public object GetCurrentPattern(object p)=>TryGetCurrentPattern(p,out var v)?v:throw new InvalidOperationException("no pattern");
        public bool TryGetCurrentPattern(object p,out object v){
            World.Read();
            v=(string)p=="Into"?new ScrollItemPattern(this):(string)p=="Scroll"?new ScrollPattern(this):new SelectionItemPattern(this);
            return (string)p=="Into"?true:(string)p=="Scroll"?Scrolls:Kind==ControlType.TabItem;
        }
        public AutomationElementCollection FindAll(TreeScope s,Condition c){World.Read();return new(All().Where(c.Is).ToList());}
        public static AutomationElement FromHandle(nint h){World.Read();return World.Root;}
        public static AutomationElement? FromPoint(Point p){
            World.Read();
            if(World.Under(new((int)p.X,(int)p.Y)) is 0 or World.Other)return null;
            return World.Root.All().Where(e=>!e.Off && e.Area.Contains(p.X,p.Y)).LastOrDefault();
        }
    }
}
namespace System.Windows.Automation.Text{public class TextPatternRange{public TextPatternRange? FindText(string s,bool back,bool any)=>null;public void ScrollIntoView(bool top){} public System.Windows.Rect[] GetBoundingRectangles()=>[];}}
namespace DrewOrbit{
    internal sealed record Monitor(int Number,string Name,Rectangle Bounds,bool Primary);
    enum StopReason{None,NotInFront,YourInput,HeldKey,TargetChanged}
    sealed class InputTakeoverException(string text,StopReason reason=StopReason.None):InvalidOperationException(text){internal StopReason Reason=>reason;}
    static class StopReasons{
        internal static InputTakeoverException Input(bool moved,int key,bool? sent)=>new(moved?"The mouse moved. I stopped.":"New input stopped the task.",StopReason.YourInput);
        internal static string Held(int key)=>"A key is held down.";
    }
    static class AssistantAddress{internal static string Body(string s)=>s;}
    static class SkillFinder{internal static bool Turned(string s)=>false;}
    static class OwnBar{internal static nint Over(Point p)=>0;internal static bool StepAside(nint h)=>false;}
    static class Intent{internal static bool IsDiscussion(string s)=>false;}
    static class Actions{internal static string CommandText(string s)=>s;}
    public static partial class Desktop{
        static nint GetForegroundWindow()=>World.Front;
        static bool IsIconic(nint h)=>false;
        static short GetAsyncKeyState(int k)=>(short)(World.Held && k==1?-1:0);
        static bool InputHeld()=>World.Held;
        static int HeldKey()=>1;
        static bool MovementAt(Activity a)=>World.Verified;
        internal static Activity Measure()=>new(World.At,World.Mouse,World.Front);
        static nint WindowFromPoint(Point p)=>World.Under(p);
        static uint GetDpiForWindow(nint h)=>96;
        static bool PopupOf(nint h,nint top)=>false;
        static class FastDesk{internal static bool TipOnly(nint h)=>false;}
        static nint GetAncestor(nint h,uint flag)=>h==World.Page?World.App:h;
        static int GetClassName(nint h,StringBuilder s,int n){s.Append("Chrome_RenderWidgetHostHWND");return s.Length;}
        static nint ButtonMessage(nint h,uint m,int w,int l,uint f,uint t,out nint r){r=1;World.Sent.Add("wheel");foreach(var e in World.Root.All())if(e.Scrolls)e.Percent=50;return 1;}
        static uint GetWindowThreadProcessId(nint h,out uint pid){pid=(uint)h;return 1;}
        static string Program(uint pid)=>"Media Player";
        static Monitor[] Monitors()=>World.Screens;
        static uint Check(nint h)=>1;
        static Rectangle Bounds(nint h)=>World.Box;
        static string Name(nint h)=>"Window";
        static bool Browser(nint h)=>World.Browser;
        static string ProcessName(uint pid)=>World.Process;
        static List<nint> Windows()=>[World.App];
        static void Focus(nint h)=>World.Front=h;
        static void BrowserFocus(nint h,CancellationToken t,Action<string>? log=null){}
        static void AnnounceIndependent(Point p,CancellationToken t,Action? own=null,System.Windows.Rect? area=null){World.Read();t.ThrowIfCancellationRequested();}
        static bool Clickable(string kind)=>kind is "Button" or "Hyperlink" or "TabItem" or "MenuItem" or "CheckBox" or "RadioButton";
        static AutomationElement WebPage(nint h)=>World.Root.All().First(e=>e.Kind==ControlType.Document);
        static AutomationElement ReadingPage(nint h)=>WebPage(h);
        static AutomationElement TabPage(nint h)=>WebPage(h);
        static AutomationElement? MainDocument(AutomationElement root)=>World.Browser?WebPage(0):null;
        static AutomationElement FirstPage(nint h,CancellationToken t,Func<nint,AutomationElement> read)=>read(h);
        static T FirstRead<T>(Func<T> read,Func<T,bool> ok,Func<int,bool>? wait)=>read();
        static Func<int,bool>? QuietWait(CancellationToken t)=>null;
        static bool ReadablePage(string url)=>true;
        static string Val(AutomationElement e)=>"https://example.test/";
        static AutomationElement[] Controls(AutomationElement e,ControlType t){World.Read();return e.All().Where(x=>x.Kind==t).ToArray();}
        static string WithoutDisplay(string s)=>s;
        // Apps without a scroll pattern have their own route, and it is not used here.
        sealed class NoScrollPatternException():InvalidOperationException(NothingScrolls);
        const string NothingScrolls="No visible scrollable area in this window.";
        static string PlainScroll(nint h,uint pid,Rectangle bounds,Activity idle,bool up,bool horizontal,bool small,bool smooth,ScrollStep? repeated,string expired,CancellationToken token,Action? before)=>throw new NoScrollPatternException();
        static bool ValueAt(nint h,Point p)=>AutomationElement.FromPoint(new(p.X,p.Y)) is {} e && (e.Kind==ControlType.Spinner || e.Kind==ControlType.ComboBox);
        static bool PageApp(nint h)=>false;
        static bool InWindow(nint h,AutomationElement a)=>true;
        static string Clean(string s,int most)=>s.Length>most?s[..most]:s;
        static bool Sensitive(string s)=>false;
        static bool PreferPanel(System.Windows.Rect one,System.Windows.Rect other)=>one.Width*one.Height>other.Width*other.Height;
        static string AutomationClass(nint h)=>"";
        static bool FrontIsMenuOf(nint h)=>false;
        readonly record struct Input;
        static Input Key(ushort key,uint flags=0)=>default;
        static void Send(Input[] keys)=>World.Sent.Add("keys");
        static string Words(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
        static string ShortTitle(string s)=>s;
        static int NativeStyle(nint h,int i)=>0;
        static bool Viewable(nint h)=>true;
        static bool GetCursorPos(out Point p){p=World.Mouse;return true;}
        static bool EnumWindows(Func<nint,nint,bool> each,nint l)=>true;
        static bool GetClientRect(nint h)=>true;
        static InvalidOperationException Error(string s,StopReason r=StopReason.None)=>new InvalidOperationException(s);
        static void SelectBrowserTab(nint h,AutomationElement tab,SelectionItemPattern pick,Action guard,CancellationToken t){guard();pick.Select();}
    }
}
