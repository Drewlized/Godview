using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern bool QueryFullProcessImageNameW(IntPtr process,uint flags,StringBuilder name,ref int size);
    internal static string ImagePath(uint pid){
        var handle=OpenProcess(0x1000,false,pid);
        if(handle==IntPtr.Zero)return "";
        try{
            int size=1024;
            var path=new StringBuilder(size);
            return QueryFullProcessImageNameW(handle,0,path,ref size)?path.ToString():"";
        }finally{CloseHandle(handle);}
    }
    static bool Renderer(uint host,uint child,string outer,string inner){
        if(outer!=inner || outer is not ("chrome" or "msedge" or "brave" or "firefox" or "opera" or "vivaldi"))return false;
        string image=ImagePath(host);
        return image.Length>0 && image.Equals(ImagePath(child),StringComparison.OrdinalIgnoreCase);
    }

    // A process can own many windows, and a window can host several processes.
    internal static bool InWindow(IntPtr h,AutomationElement element)=>OwnedElement(h,element,false);
    // The address field must be outside every page or frame, even when the
    // browser reports the same PID for both the page and the toolbar.
    static bool OwnedElement(IntPtr h,AutomationElement element,bool toolbar,AutomationElement? document=null){
        if(h==0)return false;
        GetWindowThreadProcessId(h,out uint host);
        int child=element.Current.ProcessId;
        if(host==0 || child<=0)return false;
        bool page=false,inside=false;
        if(child!=host){
            if(!StandardUser((uint)child))return false;
            string outer=ProcessName(host),inner=ProcessName((uint)child);
            page=!toolbar && document==null && inner==WebHost;
            if(page){
                // Decided below, once the walk has shown whose window the control is in.
                if(outer==WebHost)return false;
            }else if(!(outer=="applicationframehost" && inner=="systemsettings") &&
                !Renderer(host,(uint)child,outer,inner))return false;
        }
        var root=AutomationElement.FromHandle(h);
        var node=element;
        for(int i=0;i<(page?192:96) && node!=null;i++,node=TreeWalker.RawViewWalker.GetParent(node)){
            if(Automation.Compare(root,node))return document==null && root.Current.ProcessId==host &&
                (!page || AppPage(ProcessName(host),WebHost,inside,!inside && StartedBy(host,(uint)child)));
            if((toolbar || document!=null) && node.Current.ControlType==ControlType.Document){
                if(toolbar || document==null || !Automation.Compare(document,node))return false;
                document=null;
            }
            int native=node.Current.NativeWindowHandle;
            if(native!=0 && GetAncestor((IntPtr)native,2)!=h)return false;
            if(page && native!=0){GetWindowThreadProcessId((IntPtr)native,out uint owner);inside|=owner==child;}
        }
        return false;
    }

    internal static bool NeedsControlIdentity(string words)=>AtPointer(Actions.CommandText(words));

    static ControlIdentity? IdentifyControl(AutomationElement element){
        var c=element.Current;
        if(c.IsPassword || !c.IsEnabled || c.IsOffscreen)return null;
        var id=element.GetRuntimeId();
        var rect=c.BoundingRectangle;
        if(id==null || id.Length==0 || rect.IsEmpty || c.ProcessId<=0)return null;
        var type=c.ControlType;
        // Never read the value of an edit field.
        string destination=type==ControlType.Hyperlink?Val(element):"";
        return new(string.Join(".",id),c.ProcessId,type.Id,c.Name??"",c.AutomationId??"",
            rect.Left,rect.Top,rect.Width,rect.Height,destination);
    }

    static ControlIdentity? ReadControl(Pointing point){
        point.CheckClick(point.Window);
        var element=ActionUnder(point.Window,point.Cursor);
        if(element==null)return null;
        var identity=IdentifyControl(element);
        point.CheckClick(point.Window);
        return identity;
    }

    internal static AutomationElement? ActionUnder(IntPtr h,Point point){
        if(TopAt(point)!=h)return null;
        var hit=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
        return ActionAncestor(h,point,hit);
    }
    internal static AutomationElement? ActionAncestor(IntPtr h,Point point,AutomationElement? node){
        for(int i=0;i<12 && node!=null;i++,node=TreeWalker.RawViewWalker.GetParent(node)){
            var n=node.Current;
            if(n.IsPassword || n.IsOffscreen || !n.IsEnabled || !n.BoundingRectangle.Contains(point.X,point.Y))return null;
            var k=n.ControlType;
            if(k==ControlType.Button || k==ControlType.Edit || k==ControlType.TabItem ||
               k==ControlType.MenuItem || k==ControlType.Hyperlink || k==ControlType.TreeItem ||
               k==ControlType.ListItem || k==ControlType.ComboBox ||
               (k==ControlType.Image && node.TryGetCurrentPattern(InvokePattern.Pattern,out _)))
                return InWindow(h,node) && Receives(node,point)?node:null;
            if(k!=ControlType.Text && k!=ControlType.Image && k!=ControlType.Group && k!=ControlType.Custom)return null;
            if(Sensitive(n.Name??""))return null;
        }
        return null;
    }
}
