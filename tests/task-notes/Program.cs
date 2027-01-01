using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DrewOrbit;

// The fixture never shows a window, touches the clipboard or opens real history.
internal static class CopyText{internal const string Excluded="ExcludeClipboardContentFromMonitorProcessing";}
public partial class Popup:Window{
    static bool check=>true;
    static bool fieldMode=>true;
    readonly Dictionary<int,Guid> recordedTurns=new();
    TaskHistory pastTasks=>throw new Exception("No history access in this fixture");
    static bool StorageProblem(Exception ex)=>false;
    static bool SetWindowDisplayAffinity(nint h,uint value)=>throw new Exception("No desktop access in this fixture");
}

internal static class Checks{
    static int count;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);count++;}
    static IEnumerable<T> Find<T>(DependencyObject parent){
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var child=VisualTreeHelper.GetChild(parent,i);
            if(child is T match)yield return match;
            foreach(var item in Find<T>(child))yield return item;
        }
    }
    static double Contrast(Brush foreground,Brush background){
        static double Light(Brush brush){
            var c=((SolidColorBrush)brush).Color;
            static double Linear(double b)=>b<=0.04045?b/12.92:Math.Pow((b+0.055)/1.055,2.4);
            return 0.2126*Linear(c.R/255d)+0.7152*Linear(c.G/255d)+0.0722*Linear(c.B/255d);
        }
        double a=Light(foreground),b=Light(background);
        return (Math.Max(a,b)+0.05)/(Math.Min(a,b)+0.05);
    }
    [STAThread] static void Main(){
        IReadOnlyList<PastTask>? saved=null;
        bool broken=false;
        var now=DateTimeOffset.UtcNow;
        var old=new PastTask(Guid.NewGuid(),"Open Paint",now,now,TaskOutcome.Complete,true,false,true,["Opened Paint"]);
        var latest=TaskHistoryRules.Tidy(new PastTask(Guid.NewGuid(),"search for SECRET",now,now.AddMinutes(1),TaskOutcome.Interrupted,true,false,true,["Clicked Button “SECRET”"]));
        var window=new TaskNotesWindow(()=>broken?throw new InvalidOperationException():saved,id=>id==latest.Id,null);
        var root=(Grid)window.Content;
        var list=Find<ListBox>(root).Single();
        var detail=Find<TextBox>(root).Single();
        var copy=Find<Button>(root).Single(b=>(string)b.Content=="Copy notes");
        var pin=Find<CheckBox>(root).Single();
        window.RefreshNotes();
        Check(list.Items.Count==0 && !copy.IsEnabled && detail.Text.Contains("turn on task history"),"disabled state");
        saved=[];window.RefreshNotes();
        Check(!copy.IsEnabled && detail.Text.Contains("No tasks saved"),"empty state");
        saved=[old,latest];window.RefreshNotes();
        Check(list.Items.Count==2 && detail.IsReadOnly && copy.IsEnabled && detail.Text.Contains("In progress"),"most recent active task");
        Check(!detail.Text.Contains("SECRET") && !AutomationProperties.GetName((ListBoxItem)list.SelectedItem).Contains("SECRET"),"redacted names and notes");
        root.Measure(new Size(364,320));root.Arrange(new Rect(0,0,364,320));root.UpdateLayout();
        Check(list.ActualHeight>42 && detail.ActualHeight>60 && copy.ActualWidth>66 && pin.ActualWidth>75,"controls usable at minimum size");
        var selected=(Border)((ListBoxItem)list.SelectedItem).Content;
        var row=Find<TextBlock>(selected).First();
        double bodyRatio=Contrast(detail.Foreground,detail.Background),rowRatio=Contrast(row.Foreground,selected.Background);
        Console.WriteLine($"Contrast: body {bodyRatio:F2}, selection {rowRatio:F2}");
        Check(SystemParameters.HighContrast || (bodyRatio>7 && rowRatio>7 && Contrast(copy.Foreground,window.Background)>7),"legible text contrast");
        Check(!detail.IsUndoEnabled && AutomationProperties.GetName(detail).Length>0 && AutomationProperties.GetName(list).Length>0,"no undo retention and accessible names");
        list.SelectedIndex=1;
        Check(detail.Text.Contains("Reported complete") && detail.Text.Contains("1.  Opened Paint"),"selection and steps");
        pin.IsChecked=true;Check(window.Topmost,"pin");
        pin.IsChecked=false;Check(!window.Topmost,"unpin");
        saved=[old with{Updated=now.AddHours(1)},latest];window.RefreshNotes();
        Check(list.SelectedIndex==0 && detail.Text.Contains("Paint"),"selection follows stable ID");
        broken=true;window.RefreshNotes();
        Check(!copy.IsEnabled && list.Items.Count==0 && !detail.Text.Contains("Paint"),"failure clears old notes");
        broken=false;saved=[old];window.RefreshNotes();saved=null;window.RefreshNotes();
        Check(list.Items.Count==0 && !copy.IsEnabled && !detail.Text.Contains("Paint"),"disabling removes visible data");
        Check(TaskNotesWindow.Outcome(latest,false)=="Interrupted","ended process is not active");
        window.Close();
        Console.WriteLine($"Verified {count} task notes checks.");
    }
}
