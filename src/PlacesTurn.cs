using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace DrewOrbit;

// A display was unplugged, plugged in or turned, its size changed, or the taskbar moved. Everything of Godview that is up
// at that moment goes where it belongs now. What appears later asks for its place by itself.
public partial class Popup{
    readonly DispatcherTimer placesLook=new(DispatcherPriority.Background);
    FloatingReply.Scene? replyScene;    // Where the last answer was put, and for which display size.
    bool displaysMoved;int placesLooks;

    void SetupPlaces(){
        placesLook.Tick+=(_,_)=>{
            placesLook.Stop();
            if(Dark || !IsVisible)return; // Asked for again when somebody can see it.
            try{PlaceAgain();}
            catch(Exception e) when(e is InvalidOperationException or Win32Exception or ExternalException or ArgumentException){Trace.WriteLine("Places: "+e.GetType().Name);}
            // Windows tells it before it has moved everything, so there is one more look.
            if(placesLooks++==0){placesLook.Interval=TimeSpan.FromSeconds(1);placesLook.Start();}
        };
        Closed+=(_,_)=>placesLook.Stop();
    }
    void PlacesChanged(bool displays){
        displaysMoved|=displays;
        // After a display slept and came back everything looks as before, but Windows has moved the bar.
        if(displays)dockLast=null;
        DockSoon();
        // One change makes a row of messages. The last one counts.
        placesLooks=0;placesLook.Stop();placesLook.Interval=TimeSpan.FromMilliseconds(250);placesLook.Start();
    }
    void PlaceAgain(){
        bool moved=displaysMoved,all=moved || placesLooks>0;displaysMoved=false;
        if(all)dockLast=null;
        PollDock();
        if(PanelOpen && panel is {} open)PlacePanel(open);
        OwnPlaces.Again();waitBoard?.Corner();SyncEdges();
        if(guideArrow is {IsDisposed:false,Stands:false})HideGuide();
        var screens=Desktop.ReplyScreens();
        if(floating is {Visible:true} reply && replyScene is {} was){
            if(ReplyPlace.Stands(was.Work,was.Scale,screens.Select(s=>(s.Work,s.Scale)))){if(all)reply.Again();}
            else MoveReply(reply);
        }
        if(stepWords?.Where is {} step && !screens.Any(s=>s.Work.Contains(step)))stepWords.Clear();
        if(floatingWords is {Visible:true,IsDisposed:false} caption && (moved || !screens.Any(s=>s.Work.Contains(caption.Bounds))))caption.Again(floating?.Where);
        if(shotPreview!=null && shotShown is {} ask && (moved || !screens.Any(s=>s.Work.Contains(shotPreview.Bounds))))ShowShot(ask);
    }
    // The room it was made for is not there any more. The same words are written again where they fit now.
    void MoveReply(FloatingReply reply){
        string words=reply.Text;
        // What it pointed at has most likely moved too.
        replyPoint=null;replyAbout=null;ringWatch=null;
        if(words.Length==0)return;
        if(Scene() is {} scene && reply.Show(words,scene,true)){replyScene=scene;Remember(words,scene.Work);return;}
        reply.Drop();
        if(mini)(floatingWords??=new FollowCaption()).Present(words,0,Desktop.Target(previous));
    }
}
