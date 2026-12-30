using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DrewOrbit;

// Draws SettingsPages. It knows nothing about what the settings do. Sizes, colors and
// times come from the sample, in small-bar-settings/values.json.
public partial class SettingsPanel : Window
{
    // The one line to change when the person has chosen: List or Side.
    internal static SettingsLayout Layout=SettingsLayout.List;
    internal const double Gap=14;
    const double ListWidth=324,SideWidth=436,Tall=48+346;
    readonly SettingsPage[] pages;
    readonly Func<string> trouble;
    readonly bool still;
    readonly DispatcherTimer rest=new(){Interval=TimeSpan.FromMilliseconds(400)};
    readonly List<Action> refresh=[];
    Action? settle;
    string page="";
    bool drawing,closing;
    internal bool Going=>closing;
    internal string PageName=>page;

    internal SettingsPanel(SettingsPage[] all,Func<string> problem,bool light,bool noMotion,string open="")
    {
        pages=all.Where(p=>p.Shown.Any()).ToArray();trouble=problem;still=noMotion;
        InitializeComponent();
        Width=Layout==SettingsLayout.Side?SideWidth:ListWidth;Height=Tall;
        Paint(light);
        Rail.Visibility=Layout==SettingsLayout.Side?Visibility.Visible:Visibility.Collapsed;
        CloseButton.Click+=(_,_)=>Leave();
        BackButton.Click+=(_,_)=>{string from=page;bool keys=ByKeyboard;Go(Above(page));if(keys)Focus(from);};
        PreviewKeyDown+=(_,e)=>{
            if(capture!=null){e.Handled=true;Pressed(e.Key==Key.System?e.SystemKey:e.Key==Key.ImeProcessed?e.ImeProcessedKey:e.Key);return;}
            if(e.Key!=Key.Escape || Dropped)return;
            e.Handled=true;Escape();
        };
        PreviewKeyUp+=(_,e)=>{if(capture==null)return;e.Handled=true;Released();};
        rest.Tick+=(_,_)=>Settle();
        Closed+=(_,_)=>{closed=closing=true;Settle();};
        foreach(var p in pages.Where(p=>p.Under=="")){
            var name=new RadioButton{Content=p.Name,Style=(Style)FindResource("Side"),GroupName="pages",Tag=p.Name};
            name.Checked+=(_,_)=>{if(!drawing)Go(p.Name);};
            Names.Children.Add(name);
        }
        Go(open,false);
        Loaded+=(_,_)=>Enter();
    }
    // While Godview listens, Windows gives Esc to the bar, and the bar passes it on.
    internal void Escape(){
        if(Dropped){foreach(var list in Rows.Children.OfType<FrameworkElement>().SelectMany(Inside).OfType<ComboBox>())list.IsDropDownOpen=false;return;}
        if(Undo?.Invoke()!=true)Leave();
    }
    // A drop-down list is a window of its own, and Esc closes only the list.
    internal bool Dropped=>Rows.Children.OfType<FrameworkElement>().SelectMany(Inside).OfType<ComboBox>().Any(c=>c.IsDropDownOpen);
    static IEnumerable<DependencyObject> Inside(DependencyObject from){
        yield return from;
        foreach(var child in LogicalTreeHelper.GetChildren(from).OfType<DependencyObject>())foreach(var more in Inside(child))yield return more;
    }

    bool painted;
    internal void Paint(bool light){
        void Set(string key,string color){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));b.Freeze();Resources[key]=b;}
        // The look of GODVIEW's window. These are the only places with colors.
        Set("Back",light?"#FFFFFF":"#000000");Set("Ink",light?"#06222E":"#FFFFFF");Set("Soft",light?"#49626D":"#A4ADB1");
        Set("Control",light?"#E3EEF2":"#16191B");Set("Rule",light?"#CBDDE4":"#1C2022");Set("Hover",light?"#CBDDE4":"#1B1F21");
        // The chosen orb decides the accent. On white only a darker one can be read.
        Set("Accent",light?"#0B6E80":LookChoices.Accent().One);painted=light;
    }

    internal void Go(string name,bool slide=true){
        Settle();StopKeys();Fresh?.Invoke();Undo=null;
        if(pages.All(p=>p.Name!=name))name="";
        if(name=="" && Layout==SettingsLayout.Side && pages.Length>0)name=pages[0].Name;
        page=name;
        drawing=true;
        try{
            refresh.Clear();Rows.Children.Clear();
            bool side=Layout==SettingsLayout.Side;
            Heading.Text=side || page==""?"Settings":page;
            string under=Above(page);
            BackButton.Visibility=page=="" || side && under==""?Visibility.Collapsed:Visibility.Visible;
            if(side && under!="")Heading.Text=page;
            foreach(RadioButton b in Names.Children)b.IsChecked=(string)b.Tag==(under==""?page:under);
            foreach(var item in page==""?pages.Where(p=>p.Under=="").Select(PageLine):pages.First(p=>p.Name==page).Shown.Select(Draw)){
                if(Rows.Children.Count>0){
                    var rule=new Border{Height=1};rule.SetResourceReference(Border.BackgroundProperty,"Rule");
                    Rows.Children.Add(rule);
                }
                Rows.Children.Add(item);
            }
            Scroll.ScrollToTop();
        }finally{drawing=false;}
        Notice();
        if(slide)Move(Rows,Shift,TranslateTransform.XProperty,12,.14);
    }
    string Above(string name)=>pages.FirstOrDefault(p=>p.Name==name)?.Under??"";
    // After something else changed a setting, for example a spoken request.
    internal void Refresh(){
        drawing=true;
        if(!painted && Resources["Accent"] is SolidColorBrush now && now.Color!=(Color)ColorConverter.ConvertFromString(LookChoices.Accent().One))Paint(false);
        try{foreach(var again in refresh.ToArray())again();}finally{drawing=false;}
        Notice();
    }
    void Notice(){string text=trouble();Trouble.Text=text;Trouble.Visibility=text==""?Visibility.Collapsed:Visibility.Visible;}
    void Changed(Action set){if(drawing)return;set();Refresh();}
    void Settle(){rest.Stop();var done=settle;settle=null;if(done==null)return;done();if(!closing)Notice();}
    void Later(Action? done){settle=done;rest.Stop();if(done!=null)rest.Start();}

    // After a click, a focus ring would only be noise.
    static bool ByKeyboard=>InputManager.Current.MostRecentInputDevice is KeyboardDevice;
    void Focus(string name){foreach(var b in Rows.Children.OfType<Button>())if((string?)b.Tag==name)b.Focus();}

    FrameworkElement Draw(PageRow row)=>pages.FirstOrDefault(p=>p.Name==row.Name) is {} p?PageLine(p with{Now=row.Now}):Quiet(row.Name);
    FrameworkElement PageLine(SettingsPage p){
        var now=Quiet(p.Now());now.TextWrapping=TextWrapping.NoWrap;now.TextTrimming=TextTrimming.CharacterEllipsis;now.TextAlignment=TextAlignment.Right;now.FontSize=14;now.Margin=new(12,0,0,0);
        refresh.Add(()=>now.Text=p.Now());
        var line=new DockPanel{LastChildFill=true};
        line.Children.Add(new TextBlock{Text=p.Name,FontWeight=FontWeights.SemiBold});line.Children.Add(now);
        var b=new Button{Style=(Style)FindResource("Line"),Content=line,Tag=p.Name,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetName(b,p.Name+(now.Text==""?"":", "+now.Text));
        b.Click+=(_,_)=>{bool keys=ByKeyboard;Go(p.Name);if(keys && BackButton.IsVisible)BackButton.Focus();};
        return b;
    }
    TextBlock Quiet(string text)=>new(){Text=text,Style=(Style)FindResource("Quiet")};
    FrameworkElement Label(SettingRow row){
        var all=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(0,6,0,6)};
        all.Children.Add(new TextBlock{Text=row.Name,TextWrapping=TextWrapping.Wrap});
        if(row.Hint!="")all.Children.Add(Quiet(row.Hint));
        return all;
    }
    static T Named<T>(T control,SettingRow row) where T:DependencyObject{
        AutomationProperties.SetName(control,row.Name);
        if(row.Hint!="")AutomationProperties.SetHelpText(control,row.Hint);
        return control;
    }

    FrameworkElement Draw(SettingRow row)=>row switch{
        SwitchRow r=>Draw(r),ChoiceRow r=>Draw(r),SliderRow r=>Draw(r),ListRow r=>Draw(r),
        PageRow r=>Draw(r),SayRow r=>Draw(r),PicksRow r=>Draw(r.Picks),
        ButtonRow r=>Draw(r),KeysRow r=>Draw(r),WordsRow r=>Draw(r),GlideRow r=>Draw(r),
        _=>Extra?.Invoke(this,row)??throw new NotSupportedException(row.GetType().Name)};
    // A page with its own kind of row draws it itself.
    internal static Func<SettingsPanel,SettingRow,FrameworkElement?>? Extra {get;set;}
    internal void Also(Action read)=>refresh.Add(read);
    // Esc first takes back words that are being changed.
    internal Func<bool>? Undo {get;set;}

    FrameworkElement Draw(SayRow row){
        var all=(StackPanel)Label(row);
        ((TextBlock)all.Children[0]).FontWeight=FontWeights.SemiBold;
        var needs=Quiet("");needs.SetResourceReference(TextBlock.ForegroundProperty,"Accent");all.Children.Add(needs);
        void Read(){needs.Text=row.Needs();needs.Visibility=needs.Text==""?Visibility.Collapsed:Visibility.Visible;}
        Read();refresh.Add(Read);
        return all;
    }
    FrameworkElement Draw(SwitchRow row){
        var box=Named(new CheckBox{Style=(Style)FindResource("Switch"),Content=Label(row)},row);
        void Read()=>box.IsChecked=row.Get();
        Read();refresh.Add(Read);
        box.Click+=(_,_)=>Changed(()=>row.Set(box.IsChecked==true));
        return box;
    }
    FrameworkElement Draw(ChoiceRow row){
        var strip=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        string group=Guid.NewGuid().ToString("N");
        foreach(string option in row.Options){
            var b=new RadioButton{Style=(Style)FindResource("Segment"),Content=option,GroupName=group};
            AutomationProperties.SetName(b,row.Name+", "+option);
            b.Checked+=(_,_)=>Changed(()=>row.Set(option));
            strip.Children.Add(b);
        }
        void Read(){string now=row.Get();foreach(RadioButton b in strip.Children)b.IsChecked=(string)b.Content==now;}
        Read();refresh.Add(Read);
        var face=new Border{CornerRadius=new(17),Padding=new(3),Margin=new(0,2,0,10),Child=strip};
        face.SetResourceReference(Border.BackgroundProperty,"Control");
        var all=new StackPanel();all.Children.Add(Label(row));all.Children.Add(face);
        return all;
    }
    FrameworkElement Draw(SliderRow row){
        var text=new TextBlock{Margin=new(0,10,0,0)};
        var slider=Named(new Slider{Minimum=row.Least,Maximum=row.Most,SmallChange=row.Step,LargeChange=row.Step,Margin=new(0,0,0,6)},row);
        void Say(double v){text.Text=row.Name+": "+row.Say(v);AutomationProperties.SetItemStatus(slider,row.Say(v));}
        void Read(){double v=row.Get();slider.Value=v;Say(v);}
        Read();refresh.Add(Read);
        slider.ValueChanged+=(_,_)=>{
            if(drawing)return;
            double v=SettingsWords.Snap(slider.Value,row);
            Changed(()=>row.Set(v));
            Later(row.Done);
        };
        var all=new StackPanel();all.Children.Add(text);all.Children.Add(slider);
        return all;
    }
    FrameworkElement Draw(ListRow row){
        var list=Named(new ComboBox{Width=172,VerticalAlignment=VerticalAlignment.Center,IsEnabled=false},row);
        void Read()=>list.SelectedItem=list.Items.OfType<ListItem>().FirstOrDefault(i=>i.Id==row.Get());
        list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is ListItem item && !drawing)Changed(()=>row.Set(item.Id));};
        _=Fill();
        refresh.Add(Read);
        return Beside(row,list);
        async Task Fill(){
            ListItem[] items;
            try{items=await row.Items();}catch(Exception){items=[];}
            bool was=drawing;drawing=true;
            try{list.ItemsSource=items;list.IsEnabled=items.Length>0;Read();}finally{drawing=was;}
        }
    }
    FrameworkElement Draw(ButtonRow row){
        var b=new Button{Style=(Style)FindResource("Small"),Content=row.Button(),VerticalAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(b,row.Name+", "+row.Button());
        refresh.Add(()=>b.Content=row.Button());
        b.Click+=(_,_)=>{
            // Let the panel go first. A dialog that opens now would otherwise wait behind it.
            if(row.Leaves){Leave(true);Dispatcher.BeginInvoke(row.Run,DispatcherPriority.Background);}
            else{row.Run();Refresh();}
        };
        return Beside(row,b);
    }
    // While it waits, every key goes here instead of closing the panel or moving the focus.
    KeysRow? capture;
    bool held;
    internal bool WaitsForKeys=>capture!=null;
    FrameworkElement Draw(KeysRow row){
        var b=new Button{Style=(Style)FindResource("Small"),VerticalAlignment=VerticalAlignment.Center};
        void Read(){
            b.Content=capture==row?"Press keys…":row.Get();
            AutomationProperties.SetName(b,row.Name+", "+(capture==row?"press the new keys, or Esc to keep the old ones":row.Get()));
        }
        Read();refresh.Add(Read);
        b.Click+=(_,_)=>{capture=capture==row?null:row;held=false;Refresh();};
        b.LostKeyboardFocus+=(_,_)=>StopKeys();
        return Beside(row,b);
    }
    internal void StopKeys(){if(capture==null)return;capture=null;Fresh?.Invoke();if(!closing)Refresh();}
    void Pressed(Key key){
        if(key==Key.Escape){StopKeys();return;}
        if(key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin){held=true;return;}
        var now=Keyboard.Modifiers;
        Choose(new((now.HasFlag(ModifierKeys.Alt)?1u:0)|(now.HasFlag(ModifierKeys.Control)?2u:0)|(now.HasFlag(ModifierKeys.Shift)?4u:0)|(now.HasFlag(ModifierKeys.Windows)?8u:0),(uint)KeyInterop.VirtualKeyFromKey(key)));
    }
    internal void Choose(OpenShortcut keys){
        if(capture is not {} row)return;
        held=false;
        // Keys that can't be used leave it waiting for others.
        if(keys.Problem()==null)capture=null;
        row.Set(keys);Refresh();
    }
    // Ctrl and the others went down and up, and the key between them never arrived.
    internal void Released(){
        if(!held || Keyboard.Modifiers!=ModifierKeys.None)return;
        held=false;capture?.Missed();Refresh();
    }
    FrameworkElement Beside(SettingRow row,FrameworkElement control){
        var line=new DockPanel{MinHeight=48};
        DockPanel.SetDock(control,Dock.Right);control.Margin=new(12,0,0,0);
        line.Children.Add(control);line.Children.Add(Label(row));
        return line;
    }
    FrameworkElement Draw(WordsRow row){
        var box=Named(new TextBox{Height=34,MaxLength=row.Longest},row);
        var example=Quiet(row.Example);example.Margin=new(11,0,8,0);example.VerticalAlignment=VerticalAlignment.Center;example.IsHitTestVisible=false;example.TextWrapping=TextWrapping.NoWrap;example.TextTrimming=TextTrimming.CharacterEllipsis;
        void Read(){if(box.IsKeyboardFocusWithin)return;box.Text=row.Get();example.Visibility=box.Text==""?Visibility.Visible:Visibility.Collapsed;}
        Read();refresh.Add(Read);
        box.TextChanged+=(_,_)=>{
            example.Visibility=box.Text==""?Visibility.Visible:Visibility.Collapsed;
            if(!drawing){row.Set(box.Text);Later(row.Done);}
        };
        box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Settle();}};
        var face=new Grid{Margin=new(0,0,0,10)};face.Children.Add(box);face.Children.Add(example);
        var all=new StackPanel();all.Children.Add(Label(row));all.Children.Add(face);
        return all;
    }
    // The pointer crosses the strip as fast as it will on the screen.
    FrameworkElement Draw(GlideRow row){
        var strip=new Canvas{Height=42,Margin=new(0,6,0,2),ClipToBounds=true,Background=new SolidColorBrush(Color.FromRgb(0xDF,0xF1,0xF7)),IsHitTestVisible=false};
        var goal=new System.Windows.Shapes.Ellipse{Width=18,Height=18,Stroke=new SolidColorBrush(Color.FromRgb(0xFF,0x2E,0x7E)),StrokeThickness=3};
        var move=new TranslateTransform();
        var arrow=new System.Windows.Shapes.Path{Data=Geometry.Parse("M2,1 V16 L6,12.6 8.6,18.6 11.2,17.5 8.6,11.5 H14 Z"),Fill=Brushes.White,Stroke=new SolidColorBrush(Color.FromRgb(6,0x22,0x2E)),StrokeThickness=1.6,RenderTransform=move};
        Canvas.SetRight(goal,14);Canvas.SetTop(goal,12);Canvas.SetLeft(arrow,12);Canvas.SetTop(arrow,11);
        strip.Children.Add(goal);strip.Children.Add(arrow);
        double last=-1;
        void Play(){
            double seconds=row.Seconds(),far=Math.Max(0,strip.ActualWidth-38);
            if(seconds==last || far==0)return;
            last=seconds;
            if(still || seconds<=0){move.BeginAnimation(TranslateTransform.XProperty,null);move.X=far;return;}
            move.X=0;
            move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,far,TimeSpan.FromSeconds(seconds)){BeginTime=TimeSpan.FromSeconds(.25),EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}});
        }
        strip.Loaded+=(_,_)=>Play();refresh.Add(Play);
        strip.SizeChanged+=(_,_)=>strip.Clip=new RectangleGeometry(new Rect(strip.RenderSize),12,12);
        return strip;
    }

    void Move(UIElement what,TranslateTransform by,DependencyProperty way,double from,double seconds){
        if(still)return;
        var time=TimeSpan.FromSeconds(seconds);
        what.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,time){FillBehavior=FillBehavior.Stop});
        by.BeginAnimation(way,new DoubleAnimation(from,0,time){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
    }
    void Enter()=>Move(Sheet,Rise,TranslateTransform.YProperty,14,.2);
    bool closed;
    internal event Action? Leaving;
    // A new page, or keys that were not wanted after all: the last problem is over.
    internal event Action? Fresh;
    internal void Leave(bool now=false){
        if(closed)return;
        bool leaving=closing;
        closing=true;if(!leaving)Leaving?.Invoke();
        Settle();
        if(now || still || !IsLoaded){End();return;}
        if(leaving)return;
        // A clock closes it, because a hidden or busy screen may never finish an animation.
        _=Gone();
        Sheet.BeginAnimation(OpacityProperty,new DoubleAnimation(0,TimeSpan.FromSeconds(.12)));
        Rise.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,TimeSpan.FromSeconds(.12)));
        async Task Gone(){await Task.Delay(130);End();}
    }
    // Closing takes the focus away, and losing the focus closes. Windows' "Close" must not run inside itself.
    bool ending;
    void End(){if(ending || closed)return;ending=true;Close();}
}
