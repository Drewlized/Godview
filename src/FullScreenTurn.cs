using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Interop;
using F=System.Windows.Forms;
namespace DrewOrbit;

public static partial class Desktop{
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int FilmStyle(nint h,int index);
    [DllImport("user32.dll",EntryPoint="IsZoomed")]static extern bool FilmZoomed(nint h);
    [DllImport("user32.dll")]static extern nint OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")]static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformationW(nint h,int index,StringBuilder name,int size,out int needed);
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]static extern bool FocusSystemInfo(uint action,uint value,out int result,uint flags);
    // A shell notification hint is not a focus lock. A second logged-on
    // profile can report "not present" on an active interactive desktop.
    // Never switch on a screen saver, a secure desktop or a failed check.
    static bool InteractiveForeground(nint front){
        if(front==0 || !IsWindowVisible(front) || !FocusSystemInfo(0x72,0,out var saver,0) || saver!=0)return false;
        var desktop=OpenInputDesktop(0,false,1);
        if(desktop==0)return false;
        try{
            var name=new StringBuilder(256);
            return GetUserObjectInformationW(desktop,2,name,name.Capacity*2,out _) &&
                name.ToString().Equals("Default",StringComparison.OrdinalIgnoreCase) && GetForegroundWindow()==front;
        }finally{CloseDesktop(desktop);}
    }
    // The overlay deliberately hides even for a movie behind another app.
    // A user-requested switch instead checks the app that would lose focus.
    static bool OccupiedForeground(nint front,int state){
        if(state is 3 or 4 || state==1 && !InteractiveForeground(front))return true;
        if(front==0 || front==GetShellWindow())return false;
        if(!ReplyRect(front,out var r) || r.R<=r.L || r.B<=r.T)return true;
        var box=Rectangle.FromLTRB(r.L,r.T,r.R,r.B);
        bool zoomed=FilmZoomed(front) && (FilmStyle(front,-16)&0x00040000)!=0;
        return Monitors().Any(m=>FullScreen.Covers(new(box,zoomed,false,state==2 && !zoomed && box.Contains(m.Bounds)),m.Bounds));
    }
    // Any thread. Programs that don't answer can't hold it up: nothing here asks a program itself.
    internal static Rectangle[] FullScreens(Rectangle[] displays){
        var front=GetForegroundWindow();
        bool asked=SHQueryUserNotificationState(out int state)==0;
        var list=new List<FullScreen.Seen>();
        EnumWindows((h,_)=>{
            if(!Candidate(h) || IsIconic(h) || !ReplyRect(h,out var r) || r.R<=r.L || r.B<=r.T)return true;
            int style=FilmStyle(h,-16),extra=FilmStyle(h,-20);
            var box=Rectangle.FromLTRB(r.L,r.T,r.R,r.B);
            bool ghost=(extra&0x20)!=0 || (extra&0x08000000)!=0;
            // 3: a game owns the display. 2: something fills it.
            bool fills=asked && h==front && (state==3 || state==2 && displays.Any(d=>box.Contains(d)) && !FilmZoomed(h));
            list.Add(new(box,FilmZoomed(h) && (style&0x00040000)!=0,ghost,fills));
            return list.Count<80;
        },0);
        return FullScreen.On(displays,list);
    }
    /// <summary>Godview's own top-most windows, seen or put away here.</summary>
    internal static List<(nint Window,Rectangle Box,bool Wpf)> OwnOnTop(){
        var found=new List<(nint,Rectangle,bool)>();
        EnumWindows((h,_)=>{
            if(!IsWindowVisible(h) || (FilmStyle(h,-20)&8)==0)return true;
            GetWindowThreadProcessId(h,out uint pid);
            if(pid!=Environment.ProcessId || !ReplyRect(h,out var r) || r.R<=r.L || r.B<=r.T)return true;
            var name=new StringBuilder(200);GetClassName(h,name,name.Capacity);
            found.Add((h,Rectangle.FromLTRB(r.L,r.T,r.R,r.B),name.ToString().StartsWith("HwndWrapper",StringComparison.Ordinal)));
            return true;
        },0);
        return found;
    }
}

// Nothing of Godview lies on a full-screen game or film, unless the person talks to it at that moment.
// The microphone, running work and spoken answers go on. Everything comes back when the full screen ends.
public partial class Popup{
    [DllImport("user32.dll",EntryPoint="SetWindowPos")]static extern bool PutAway(nint h,nint order,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll",EntryPoint="IsWindow")]static extern bool StillWindow(nint h);
    readonly FullScreen.Watch films=new();
    // The windows put away. WPF doesn't notice, so the rest of the app goes on as if they were there.
    readonly HashSet<nint> putAway=new();
    long talkedAt=-1;
    bool filmsWatched;
    /// <summary>Displays that Godview stays off now. Empty while the person talks to it.</summary>
    Rectangle[] quietDisplays=[];

    void TalksNow(){
        talkedAt=Now;
        if(films.Now.Length>0)KeepOffFilms();
    }
    bool TalksToGodview=>FullScreen.Talking(talkedAt<0?-1:Now-talkedAt,mode is 2 or 3 or 4 || floating?.Visible==true,AsksNow) || IsActive;
    // A spoken "yes" would count now.
    bool AsksNow=>QuestionOpen || PickOpen || heardOpen is {} heard && Now-heard.Asked<=HeardMs;

    async void WatchFilms(){
        if(filmsWatched || check || fieldMode)return;
        filmsWatched=true;
        bool closed=false;Closed+=(_,_)=>closed=true;
        while(!closed && !Dispatcher.HasShutdownStarted){
            try{
                var displays=F.Screen.AllScreens.Select(s=>s.Bounds).ToArray();
                var began=films.Look(await Task.Run(()=>Desktop.FullScreens(displays)));
                if(closed)return;
                if(began.Length>0 && !TalksToGodview)ClearFor(began);
                if(films.Now.Length>0 || quietDisplays.Length>0 || putAway.Count>0)KeepOffFilms();
            }catch(Exception e) when(e is InvalidOperationException or Win32Exception or ExternalException or ArgumentException){Trace.WriteLine("Full-screen check: "+e.GetType().Name);}
            await Task.Delay(films.Now.Length>0 || quietDisplays.Length>0 || putAway.Count>0?400:1000);
        }
    }
    // What was already there when the game or film began goes for good. It belonged to an earlier moment.
    void ClearFor(Rectangle[] began){
        if(floating?.Where is {} reply && FullScreen.Hidden(reply,began))floating.Drop();
        if(stepWords?.Where is {} words && FullScreen.Hidden(words,began))stepWords.Clear();
        actions?.End();
        foreach(var w in Desktop.OwnOnTop())if(!w.Wpf && FullScreen.Hidden(w.Box,began))PutAway(w.Window,0,0,0,0,0,0x97);
    }
    void KeepOffFilms(){
        var quiet=TalksToGodview?[]:films.Now;
        if(quiet.Length>0 && floating?.Where is {} late && FullScreen.Hidden(late,quiet))floating.Drop();
        if(!quiet.SequenceEqual(quietDisplays)){
            quietDisplays=quiet;LabelSurface.Quiet=quiet;
            SyncEdges();dockLast=null;PollDock();
        }
        // 0x80 hides, 0x40 shows. Never moved, resized, raised or activated here.
        if(quiet.Length>0)foreach(var w in Desktop.OwnOnTop())
            if(w.Wpf && FullScreen.Hidden(w.Box,quiet) && PutAway(w.Window,0,0,0,0,0,0x97))putAway.Add(w.Window);
        foreach(var h in putAway.ToArray()){
            if(!StillWindow(h)){putAway.Remove(h);continue;}
            if(Desktop.ReplyBoxOf(h) is {} box && FullScreen.Hidden(box,quiet))continue;
            putAway.Remove(h);
            // Closed or hidden by the app itself meanwhile: leave it.
            if(HwndSource.FromHwnd(h)?.RootVisual is System.Windows.Window {IsVisible:true})PutAway(h,0,0,0,0,0,0x57);
        }
    }
    // The display for the small bar.
    DockArea? AwayFromFilms(Point pointer){
        if(quietDisplays.Length==0)return DockArea.At(pointer);
        var displays=F.Screen.AllScreens.Select(s=>s.Bounds).ToArray();
        int On(Point p)=>Array.FindIndex(displays,d=>d.Contains(p));
        int home=FullScreen.Home(On(pointer),dockLast is {} last?Array.IndexOf(displays,last.area.Bounds):-1,displays,quietDisplays);
        return home<0?DockArea.At(pointer):DockArea.At(new(displays[home].X+displays[home].Width/2,displays[home].Y+displays[home].Height/2));
    }
}
