using System;
using System.IO;

namespace DrewOrbit;

// "Watch for something" is off until the person turns it on, in Settings. The file exists only while it is on.
internal static class NewParts{
    internal static bool Watch;
    static string file="";
    internal static void Load(string folder){file=Path.Combine(folder,"watch-for-something.txt");Watch=File.Exists(file);}
    // False when it could not be kept. It then counts only until Godview closes.
    internal static bool Save(){
        try{if(Watch)File.WriteAllText(file,"on");else File.Delete(file);return true;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }
}
public partial class Popup{
    void SetupWatchFor(){
        if(!check)NewParts.Load(Folder);
        WatchForSwitch.IsChecked=NewParts.Watch;
        WatchForSwitch.Click+=(_,_)=>{
            NewParts.Watch=WatchForSwitch.IsChecked==true;
            if(!NewParts.Watch)StopWatchFor();
            if(!NewParts.Save())Caption("That could not be saved. It counts until Godview closes.");
        };
    }
}
