using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

namespace DrewOrbit;

// Discord, Spotify, Teams, WhatsApp, Steam and many others are web pages inside an app window.
// Like a browser they describe the page only once something asks, and a page is too deep to
// read one control at a time.
public static partial class Desktop
{
    internal static bool PageWindowClass(string name)=>
        name.StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal) || name=="Chrome_RenderWidgetHostHWND";
    internal static bool PageApp(IntPtr h){
        if(h==0 || Browser(h))return false;
        bool found=PageWindowClass(ClassOf(h));
        if(!found)EnumChildWindows(h,(child,_)=>!(found=PageWindowClass(ClassOf(child)) && IsWindowVisible(child)),IntPtr.Zero);
        return found;
    }
    static string ClassOf(IntPtr h){var name=new StringBuilder(200);GetClassName(h,name,name.Capacity);return name.ToString();}
    // A window can hold several pages, such as a side bar and a chat. A browser shows one.
    static AutomationElement[] ShownPages(AutomationElement root,bool browser){
        // The search stops at the page that shows. Reading all of a long page only to find it costs time on every look.
        if(browser)return root.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false))) is {} page?[page]:[];
        bool whole=PageWindowClass(root.Current.ClassName??"");
        int host=root.Current.ProcessId;
        return root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document))
            .Cast<AutomationElement>().Where(d=>!d.Current.IsOffscreen && WebPart(whole,d.Current.ProcessId!=host,d.Current.FrameworkId))
            .Take(4).ToArray();
    }
    // Word can show a web side bar next to its own document, which is not a web page.
    internal static bool WebPart(bool whole,bool otherProcess,string? framework)=>whole || otherProcess || framework=="Chrome";
    // In an app every page has to be the same one, because a side bar stays while the chat beside it changes.
    static PageMark? MarkPages(AutomationElement[] pages,bool app){
        var marks=pages.Select(MarkPage).ToArray();
        if(!app)return marks.FirstOrDefault(p=>p!=null);
        return marks.Length==0 || marks.Contains(null)?null:new(string.Join("\n",marks.Select(m=>m!.Address)),string.Join("\n",marks.Select(m=>m!.Document)),true);
    }
    internal static string NamelessNote(int count)=>count<1?"":
        count==1?"1 control here has no name. Use the image to recognize it.":count+" controls here have no name. Use the image to recognize them.";
    delegate bool ChildWindow(IntPtr h,IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,ChildWindow each,IntPtr state);
}
