using System;
using System.IO;

namespace DrewOrbit;

// These are off until the person turns them on, in Settings. Each has a small file that exists only while it is on.
internal static class NewParts{
    internal static bool Watch,Routines,Jobs;
    static string folder="";
    static string Of(string name)=>Path.Combine(folder,name+".txt");
    internal static void Load(string where){
        folder=where;Watch=File.Exists(Of("watch-for-something"));Routines=File.Exists(Of("routines"));Jobs=File.Exists(Of("shown-jobs-on"));
        TextEdit.On|=File.Exists(Of("edit-text"));
        BeforeAfter.On|=File.Exists(Of("before-and-after"));
        LongerJobs.On|=File.Exists(Of("mouse-and-longer-jobs"));
    }
    // False when it could not be kept. It then counts only until Godview closes.
    internal static bool Save(){
        try{
            Keep("watch-for-something",Watch);Keep("routines",Routines);Keep("shown-jobs-on",Jobs);Keep("edit-text",TextEdit.On);
            Keep("before-and-after",BeforeAfter.On);Keep("mouse-and-longer-jobs",LongerJobs.On);
            return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }
    static void Keep(string name,bool on){if(on)File.WriteAllText(Of(name),"on");else File.Delete(Of(name));}
}
public partial class Popup{
    void OpenTaughtJobs(object sender,System.Windows.RoutedEventArgs e)=>OpenJobs();
    void SetupNewParts(){
        if(!check)NewParts.Load(Folder);
        Switch(WatchForSwitch,NewParts.Watch,on=>{NewParts.Watch=on;if(!on)StopWatchFor();});
        Switch(RoutineSwitch,NewParts.Routines,on=>{NewParts.Routines=on;if(!on)ForgetJobs();});
        Switch(JobSwitch,NewParts.Jobs,on=>{NewParts.Jobs=on;if(!on)ForgetJobs();});
        Switch(EditTextSwitch,TextEdit.On,on=>TextEdit.On=on);
        Switch(BeforeAfterSwitch,BeforeAfter.On,on=>BeforeAfter.On=on);
        Switch(LongerJobsSwitch,LongerJobs.On,on=>LongerJobs.On=on);
        void Switch(System.Windows.Controls.CheckBox box,bool on,Action<bool> set){
            box.IsChecked=on;
            // Not Click: a screen reader or voice control changes the box without one.
            box.Checked+=(_,_)=>Changed();box.Unchecked+=(_,_)=>Changed();
            void Changed(){set(box.IsChecked==true);if(!NewParts.Save())Caption("That could not be saved. It counts until Godview closes.");}
        }
    }
}
