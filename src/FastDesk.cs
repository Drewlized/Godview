using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop{
    // What the fast loop needs from the app. Measure is replaced only in tests.
    internal sealed record FastHost(Func<CancellationToken,Task> Checkpoint,Action RequireReady,Func<CancellationToken,Task<IDisposable>> Uncover,Func<Activity>? Measure=null);

    // One window for the fast loop. It reads names and places of controls through
    // Windows, takes no picture, and presses through the same checks as today.
    internal sealed class FastDesk:IFastWorld{
        const int ReadMs=1500,CheckMs=7000;
        // The kinds that the screen index reads, and text for what should appear.
        static readonly ControlType[] kinds=[ControlType.Button,ControlType.TabItem,ControlType.MenuItem,ControlType.Edit,ControlType.ComboBox,
            ControlType.ListItem,ControlType.TreeItem,ControlType.Hyperlink,ControlType.RadioButton,ControlType.CheckBox,ControlType.Text];
        sealed record Checked(string Label,string Id,object? View,Rectangle Box);
        readonly nint window;
        readonly FastHost host;
        readonly Func<Activity> measure;
        readonly BoundedReader reader=new();
        Activity idle;
        Checked? ready;

        // Null unless ORBIT_FAST_HELPER=1.
        internal static FastDesk? For(nint h,Activity idle,FastHost host)=>FastWatch.On && h!=0?new(h,idle,host):null;
        FastDesk(nint h,Activity since,FastHost app){window=h;host=app;measure=app.Measure??Desktop.Measure;idle=since;}

        public Rectangle Area=>Bounds(window);
        public IDisposable Listen(Action<FastChange> changed)=>new FastWatch(window,changed);
        public Task Hold(CancellationToken token)=>host.Checkpoint(token);
        public bool SameWindow(){
            var next=measure();
            idle.RequireInput(next,false);
            return next.Window==window || PopupOf(window,next.Window);
        }

        public async Task<SceneFind> Find(string label,CancellationToken token){
            SceneIndex? seen=null;
            try{seen=await reader.TryRead(stop=>Read(stop,null),TimeSpan.FromMilliseconds(ReadMs),token).ConfigureAwait(false);}
            catch(Exception e) when(!token.IsCancellationRequested && Passing(e)){}
            return seen==null?new(SceneMatch.Stale,Rectangle.Empty,SceneRead.None,0,false):seen.Find(Words(label),Bounds(window),Mine);
        }
        // For the planner: the controls that are there now. Null when they could not be read.
        internal async Task<FastScreen?> Screen(CancellationToken token){
            if(!SameWindow())return null;
            var found=new List<FastControl>();
            try{if(await reader.TryRead(stop=>Read(stop,found),TimeSpan.FromMilliseconds(ReadMs),token).ConfigureAwait(false)==null)return null;}
            catch(Exception e) when(!token.IsCancellationRequested && Passing(e)){return null;}
            GetWindowThreadProcessId(window,out uint pid);
            return new(ProcessName(pid),Name(window),found);
        }
        // A control can vanish while it is read.
        static bool Passing(Exception e)=>e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException;
        bool Mine(Point p){
            var top=GetAncestor(WindowFromPoint(p),2);
            if(top==window || PopupOf(window,top))return true;
            // Godview's own bar moves aside before a press.
            GetWindowThreadProcessId(top,out uint pid);
            return pid==Environment.ProcessId;
        }
        SceneIndex Read(CancellationToken stop,List<FastControl>? list){
            if(!Viewable(window))throw Error("The window is not available.");
            var area=Bounds(window);
            var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None};
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty})cache.Add(p);
            var filter=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                new PropertyCondition(AutomationElement.IsEnabledProperty,true),new PropertyCondition(AutomationElement.IsPasswordProperty,false),
                new OrCondition(kinds.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray()));
            var controls=new List<(string,string,Rectangle)>();
            var text=new List<SceneWord[]>();
            using(cache.Activate())
                foreach(AutomationElement a in AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants,filter)){
                    stop.ThrowIfCancellationRequested();
                    var c=a.Cached;var r=c.BoundingRectangle;
                    if(string.IsNullOrWhiteSpace(c.Name) || r.IsEmpty || r.Width<2 || r.Height<2)continue;
                    string name=Clean(c.Name,300);
                    var box=Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
                    if(c.ControlType==ControlType.Text)text.Add(name.Split(' ').Select(w=>new SceneWord(w,box)).ToArray());
                    else{
                        string kind=c.ControlType.ProgrammaticName.Replace("ControlType.","");
                        controls.Add((name,kind,box));list?.Add(new(name,kind));
                    }
                }
            if(Bounds(window)!=area)throw Error("The window moved.");
            var index=new SceneIndex(name=>[Words(name),ControlName(name),..Aliases(name)]);
            index.PublishControls(area,0,controls);
            index.PublishText(area,0,text);
            return index;
        }

        // Today's own search has to find the same control in the same place.
        public async Task<bool?> Automatic(string label,Rectangle box,CancellationToken token){
            ready=null;
            string purpose="click "+label;
            try{
                return await Task.Run<bool?>(()=>{
                    InspectFor(window,purpose,out var seen);
                    token.ThrowIfCancellationRequested();
                    string id=DirectClick(window,purpose);
                    if(!int.TryParse(id,out int number) || current is not {} view || view.Window!=window || number<1 || number>view.Items.Count)return null;
                    var r=view.Items[number-1].Rect;
                    if(!r.Contains(box.Left+box.Width/2,box.Top+box.Height/2))return null;
                    if(!Desktop.Automatic(window,"click",id,purpose))return false;
                    ready=new(label,id,seen.View,box);
                    return true;
                },token).WaitAsync(TimeSpan.FromMilliseconds(CheckMs),token).ConfigureAwait(false);
            }catch(Exception e) when(!token.IsCancellationRequested && Passing(e)){return null;}
        }

        public async Task<bool> Press(string label,Rectangle box,CancellationToken token){
            var target=ready;ready=null;
            if(target==null || target.Label!=label || target.Box!=box)return false;
            bool near=false,sent=false;
            using var clear=await host.Uncover(token).ConfigureAwait(false);
            await host.Checkpoint(token).ConfigureAwait(false);
            try{
                await Task.Run(()=>{
                    RequireUnchanged();
                    Execute(window,"click",target.Id,0,0,token,true,null,dispatched=>{
                        if(!dispatched){RequireUnchanged();host.RequireReady();near=true;}
                        else{sent=true;idle.RequireInput(measure(),true);}
                    },target.View);
                },token).ConfigureAwait(false);
            }
            // Refused before input was near, so nothing was sent.
            catch(Exception e) when(!near && !token.IsCancellationRequested && Passing(e)){return false;}
            // Sent, and only its result is unclear. The loop looks for that itself.
            catch(Exception e) when(sent && !token.IsCancellationRequested && Passing(e)){}
            // Anything else is unknown and ends the task.
            var after=measure();
            idle.RequireInput(after,true);
            idle=after;
            return true;
        }
        void RequireUnchanged(){
            if(!SameWindow())throw new InputTakeoverException("The active window changed. I stopped.");
        }
    }
}

public partial class Popup{
    // Ready for the planner. Nothing calls it yet. Run the loop away from this
    // window's own thread, because reading controls waits for the other app.
    Desktop.FastDesk? FastDeskFor(IntPtr h,Desktop.Activity idle)=>Desktop.FastDesk.For(h,idle,new(
        ct=>Dispatcher.InvokeAsync(()=>TaskCheckpoint(ct)).Task.Unwrap(),
        RequireReadyToDispatch,
        async ct=>{
            var view=await Dispatcher.InvokeAsync(()=>ClearView.Begin(this,h,ct)).Task.Unwrap().ConfigureAwait(false);
            return new Aside(()=>Dispatcher.InvokeAsync(view.Dispose));
        }));
    sealed class Aside(Action end):IDisposable{public void Dispose()=>end();}
}
