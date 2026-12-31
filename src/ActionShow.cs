using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace DrewOrbit;

// The arrow alone shows where Godview presses. Nothing is drawn around what it uses, before, during or after a press.
// A longer job says its step in a few words, and those make way for the thing it works on.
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
        Closed+=(_,_)=>{Desktop.ShowAction=null;stepWords?.Dispose();stepWords=null;};
    }
    void TakeNote(ActionNote note){
        if(!IsVisible || Dispatcher.HasShutdownStarted || FullScreen.Hidden(new(note.At,new(1,1)),quietDisplays))return;
        if(note.Area is {} thing && stepWords?.Where is {} words && words.IntersectsWith(Rectangle.Inflate(thing,8,8)))stepWords.Clear();
    }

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
