using System;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop {
    internal static string OpenIcon(Pointing anchor,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        var h=anchor.Window;anchor.CheckClick(h);
        if(!IconHost(h))throw Error("The icon moved. Point to it again.");
        var p=new System.Windows.Point(anchor.Cursor.X,anchor.Cursor.Y);
        var element=AutomationElement.FromPoint(p);
        GetWindowThreadProcessId(h,out var pid);
        for(int i=0; i<6 && element!=null;i++,element=TreeWalker.RawViewWalker.GetParent(element)){
            var e=element.Current;
            if(e.ProcessId!=pid||e.IsOffscreen||!e.IsEnabled||!e.BoundingRectangle.Contains(p))break;
            if(e.ControlType!=ControlType.Button && e.ControlType!=ControlType.ListItem)continue;
            var label=e.Name;var rect=e.BoundingRectangle;
            string? app=Apps.InstalledIcon(label??"");
            if(app==null)break;
            anchor.CheckClick(h);
            if(!Receives(element,anchor.Cursor)||element.Current.Name!=label||element.Current.BoundingRectangle!=rect)throw Error("That icon changed. Please point again.");
            ct.ThrowIfCancellationRequested();
            if(app=="Paint")return PaintWork("",ct);
            Apps.Open(app);
            for(int n=0;n<25;n++){
                ct.WaitHandle.WaitOne(125);ct.ThrowIfCancellationRequested();
                var front=GetForegroundWindow();
                if(!Candidate(front))continue;
                GetWindowThreadProcessId(front,out var active);
                string process;try{process=ProcessName(active);}catch(ArgumentException){continue;}
                if(Words(Name(front)).Contains(Words(app)) && (process==Words(app).Replace(" ","") || app=="Google Chrome" && process=="chrome" || app=="Microsoft Edge" && process=="msedge"))
                    return app+" is in front. "+Place(front,"primary display",ct);
            }
            return "Windows received the request for "+app+". I couldn't verify its window.";
        }
        throw Error("Which app do you mean? I couldn't match that icon to a single installed app.");
    }
}

