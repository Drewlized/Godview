using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace DrewOrbit;

// Reads window identities. Nothing here sends input or changes focus.
public static partial class Desktop
{
    [DllImport("user32.dll",EntryPoint="GetWindowDisplayAffinity")] static extern bool CaptureRule(IntPtr h,out uint mode);
    internal static WindowCard[] WindowCards(){
        var layout=Monitors();
        var known=new Dictionary<uint,(string Name,long Started)>();
        return Windows().Select(h=>Card(h,layout,known)).OfType<WindowCard>().ToArray();
    }
    internal static WindowCard? WindowCardOf(IntPtr h)=>Candidate(h)?Card(h,Monitors(),new()):null;
    static WindowCard? Card(IntPtr h,Monitor[] layout,Dictionary<uint,(string Name,long Started)> known){
        GetWindowThreadProcessId(h,out uint pid);
        if(!known.TryGetValue(pid,out var owner)){
            string name="";long started=0;
            try{
                using var process=Process.GetProcessById((int)pid);
                name=process.ProcessName.ToLowerInvariant();
                started=process.StartTime.ToFileTimeUtc(); // Refused for apps that run as administrator.
            }catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException){}
            known[pid]=owner=(name,started);
        }
        var kind=new StringBuilder(200);
        GetClassName(h,kind,kind.Capacity);
        bool minimized=IsIconic(h);
        int display=0;string place="";
        if(!minimized)
            try{var bounds=Bounds(h);display=Dominant(layout,bounds)?.Number??0;if(layout.Length>1)place=Label(layout,bounds);}
            catch(InvalidOperationException){return null;}
        bool readable;string why="";
        try{Check(h,true);readable=true;}
        catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){readable=false;if(e is InvalidOperationException)why=e.Message;}
        // An app can ask Windows to keep its window out of pictures. If that
        // can't be checked, treat it as hidden.
        bool hidden=!CaptureRule(h,out uint mode) || mode!=0;
        return new(h,pid,owner.Started,kind.ToString(),owner.Name,Name(h),display,place,minimized,readable,hidden,why);
    }
    static IntPtr ChooseOne(IntPtr[] possible){
        if(possible.Length==1)return possible[0];
        var layout=Monitors();
        var known=new Dictionary<uint,(string Name,long Started)>();
        var cards=possible.Select(h=>Card(h,layout,known)).OfType<WindowCard>().ToArray();
        throw cards.Length>1?new WindowChoice.NeededException(cards):Error("Choose a single open window by title.");
    }
    internal static int? ChosenDisplay(string words,IntPtr near){
        var layout=Monitors();
        Monitor? here=Candidate(near) && !IsIconic(near)?Dominant(layout,Bounds(near)):null;
        return SelectMonitor(words,layout,here)?.Number;
    }
}
