using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Stays on top of everything for as long as a job is watched. It takes no focus, so using it
// doesn't disturb the job. Closing or hiding it ends the watching.
internal sealed class JobSign:Window{
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int index,int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int high,uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Box r);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    readonly TextBlock text=new(){Foreground=Brushes.White,FontSize=14,VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,12,0)};
    readonly Ellipse dot=new(){Width=11,Height=11,VerticalAlignment=VerticalAlignment.Center};
    readonly Button away;
    IntPtr handle;
    bool moved;
    static readonly Brush red=new SolidColorBrush(Color.FromRgb(255,77,77)),grey=new SolidColorBrush(Color.FromRgb(150,150,150));

    internal JobSign(Action done,Action discard,Action look){
        Title="Godview is watching";WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;ShowActivated=false;Topmost=true;SizeToContent=SizeToContent.WidthAndHeight;WindowStartupLocation=WindowStartupLocation.Manual;
        Button Add(string label,string help,Action act){
            var b=new Button{Content=label,Focusable=false,Cursor=Cursors.Arrow,Padding=new(12,4,12,4),Margin=new(4,0,0,0),FontSize=13,ToolTip=help};
            AutomationProperties.SetName(b,label);b.Click+=(_,_)=>act();return b;
        }
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        row.Children.Add(dot);row.Children.Add(text);
        row.Children.Add(Add("Done","Stop watching and give the job a name",done));
        row.Children.Add(away=Add("Look away","Don’t watch the next part",look));
        row.Children.Add(Add("Don’t save","Stop watching and save nothing",discard));
        Content=new Border{Background=new SolidColorBrush(Color.FromArgb(244,12,16,24)),BorderBrush=red,BorderThickness=new(1.5),CornerRadius=new(12),Padding=new(14,8,10,8),Child=row};
        AutomationProperties.SetLiveSetting(text,AutomationLiveSetting.Polite);
        SourceInitialized+=(_,_)=>{
            handle=new WindowInteropHelper(this).Handle;
            SetStyle(handle,-20,GetStyle(handle,-20)|0x08000000|0x80); // Never active, not in Alt+Tab.
        };
        // It can cover what the job needs, so it can be moved. Then it stays there.
        MouseLeftButtonDown+=(_,_)=>{try{DragMove();moved=true;}catch(InvalidOperationException){}};
        Cursor=Cursors.SizeAll;
        Loaded+=(_,_)=>Follow();
    }
    internal bool InSight=>IsVisible && handle!=IntPtr.Zero && IsWindowVisible(handle) && WindowState!=WindowState.Minimized;
    internal void Say(string state,int steps,bool looking){
        text.Text=state+" · "+(steps==1?"1 step":steps+" steps");
        dot.Fill=looking?red:grey;
        string label=state=="Not looking"?"Keep watching":"Look away";
        away.Content=label;AutomationProperties.SetName(away,label);
    }
    // At the top of the screen where the person works, above other windows that stay on top.
    internal void Follow(){
        if(handle==IntPtr.Zero || !GetWindowRect(handle,out var r))return;
        var front=GetForegroundWindow();
        var area=Forms.Screen.FromHandle(front==IntPtr.Zero?handle:front).WorkingArea;
        SetWindowPos(handle,new IntPtr(-1),area.Left+(area.Width-(r.R-r.L))/2,area.Top+8,0,0,0x0001|0x0010|(moved?0x0002u:0));
    }
}

// Shown only when the microphone is off, so there is a place to type the name.
internal sealed class JobNameWindow:Window{
    internal JobNameWindow(string question,Func<string,string?> save,Action closed){
        Title="Name this job";Width=430;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterScreen;Topmost=true;
        var name=new TextBox{MaxLength=JobRules.MaxName,FontSize=15,Padding=new(6),Margin=new(0,10,0,6)};
        AutomationProperties.SetName(name,"Name of the job");
        var problem=new TextBlock{TextWrapping=TextWrapping.Wrap};
        var ok=new Button{Content="Save",IsDefault=true,Padding=new(16,5,16,5),Margin=new(0,8,8,0)};
        var no=new Button{Content="Don’t save",IsCancel=true,Padding=new(16,5,16,5),Margin=new(0,8,0,0)};
        ok.Click+=(_,_)=>{if(save(name.Text) is string why)problem.Text=why;else Close();};
        no.Click+=(_,_)=>Close();
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};row.Children.Add(ok);row.Children.Add(no);
        var all=new StackPanel{Margin=new(18)};
        all.Children.Add(new TextBlock{Text=question,TextWrapping=TextWrapping.Wrap,FontSize=14});all.Children.Add(name);all.Children.Add(problem);all.Children.Add(row);
        Content=all;
        Loaded+=(_,_)=>name.Focus();Closed+=(_,_)=>closed();
    }
}

// Every saved job with its steps. Nothing here runs a job.
internal sealed class JobsWindow:Window{
    readonly JobStore store;
    readonly ListBox jobs=new(),steps=new();
    readonly TextBox name=new(){MaxLength=JobRules.MaxName,Padding=new(4)},words=new(){MaxLength=JobRules.MaxWords,Padding=new(4)};
    readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new(0,10,0,0)};
    readonly StackPanel wording=new(),also=new();
    readonly TextBlock alsoText=new(){TextWrapping=TextWrapping.Wrap,Margin=new(0,8,0,0)};
    ShownJob? open;

    internal JobsWindow(JobStore store){
        this.store=store;
        Title="My jobs";Width=780;Height=520;MinWidth=620;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var grid=new Grid{Margin=new(16)};
        grid.ColumnDefinitions.Add(new(){Width=new(230)});grid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        foreach(var h in new[]{GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto,GridLength.Auto})grid.RowDefinitions.Add(new(){Height=h});
        void Put(UIElement e,int row,int column,int span=1){Grid.SetRow(e,row);Grid.SetColumn(e,column);Grid.SetColumnSpan(e,span);grid.Children.Add(e);}
        Put(new TextBlock{Text="Jobs you showed me. They are saved only on this PC, encrypted for your Windows account.",TextWrapping=TextWrapping.Wrap,Margin=new(0,0,0,10)},0,0,2);
        AutomationProperties.SetName(jobs,"Jobs");AutomationProperties.SetName(steps,"Steps");AutomationProperties.SetName(name,"Name of the job");AutomationProperties.SetName(words,"Words to type");
        jobs.Margin=new(0,0,12,0);Put(jobs,1,0);Put(steps,1,1);
        Button Add(Panel to,string label,Action act){var b=new Button{Content=label,Padding=new(10,5,10,5),Margin=new(0,8,6,0)};b.Click+=(_,_)=>Try(act);to.Children.Add(b);return b;}
        var left=new WrapPanel();
        Add(left,"Delete job",()=>{
            var job=Chosen();
            if(MessageBox.Show(this,"Delete “"+job.Name+"”? It can’t be brought back.","My jobs",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            store.Delete(job.Id);Reload(default,"Deleted.");
        });
        Add(left,"Delete all",()=>{
            if(MessageBox.Show(this,"Delete every job? They can’t be brought back.","My jobs",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            store.Clear();Reload(default,"All jobs are deleted.");
        });
        Put(left,2,0);
        var right=new StackPanel();
        var rename=new DockPanel{Margin=new(0,8,0,0)};
        var set=new Button{Content="Rename",Padding=new(10,5,10,5),Margin=new(6,0,0,0)};set.Click+=(_,_)=>Try(()=>Save(Chosen() with{Name=JobPhrases.Name(name.Text)??throw new InvalidOperationException("Use a short name, such as “report”.")},"Renamed."));
        DockPanel.SetDock(set,Dock.Right);rename.Children.Add(set);rename.Children.Add(name);right.Children.Add(rename);
        also.Children.Add(alsoText);Add(also,"Forget those words",()=>Save(Chosen() with{Also=null},"Only its name starts it now."));right.Children.Add(also);
        wording.Children.Add(new TextBlock{Text="Words to type. Leave it empty to be asked each time.",Margin=new(0,10,0,3)});wording.Children.Add(words);
        Add(wording,"Save words",()=>{
            int i=Step();
            string text=words.Text.Trim();
            if(JobRules.PrivateText(text))throw new InvalidOperationException("That looks like a password, code or payment detail. I don’t save those. Leave it empty and I’ll ask you.");
            Change(i,Chosen().Steps[i] with{Words=text.Length==0?null:text},"Saved.");
        });
        right.Children.Add(wording);
        var row=new WrapPanel();
        Add(row,"I’ll do this step",()=>{int i=Step();var s=Chosen().Steps[i];if(s.Do!=JobDo.Yours)Change(i,new(JobDo.Yours,s.App,s.AppName,Name:Lower(JobRules.Say(s with{Words=null}))),"You’ll be asked to do that step.");});
        Add(row,"Move up",()=>Move(-1));Add(row,"Move down",()=>Move(1));
        Add(row,"Remove step",()=>{
            var job=Chosen();int i=Step();
            if(job.Steps.Count==1)throw new InvalidOperationException("A job needs a step. Delete the job instead.");
            Save(job with{Steps=job.Steps.Where((_,n)=>n!=i).ToList()},"Step removed.",Math.Min(i,job.Steps.Count-2));
        });
        right.Children.Add(row);Put(right,2,1);Put(status,3,0,2);
        Content=grid;
        jobs.SelectionChanged+=(_,_)=>ShowSteps();
        steps.SelectionChanged+=(_,_)=>ShowWords();
        Reload(default,"");
    }
    static string Lower(string text)=>text.Length==0?text:char.ToLowerInvariant(text[0])+text[1..];
    ShownJob Chosen()=>open??throw new InvalidOperationException("Choose a job first.");
    int Step()=>steps.SelectedIndex>=0?steps.SelectedIndex:throw new InvalidOperationException("Choose a step first.");
    void Change(int i,ShownStep step,string done){var list=Chosen().Steps.ToList();list[i]=step;Save(open! with{Steps=list},done,i);}
    void Move(int by){
        int i=Step(),to=i+by;var list=Chosen().Steps.ToList();
        if(to<0 || to>=list.Count)return;
        (list[i],list[to])=(list[to],list[i]);Save(open! with{Steps=list},"Moved.",to);
    }
    void Save(ShownJob next,string done,int step=-1){
        if(!store.Change(Chosen(),next)){Reload(open!.Id,"This job was changed somewhere else, so I loaded it again.");return;}
        Reload(next.Id,done);steps.SelectedIndex=step;
    }
    void Try(Action act){
        try{act();}
        catch(InvalidOperationException ex){status.Text=ex.Message;}
        catch(Exception ex) when(Problem(ex)){status.Text="Your saved jobs can’t be read or changed right now. Nothing was removed.";}
    }
    static bool Problem(Exception ex)=>ex is System.IO.IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException or System.Text.Json.JsonException or System.IO.InvalidDataException;
    internal void Select(Guid id){if(id!=default)Try(()=>Reload(id,""));}
    void Reload(Guid id,string done){
        IReadOnlyList<ShownJob> all;
        try{all=store.List();}
        catch(Exception ex) when(Problem(ex)){jobs.Items.Clear();open=null;ShowSteps();status.Text="Your saved jobs can’t be read. “Delete all” starts over.";return;}
        jobs.Items.Clear();
        foreach(var job in all)jobs.Items.Add(new ListBoxItem{Content=new TextBlock{Text=job.Name,TextWrapping=TextWrapping.Wrap},Tag=job});
        jobs.SelectedIndex=Math.Max(0,all.ToList().FindIndex(j=>j.Id==id));
        ShowSteps();
        status.Text=done.Length>0?done:all.Count==0?"No jobs yet. Say “watch me do this”, do the job, then say “done”.":"";
    }
    void ShowSteps(){
        open=(jobs.SelectedItem as ListBoxItem)?.Tag as ShownJob;
        steps.Items.Clear();name.Text=open?.Name??"";
        also.Visibility=open?.Also is {Count:>0}?Visibility.Visible:Visibility.Collapsed;
        alsoText.Text="You also call it "+string.Join(", ",(open?.Also??[]).Select(n=>"“"+n+"”"))+".";
        if(open!=null)foreach(string line in JobRules.List(open).Split('\n'))steps.Items.Add(new ListBoxItem{Content=new TextBlock{Text=line,TextWrapping=TextWrapping.Wrap}});
        ShowWords();
    }
    void ShowWords(){
        int i=steps.SelectedIndex;
        bool fill=open!=null && i>=0 && i<open.Steps.Count && open.Steps[i].Do==JobDo.Fill;
        wording.Visibility=fill?Visibility.Visible:Visibility.Collapsed;
        words.Text=fill?open!.Steps[i].Words??"":"";
    }
}
