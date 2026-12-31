using System;
using System.IO;

namespace DrewOrbit;

// These are off until the person turns them on, in Settings. Each has a small file that exists only while it is on.
internal static class NewParts{
    internal static bool Watch;
    static string folder="";
    static string Of(string name)=>Path.Combine(folder,name+".txt");
    internal static void Load(string where){
        folder=where;Watch=File.Exists(Of("watch-for-something"));
        TextEdit.On|=File.Exists(Of("edit-text"));
        BeforeAfter.On|=File.Exists(Of("before-and-after"));
        LongerJobs.On|=File.Exists(Of("mouse-and-longer-jobs"));
        Office.Microsoft|=File.Exists(Of("word-and-powerpoint"));
        Office.Google|=File.Exists(Of("google-sheets"));
        // This one is on until somebody switches it off.
        Office.Libre&=!File.Exists(Of("libreoffice-off"));
    }
    // False when it could not be kept. It then counts only until Godview closes.
    internal static bool Save(){
        try{
            Keep("watch-for-something",Watch);Keep("edit-text",TextEdit.On);
            Keep("before-and-after",BeforeAfter.On);Keep("mouse-and-longer-jobs",LongerJobs.On);
            Keep("word-and-powerpoint",Office.Microsoft);Keep("libreoffice-off",!Office.Libre);Keep("google-sheets",Office.Google);
            return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }
    static void Keep(string name,bool on){if(on)File.WriteAllText(Of(name),"on");else File.Delete(Of(name));}
}
public partial class Popup{
    void SetupNewParts(){
        if(!check)NewParts.Load(Folder);
        Switch(WatchForSwitch,NewParts.Watch,on=>{NewParts.Watch=on;if(!on)StopWatchFor();});
        Switch(EditTextSwitch,TextEdit.On,on=>TextEdit.On=on);
        Switch(BeforeAfterSwitch,BeforeAfter.On,on=>BeforeAfter.On=on);
        Switch(LongerJobsSwitch,LongerJobs.On,on=>LongerJobs.On=on);
        Switch(LibreSwitch,Office.Libre,on=>Office.Libre=on);
        Switch(GoogleSwitch,Office.Google,on=>Office.Google=on);
        Switch(OfficeSwitch,Office.Microsoft,on=>Office.Microsoft=on);
        // The same boxes, on the page "New abilities" of the settings panel.
        Add("Watch for something","Say “tell me when the download is done”. It looks only at what you name, for an hour at most, and keeps nothing.","watch(?:ing)?(?: for (?:something|things))?|(?:the )?watch for",WatchForSwitch);
        Add("Edit text by talking","Say “make the last sentence bold” or “replace blue with red”. “Undo that” takes it back.","edit(?:ing)? (?:my )?text(?: by (?:talking|voice))?|(?:text|voice) editing",EditTextSwitch);
        Add("Show before and after","When much text changes, you see the old and the new text for a moment. It needs “Edit text by talking”.","before and after|showing before and after",BeforeAfterSwitch);
        Add("Drag, draw and longer jobs","It may drag, double-click and draw, and work through up to 40 steps. Moving your mouse stops it.","drag(?:ging)?(?: and drawing)?|drawing|longer jobs|long jobs|double clicking",LongerJobsSwitch);
        Add("LibreOffice","It works directly in your open document, sheet or presentation, and can bring tables and charts from one to the other. “Undo that” takes it back.","(?:working (?:directly )?in )?libre ?office",LibreSwitch);
        Add("Google Sheets","Say “put the sum of Price in B9” in a sheet in your browser. It uses the page’s own copy, paste and undo, and gives your clipboard back.","(?:working (?:directly )?in )?google sheets?",GoogleSwitch);
        Add("Word and PowerPoint","The same in Microsoft’s own programs. It has not been tried in the real ones yet.","(?:working (?:directly )?in )?(?:(?:microsoft )?word and power ?point|microsoft office)|working (?:directly )?in (?:word|power ?point|documents)",OfficeSwitch);
        void Add(string name,string sentence,string words,System.Windows.Controls.CheckBox box)=>
            NewAbilities.Add(new(name,sentence,words,()=>box.IsChecked==true,on=>box.IsChecked=on));
        void Switch(System.Windows.Controls.CheckBox box,bool on,Action<bool> set){
            box.IsChecked=on;
            // Not Click: a screen reader or voice control changes the box without one.
            box.Checked+=(_,_)=>Changed();box.Unchecked+=(_,_)=>Changed();
            void Changed(){set(box.IsChecked==true);if(!NewParts.Save())Caption("That could not be saved. It counts until Godview closes.");}
        }
    }
}
