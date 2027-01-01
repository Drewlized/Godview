using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;

namespace DrewOrbit;

public partial class Popup{
    TaskNotesWindow? taskNotes;

    void ShowTaskNotes(){
        if(check || fieldMode)return;
        if(taskNotes==null){
            // Popup itself is topmost. An owned window could not be unpinned.
            var notes=new TaskNotesWindow(ReadNotes,recordedTurns.ContainsValue,TryFindResource(typeof(Button)) as Style);
            notes.SourceInitialized+=(_,_)=>SetWindowDisplayAffinity(new WindowInteropHelper(notes).Handle,0x11);
            notes.Closed+=(_,_)=>taskNotes=null;
            taskNotes=notes;
            notes.Show();
        }
        if(taskNotes is not {} view)return;
        view.RefreshNotes();
        if(view.WindowState==WindowState.Minimized)view.WindowState=WindowState.Normal;
        view.Activate();
    }

    // Use the existing history reader so current privacy and retention rules
    // also apply to old entries. Opening this view never opts anyone in.
    IReadOnlyList<PastTask>? ReadNotes(){
        try{return pastTasks.Enabled?pastTasks.List():null;}
        catch(Exception ex) when(StorageProblem(ex)){throw new InvalidOperationException("Task history is unavailable. Try Refresh in a moment.",ex);}
    }
}

internal sealed class TaskNotesWindow:Window{
    readonly Func<IReadOnlyList<PastTask>?> read;
    readonly Func<Guid,bool> running;
    readonly ListBox list=new(){BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
    readonly TextBox detail=new(){IsReadOnly=true,IsUndoEnabled=false,TextWrapping=TextWrapping.Wrap,
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new(0),Padding=new(12,10,12,10)};
    readonly Button copy=new(){Content="Copy notes",ToolTip="Copy the displayed notes or the selected text"};
    readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,FontSize=13,VerticalAlignment=VerticalAlignment.Center};
    static Brush ColorFor(string hex,Brush contrast)=>SystemParameters.HighContrast?contrast:
        new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

    internal TaskNotesWindow(Func<IReadOnlyList<PastTask>?> read,Func<Guid,bool> running,Style? buttonStyle){
        this.read=read;this.running=running;
        Title="Task notes · Godview";Width=480;Height=570;MinWidth=380;MinHeight=365;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new("Segoe UI Variable Text, Segoe UI");FontSize=14;UseLayoutRounding=true;
        Background=ColorFor("#0C1116",SystemColors.WindowBrush);
        Foreground=ColorFor("#F1F7FF",SystemColors.WindowTextBrush);
        var accent=ColorFor("#9DEFFF",SystemColors.WindowTextBrush);
        var panel=ColorFor("#161E27",SystemColors.WindowBrush);
        if(buttonStyle!=null && !SystemParameters.HighContrast)Resources[typeof(Button)]=buttonStyle;
        var root=new Grid{Margin=new(18)};
        foreach(var size in new[]{GridLength.Auto,new GridLength(2,GridUnitType.Star),new GridLength(3,GridUnitType.Star),GridLength.Auto})
            root.RowDefinitions.Add(new(){Height=size});
        void Add(UIElement element,int row){Grid.SetRow(element,row);root.Children.Add(element);}
        var header=new DockPanel{Margin=new(0,0,0,14)};
        var pin=new CheckBox{Content="Keep on top",Foreground=Foreground,VerticalAlignment=VerticalAlignment.Center,
            VerticalContentAlignment=VerticalAlignment.Center,Padding=new(4,5,0,5)};
        pin.Checked+=(_,_)=>Topmost=true;
        pin.Unchecked+=(_,_)=>Topmost=false;
        DockPanel.SetDock(pin,Dock.Right);header.Children.Add(pin);
        header.Children.Add(new TextBlock{Text="Task notes",FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=Foreground});
        Add(header,0);
        list.Background=panel;list.Foreground=Foreground;
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(list,"Saved tasks, most recent first");
        list.SelectionChanged+=(_,_)=>DisplaySelection();
        Add(new Border{CornerRadius=new(10),Background=panel,Padding=new(6),Child=list,Margin=new(0,0,0,10)},1);
        detail.Background=panel;detail.Foreground=Foreground;detail.CaretBrush=accent;
        AutomationProperties.SetName(detail,"Selected task and recorded steps");
        // Route keyboard and context-menu Copy through the same exclusion flag.
        CommandManager.AddPreviewExecutedHandler(detail,(_,e)=>{
            if(e.Command==ApplicationCommands.Copy){e.Handled=true;if(detail.SelectionLength>0)CopyNotes();}
        });
        Add(new Border{CornerRadius=new(10),Background=panel,Padding=new(2),Child=detail},2);
        var footer=new DockPanel{Margin=new(0,12,0,0)};
        var refresh=new Button{Content="Refresh",ToolTip="Refresh task notes (F5)",Foreground=Foreground};
        refresh.Click+=(_,_)=>RefreshNotes();
        copy.Click+=(_,_)=>CopyNotes();copy.Foreground=accent;
        foreach(var button in new[]{copy,refresh}){
            button.Padding=new(10,6,10,6);button.Margin=new(6,0,0,0);
            button.BorderBrush=ColorFor("#384956",SystemColors.WindowTextBrush);
            AutomationProperties.SetName(button,(string)button.Content);
            DockPanel.SetDock(button,Dock.Right);footer.Children.Add(button);
        }
        status.Foreground=ColorFor("#B9C9D8",SystemColors.WindowTextBrush);
        AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
        footer.Children.Add(status);Add(footer,3);Content=root;
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;Close();}
            else if(e.Key==Key.F5){e.Handled=true;RefreshNotes();}
        };
    }

    internal void RefreshNotes(){
        Guid? selected=(list.SelectedItem as ListBoxItem)?.Tag as Guid?;
        list.Items.Clear();detail.Clear();copy.IsEnabled=false;
        IReadOnlyList<PastTask>? items;
        try{items=read();}
        catch(InvalidOperationException){Empty("Unavailable","I couldn’t read task history. Try Refresh in a moment.");return;}
        if(items==null){Empty("History off","Say “turn on task history” to save future tasks on this PC for seven days.");return;}
        if(items.Count==0){Empty("History on","No tasks saved yet. Refresh after your next desktop task.");return;}
        int index=0;
        foreach(var task in items.OrderByDescending(t=>t.Updated)){
            var outcome=Outcome(task,running(task.Id));
            string caption=$"{task.Updated.LocalDateTime:g}  ·  {outcome}";
            var text=new TextBlock{Text=task.Shown,TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold};
            var row=new StackPanel();
            row.Children.Add(text);row.Children.Add(new TextBlock{Text=caption,FontSize=12});
            var surface=new Border{Child=row,CornerRadius=new(6),Padding=new(9,6,9,6),Background=list.Background};
            var item=new ListBoxItem{Content=surface,Tag=task.Id,DataContext=task,Padding=new(0),Margin=new(0,1,0,1),Foreground=Foreground};
            void Highlight(bool on){
                surface.Background=on?ColorFor("#174052",SystemColors.HighlightBrush):list.Background;
                TextElement.SetForeground(row,on?ColorFor("#CEFAFF",SystemColors.HighlightTextBrush):Foreground);
            }
            Highlight(false);
            item.Selected+=(_,_)=>Highlight(true);item.Unselected+=(_,_)=>Highlight(false);
            AutomationProperties.SetName(item,task.Shown+", "+caption);
            if(selected==task.Id)index=list.Items.Count;
            list.Items.Add(item);
        }
        list.SelectedIndex=index;list.ScrollIntoView(list.SelectedItem);
    }

    void Empty(string state,string message){status.Text=state;detail.Text=message;}
    internal static string Outcome(PastTask task,bool active)=>active && task.Outcome==TaskOutcome.Interrupted?"In progress":
        task.Outcome switch{TaskOutcome.Complete=>"Reported complete",TaskOutcome.Ended=>"Ended",
            TaskOutcome.Stopped=>"Stopped by you",TaskOutcome.Failed=>"Stopped by a problem",_=>"Interrupted"};

    void DisplaySelection(){
        if(list.SelectedItem is not ListBoxItem {DataContext:PastTask task}){detail.Clear();copy.IsEnabled=false;return;}
        string steps=task.Steps.Count==0?"No steps were recorded.":string.Join(Environment.NewLine,task.Steps.Select((step,i)=>$"{i+1}.  {step}"));
        detail.Text=$"{task.Shown}\r\n{Outcome(task,running(task.Id))}  ·  {task.Updated.LocalDateTime:g}\r\n\r\n{steps}";
        detail.ScrollToHome();copy.IsEnabled=true;
        status.Text=$"{list.Items.Count} saved  ·  7 days";
    }

    void CopyNotes(){
        if(!copy.IsEnabled)return;
        bool selected=detail.SelectionLength>0;
        var data=new DataObject();
        data.SetText(selected?detail.SelectedText:detail.Text);
        data.SetData(CopyText.Excluded,new System.IO.MemoryStream(new byte[4]));
        try{Clipboard.SetDataObject(data,true);status.Text=selected?"Selection copied":"Notes copied";}
        catch(ExternalException){status.Text="Clipboard busy. Try again.";}
    }
}
