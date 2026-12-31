using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using F=System.Windows.Forms;
using Scene=DrewOrbit.FloatingReply.Scene;

namespace DrewOrbit;

// The answer that writes itself behind a small dark circle. It only shows text. It
// never takes a click, except on its own X, and never the focus. When nothing is
// shown, nothing runs and no picture is kept. Lives on the thread of FloatingReply.
internal sealed class ReplyStage:IDisposable{
    // What the rest of Godview may know about it, from any thread.
    internal sealed record Seen(bool Visible,string Text,Point? Corner,Rectangle? Where);
    internal static readonly Seen Nothing=new(false,"",null,null);
    volatile Seen state=Nothing;
    internal Seen State=>state;
    // After every change, also one asked for from outside.
    internal void Tell(){
        var now=stage==Stage.Off?Nothing:new Seen(true,next?.Text??text,Corner,paint==null?null:Body);
        if(now!=state)state=now;
    }
    enum Stage{Off,Trip,Play,Change}
    readonly ReplySurface plate=new(),dot=new(),marks=new();
    readonly ReplyClose cross=new();
    // For the time in which nothing moves.
    readonly F.Timer timer=new(){Interval=15};
    // For movement: one frame for each picture of the display.
    readonly ReplyPace pace=new();
    readonly Bell bell;
    bool moving,called;
    // Asks for the next frame through the message queue, so that everything else that
    // waits there gets its turn between two frames.
    sealed class Bell:F.NativeWindow,IDisposable{
        [StructLayout(LayoutKind.Sequential)] struct Message{public nint Window;public uint Kind;public nint W,L;public uint Time;public Point At;public uint Extra;}
        [DllImport("user32.dll")] static extern bool PostMessageW(nint h,uint message,nint w,nint l);
        [DllImport("user32.dll")] static extern bool PeekMessageW(out Message m,nint h,uint from,uint to,uint remove);
        [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Message m);
        const int Frame=0x8001;
        readonly Action next;
        internal Bell(Action next){this.next=next;CreateHandle(new());}
        internal void Ring()=>PostMessageW(Handle,Frame,0,0);
        protected override void WndProc(ref F.Message m){
            if(m.Msg!=Frame){base.WndProc(ref m);return;}
            // Windows hands out a click only when nothing else waits.
            while(PeekMessageW(out var mouse,0,0x200,0x20E,1))DispatchMessageW(ref mouse);
            next();
        }
        public void Dispose()=>DestroyHandle();
    }
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Func<bool> closable;
    ReplyMorph? morph;
    Stage stage;
    Scene? scene;
    string text="",raw="";
    ReplyText.Row[][] pages=[];
    int page;
    ReplyMotion? motion;ReplyPaint? paint;ReplyTrip? trip;
    Rectangle marksBox;bool marksDone;
    Bitmap? crossImage;
    Point at;                // Canvas corner of the text.
    ReplyPaint? shown;Point shownAt;
    double began;
    (string Text,Scene Scene)? next;
    PointF? circle;          // Where the circle is, while it is visible.
    ReplyMotion.Frame? drawn;double drawnAt;
    bool leaving;
    double? frozen;          // The moment of writing at which it was cut off.
    double leaveTime;bool fades;
    ReplyLook look=ReplyStyle.Trail;
    double textSize=1;
    // The person's choice. It counts from the next reply on.
    internal ReplyLook Style{get;set;}=ReplyStyle.Trail;
    internal double Speed{get;set;}=1;
    internal double TextSize{get;set;}=1;
    // Where the text starts, to keep it there when only its look changes.
    internal Point? Corner=>stage is Stage.Play or Stage.Change && paint!=null?new(at.X+paint.Soft,at.Y+paint.Soft):null;

    // closable: false while Godview works. The X takes clicks and could be in its way.
    internal ReplyStage(Func<bool> closable){
        this.closable=closable;bell=new(Next);
        timer.Tick+=(_,_)=>{timer.Stop();Step();};cross.Pressed+=()=>{Stop();Tell();Closed?.Invoke();};
    }
    // The person pressed the X.
    internal Action? Closed{get;set;}
    // The next frame comes with the next picture of the display.
    void Run(){timer.Stop();moving=true;if(!called){called=true;bell.Ring();}}
    // Nothing changes for a while.
    void Sleep(double time){moving=false;pace.Rest();timer.Interval=(int)Math.Clamp(time,1,1000);timer.Start();}
    void Next(){
        called=false;if(!moving)return;
        pace.Wait();
        double start=ReplyPace.Moment;Step();pace.Worked(start);
        if(moving && !called){called=true;bell.Ring();}
    }
    void Step(){double start=ReplyPace.Moment;Tick();Tell();Drew?.Invoke(start,ReplyPace.Moment-start);}
    // For measuring only: when a frame began and how long it took, in milliseconds.
    internal Action<double,double>? Drew{get;set;}
    static string Flat(string t)=>t.Replace('\n',' ');
    // False when there is no good place. The caller then shows the words elsewhere.
    internal bool Show(string words,Scene where,bool again=false){bool shown=Place(words,where,again);Tell();return shown;}
    bool Place(string words,Scene where,bool again){
        // Captions arrive on one line and the final answer with its line breaks.
        string said=Flat(words).Trim();words=ReplyText.Clean(words);
        if(words.Length==0)return false;
        if(!again && stage!=Stage.Off && !leaving && where.Work==scene!.Work && !(stage==Stage.Play && Now>=motion!.Leaves)){
            if(said==raw)return true;
            string a=Flat(text),b=Flat(words);
            // The same words again, or the start of what is already there.
            if(a.StartsWith(b,StringComparison.Ordinal))return true;
            int same=0;while(same<a.Length && same<b.Length && a[same]==b[same])same++;
            if(same>=Shown() && Grow(words,where)){raw=said;return true;}
        }
        if(stage==Stage.Off){if(!Start(words,where))return false;raw=said;return true;}
        if(Fit(words,where)==null)return false;
        raw=said;next=(words,where);if(!leaving)Leave(false);
        return true;
    }
    int Shown(){
        if(stage!=Stage.Play || motion==null)return 0;
        return pages.Take(page).Sum(p=>p.Sum(r=>r.Text.Length+1))+motion.LettersAt(Now);
    }
    double Now=>clock.Elapsed.TotalMilliseconds-began;
    double Widest(Scene where,double s,ReplyLook style){
        double em=ReplyStyle.Font*s;
        return Math.Min(ReplyStyle.Widest*em,where.Work.Width-2*ReplyStyle.Margin*where.Scale-2*em)-2*style.Side*em;
    }
    (ReplyText.Row[][] Pages,Rectangle Place)? Fit(string words,Scene where){
        double s=ReplyStyle.Crisp(where.Scale*TextSize),widest=Widest(where,s,Style);
        if(widest<4*ReplyStyle.Font*s)return null;
        var made=ReplyPaint.Measured(s,measure=>ReplyText.Pages(words,widest,measure));
        if(made.Length==0)return null;
        var sizes=made.Select(p=>ReplyPaint.Room(new ReplyMotion(p,s,Style,Style.Letters))).ToArray();
        var most=new Size(sizes.Max(x=>x.Width),sizes.Max(x=>x.Height));
        room=(int)Math.Ceiling(new ReplyMotion(made[0],s,Style,Style.Letters).Room);
        return ReplyPlace.Choose(where.Work,most,where.Scale,where.Ring??where.About,where.KeepClear,where.Windows,
            Style.Plate.A==0?where.Busy:null,where.Spot,room) is {} r?(made,r):null;
    }
    bool Start(string words,Scene where){
        if(Fit(words,where) is not {} fit)return false;
        text=words;scene=where;pages=fit.Pages;page=0;textSize=TextSize;look=Style.At(Speed);
        Load(0);
        at=new(fit.Place.X-paint!.Soft,fit.Place.Y-paint.Soft);
        centered=Math.Abs(fit.Place.X-ReplyPlace.Center(where.Work,fit.Place.Width-room))<=1;
        Center(false);
        var first=motion!.Dot(0);Point to=new(at.X+paint.Soft+(int)first.X,at.Y+paint.Soft+(int)first.Y);
        // A circle that is already there goes on. Anywhere else it is not flown over.
        bool stays=where.Ring==null && circle is {} c && ReplyTrip.Distance(c,to)<1.5*motion.Em;
        (Point,Point)? arrow=null;
        if(where.Ring is {} ring){
            var body=new Rectangle(new(at.X+paint.Soft,at.Y+paint.Soft),Size.Ceiling(motion.Size));
            if(where.Work.Contains(new Point(ring.Left+ring.Width/2,ring.Top+ring.Height/2))){
                arrow=ReplyPlace.Arrow(body,ring,where.Scale);
                // Without a ring the arrow must be there. Close to the words it goes on to the middle of the thing.
                if(arrow==null && where.ArrowOnly)arrow=ReplyPlace.Arrow(body,new(ring.Left+ring.Width/2,ring.Top+ring.Height/2,0,0),where.Scale);
            }
        }
        trip=new(to,look,motion.Em,!stays,where.ArrowOnly?null:where.Ring,arrow);
        began=clock.Elapsed.TotalMilliseconds;drawn=null;marksDone=true;stage=Stage.Trip;
        if(trip.Ring.Length+trip.Arrow.Length>0){marksBox=paint.MarksBox(trip);marksDone=false;}
        if(motion.Still){
            // No movement: the finished ring, arrow and text.
            if(!marksDone)DrawMarks(double.MaxValue/4,1);
            stage=Stage.Play;
        }
        Run();Tick();
        return stage!=Stage.Off;
    }
    void Load(int settled){
        paint?.Dispose();
        var rows=pages[page];int letters=pages.Sum(p=>p.Sum(r=>ReplyText.Letters(r.Text)));double s=ReplyStyle.Crisp(scene!.Scale*textSize);
        motion=new(rows,s,look,ReplyText.Speed(letters,look),LabelSurface.Reduced || ReplyText.Whole(text),settled);
        paint=new(rows,s,look);
    }
    // A streamed reply got longer. What is written stays, and the circle goes on.
    bool Grow(string words,Scene where){
        bool trips=stage==Stage.Trip;
        double t=Now;int shown=trips?0:motion!.LettersAt(t);bool finished=!trips && t>=motion!.Written;
        double s=ReplyStyle.Crisp(scene!.Scale*textSize);
        var made=ReplyPaint.Measured(s,measure=>ReplyText.Pages(words,Widest(scene,s,look),measure,Math.Max(ReplyStyle.Lines,pages[page].Length)));
        if(page>=made.Length)return false;
        var size=ReplyPaint.Room(new ReplyMotion(made[page],s,look,look.Letters));
        var place=ReplyPlace.Grow(new(at.X+paint!.Soft,at.Y+paint.Soft),size,scene.Work,scene.Scale);
        // Never grow over the thing it explains, or onto a private window. It is written again beside it.
        if((where.Ring??where.About) is {} about && about.IntersectsWith(new(place,size)) || ReplyPlace.Blocked(new(place,size),where.Windows))return false;
        // On its way the circle needs the same first letter to go to.
        if(trips && place!=new Point(at.X+paint.Soft,at.Y+paint.Soft))return false;
        text=words;pages=made;Load(finished?shown:0);
        if(!trips)began=clock.Elapsed.TotalMilliseconds-Math.Max(motion!.Still?0:look.Appear,shown==0?Math.Min(t,motion.TimeOf(0)):motion.TimeOf(shown));
        at=new(place.X-paint.Soft,place.Y-paint.Soft);drawn=null;
        // On its way the circle keeps its goal. The words are centered when it arrives.
        if(!trips)Center(true);
        Run();
        return true;
    }
    // Words in the middle of the display stay in the middle while they grow.
    const double Sliding=260;
    bool centered;int room;(int From,int To,double Began)? slide;
    void Center(bool smooth){
        slide=null;
        if(!centered || paint==null || motion==null || scene is not {} s)return;
        var size=ReplyPaint.Room(motion);int margin=(int)Math.Round(ReplyStyle.Margin*s.Scale);
        int x=Math.Max(s.Work.Left+margin,Math.Min(ReplyPlace.Center(s.Work,(int)motion.Size.Width),s.Work.Right-margin-size.Width));
        var there=new Rectangle(new(x,at.Y+paint.Soft),size);
        if(x-paint.Soft==at.X || (s.Ring??s.About) is {} about && about.IntersectsWith(there) || ReplyPlace.Blocked(there,s.Windows))return;
        if(smooth && !motion.Still)slide=(at.X,x-paint.Soft,clock.Elapsed.TotalMilliseconds);
        else at.X=x-paint.Soft;
    }
    void Slide(){
        if(slide is not {} s)return;
        double part=(clock.Elapsed.TotalMilliseconds-s.Began)/Sliding;
        at.X=s.From+(int)Math.Round((s.To-s.From)*ReplyMotion.Ease(part));
        if(part>=1)slide=null;
    }
    internal bool Writing=>stage==Stage.Trip || stage==Stage.Play && !leaving && (Now<motion!.Written || page+1<pages.Length);
    // Shows the finished text in another look, size or place. Null when the words
    // are not up any more. Size is the biggest one that fits, up to the asked one.
    internal double? Change(ReplyLook style,double size,Scene where,bool carry){
        if(leaving || stage!=Stage.Play && stage!=Stage.Change || motion==null || paint==null)return null;
        double had=TextSize;var hadStyle=Style;
        (ReplyText.Row[][] Pages,Rectangle Place)? fit=null;Style=style;
        for(int i=Array.IndexOf(ReplyStyle.Sizes,size);i>=0 && fit==null;i--){TextSize=ReplyStyle.Sizes[i];fit=Fit(text,where);}
        if(fit is not {} f){TextSize=had;Style=hadStyle;return null;}
        var before=paint.Frame(motion,motion.Quiet);var corner=at;bool moved=where.Work!=scene!.Work;
        // The X is as big as its display wants it.
        if(where.Scale!=scene.Scale){HideCross();crossImage?.Dispose();crossImage=null;}
        double old=textSize;string kind=carry?"carry":Math.Abs(old-TextSize)>.01?"size":"look";
        scene=where;pages=f.Pages;page=Math.Min(page,pages.Length-1);textSize=TextSize;look=Style.At(Speed);
        if(carry)DropMarks();
        Load(int.MaxValue);slide=null;centered=Math.Abs(f.Place.X-ReplyPlace.Center(where.Work,f.Place.Width-room))<=1;
        at=new(f.Place.X-paint.Soft,f.Place.Y-paint.Soft);
        var after=paint.Frame(motion!,motion!.Quiet);
        morph?.Dispose();
        morph=new(kind,before,corner,after,at,look,motion.Em,Point.Round(motion.Text(0))+new Size(paint.Soft,paint.Soft+(int)(motion.Em*.66)));
        HideCross();stage=Stage.Change;began=clock.Elapsed.TotalMilliseconds;frozen=null;drawn=null;
        if(motion.Still)began-=morph.Time;
        Run();Tick();Tell();
        return TextSize;
    }
    // "Stop", an interruption or the X: the writing ends now and everything fades.
    internal void Stop(){next=null;Leave(true);}
    // A new request or changed words: the text is wiped away.
    internal void Clear(){next=null;Leave(false);}
    void Leave(bool fade){
        if(stage==Stage.Off)return;
        leaving=true;
        if(stage==Stage.Change){EndMorph();frozen=motion!.Quiet;began=clock.Elapsed.TotalMilliseconds;fades=fade;leaveTime=fade?ReplyStyle.Stop:look.Wipe;return;}
        if(stage==Stage.Trip || motion!.Still){if(next==null)circle=null;Finish();return;}
        if(frozen==null && Now<motion.Leaves){frozen=Now;began=clock.Elapsed.TotalMilliseconds;fades=fade;leaveTime=fade?ReplyStyle.Stop:look.Wipe;}
        cross.Hide();Run();
    }
    void EndMorph(){stage=Stage.Play;morph?.Dispose();morph=null;dot.Hide();}
    void Tick(){
        try{
            if(stage==Stage.Off){Halt();return;}
            if(stage==Stage.Trip){
                double way=Now;
                if(!marksDone && !DrawMarks(way,1))return;
                if(way<trip!.Ends){
                    var (image,corner)=paint!.Moving(trip,way);
                    using(image)if(!dot.Frame(image,corner) || !OwnOverlay.SeeThrough(dot.Handle)){Drop();return;}
                    circle=trip.At(way).At;return;
                }
                stage=Stage.Play;began=clock.Elapsed.TotalMilliseconds-look.Appear;Center(true);
            }
            if(stage==Stage.Change){
                double done=Now/morph!.Time;
                if(done<1){
                    var (image,corner,middle)=morph.At(done);
                    shown=null;
                    using(image)if(!plate.Frame(image,corner) || !OwnOverlay.SeeThrough(plate.Handle)){Drop();return;}
                    var (circled,spot)=paint!.Still(middle);
                    using(circled)if(!dot.Frame(circled,spot) || !OwnOverlay.SeeThrough(dot.Handle)){Drop();return;}
                    return;
                }
                EndMorph();
                // The time to read starts again.
                began=clock.Elapsed.TotalMilliseconds-motion!.Quiet;
            }
            Slide();
            double t=Now;
            if(frozen is {} cut){
                if(t>=leaveTime){frozen=null;Finish();return;}
                Draw(cut,t/leaveTime);return;
            }
            bool over=t>motion!.Written && Over() && Reading();
            // Someone who is reading it with the pointer on it is not finished.
            if(over && t>motion.Leaves-400 && t<motion.Leaves){began+=t-(motion.Leaves-400);t=Now;}
            if(t>=motion.Ends){
                if(!leaving && page+1<pages.Length){page++;Load(0);Center(false);began=clock.Elapsed.TotalMilliseconds;drawn=null;t=0;}
                else{Finish();return;}
            }
            Draw(t,0);
            if(stage==Stage.Off)return;
            if(over && closable())ShowCross();else HideCross();
            // Awake often enough to see the pointer arrive.
            double rest=motion.NextChange(t)-t;
            // The last letters and the tail are drawn to their end first.
            if(rest>20 && slide==null)Sleep(Math.Min(rest,over?60:120));else Run();
        }catch(Exception e){
            // This handler has no caller. An error leaving it would close Godview.
            Trace.WriteLine("Floating reply ended: "+e.GetType().Name);
            try{Drop();}catch(Exception x) when(x is InvalidOperationException or ExternalException){}
        }
    }
    bool DrawMarks(double t,double alpha){
        using var image=paint!.Marks(trip!,marksBox,t);
        using var faded=alpha<1?ReplyPaint.Faded(image,alpha):null;
        if(!marks.Frame(faded??image,marksBox.Location) || !OwnOverlay.SeeThrough(marks.Handle)){Drop();return false;}
        if(alpha==1 && trip!.Drawn(t))marksDone=true;
        return true;
    }
    // The thing moved, or it is gone. The words stay.
    internal void DropMarks(){marks.Hide();marksDone=true;if(scene!=null)scene=scene with{Ring=null,About=null};}
    void Draw(double t,double gone){
        var now=motion!.At(t);
        if(gone==0 && drawn==now && shownAt==at && t-drawnAt>look.Fade+look.Tail*ReplyStyle.TailStep+20)return;
        if(drawn!=now)drawnAt=t;
        drawn=now;
        var dirty=paint!.Paint(motion,t);double alpha=1;
        if(gone>0){if(fades)alpha=1-gone;else{paint.Wipe(ReplyMotion.Ease(gone));dirty=new(Point.Empty,paint.Canvas.Size);}}
        // Another page has another picture and place. Windows then needs all of it.
        bool same=shown==paint && shownAt==at;shown=null;
        if(!plate.Frame(paint.Canvas,at,same?dirty:null,alpha) || !OwnOverlay.SeeThrough(plate.Handle)){Drop();return;}
        shown=paint;shownAt=at;
        if(dot.Visible)dot.Hide();
        double left=gone>0?1-gone:1-now.Wiped;
        if(left<1 && marks.Visible && !DrawMarks(double.MaxValue/4,left))return;
        circle=now.Radius>1?new(at.X+paint.Soft+now.Circle.X,at.Y+paint.Soft+now.Circle.Y):null;
    }
    // The displays changed. Windows may have moved what is up, and what rests is not drawn again by itself.
    internal void Again(){
        if(stage==Stage.Off)return;
        shown=null;drawn=null;HideCross();
        if(marks.Visible && trip!=null && marksDone && !DrawMarks(double.MaxValue/4,1))return;
        Run();
    }
    Rectangle Body=>new(at.X+paint!.Soft,at.Y+paint.Soft,(int)motion!.Size.Width,(int)motion.Size.Height);
    // A pointer that was left lying there does not keep the words up for good.
    Point pointer;long pointerMoved;
    bool Reading(){
        if(F.Cursor.Position is var p && p!=pointer){pointer=p;pointerMoved=Environment.TickCount64;}
        return Environment.TickCount64-pointerMoved<ReplyStyle.Reading;
    }
    bool Over(){
        var p=F.Cursor.Position;
        return Body.Contains(p) || cross.Visible && cross.Bounds.Contains(p);
    }
    internal void HideCross(){if(cross.Visible)cross.Hide();}
    void ShowCross(){
        crossImage??=ReplyPaint.Cross(scene!.Scale);
        var spot=new Point(Body.Right-crossImage.Width/3,Body.Top-crossImage.Height*2/3);
        spot=new(Math.Clamp(spot.X,scene!.Work.Left,scene.Work.Right-crossImage.Width),Math.Clamp(spot.Y,scene.Work.Top,scene.Work.Bottom-crossImage.Height));
        cross.Frame(crossImage,spot);
        cross.Bounds=new(spot,crossImage.Size);
    }
    void Finish(){
        var waiting=next;var last=circle;
        Drop();
        // Where the circle was. Only an answer that begins right there keeps it.
        if(waiting is {} n){circle=last;Start(n.Text,n.Scene);}
    }
    void Halt(){timer.Stop();moving=false;pace.Rest();}
    // At once, without a movement. Nothing runs and no picture is kept afterwards.
    internal void Drop(){
        Halt();next=null;frozen=null;leaving=false;circle=null;stage=Stage.Off;
        plate.Hide();dot.Hide();marks.Hide();cross.Hide();
        morph?.Dispose();morph=null;shown=null;
        paint?.Dispose();paint=null;crossImage?.Dispose();crossImage=null;motion=null;trip=null;
        text=raw="";pages=[];page=0;
    }
    public void Dispose(){
        Drop();
        timer.Dispose();bell.Dispose();plate.Dispose();dot.Dispose();marks.Dispose();cross.Dispose();
    }
}
