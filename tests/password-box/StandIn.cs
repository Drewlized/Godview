using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Automation;

// A browser as Windows shows it: nothing in it until somebody asks, and frames that come later than their page.
namespace System.Windows.Automation{
    public class ElementNotAvailableException:Exception;
    public sealed class ControlType{public static readonly ControlType Edit=new(),Document=new(),Text=new();}
    public class AutomationProperty;
    public enum TreeScope{Descendants}
    public enum AutomationElementMode{None}
    public abstract class Condition{internal abstract bool Fits(AutomationElement e);}
    public sealed class PropertyCondition(AutomationProperty p,object v):Condition{
        internal override bool Fits(AutomationElement e)=>v.Equals(p==AutomationElement.IsPasswordProperty?e.Password:p==AutomationElement.IsOffscreenProperty?e.Off:e.Kind);}
    public sealed class AndCondition(params Condition[] all):Condition{internal override bool Fits(AutomationElement e)=>all.All(c=>c.Fits(e));}
    public sealed class OrCondition(params Condition[] all):Condition{internal override bool Fits(AutomationElement e)=>all.Any(c=>c.Fits(e));}
    public sealed class CacheRequest{public AutomationElementMode AutomationElementMode;public void Add(AutomationProperty p){} public IDisposable Activate()=>new MemoryStream();}
    public sealed record Facts(System.Windows.Rect BoundingRectangle,bool IsPassword,string Name);
    public sealed class AutomationElement{
        public static readonly AutomationProperty NameProperty=new(),IsPasswordProperty=new(),IsOffscreenProperty=new(),ControlTypeProperty=new();
        internal ControlType Kind=ControlType.Text;internal bool Password,Off=false;internal string Name="",Address="";internal Rectangle Box;internal int Id;
        internal int After; // Milliseconds from the first question until this is there.
        internal List<AutomationElement> In=[];
        internal static AutomationElement Window=new();internal static long Asked;internal static Exception? Fault;internal static int Reads,Slow;
        internal static long Now=>Asked==0?-1:Environment.TickCount64-Asked;
        internal IEnumerable<AutomationElement> Shown=>In.Where(e=>Now>=e.After);
        public static AutomationElement FromHandle(IntPtr h)=>Window;
        public Facts Current=>new(new(Box.X,Box.Y,Box.Width,Box.Height),Password,Name);
        public Facts Cached=>Current;
        public int[] GetRuntimeId()=>[Id];
        IEnumerable<AutomationElement> All()=>Shown.SelectMany(e=>e.All().Prepend(e));
        public List<AutomationElement> FindAll(TreeScope s,Condition c){
            Reads++;if(Slow>0)Thread.Sleep(Slow);
            if(Fault!=null)throw Fault;
            var found=All().Where(c.Fits).ToList();
            if(Asked==0)Asked=Environment.TickCount64; // The first question is what wakes it, and gets nothing.
            return found;
        }
    }
    public sealed class TreeWalker{public static readonly TreeWalker ControlViewWalker=new();public AutomationElement? GetFirstChild(AutomationElement e)=>e.Shown.FirstOrDefault();}
}
namespace System.Windows{public readonly record struct Rect(double Left,double Top,double Width,double Height){public bool IsEmpty=>Width<=0;}}
namespace DrewOrbit{
    static class ScreenSecrets{internal static readonly Regex Name=new("(?i)password");}
    public static partial class Desktop{
        internal static bool Web=true;internal static List<(string Kind,Rectangle Box)> Parts=[];
        internal struct Edge{internal int Left,Top,Right,Bottom;}
        delegate bool ChildWindow(IntPtr h,IntPtr state);
        static void EnumChildWindows(IntPtr h,ChildWindow each,IntPtr state){for(int i=0;i<Parts.Count;i++)each(100+i,0);}
        static bool Browser(IntPtr h)=>Web;static bool PageApp(IntPtr h)=>false;
        static string AutomationClass(IntPtr h)=>h>=100?Parts[(int)h-100].Kind:"";
        static bool IsWindowVisible(IntPtr h)=>true;
        static bool GetWindowRect(IntPtr h,out Edge r){var b=Parts[(int)h-100].Box;r=new(){Left=b.Left,Top=b.Top,Right=b.Right,Bottom=b.Bottom};return true;}
        static Rectangle Bounds(IntPtr h)=>new(0,0,1000,800);
        static string AddressOf(AutomationElement e)=>e.Address;
        static Condition visibleDocument=>new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
    }
}
