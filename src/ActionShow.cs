using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using F=System.Windows.Forms;

namespace DrewOrbit;

// One small picture. Clicks go through it, it never takes the
// focus, and LabelSurface leaves it out of screen copies before it is first shown.
internal sealed class ActionSpot:ReplySurface{
    Bitmap? image;Point where;byte alpha;
    internal bool Put(Bitmap picture,Point at,double strength){
        byte a=(byte)Math.Clamp(Math.Round(255*strength),0,255);
        if(Visible && ReferenceEquals(image,picture) && where==at && alpha==a)return true;
        if(!ReferenceEquals(image,picture))DropGlyph();
        (image,where,alpha)=(picture,at,a);
        return ShowGlyph(picture,at,a) && OwnOverlay.SeeThrough(Handle);
    }
    // The size Windows suggests on another display would undo the place.
    protected override void WndProc(ref F.Message m){if(m.Msg==0x02E0){m.Result=0;return;}base.WndProc(ref m);}
}

// Shows what Godview does: a light around what it uses. Nothing follows its pointer.
// Runs on the interface thread. The timer runs only while something shows.
internal sealed class ActionShow:IDisposable{
    readonly ActionSpot light=new();
    readonly F.Timer timer=new(){Interval=15};
    readonly Stopwatch clock=Stopwatch.StartNew();
    Rectangle? target;
    Bitmap? glow;Point glowAt;double lit=double.MinValue;Rectangle? litThing;
    double Now=>clock.Elapsed.TotalMilliseconds;
    // False when something else already stands there, such as an answer.
    internal Func<Rectangle,bool> Free{get;set;}=_=>true;
    internal bool Lit=>glow!=null;
    internal ActionShow()=>timer.Tick+=(_,_)=>Guarded(Tick);

    void Guarded(Action draw){
        // This has no caller that could handle an error. The step itself goes on.
        try{draw();}
        catch(Exception e) when(e is Win32Exception or ExternalException or InvalidOperationException or ArgumentException){
            Trace.WriteLine("Action display ended: "+e.GetType().Name);
            try{End();}catch(Exception x) when(x is InvalidOperationException or ExternalException){}
        }
    }
    internal void Note(ActionNote note)=>Guarded(()=>{
        switch(note.Kind){
            case ActionKind.Glide:target=note.Area;break;
            case ActionKind.DragStart:target=null;break;
            case ActionKind.DragEnd:if(note.Area is {} place)Light(place);break;
            case ActionKind.Type:if(note.Area is {} field && !(litThing is {} was && ActionLight.Same(was,field) && Now-lit<2500))Light(field);break;
        }
    });
    // The pointer moved. What it went to lights up when it is there.
    internal void Track(bool arrived)=>Guarded(()=>{
        if(arrived && target is {} thing){
            target=null;
            if(!(litThing is {} was && ActionLight.Same(was,thing) && Now-lit<ActionLight.Ends))Light(thing);
        }
    });
    void Light(Rectangle thing){
        var display=F.Screen.FromRectangle(thing).Bounds;double size=LabelSurface.ScaleAt(thing);
        if(ActionLight.Around(thing,display,size) is not {} around)return;
        int room=ActionLight.Room(size);
        var box=Rectangle.Intersect(Rectangle.Inflate(around,room,room),display);
        if(box.Width<=0 || box.Height<=0 || !Free(box))return;
        light.Hide();glow?.Dispose();
        glow=Outline(around,box,size);glowAt=box.Location;lit=Now;litThing=thing;
        Draw();Wake(15);
    }
    // Dark with a white edge, like the floating reply, so it shows on any color.
    internal static Bitmap Outline(Rectangle around,Rectangle box,double s){
        var image=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(image);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.TranslateTransform(-box.X,-box.Y);
        // Nothing is ever drawn on the thing itself.
        g.ExcludeClip(around);
        double middle=ActionLight.Gap+ActionLight.Edge+ActionLight.Line/2;
        void Stroke(double wide,Color color){
            var r=RectangleF.Inflate(around,(float)(middle*s),(float)(middle*s));
            float d=(float)Math.Min(Math.Min(r.Width,r.Height),16*s);
            using var path=new GraphicsPath();
            path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();
            using var pen=new Pen(color,(float)(wide*s));g.DrawPath(pen,path);
        }
        double full=ActionLight.Line+2*ActionLight.Edge;
        for(int i=3;i>0;i--)Stroke(full+2*ActionLight.Glow*i/3,Color.FromArgb(34,255,255,255));
        Stroke(full,Color.White);Stroke(ActionLight.Line,ReplyStyle.Dark);
        return image;
    }
    void Draw(){
        if(glow==null)return;
        double at=Now-lit;
        if(at>=ActionLight.Ends){light.Hide();glow.Dispose();glow=null;}
        else if(!light.Put(glow,glowAt,ActionLight.Alpha(at,LabelSurface.Reduced)))throw new InvalidOperationException();
    }
    void Tick(){
        Draw();
        if(glow==null){timer.Stop();return;}
        double at=Now-lit;
        Wake(Math.Clamp(ActionLight.Next(at,LabelSurface.Reduced)-at,15,500));
    }
    void Wake(double ms){timer.Stop();timer.Interval=(int)Math.Ceiling(ms);timer.Start();}
    // Everything goes at once.
    internal void End(){
        timer.Stop();target=null;
        light.Hide();glow?.Dispose();glow=null;
    }
    public void Dispose(){
        End();timer.Dispose();light.Dispose();
    }
}

public static partial class Desktop{
    // Set by the window. It never waits and never throws, so a step takes as long as before.
    internal static Action<ActionNote>? ShowAction;
    // The field that just got text. It is looked up on the side, after the typing.
    static void ShowTyping(nint h)=>ShowTyping(h,ShowAction);
    static void ShowTyping(nint h,Action<ActionNote>? show){
        if(show==null)return;
        _=System.Threading.Tasks.Task.Run(()=>{
            try{
                var focus=System.Windows.Automation.AutomationElement.FocusedElement;
                if(focus==null || focus.Current.IsPassword || GetForegroundWindow()!=h || !InWindow(h,focus))return;
                if(ActionNote.Box(focus.Current.BoundingRectangle) is {} box)show(new(ActionKind.Type,new(box.X+box.Width/2,box.Y+box.Height/2),box));
            }catch(Exception e) when(e is System.Windows.Automation.ElementNotAvailableException or InvalidOperationException or ExternalException or ArgumentException or TimeoutException or Win32Exception){}
        });
    }
}

public partial class Popup{
    ActionShow? actions;
    FloatingReply? stepWords;
    bool showReady;
    // Called on the interface thread, once.
    void BeginActionShow(){
        if(showReady)return;
        showReady=true;
        Desktop.ShowAction=note=>{
            // Nothing is drawn along the way of a drag.
            if(note.Kind==ActionKind.DragMove)return;
            Dispatcher.BeginInvoke(DispatcherPriority.Render,()=>TakeNote(note));
        };
        Closed+=(_,_)=>{Desktop.ShowAction=null;actions?.Dispose();actions=null;stepWords?.Dispose();stepWords=null;};
    }
    void TakeNote(ActionNote note){
        if(!IsVisible || Dispatcher.HasShutdownStarted || FullScreen.Hidden(new(note.At,new(1,1)),quietDisplays))return;
        if(note.Area is {} thing && stepWords?.Where is {} words && words.IntersectsWith(Rectangle.Inflate(thing,8,8)))stepWords.Clear();
        (actions??=new ActionShow{Free=NothingThere}).Note(note);
    }
    void ShowPointerWay(bool arrived)=>(actions??=new ActionShow{Free=NothingThere}).Track(arrived);
    // An answer, or its ring around the same thing, is enough.
    bool NothingThere(Rectangle box)=>!(floating?.Where is {} words && words.IntersectsWith(box) || floating?.Visible==true && replyAbout is {} about && about.IntersectsWith(box));


    // A longer job: a few words beside the small bar. They fade by themselves.
    void ShowStep(string act,string value,string description,bool priv=false){
        if(!FloatAllowed || cardReview)return;
        try{
            string words=ActionWords.Step(act,value,description,text=>priv || Sensitive(text) || Desktop.Sensitive(text));
            if(words=="" || System.Windows.PresentationSource.FromVisual(MiniBar)==null || MiniBar.ActualWidth<1)return;
            // The window is bigger than what is seen of it. The words belong beside the bar itself.
            var (a,b)=(MiniBar.PointToScreen(new(0,0)),MiniBar.PointToScreen(new(MiniBar.ActualWidth,MiniBar.ActualHeight)));
            var bar=Rectangle.FromLTRB((int)a.X,(int)a.Y,(int)Math.Ceiling(b.X),(int)Math.Ceiling(b.Y));
            if(Desktop.ReplyScreens().FirstOrDefault(s=>s.Bounds.Contains(Middle(bar))) is not {} screen)return;
            var clear=new System.Collections.Generic.List<Rectangle>{bar};
            if(floating?.Where is {} reply)clear.Add(reply);
            int gap=(int)Math.Round(14*screen.Scale);
            Point Beside(Size size){
                int y=bar.Top+(bar.Height-size.Height)/2;
                return bar.Right+gap+size.Width<=screen.Work.Right-gap?new(bar.Right+gap,y):bar.Left-gap-size.Width>=screen.Work.Left+gap?new(bar.Left-gap-size.Width,y):
                    new(bar.Left+(bar.Width-size.Width)/2,bar.Bottom+gap+size.Height<=screen.Work.Bottom?bar.Bottom+gap:bar.Top-gap-size.Height);
            }
            stepWords??=new(()=>false);
            (stepWords.Style,stepWords.Speed,stepWords.TextSize)=(replyChoice.Style,Math.Max(1,replyChoice.Speed),ReplyChoice.Step(replyChoice.Size,-1));
            stepWords.Show(words,new(screen.Work,screen.Scale,null,[..clear],[..quietDisplays.Select(q=>new ReplyPlace.Cover(q,true)),..Desktop.ReplyCovers(TalksToGodview)],Spot:Beside));
        }catch(Exception e) when(e is InvalidOperationException or Win32Exception or ExternalException or ArgumentException){
            Trace.WriteLine("Step words unavailable: "+e.GetType().Name);
        }
    }
}
