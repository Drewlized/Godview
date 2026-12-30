using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;

public static partial class Desktop{
    // Hidden windows too. An app in the tray shows the window it already had.
    internal static HashSet<nint> OpenWindows(){
        HashSet<nint> all=[];
        EnumWindows((h,_)=>{all.Add(h);return true;},IntPtr.Zero);
        return all;
    }
    /// <summary>Closes the window that opening this app has just added. False when there is no such window.</summary>
    internal static bool CloseAdded(string app,string instead,HashSet<nint> before,long since,CancellationToken ct){
        // An empty list means it could not be read. Then nothing is known to be new.
        if(before.Count==0)return false;
        nint seen=0;
        // A click or a key after the correction may be in the new window. Then it stays.
        Touched();
        for(int i=0;i<60;i++){
            if(ct.WaitHandle.WaitOne(200))return false;
            if(Touched())return false;
            // Without a start by Godview, the one new window is the person's own.
            if(!Apps.Started(app,since))continue;
            var now=new List<nint>();
            foreach(var h in Windows())
                try{
                    GetWindowThreadProcessId(h,out uint pid);
                    bool Fits(string name)=>AppWindows.NamesWindow(name.ToLowerInvariant(),ProcessName(pid),Name(h),AutomationClass(h),Browser(h)) || Apps.MatchesProcess(name,(int)pid);
                    // "Outlook" and "Outlook (new)" can both fit. Then it is not known whose window this is.
                    if(Fits(app)){if(!before.Contains(h) && Fits(instead))return false;now.Add(h);}
                }catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){}
            if(JustOpened.Added(before,now,JustOpened.Reuses(app)) is not {} added){seen=0;continue;}
            // Seen twice, so a starting screen that is replaced by the real window is not taken for it.
            if(added!=seen){seen=added;continue;}
            return !ct.IsCancellationRequested && Candidate(added) && RequestClose(added,0x10,0,0);
        }
        return false;
    }
    static bool Touched(){
        bool any=false;
        for(int key=1;key<255;key++)if(GetAsyncKeyState(key)!=0)any=true;
        return any;
    }
}
public partial class Popup{
    (string App,HashSet<nint> Before,long At)? opening;
    string takingBack="";
    CancellationTokenSource? closingOpened;
    // "Stop", a new request or the same app again ends the search for the window.
    partial void KeepOpened(){closingOpened?.Cancel();closingOpened=null;}
    static string? OpensApp(string words)=>PlainSpeech.Whole(words,PlainName) is {} open && open.StartsWith("open ",StringComparison.Ordinal) &&
        Intent.CanonicalApp(open[5..]) is {} app && !app.EndsWith(" settings",StringComparison.OrdinalIgnoreCase) && app is not ("Settings" or "Volume mixer" or "G-Helper")?app:null;
    partial void NoteOpening(string words){
        // Noted at the first words when the app opened early.
        if(OpensApp(words) is not {} app){opening=null;return;}
        if(opening is {} noted && noted.App==app && Now-noted.At<JustOpened.Lifetime)return;
        opening=(app,Desktop.OpenWindows(),Now);
    }
    // A correction inside one sentence only matters here when the app opened early, from its first words.
    partial void TakeBackOpened(string corrected,bool replaced){
        if(!replaced && early==null || opening is not {} first || Now-first.At>JustOpened.Lifetime || OpensApp(corrected) is not {} app || app==first.App)return;
        opening=null;takingBack=early!=null?first.App:"";
        int id=phrase;
        var stop=closingOpened=new CancellationTokenSource();
        _=Close();
        async Task Close(){
            try{if(await Task.Run(()=>Desktop.CloseAdded(first.App,app,first.Before,first.At,stop.Token)))Flow(id,"closed the app that was corrected");}
            catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){Flow(id,"corrected app left open");}
        }
    }
}
