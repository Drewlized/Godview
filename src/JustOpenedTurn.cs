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
    internal static bool CloseAdded(string app,HashSet<nint> before,CancellationToken ct){
        // An empty list means it could not be read. Then nothing is known to be new.
        if(before.Count==0)return false;
        nint seen=0;
        for(int i=0;i<30;i++){
            if(ct.WaitHandle.WaitOne(200))return false;
            var now=new List<nint>();
            foreach(var h in Windows())
                try{
                    GetWindowThreadProcessId(h,out uint pid);
                    if(AppWindows.NamesWindow(app.ToLowerInvariant(),ProcessName(pid),Name(h),AutomationClass(h),Browser(h)) || Apps.MatchesProcess(app,(int)pid))now.Add(h);
                }catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){}
            if(JustOpened.Added(before,now,JustOpened.Reuses(app)) is not {} added){seen=0;continue;}
            // Seen twice, so a starting screen that is replaced by the real window is not taken for it.
            if(added!=seen){seen=added;continue;}
            return Candidate(added) && RequestClose(added,0x10,0,0);
        }
        return false;
    }
}
public partial class Popup{
    (string App,HashSet<nint> Before,long At)? opening;
    string takingBack="";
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
        _=Close();
        async Task Close(){
            try{if(await Task.Run(()=>Desktop.CloseAdded(first.App,first.Before,CancellationToken.None)))Flow(id,"closed the app that was corrected");}
            catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){Flow(id,"corrected app left open");}
        }
    }
}
