using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using F=System.Windows.Forms;
namespace DrewOrbit;

public static partial class Desktop{
    internal sealed record Scene(Board Board,string Controls,string? Image,Rectangle Visible,double Scale);
    internal enum ScenePlace{Here,Behind,Gone}
    static readonly BoundedReader scenes=new(),sceneChecks=new();
    // Null means the app did not answer in time.
    internal static Task<Scene?> ReadScene(nint window,CancellationToken token)=>
        scenes.TryRead(stop=>{
            string controls=Inspect(window,stop);
            var view=RequireView(window);
            var items=new List<Choice>();
            for(int i=0;i<view.Items.Count;i++){
                var r=view.Items[i].Rect;
                if(r.IsEmpty || double.IsInfinity(r.Width) || r.Width<1 || r.Height<1)continue;
                items.Add(new(i+1,view.Items[i].Label,new((int)r.Left,(int)r.Top,(int)r.Width,(int)r.Height)));
            }
            string? image=null;
            try{image=Operator.Capture(window);}
            catch(InvalidOperationException) when(items.Count>0){}
            catch(Win32Exception) when(items.Count>0){}
            stop.ThrowIfCancellationRequested();
            // One display keeps sizes right when a window spans two scales.
            var screen=view.Layout.Select(m=>m.Bounds).OrderByDescending(b=>TeachLayout.Overlap(b,view.Bounds)).First();
            var visible=Rectangle.Intersect(view.Bounds,screen);
            if(visible.Width<80 || visible.Height<60)throw Error("Make that window larger, then ask again.");
            return new Scene(new(window,view.Bounds,view.Title,view,items.ToArray()),controls,image,visible,LabelSurface.ScaleAt(screen));
        },TimeSpan.FromSeconds(7),token);

    internal static ScenePlace WhereIs(Scene scene){
        var board=scene.Board;
        if(!IsWindowVisible(board.Window) || IsIconic(board.Window) || Name(board.Window)!=board.Title ||
           !GetWindowRect(board.Window,out var r) || Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom)!=board.Area ||
           !Monitors().SequenceEqual(((View)board.State).Layout))return ScenePlace.Gone;
        return Target(board.Window)==board.Window?ScenePlace.Here:ScenePlace.Behind;
    }
    sealed class Answer{internal bool Same;}
    // True means every watched control is where it was. Null means no answer yet.
    internal static Task<bool?> SceneUnchanged(Scene scene,int[] controls,CancellationToken token)=>
        TeachCheck.Ask(async()=>{
            var answer=await sceneChecks.TryRead(_=>new Answer{Same=controls.All(id=>Unchanged(((View)scene.Board.State).Items[id-1]))},
                TimeSpan.FromMilliseconds(900),token);
            return answer?.Same;
        },token);
}

// Dispatcher-owned. Drawings stay until cleared, stopped, ten minutes pass or
// the window under them moves or changes. They never send input.
public partial class Popup{
    TeachOverlay? drawing;
    Desktop.Scene? drawingScene;
    TeachShape[] drawn=[];
    int[] drawingWatch=[];
    F.Timer? drawingTimer;
    bool drawingHinted;

    void ClearDrawings(){
        drawingTimer?.Dispose();drawingTimer=null;
        var old=drawing;drawing=null;drawingScene=null;drawn=[];drawingWatch=[];
        old?.Close();old?.Dispose();
    }

    async Task<string> TeachTurn(TeachRequest request,string words,nint window,Desktop.Pointing? point,CancellationToken token){
        if(request.Kind==TeachKind.Clear){bool any=drawing!=null;ClearDrawings();return any?"Cleared the drawings.":"There are no drawings on the screen.";}
        if(window==0 || !Desktop.Viewable(window))return "Bring the app you want me to draw on to the front, then ask again.";
        if(brain.Online!=null && !brain.OnlineVision)return "Window sharing is off for this provider.";
        Desktop.Scene? scene;
        using(await ClearView.Begin(this,window,token))scene=await Desktop.ReadScene(window,token);
        token.ThrowIfCancellationRequested();
        if(scene==null)return "I couldn’t read that window in time. Please try again.";
        if(scene.Image==null && scene.Board.Items.Length==0)return "I can’t see that window well enough to draw on it.";
        var controls=scene.Board.Items.ToDictionary(c=>c.Id,c=>c.Bounds);
        string? pointer=null;
        point=point!=null && Now-point.At<=5000?point:Desktop.PointNow();
        if(point!=null && point.Window==window && scene.Board.Area.Contains(point.Cursor)){
            var (x,y)=Desktop.Normalize(scene.Board.Area,point.Cursor);pointer=$"{x},{y}";
        }
        Thread(words,"Working out what to draw…");
        string input=JsonSerializer.Serialize(new{userRequest=words,pointer,picture=scene.Image!=null,controls=scene.Controls});
        var plan=TeachPlan.Parse(await brain.Plan(TeachPlan.Rules,input,scene.Image,token,words),controls.Keys.ToHashSet());
        token.ThrowIfCancellationRequested();
        if(plan.Marks.Length==0)return plan.Dropped==0 && plan.Say!=""?plan.Say:"I couldn’t place that reliably, so I drew nothing. Try naming the button or area.";
        if(Desktop.WhereIs(scene)!=Desktop.ScenePlace.Here)return "The window changed while I was looking. Please ask again.";
        bool adding=request.Kind==TeachKind.Add && drawing!=null && drawingScene is {} earlier &&
            earlier.Board.Window==window && earlier.Board.Area==scene.Board.Area && earlier.Board.Title==scene.Board.Title;
        TeachShape[] kept=adding?drawn:[];
        var added=TeachLayout.Arrange(plan.Marks,controls,scene.Board.Area,scene.Visible,scene.Scale,
            text=>TeachOverlay.Measure(text,scene.Scale),kept,request.Color,true);
        if(added.Length==0)return kept.Length>=TeachLayout.MaxShapes?"The screen is full of drawings. Say “clear the drawings” first.":
            "I couldn’t place that reliably, so I drew nothing. Try naming the button or area.";
        var watch=TeachLayout.Watch(plan.Marks,added,controls);
        if(watch.Length>0 && await Desktop.SceneUnchanged(scene,watch,token)==false)return "That part of the window moved while I was looking. Please ask again.";
        token.ThrowIfCancellationRequested();
        ClearDrawings();
        var next=new TeachOverlay([..kept,..added],scene.Visible,scene.Scale);
        try{next.Present();}catch{next.Dispose();throw;}
        drawing=next;drawingScene=scene;drawn=[..kept,..added];drawingWatch=watch;
        WatchDrawing(next,scene);
        int missed=plan.Dropped+plan.Marks.Length-added.Length;
        string answer=missed>0?$"I could place only {added.Length} of {added.Length+missed} marks. "+plan.Say:
            plan.Say!=""?plan.Say:added.Length==1?"I marked it.":$"I drew {added.Length} marks.";
        if(!drawingHinted){drawingHinted=true;answer=answer.TrimEnd()+" Say “clear the drawings” when you’re done.";}
        return answer;
    }

    void WatchDrawing(TeachOverlay overlay,Desktop.Scene scene){
        var timer=drawingTimer=new F.Timer{Interval=250};
        long nextCheck=Now+1000;bool checking=false;var looks=new TeachCheck();
        timer.Tick+=async (_,_)=>{
            if(drawing!=overlay || checking)return;
            try{
                var place=Desktop.WhereIs(scene);
                if(place==Desktop.ScenePlace.Gone || overlay.Expired){ClearDrawings();return;}
                // Another app is in front. Come back when this window does.
                if(place==Desktop.ScenePlace.Behind){overlay.Hide();return;}
                if(drawingWatch.Length>0 && (Now>=nextCheck || !overlay.Visible)){
                    checking=true;
                    bool? same;
                    try{same=await Desktop.SceneUnchanged(scene,drawingWatch,CancellationToken.None);}finally{checking=false;}
                    nextCheck=Now+1000;
                    if(drawing!=overlay)return;
                    var next=looks.Take(same);
                    if(next==TeachCheck.Next.Clear){ClearDrawings();return;}
                    if(next==TeachCheck.Next.LookAgain){nextCheck=Now;return;}
                    if(Desktop.WhereIs(scene)!=Desktop.ScenePlace.Here)return;
                }
                overlay.Present();
            }catch(Exception e){
                // This handler has no caller. An error leaving it would close Godview.
                System.Diagnostics.Trace.WriteLine("Drawing check ended: "+e.GetType().Name);
                if(drawing==overlay)try{ClearDrawings();}catch(Exception x) when(x is InvalidOperationException or ExternalException){}
            }
        };
        timer.Start();
    }
}
