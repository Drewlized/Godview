using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace DrewOrbit;

// Trial of a live index of every display. Off unless ORBIT_SCENE_SHADOW=1.
// It looks up what Godview is about to click and records whether both agree.
// It has no way to act: nothing here sends input or returns a target to a caller.
// It looks only around speech while live voice is on, and forgets everything with it.
// Every picture comes from SamplePanels, which blacks out protected windows first.
public static partial class Desktop{
    static readonly SceneShadow? shadow=Environment.GetEnvironmentVariable("ORBIT_SCENE_SHADOW")=="1"?new():null;

    // Called for each sound during live voice. Does nothing unless the trial is on.
    internal static void SceneHeard(Func<bool> awake,CancellationToken session)=>shadow?.Heard(awake,session);

    internal sealed record SceneAsk(SceneFind Found,double LookupMs,long FrameAgeMs,int Gaps);
    internal static SceneAsk? AskScene(IntPtr h,string goal){
        try{return shadow?.Ask(h,goal);}catch(Exception){return null;}
    }
    internal static void CompareScene(SceneAsk? asked,IntPtr h,Proposal plan){
        if(asked==null)return;
        try{shadow?.Compare(asked,h,plan);}catch(Exception){}
    }

    sealed class SceneShadow{
        const int TextQuietMs=150,ControlQuietMs=300,Margin=24;
        sealed class Eye(Monitor display){
            internal readonly Monitor Display=display;
            internal readonly SceneChange Change=new(display.Bounds.Size);
            internal readonly byte[] Pixels=new byte[checked(display.Bounds.Width*display.Bounds.Height*4)];
            // Made only while a browser window on this display has to stay out.
            internal byte[]? Masked;
        }
        // Taken after frameGate when both are needed, never before it.
        readonly object gate=new();
        readonly SceneIndex index=new(label=>[Words(label),ControlName(label),..Aliases(label)]);
        readonly SceneLedger ledger=new(Path.Combine(AppPaths.LocalDataRoot,"Drew Orbit","scene-shadow.log"));
        Eye[] eyes=[];
        CancellationTokenSource life=new();
        readonly SceneTrigger trigger=new();
        readonly Timer forget;
        long seen,nextControls,rested,changed,watched;
        int working,failures,asking;
        readonly ScenePrivacy privacy=new();
        IntPtr window;

        internal SceneShadow()=>forget=new(_=>{if(!trigger.More(Environment.TickCount64))DropPanels();});

        internal void Heard(Func<bool> awake,CancellationToken session){
            if(session.IsCancellationRequested || !trigger.Sound(Environment.TickCount64))return;
            _=Task.Run(()=>Round(awake,session),CancellationToken.None);
        }
        async Task Round(Func<bool> awake,CancellationToken session){
            CancellationTokenSource stop;
            lock(gate)stop=CancellationTokenSource.CreateLinkedTokenSource(session,life.Token);
            using(stop){
                forget.Change(Timeout.Infinite,Timeout.Infinite);
                do{
                    try{
                        while(!stop.IsCancellationRequested && trigger.More(Environment.TickCount64)){
                            // A sound can start a round just before standby begins.
                            if(!awake()){stop.Cancel();DropPanels();break;}
                            SamplePanels(stop.Token);
                            await Task.Delay(1000/Math.Clamp(FrameRate,5,10),stop.Token).ConfigureAwait(false);
                        }
                    }catch(OperationCanceledException){}
                }while(!trigger.End(Environment.TickCount64,stop.IsCancellationRequested));
                if(!stop.IsCancellationRequested)forget.Change(SceneTrigger.KeepMs,Timeout.Infinite);
            }
        }

        internal void Clear(){
            lock(gate){
                life.Cancel();life=new();
                foreach(var eye in eyes){Array.Clear(eye.Pixels);if(eye.Masked!=null)Array.Clear(eye.Masked);}
                privacy.Clear();
                eyes=[];seen=watched=0;index.Clear();
            }
        }

        // Runs on the capture worker after a set of frames is published.
        internal void Observe(Monitor[] layout,int version,Rectangle[] unread){
            try{
                var clock=Stopwatch.StartNew();
                lock(gate)if(!eyes.Select(e=>e.Display).SequenceEqual(layout)){Clear();eyes=layout.DistinctBy(m=>m.Bounds).Select(m=>new Eye(m)).ToArray();}
                var restless=new List<Rectangle>();
                foreach(var display in layout.DistinctBy(m=>m.Bounds)){
                    // A stopped session can dispose these frames, so hold the lock while reading one.
                    lock(frameGate)lock(gate){
                        var eye=eyes.FirstOrDefault(e=>e.Display==display);
                        if(version!=epoch || eye==null || !panels.TryGetValue(display.Bounds,out var frame))return;
                        restless.AddRange(Take(eye,frame,unread));
                    }
                }
                lock(frameGate)lock(gate){
                    if(version!=epoch)return;
                    index.SetRestless(restless);
                    // Motion is judged by the time spent looking, not by the silence between rounds.
                    long now=Environment.TickCount64;
                    watched+=seen==0?0:Math.Min(now-seen,1000);seen=now;
                }
                ledger.Frame(clock.Elapsed.TotalMilliseconds);
                var (items,gaps)=index.Count;
                ledger.Cost(DateTime.UtcNow,items,gaps,failures);
                Start();
            }catch(Exception){failures++;}
        }
        unsafe IEnumerable<Rectangle> Take(Eye eye,Bitmap frame,Rectangle[] unread){
            var area=eye.Display.Bounds;
            int row=area.Width*4;
            long now=Environment.TickCount64;
            var bits=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try{
                if(bits.Stride!=row || frame.Size!=area.Size)throw new InvalidOperationException("Unexpected screen stride.");
                var seen=new ReadOnlySpan<byte>((void*)bits.Scan0,row*area.Height);
                var holes=ScreenMask.On(area,unread);
                if(holes.Length>0){
                    // The shared picture stays as it is. Only the index's own copy is blacked out.
                    eye.Masked??=new byte[seen.Length];
                    seen.CopyTo(eye.Masked);
                    ScenePrivacy.Blacken(eye.Masked,row,holes);
                    seen=eye.Masked;
                }else eye.Masked=null;
                var parts=eye.Change.Update(seen,row,watched);
                foreach(var r in parts)for(int y=r.Top;y<r.Bottom;y++)
                    seen.Slice(y*row+r.Left*4,r.Width*4).CopyTo(eye.Pixels.AsSpan(y*row+r.Left*4));
                if(parts.Count>0)changed=now;
                var places=parts.Select(r=>Placed(r,area)).ToArray();
                index.Changed(places,now);
                FastWatch.Seen(places);
            }finally{frame.UnlockBits(bits);}
            return eye.Change.Restless(watched).Select(r=>Placed(r,area)).ToArray();
        }
        static Rectangle Placed(Rectangle local,Rectangle display){local.Offset(display.Location);return local;}

        // The parts of the desktop that show a browser window which is private, or
        // not yet proven normal. Asked before and after a copy, like ProtectedAreas.
        internal Rectangle[] Unread(){
            for(int attempt=0;attempt<3;attempt++)
                if(WindowsInOrder() is {} order){
                    privacy.Keep(order.ToHashSet());
                    ScreenMask.Pane[] panes;
                    lock(ownerGate)panes=order.Select(h=>Pane(h,false) is {} pane?pane with{Guarded=!Open(h)}:null).OfType<ScreenMask.Pane>().ToArray();
                    AskNext();
                    return ScreenMask.Hidden(panes);
                }
            throw Error("The open windows kept changing.");
        }
        bool Open(IntPtr h){
            try{
                GetWindowThreadProcessId(h,out uint pid);
                if(pid==Environment.ProcessId)return true;
                if(pid==0)return false;
                string process;
                lock(ownerGate)process=owners.TryGetValue((h,pid),out var owner)?owner.Name:ProcessName(pid);
                // A menu or list belongs to the window that opened it.
                return !PrivateWindow.Applies(process,ClassOf(h)) || privacy.Readable(new(GetAncestor(h,3) is var top && top!=IntPtr.Zero?top:h,pid));
            }catch(Exception){return false;}
        }
        static string ClassOf(IntPtr h){
            var name=new System.Text.StringBuilder(200);
            GetClassName(h,name,name.Capacity);
            return name.ToString();
        }
        // Asking can take over a second, so the copy never waits for it.
        void AskNext(){
            if(Interlocked.CompareExchange(ref asking,1,0)!=0)return;
            if(privacy.Due(Environment.TickCount64) is not {} due){Volatile.Write(ref asking,0);return;}
            CancellationToken token;
            lock(gate)token=life.Token;
            _=Task.Run(async()=>{
                try{
                    var h=due.Key.Window;
                    // The whole title. Its end names the browser, and Name would cut that off.
                    var words=new System.Text.StringBuilder(2048);
                    GetWindowText(h,words,words.Capacity);
                    string title=words.ToString();
                    if(title.Length==0)return;
                    var answer=await PrivateCheck(h,ProcessName(due.Key.Process),ClassOf(h),title,token).ConfigureAwait(false);
                    privacy.Answer(due,answer==PrivateWindow.Answer.Unsure?null:answer==PrivateWindow.Answer.Normal);
                }catch(Exception){} // Not proven, so it stays out.
                finally{Volatile.Write(ref asking,0);}
            },CancellationToken.None);
        }

        void Start(){
            CancellationToken token;
            lock(gate)token=life.Token;
            if(Interlocked.CompareExchange(ref working,1,0)!=0)return;
            _=Task.Run(async()=>{
                try{while(!token.IsCancellationRequested && (ReadControls() | await ReadText(token).ConfigureAwait(false))){}}
                catch(OperationCanceledException){}
                catch(Exception){failures++;}
                finally{Volatile.Write(ref working,0);}
            },CancellationToken.None);
        }

        // One bulk request for the window in use. Other windows keep a gap.
        bool ReadControls(){
            var h=Target(window);
            if(h==IntPtr.Zero || Environment.TickCount64<nextControls || !Viewable(h))return false;
            window=h;
            if(!Open(h))return false;
            var area=Bounds(h);
            if(index.Next(SceneRead.Controls,area,Environment.TickCount64,ControlQuietMs).IsEmpty)return false;
            long version=index.Version;
            var clock=Stopwatch.StartNew();
            try{
                var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None};
                foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty})cache.Add(p);
                var types=new[]{ControlType.Button,ControlType.TabItem,ControlType.MenuItem,ControlType.Edit,ControlType.ComboBox,
                    ControlType.ListItem,ControlType.TreeItem,ControlType.Hyperlink,ControlType.RadioButton,ControlType.CheckBox};
                var filter=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                    new PropertyCondition(AutomationElement.IsEnabledProperty,true),new PropertyCondition(AutomationElement.IsPasswordProperty,false),
                    new OrCondition(types.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray()));
                var found=new List<(string,string,Rectangle)>();
                using(cache.Activate())
                    foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,filter)){
                        var c=a.Cached;var r=c.BoundingRectangle;
                        if(string.IsNullOrWhiteSpace(c.Name) || r.IsEmpty || r.Width<2 || r.Height<2)continue;
                        found.Add((Clean(c.Name,300),c.ControlType.ProgrammaticName.Replace("ControlType.",""),
                            Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom))));
                    }
                if(Bounds(h)==area)index.PublishControls(area,version,found);
            }finally{
                // A slow app is asked less often.
                nextControls=Environment.TickCount64+Math.Max(1000,4*clock.ElapsedMilliseconds);
                ledger.Read(SceneRead.Controls,clock.Elapsed.TotalMilliseconds);
            }
            return true;
        }

        async Task<bool> ReadText(CancellationToken token){
            Rectangle area=default,crop=default;byte[]? pixels=null;long version=0;
            // Nothing was readable at this version, so nothing is now.
            if(index.Version==rested)return false;
            lock(gate){
                token.ThrowIfCancellationRequested();
                int limit=(int)OcrEngine.MaxImageDimension-2*Margin;
                foreach(var eye in eyes){
                    var all=eye.Display.Bounds;
                    // Protected windows are already black in these pixels.
                    area=index.Next(SceneRead.Text,all,Environment.TickCount64,TextQuietMs);
                    if(area.IsEmpty)continue;
                    area.Width=Math.Min(area.Width,limit);area.Height=Math.Min(area.Height,limit);
                    crop=Rectangle.Intersect(Rectangle.Inflate(area,Margin,Margin),all);
                    pixels=new byte[crop.Width*crop.Height*4];
                    for(int y=0;y<crop.Height;y++)
                        Buffer.BlockCopy(eye.Pixels,((crop.Top-all.Top+y)*all.Width+crop.Left-all.Left)*4,pixels,y*crop.Width*4,crop.Width*4);
                    version=index.Version;
                    break;
                }
                if(pixels==null && Environment.TickCount64-changed>=TextQuietMs)rested=index.Version;
            }
            if(pixels==null)return false;
            var clock=Stopwatch.StartNew();
            var lines=new List<SceneWord[]>();
            // Windows OCR needs 40 pixels each way. Anything smaller holds no readable word.
            if(crop.Width>=40 && crop.Height>=40){
                var engine=OcrEngine.TryCreateFromUserProfileLanguages()??throw new InvalidOperationException("Missing OCR language.");
                using var image=SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Bgra8,crop.Width,crop.Height,BitmapAlphaMode.Ignore);
                var result=await engine.RecognizeAsync(image);
                double turn=(result.TextAngle??0)*Math.PI/180;
                foreach(var line in result.Lines)
                    lines.Add(line.Words.Select(w=>new SceneWord(w.Text,SceneText.Place(w.BoundingRect.X,w.BoundingRect.Y,w.BoundingRect.Width,w.BoundingRect.Height,turn,crop))).ToArray());
            }
            Array.Clear(pixels);
            // The index refuses a read that began before it was last cleared.
            index.PublishText(area,version,lines.SelectMany(SceneText.Split));
            ledger.Read(SceneRead.Text,clock.Elapsed.TotalMilliseconds);
            // Rest as long as the read took.
            await Task.Delay((int)clock.ElapsedMilliseconds,token).ConfigureAwait(false);
            return true;
        }
        internal SceneAsk? Ask(IntPtr h,string goal){
            if(Operator.Sequence(goal) || Intent.IsDiscussion(goal) || AtPointer(goal) || PositionIn(goal).Length>0 ||
               PlaybackRequest(goal).Length>0 || NearbyMatch(goal).Success)return null; // The index holds names, not positions.
            string label=DirectLabel(goal);
            long age;
            lock(gate)age=seen==0?long.MaxValue:Environment.TickCount64-seen;
            if(TooShort(label) || age>1000 || !Viewable(h) || !Open(h))return null;
            var clock=Stopwatch.StartNew();
            var found=index.Find(label,Bounds(h),p=>GetAncestor(WindowFromPoint(p),2) is var top && (top==h || PopupOf(h,top)));
            return new(found,clock.Elapsed.TotalMilliseconds,age,index.Count.Gaps);
        }
        internal void Compare(SceneAsk asked,IntPtr h,Proposal plan){
            Rectangle? place=null;
            var route=SceneRoute.Asked;
            if(plan.Action=="click"){
                if(int.TryParse(plan.Value.TrimStart('#'),out int id)){
                    var view=current;
                    if(view==null || view.Window!=h || id<1 || id>view.Items.Count)return;
                    var item=view.Items[id-1];var r=item.Rect;
                    place=Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
                    route=ReferenceEquals(view.Named,item)?SceneRoute.Named:SceneRoute.Planner;
                }else{
                    if(plan.X<0 || plan.Y<0)return;
                    var b=Bounds(h);
                    place=new(b.Left+(int)Math.Round(plan.X*(b.Width-1)/1000d),b.Top+(int)Math.Round(plan.Y*(b.Height-1)/1000d),1,1);
                    route=SceneRoute.Point;
                }
            }else if(plan.Action!="stop")return;
            ledger.Lookup(DateTime.UtcNow,SceneLedger.Judge(asked.Found,place),route,asked.Found,asked.LookupMs,asked.FrameAgeMs,asked.Gaps);
        }
    }
}
