using System.Windows.Automation;
using DrewOrbit;
using static System.Windows.Automation.ControlType;

// The test assembly targets plain .NET and never loads Windows UI Automation.
int passed=0;
void Check(bool ok,string test){
    if(!ok)throw new Exception(test);
    passed++;Console.WriteLine("PASS "+test);
}
var root=Desktop.Root;
var strip=new AutomationElement(Tab,root);
var home=new AutomationElement(TabItem,strip,"Home"){IsSelected=true};
var work=new AutomationElement(TabItem,strip,"Work");
var page=new AutomationElement(Document,root){BoundingRectangle=new(0,80,800,600)};
var inside=new AutomationElement(Tab,page);
_ = new AutomationElement(TabItem,inside,"Fake above page");
_ = new AutomationElement(TabItem,strip,"Password: synthetic");
_ = new AutomationElement(TabItem,strip,"Offscreen"){IsOffscreen=true};
_ = new AutomationElement(TabItem,strip,"Password field"){IsPassword=true};
string[] Names()=>Desktop.FocusTabNames(1,default);
string? Current()=>Desktop.SelectedFocusTab(1,default);
bool Go(string title)=>Desktop.ActivateFocusTab(1,title,default);
var previous=Current();
Check(previous=="Home" && Names().SequenceEqual(new[]{"Home","Work"}) && Desktop.Selections==0,"WPF enumeration leaves selection alone");
Check(Go("Work") && Current()=="Work","WPF selects an inactive tab");
Check(Go("Work") && Desktop.Selections==1,"already active tab is not selected twice");
Check(Go(previous!) && Current()=="Home","restore previous WPF tab");
Check(!Go("Wor") && !Go("Fake above page") && Current()=="Home","no partial or document tab match");
var twin=new AutomationElement(TabItem,strip,"WORK");
Check(!Go("Work") && Current()=="Home","ambiguous title does not switch");
twin.Name="home";
Check(Current()==null,"ambiguous return title is not saved");
twin.IsOffscreen=true;
Desktop.IgnoreSelection=true;
Check(!Go("Work") && Current()=="Home","failed selection is not reported as a switch");
Desktop.IgnoreSelection=false;
Desktop.IsBrowser=true;root.FrameworkId="Chrome";
work.Name="Work - audio playing";
var impostor=new AutomationElement(TabItem,strip,"In page"){BoundingRectangle=new(10,90,110,130)};
Check(Names().SequenceEqual(new[]{"Home","Work"}) && !Go("In page"),"browser excludes overlapping controls and page descendants");
Check(Go("Work") && Current()=="Work" && Desktop.BrowserCalls==1,"browser switches by stable title");
Check(Go("Home") && Current()=="Home","return to original browser tab");
page.BoundingRectangle=new(120,80,800,600);
home.BoundingRectangle=new(0,85,110,120);work.BoundingRectangle=new(0,125,110,160);
impostor.IsOffscreen=true;
Check(Names().Length==2 && Go("Work"),"vertical browser strip");
Desktop.BeforeSelect=()=>home.Id++;
Check(!Go("Home") && Current()=="Work","replaced runtime identity cancels activation");
page.IsOffscreen=true;
Check(Names().Length==0 && !Go("Home"),"missing document cannot authorize a browser tab");
using var cts=new CancellationTokenSource();cts.Cancel();
try{Desktop.ActivateFocusTab(1,"Home",cts.Token);Check(false,"cancellation");}
catch(OperationCanceledException){Check(true,"cancellation");}
Console.WriteLine($"{passed} passed");

namespace System.Windows.Automation{
    enum ControlType { Window, Tab, TabItem, Document }
    sealed class ElementNotAvailableException:Exception;
    sealed class ElementNotEnabledException:Exception;
    static class Automation{internal static bool Compare(AutomationElement a,AutomationElement b)=>a==b;}
    sealed class TreeWalker{
        internal static readonly TreeWalker ControlViewWalker=new();
        internal AutomationElement? GetParent(AutomationElement a)=>a.Parent;
    }
    readonly record struct TabBox(double Left,double Top,double Right,double Bottom){internal bool IsEmpty=>Left>=Right || Top>=Bottom;}
    sealed class AutomationElement{
        static int next;
        internal int Id=++next;
        internal int[] GetRuntimeId()=>[Id];
        internal readonly List<AutomationElement> Children=[];
        internal readonly AutomationElement? Parent;
        internal ControlType ControlType;
        internal AutomationElement Current=>this;
        internal string FrameworkId="WPF",Name;
        internal bool IsOffscreen,IsPassword,IsEnabled=true,IsSelected;
        internal TabBox BoundingRectangle=new(2,10,110,40);
        internal AutomationElement(ControlType kind,AutomationElement? parent=null,string name=""){
            ControlType=kind;Parent=parent;Name=name;parent?.Children.Add(this);
        }
        internal static AutomationElement FromHandle(nint window)=>Desktop.Root;
        internal bool TryGetCurrentPattern(object key,out object value){value=new SelectionItemPattern(this);return true;}
    }
    sealed class SelectionItemPattern(AutomationElement tab){
        internal static readonly object Pattern=new();
        internal AutomationElement Current=>tab;
        internal void Select(){
            Desktop.Selections++;
            if(!Desktop.IgnoreSelection)foreach(var t in tab.Parent!.Children)t.IsSelected=t==tab;
        }
    }
}
namespace DrewOrbit{
    public static partial class Desktop{
        internal static readonly AutomationElement Root=new(Window);
        internal static bool IsBrowser,IgnoreSelection;
        internal static int Selections,BrowserCalls;
        internal static Action? BeforeSelect;
        static bool Viewable(nint window)=>window==1;
        static bool Browser(nint window)=>IsBrowser;
        static uint Check(nint window)=>1;
        static void RequireFocus(nint window){if(window!=1)throw new InvalidOperationException();}
        static TabBox BoxOf(AutomationElement e)=>e.BoundingRectangle;
        static IEnumerable<AutomationElement> Controls(AutomationElement e,ControlType kind)=>
            e.Children.Where(c=>c.ControlType==kind).Concat(e.Children.SelectMany(c=>Controls(c,kind)));
        static string ActivateTab(nint window,AutomationElement e,SelectionItemPattern p,CancellationToken ct,Action? before,string message,Action verifyOrder){
            BrowserCalls++;BeforeSelect?.Invoke();verifyOrder();p.Select();return message;
        }
    }
}
