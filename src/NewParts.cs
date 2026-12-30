using System;
using System.IO;

namespace DrewOrbit;

// These are off until the person turns them on, in Settings. Each has a small file that exists only while it is on.
internal static class NewParts{
    internal static bool Watch,Routines;
    internal static readonly bool Jobs=false; // Teaching by showing isn’t here yet.
    static string folder="";
    static string Of(string name)=>Path.Combine(folder,name+".txt");
    internal static void Load(string where){folder=where;Watch=File.Exists(Of("watch-for-something"));Routines=File.Exists(Of("routines"));}
    // False when it could not be kept. It then counts only until Godview closes.
    internal static bool Save(){
        try{Keep("watch-for-something",Watch);Keep("routines",Routines);return true;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }
    static void Keep(string name,bool on){if(on)File.WriteAllText(Of(name),"on");else File.Delete(Of(name));}
}
public partial class Popup{
    void SetupNewParts(){
        if(!check)NewParts.Load(Folder);
        WatchForSwitch.IsChecked=NewParts.Watch;RoutineSwitch.IsChecked=NewParts.Routines;
        void Kept(){if(!NewParts.Save())Caption("That could not be saved. It counts until Godview closes.");}
        WatchForSwitch.Click+=(_,_)=>{
            NewParts.Watch=WatchForSwitch.IsChecked==true;
            if(!NewParts.Watch)StopWatchFor();
            Kept();
        };
        RoutineSwitch.Click+=(_,_)=>{
            NewParts.Routines=RoutineSwitch.IsChecked==true;
            if(!NewParts.Routines)ForgetJobs();
            Kept();
        };
    }
}
