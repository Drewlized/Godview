using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;
using PopupControl=System.Windows.Controls.Primitives.Popup;

namespace DrewOrbit;

public sealed partial class AudioSetup : Window
{
    // WinMM indexes change when devices are unplugged. Save the Windows endpoint
    // ID and resolve it before each recording or playback, including after sleep.
    sealed record Config(string Mic="", string Speakers="", float Gain=1,string Language="en",string WhisperModel="default",bool Cue=false,bool? RemovePcSound=null);
    // Waits for --echo-check on a real PC. Only a choice the person made is saved, so a later version can turn it on for
    // everybody who never touched the switch, and an "off" stays off.
    const bool RemovesPcSound=false;
    sealed record Endpoint(int Index,string Id,string Name);
    internal sealed record HardwareRoute(string Microphone,string Speakers,string MicrophoneFingerprint,
        string SpeakerFingerprint,int MicrophoneIndex,int SpeakerIndex,string Language,string WhisperModel,float Gain);
    static readonly string SettingsFile=Path.Combine(
        AppPaths.LocalDataRoot,"DrewOrbit","audio.json");
    static readonly object SettingsWriteGate=new();
    internal static double LastSettingsWriteMs {get;private set;}

    [DllImport("winmm.dll")] static extern int waveOutGetNumDevs();
    [DllImport("winmm.dll")] static extern int waveInGetNumDevs();
    [DllImport("winmm.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int waveOutMessage(nint device,uint msg,StringBuilder id,nint bytes);
    [DllImport("winmm.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int waveInMessage(nint device,uint msg,StringBuilder id,nint bytes);
    [DllImport("winmm.dll",ExactSpelling=true)]
    static extern int waveOutGetDevCapsW(nint device,out WaveOutCapabilities caps,int size);

    static string Identity(bool mic,int index)
    {
        var id=new StringBuilder(1024);
        const uint QueryFunctionInstanceId=0x811;
        int result=mic?waveInMessage(index,QueryFunctionInstanceId,id,2048):waveOutMessage(index,QueryFunctionInstanceId,id,2048);
        return result==0?id.ToString():"";
    }

    static int Resolve(bool mic,string id)
    {
        if(!string.IsNullOrEmpty(id))
        {
            int count=mic?waveInGetNumDevs():waveOutGetNumDevs();
            for(int i=0;i<count;i++) if(Identity(mic,i)==id) return i;
        }
        return -1;
    }

    static int RequireDevice(bool input,string id)
    {
        int index=Resolve(input,id);
        if(index<0 && !string.IsNullOrEmpty(id))
            throw new IOException(input?"Selected microphone unavailable. Reconnect it or choose another input.":"Selected speakers unavailable. Reconnect them or choose another output.");
        return index;
    }

    static List<Endpoint> ListEndpoints(bool mic)
    {
        var list=new List<Endpoint>{new(-1,"","Windows default")};
        int count=mic?waveInGetNumDevs():waveOutGetNumDevs();
        for(int i=0;i<count;i++)
        {
            try
            {
                string id=Identity(mic,i);
                if(id.Length==0) continue;
                string name=mic?WaveInEvent.GetCapabilities(i).ProductName:
                    waveOutGetDevCapsW(i,out var caps,Marshal.SizeOf<WaveOutCapabilities>())==0?caps.ProductName:$"Output {i+1}";
                // Legacy WinMM display names stop at 31 characters.
                try
                {
                    string type=mic?"Capture":"Render";
                    if(Guid.TryParse(id.Split('.').Last(),out Guid guid))
                    {
                        using var key=Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\{type}\{guid:B}\Properties");
                        if(key?.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2") is string label &&
                           key.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6") is string driver)
                            name=label==driver?label:$"{label} ({driver})";
                    }
                }
                catch { /* Keep the WinMM name when driver details aren't available. */ }
                list.Add(new(i,id,name));
            }
            catch { /* Endpoint changed while enumerating. */ }
        }
        return list;
    }

    static Config ReadConfig()=>ReadConfig(out _);
    static Config ReadConfig(out string? error)
    {
        error=null;
        // Only absence means first launch. A damaged or locked file must not
        // turn an explicit endpoint into permission to use the Windows mapper.
        try
        {
            using var stream=new FileStream(SettingsFile,FileMode.Open,FileAccess.Read,FileShare.Read);
            var saved=JsonSerializer.Deserialize<Config>(stream);
            if(saved?.Mic!=null && saved.Speakers!=null)return saved;
            throw new JsonException("The audio settings document is incomplete.");
        }
        catch(FileNotFoundException){return new();}
        catch(DirectoryNotFoundException){return new();}
        catch(Exception failure) when(failure is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or System.Security.SecurityException)
        {
            error=failure.Message;
            return new("Unavailable saved microphone","Unavailable saved output");
        }
    }
    static void Apply(Voice voice,Config settings)
    {
        voice.Language=Voice.Languages.Contains(settings.Language)?settings.Language:"en";
        var selected=ModelStatus(settings.WhisperModel,voice.Language)==""?settings.WhisperModel:"default";
        voice.WhisperModel=selected;
        ListeningCue.Enabled=settings.Cue;
        voice.RemovePcSound=settings.RemovePcSound??RemovesPcSound;
        voice.Gain=Math.Clamp(settings.Gain,.25f,4);
        // Persist the stable endpoint IDs, but defer WinMM index discovery until the
        // first capture/playback worker. Startup and settings restoration must not enumerate
        // native audio drivers on the WPF dispatcher.
        voice.BindDevices(-1,-1,(input,_)=>RequireDevice(input,input?settings.Mic:settings.Speakers));
    }
    public static void Restore(Voice voice) => Apply(voice,ReadConfig(out _));

    static string Fingerprint(string id)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)))[..12].ToLowerInvariant();

    // Physical acceptance must bind to two explicit, currently present endpoints.
    // Windows default is intentionally rejected because it can silently resolve to
    // a different device after unplug/replug or when the default changes.
    internal static HardwareRoute ReadHardwareRoute()
    {
        Config settings=ReadConfig(out string? error);
        if(error!=null)throw new IOException("Audio settings could not be read: "+error);
        if(string.IsNullOrWhiteSpace(settings.Mic)||string.IsNullOrWhiteSpace(settings.Speakers))
            throw new IOException("Select and save a named microphone and named speakers in GODVIEW Audio settings first.");
        int input=RequireDevice(true,settings.Mic);
        int output=RequireDevice(false,settings.Speakers);
        Endpoint microphone=ListEndpoints(true).FirstOrDefault(x=>x.Id==settings.Mic)
            ??throw new IOException("Selected microphone changed during endpoint enumeration.");
        Endpoint speakers=ListEndpoints(false).FirstOrDefault(x=>x.Id==settings.Speakers)
            ??throw new IOException("Selected speakers changed during endpoint enumeration.");
        return new(microphone.Name,speakers.Name,Fingerprint(settings.Mic),Fingerprint(settings.Speakers),
            input,output,Voice.Languages.Contains(settings.Language)?settings.Language:"en",
            settings.WhisperModel,Math.Clamp(settings.Gain,.25f,4));
    }

    internal static bool IsNamedMicrophonePresent(string fingerprint)
    {
        Config settings=ReadConfig(out string? error);
        return error is null && !string.IsNullOrWhiteSpace(settings.Mic) &&
            Fingerprint(settings.Mic)==fingerprint && Resolve(true,settings.Mic)>=0;
    }

    static SolidColorBrush Paint(string hex)
    {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex)); b.Freeze();return b;
    }
    static readonly Brush ink=Paint("080D15"), white=Paint("F1F7FF"), cyan=Paint("78E6F5"), dim=Paint("A4B8CD"),
        amber=Paint("FFBD75"), line=Paint("293E52"), gunmetal=Paint("111D2B"), hover=Paint("1B3348"),
        menuHover=Paint("25475D"), menuSelected=Paint("1C394D");

    static Binding Templated(string path)=>new(path){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)};

    // Native WPF ComboBox popups inherit the system light theme even inside this
    // transparent dark settings window. Give both selectors an explicit template
    // so the closed control and every popup state use the same readable palette.
    static void StyleDropdown(ComboBox combo)
    {
        combo.Background=gunmetal;
        combo.Foreground=white;
        combo.BorderBrush=line;
        combo.BorderThickness=new Thickness(1);
        combo.Padding=new Thickness(11,0,34,0);
        combo.Focusable=true;
        combo.IsTabStop=true;
        combo.Template=DropdownTemplate();

        var itemBorder=new FrameworkElementFactory(typeof(Border),"surface");
        itemBorder.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        itemBorder.SetValue(Border.BorderBrushProperty,Brushes.Transparent);
        itemBorder.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        itemBorder.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));
        itemBorder.SetValue(Border.PaddingProperty,new Thickness(9,7,9,7));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(ContentControl.ContentProperty));
        content.SetValue(ContentPresenter.ContentTemplateProperty,new TemplateBindingExtension(ContentControl.ContentTemplateProperty));
        content.SetValue(ContentPresenter.ContentTemplateSelectorProperty,new TemplateBindingExtension(ContentControl.ContentTemplateSelectorProperty));
        content.SetValue(ContentPresenter.ContentStringFormatProperty,new TemplateBindingExtension(ContentControl.ContentStringFormatProperty));
        content.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
        content.SetValue(ContentPresenter.RecognizesAccessKeyProperty,true);
        itemBorder.AppendChild(content);
        var itemTemplate=new ControlTemplate(typeof(ComboBoxItem)){VisualTree=itemBorder};
        var selected=new Trigger{Property=ComboBoxItem.IsSelectedProperty,Value=true};
        selected.Setters.Add(new Setter(Border.BackgroundProperty,menuSelected,"surface"));
        selected.Setters.Add(new Setter(Border.BorderBrushProperty,line,"surface"));
        itemTemplate.Triggers.Add(selected);
        var highlighted=new Trigger{Property=ComboBoxItem.IsHighlightedProperty,Value=true};
        highlighted.Setters.Add(new Setter(Border.BackgroundProperty,menuHover,"surface"));
        highlighted.Setters.Add(new Setter(Border.BorderBrushProperty,menuHover,"surface"));
        itemTemplate.Triggers.Add(highlighted);
        var focused=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};
        focused.Setters.Add(new Setter(Border.BorderBrushProperty,cyan,"surface"));
        itemTemplate.Triggers.Add(focused);
        var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};
        disabled.Setters.Add(new Setter(Control.ForegroundProperty,dim));
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty,.62));
        itemTemplate.Triggers.Add(disabled);

        var itemStyle=new Style(typeof(ComboBoxItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty,white));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));
        itemStyle.Setters.Add(new Setter(Control.TemplateProperty,itemTemplate));
        combo.ItemContainerStyle=itemStyle;
    }

    static ControlTemplate DropdownTemplate()
    {
        var root=new FrameworkElementFactory(typeof(Grid));
        var frame=new FrameworkElementFactory(typeof(Border),"surface");
        frame.SetValue(Border.BackgroundProperty,gunmetal);
        frame.SetValue(Border.BorderBrushProperty,line);
        frame.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));
        root.AppendChild(frame);

        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentSourceProperty,"SelectionBoxItem");
        content.SetValue(ContentPresenter.MarginProperty,new Thickness(11,0,34,0));
        content.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Left);
        content.SetValue(ContentPresenter.IsHitTestVisibleProperty,false);
        content.SetValue(ContentPresenter.RecognizesAccessKeyProperty,true);
        root.AppendChild(content);

        var toggle=new FrameworkElementFactory(typeof(ToggleButton));
        toggle.SetValue(ToggleButton.FocusableProperty,false);
        toggle.SetBinding(ToggleButton.IsCheckedProperty,new Binding("IsDropDownOpen"){
            RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent),Mode=BindingMode.TwoWay});
        toggle.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);
        toggle.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Stretch);
        var toggleGrid=new FrameworkElementFactory(typeof(Grid));
        toggleGrid.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var arrow=new FrameworkElementFactory(typeof(TextBlock));
        arrow.SetValue(TextBlock.TextProperty,"⌄");
        arrow.SetValue(TextBlock.FontSizeProperty,17d);
        arrow.SetValue(TextBlock.ForegroundProperty,cyan);
        arrow.SetValue(TextBlock.HorizontalAlignmentProperty,HorizontalAlignment.Right);
        arrow.SetValue(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center);
        arrow.SetValue(FrameworkElement.MarginProperty,new Thickness(0,-2,10,0));
        arrow.SetValue(UIElement.IsHitTestVisibleProperty,false);
        toggleGrid.AppendChild(arrow);
        toggle.SetValue(Control.TemplateProperty,new ControlTemplate(typeof(ToggleButton)){VisualTree=toggleGrid});
        root.AppendChild(toggle);

        var popup=new FrameworkElementFactory(typeof(PopupControl),"PART_Popup");
        popup.SetValue(PopupControl.AllowsTransparencyProperty,true);
        popup.SetValue(PopupControl.FocusableProperty,false);
        popup.SetValue(PopupControl.PlacementProperty,PlacementMode.Bottom);
        popup.SetValue(PopupControl.PopupAnimationProperty,PopupAnimation.Fade);
        popup.SetValue(PopupControl.StaysOpenProperty,false);
        popup.SetBinding(PopupControl.PlacementTargetProperty,new Binding{
            RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});
        popup.SetBinding(PopupControl.IsOpenProperty,new Binding("IsDropDownOpen"){
            RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent),Mode=BindingMode.TwoWay});
        var shell=new FrameworkElementFactory(typeof(Border));
        shell.SetValue(Border.BackgroundProperty,gunmetal);
        shell.SetValue(Border.BorderBrushProperty,line);
        shell.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        shell.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
        shell.SetValue(Border.PaddingProperty,new Thickness(4));
        shell.SetBinding(FrameworkElement.WidthProperty,Templated("ActualWidth"));
        var scroll=new FrameworkElementFactory(typeof(ScrollViewer));
        scroll.SetValue(ScrollViewer.BackgroundProperty,gunmetal);
        scroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);
        scroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);
        scroll.SetValue(ScrollViewer.CanContentScrollProperty,true);
        scroll.SetBinding(ScrollViewer.MaxHeightProperty,Templated("MaxDropDownHeight"));
        scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        shell.AppendChild(scroll);
        popup.AppendChild(shell);
        root.AppendChild(popup);

        var template=new ControlTemplate(typeof(ComboBox)){VisualTree=root};
        var focused=new Trigger{Property=UIElement.IsKeyboardFocusWithinProperty,Value=true};
        focused.Setters.Add(new Setter(Border.BorderBrushProperty,cyan,"surface"));
        template.Triggers.Add(focused);
        var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty,.58));
        template.Triggers.Add(disabled);
        return template;
    }

    static TextBlock Text(string text,double size=14,Brush? color=null,bool bold=false) =>new()
    {
        Text=text,FontSize=size,Foreground=color??white,
        FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis
    };

    static Button Button(string label, bool primary=false)
    {
        var b=new Button{Content=label,Padding=new Thickness(13,6,13,6),Height=36,Cursor=Cursors.Hand,
            Foreground=primary?ink:white,FontSize=13,FontWeight=FontWeights.SemiBold,Background=primary?cyan:gunmetal};
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(PaddingProperty));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty,new TemplateBindingExtension(HorizontalContentAlignmentProperty));
        content.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        border.AppendChild(content);
        b.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
        b.MouseEnter+=(_,_)=>b.Background=primary?white:hover;
        b.MouseLeave+=(_,_)=>b.Background=primary?cyan:gunmetal;
        b.IsEnabledChanged+=(_,_)=>b.Opacity=b.IsEnabled?1:.45;
        return b;
    }

    static DockPanel Row(UIElement left,FrameworkElement right,double top=0)
    {
        var row=new DockPanel{Margin=new Thickness(0,top,0,0)};
        DockPanel.SetDock(right,Dock.Right); row.Children.Add(right); row.Children.Add(left);
        return row;
    }

    internal static readonly string[] RecognitionIds={"default","tiny.en","small.en","large-v3-turbo"};
    internal static string ModelStatus(string id,string lang){
        if(id=="default")return "";
        if(!RecognitionIds.Contains(id))return "Unknown model";
        if(id.EndsWith(".en")&&lang!="en")return "Choose English";
        if(lang=="yue" && id!="large-v3" && id!="large-v3-turbo")return "Requires v3";
        if(!Voice.SupportsWhisperModel(id))return "Unsupported";
        if(!ModelInstaller.WhisperKnown(id))return "Not in verified catalog";
        if(!ModelInstaller.WhisperPresent(id))return "Not installed · "+ModelInstaller.WhisperSize(id);
        return "";
    }
    internal static bool CheckModelConfig(){
        var old=JsonSerializer.Deserialize<Config>("{}");
        return old?.WhisperModel=="default" && RecognitionIds.Distinct().Count()==4 &&
            RecognitionIds.All(id=>JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(new Config(WhisperModel:id)))?.WhisperModel==id)
            && RecognitionIds.Where(id=>id!="default").All(ModelInstaller.WhisperKnown)
            && RecognitionIds.Where(id=>id.EndsWith(".en")).All(id=>ModelStatus(id,"auto")!=""&&ModelStatus(id,"es")!="")
            && ModelStatus("unknown","en")!=""&&ModelStatus("default","auto")==""&&ModelInstaller.CheckManifest();
    }
    readonly CheckBox pcSound=new(){Content="Take videos and music on this PC out of the microphone",Margin=new Thickness(0,5,0,5),Foreground=white};
    readonly CheckBox cue=new(){Content="Play a soft sound when listening starts",Margin=new Thickness(0,10,0,5),Foreground=white};
    readonly ComboBox recognizer=new(){Height=36,FontSize=12,MaxDropDownHeight=315};
    readonly TextBlock modelHint=Text("",12,dim);
    readonly TextBlock installHint=Text("",12,dim);
    readonly Button installSpeech=Button("Install speech models",true),installVoice=Button("Install Kokoro voice pack"),openModels=Button("Open model folder");
    readonly DispatcherTimer downloadClock=new(){Interval=TimeSpan.FromMilliseconds(250)};
    readonly EndpointRefreshQueue endpointChanges=new();
    DispatcherTimer? endpointRefresh;
    readonly Dictionary<string,(TextBlock Detail,ProgressBar Bar,Button Action)> downloadRows=new();
    readonly TextBlock readiness=Text("",13,cyan,true);
    readonly TextBlock downloadSummary=Text("",12,dim);
    readonly StackPanel downloads=new();
    string lastAvailability="";
    string ChosenModel=>(recognizer.SelectedItem as ComboBoxItem)?.Tag as string??"default";
    void PopulateModels(string desired){
        string lang=Voice.Languages[Math.Max(0,language.SelectedIndex)];
        recognizer.Items.Clear();
        foreach(string id in RecognitionIds){
            string why=ModelStatus(id,lang);
            string title=id=="default"?"Automatic · Orbit defaults":
                (id=="large-v3-turbo"?"Turbo (large v3)":char.ToUpperInvariant(id[0])+id[1..].Replace(".en","").Replace("-"," "))+
                (id.EndsWith(".en")?" · English only":" · Multilingual");
            bool downloadable=why.StartsWith("Not installed",StringComparison.Ordinal);
            var item=new ComboBoxItem{Content=title+(why==""?"":"  —  "+why),Tag=id,IsEnabled=why==""||downloadable};
            recognizer.Items.Add(item);
            if(id==desired&&item.IsEnabled)recognizer.SelectedItem=item;
        }
        if(recognizer.SelectedIndex<0){recognizer.SelectedIndex=0;modelHint.Text="Unavailable selection. Using Automatic · "+ModelStatus(desired,lang);}
    }
    readonly ComboBox language=new(){Width=204,Height=36,FontSize=13,MaxDropDownHeight=270};
    readonly Button compare=Button("Test speech");
    readonly TextBlock comparison=Text("",13,dim);
    readonly List<string> results=new();
    readonly System.Diagnostics.Stopwatch captureTime=new();
    long firstPacket;
    bool testing;
    CancellationTokenSource? scoring;
    const string Reference="pause stop cancel mute";
    readonly Button enroll=Button("Learn my voice"),forget=Button("Forget");
    readonly List<float> training=new();
    bool learning,processing;
    float[]? pendingVoice;
    bool changedVoice;
    readonly Voice voice;
    readonly Button input=Button(""),output=Button(""),check=Button("Check mic"),play=Button("Test voice"),
        save=Button("Save audio",true),refresh=Button("Refresh");
    readonly TextBlock gainText=Text("",14,cyan,true), levelText=Text("Mic idle",13,dim),
        status=Text("Changes apply only to Godview.",13,dim);
    readonly Slider gain=new(){Minimum=.25,Maximum=4,TickFrequency=.05,SmallChange=.05,LargeChange=.25,
        IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,IsDirectionReversed=false,Opacity=.001,Height=26,Cursor=Cursors.Hand};
    readonly Border[] meter=new Border[36];
    readonly DispatcherTimer clock=new(){Interval=TimeSpan.FromSeconds(10)};
    Endpoint mic=null!,speakers=null!;
    WaveInEvent? capture;
    CancellationTokenSource? speaking;
    Action? restoreSpeaker;
    readonly List<float> samples=new();
    double displayed;
    bool closed,settingsLoadFailed,settingsChanged,chosePcSound,initializing=true;
    string? settingsLoadError;
    System.Windows.Controls.Primitives.Popup? choices;

    public AudioSetup(Voice voice)
    {
        this.voice=voice;
        StyleDropdown(recognizer);
        StyleDropdown(language);
        Title="Audio · Godview";
        AutomationProperties.SetName(this,"Audio · Godview");
        Width=424; SizeToContent=SizeToContent.Height; MaxHeight=SystemParameters.WorkArea.Height;
        FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI"); Foreground=white; FontSize=14;
        WindowStyle=WindowStyle.None; AllowsTransparency=true; ResizeMode=ResizeMode.NoResize;
        Background=Brushes.Transparent; ShowInTaskbar=false; Topmost=true; UseLayoutRounding=true;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var panel=new StackPanel{Margin=new Thickness(23,19,23,20)};
        Content=new Border{Background=ink,CornerRadius=new CornerRadius(25),BorderThickness=new Thickness(1.4),
            BorderBrush=Paint("344859"),Child=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        var title=Text("Audio",24,white,true);
        title.MouseLeftButtonDown+=(_,_)=>DragMove();
        refresh.Click+=(_,_)=>RefreshEndpoints(mic.Id,speakers.Id);
        panel.Children.Add(Row(title,refresh));
        panel.Children.Add(Row(Text("Microphone",15,white,true),levelText,18));
        foreach(var selector in new[]{input,output})
        {
            selector.Height=42;selector.Margin=new Thickness(0,7,0,0);
            selector.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            bool isInput=selector==input;
            selector.Click+=(_,_)=>ShowPicker(selector,isInput);
        }
        panel.Children.Add(input);
        play.Click+=(_,_)=>TestSpeaker();
        panel.Children.Add(Row(Text("Speakers",15,white,true),play,14));
        panel.Children.Add(output);
        AddHardwareCheck(panel);
        readiness.TextWrapping=TextWrapping.Wrap;
        var setup=Button("Speech setup");
        AutomationProperties.SetLiveSetting(readiness,System.Windows.Automation.AutomationLiveSetting.Polite);
        setup.Click+=(_,_)=>ShowDownloads();
        panel.Children.Add(Row(readiness,setup,8));
        var settings=ReadConfig(out settingsLoadError);
        settingsLoadFailed=settingsLoadError!=null;
        var bars=new UniformGrid{Rows=1,Height=9,Margin=new Thickness(0,15,0,6)};
        for(int i=0;i<meter.Length;i++) bars.Children.Add(meter[i]=new Border{Background=line,CornerRadius=new CornerRadius(2),Margin=new Thickness(1,0,1,0)});
        panel.Children.Add(bars);
        panel.Children.Add(Row(Text("Input gain",13,dim),gainText,6));
        var track=new Grid{Height=32};
        var bed=new Border{Background=line,CornerRadius=new CornerRadius(3),Height=5,Margin=new Thickness(8,0,8,0)};
        var fill=new Border{Background=cyan,CornerRadius=new CornerRadius(3),Height=5,HorizontalAlignment=HorizontalAlignment.Left};
        var thumb=new Border{Width=15,Height=15,CornerRadius=new CornerRadius(8),Background=white,HorizontalAlignment=HorizontalAlignment.Left};
        bed.Child=fill;
        track.Children.Add(bed);track.Children.Add(thumb);track.Children.Add(gain);
        void UpdateGain()
        {
            double d=Math.Max(0,track.ActualWidth-16)*(gain.Value-.25)/3.75;
            fill.Width=d;thumb.Margin=new Thickness(d,0,0,0);
            gainText.Text=gain.Value.ToString("0.00")+"×";
        }
        gain.ValueChanged+=(_,_)=>{UpdateGain();if(!initializing)settingsChanged=true;};
        track.SizeChanged+=(_,_)=>UpdateGain();
        gain.IsKeyboardFocusedChanged+=(_,_)=>thumb.Background=gain.IsKeyboardFocused?amber:white;
        AutomationProperties.SetName(gain,"Input gain");
        gain.Value=Math.Clamp(settings.Gain,.25f,4); panel.Children.Add(track);
        check.Click+=(_,_)=>{if(capture==null) StartMic(); else StopMic(false);};
        panel.Children.Add(Row(Text("10-second local level check",13,dim),check,3));
        compare.Click+=(_,_)=>StartMic(compareSpeech:true);
        var instructions=Text("Say “"+Reference+"” once in 5 seconds. Repeat on the other input. Local only, no actions.",13,dim);
        instructions.TextWrapping=TextWrapping.Wrap;
        panel.Children.Add(Row(instructions,compare,8));
        comparison.TextWrapping=TextWrapping.Wrap;
        comparison.Margin=new Thickness(0,5,0,0);
        panel.Children.Add(comparison);
        panel.Children.Add(Row(Text("Voice filter",15,white,true),forget,12));
        var note=Text("Read aloud for 10 seconds. Only an encrypted voice profile is saved on this PC.",12,dim);
        note.TextWrapping=TextWrapping.Wrap;panel.Children.Add(note);
        enroll.Margin=new Thickness(0,6,0,0);panel.Children.Add(enroll);
        enroll.Click+=(_,_)=>{StartMic(true);};
        forget.Click+=(_,_)=>{pendingVoice=null;changedVoice=true;Notice("Save audio to remove your voice profile.");State();};
        State();
        panel.Children.Add(new Border{Height=1,Background=line,Margin=new Thickness(0,19,0,0)});
        foreach(string code in Voice.Languages){
            string langTitle=code=="auto"?"Auto · detect language":code=="en"?"English":code;
            if(code!="auto" && code!="en")try{langTitle=System.Globalization.CultureInfo.GetCultureInfo(code).EnglishName+" · "+code;}catch{}
            language.Items.Add(langTitle);
        }
        language.SelectedIndex=Math.Max(0,Array.IndexOf(Voice.Languages,voice.Language));
        panel.Children.Add(Row(Text("Speech language",14,white,true),language,10));
        AutomationProperties.SetName(language,"Speech language");
        AutomationProperties.SetHelpText(language,"Choose the language used for local speech recognition.");
        language.ToolTip="Language for speech recognition";
        panel.Children.Add(Text("Whisper · decoding and refinement",14,white,true));
        recognizer.Margin=new Thickness(0,6,0,4);
        AutomationProperties.SetName(recognizer,"Local Whisper model");
        AutomationProperties.SetHelpText(recognizer,"Choose Automatic or an installed local Whisper model. Use the model status below to check availability.");
        recognizer.ToolTip="Local speech recognition model";
        panel.Children.Add(recognizer);
        modelHint.TextWrapping=TextWrapping.Wrap;
        panel.Children.Add(modelHint);
        BuildDownloads();
        panel.Children.Add(downloads);
        installSpeech.Click+=(_,_)=>{
            ModelDownloads.InstallSpeech();
            RefreshDownloads();
        };
        installVoice.Click+=(_,_)=>QueueModel("kokoro-int8");
        openModels.Click+=(_,_)=>{
            try{Directory.CreateDirectory(ModelStore.Root);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe",ModelStore.Root){UseShellExecute=true});}
            catch(Exception error){Notice("Could not open the model folder. "+error.Message,true);}
        };
        downloadClock.Tick+=(_,_)=>RefreshDownloads();
        Loaded+=(_,_)=>{ModelDownloads.Refresh();RefreshDownloads();};
        cue.IsChecked=ListeningCue.Enabled;
        cue.Checked+=(_,_)=>{if(!initializing)settingsChanged=true;};
        cue.Unchecked+=(_,_)=>{if(!initializing)settingsChanged=true;};
        panel.Children.Add(cue);
        pcSound.IsChecked=voice.RemovePcSound;
        pcSound.Checked+=(_,_)=>{if(!initializing)settingsChanged=chosePcSound=true;};
        pcSound.Unchecked+=(_,_)=>{if(!initializing)settingsChanged=chosePcSound=true;};
        panel.Children.Add(pcSound);
        recognizer.SelectionChanged+=(_,_)=>{
            if(!initializing)settingsChanged=true;
            modelHint.Text=ChosenModel=="default"?
                "Local · Godview chooses the recognition path for this language.":"Local · "+ChosenModel+" · Live English may keep the streaming transcript.";
            if(voice.LastWhisper is { } timing)modelHint.Text+="\n"+timing;
            if(!initializing)UpdateInstallHint();
        };
        PopulateModels(settings.WhisperModel);
        language.SelectionChanged+=(_,_)=>{if(!initializing)settingsChanged=true;PopulateModels(ChosenModel);};
        refresh.Click+=(_,_)=>{ModelDownloads.Refresh();PopulateModels(ChosenModel);RefreshDownloads();};
        status.TextWrapping=TextWrapping.Wrap; status.Height=42;status.Margin=new Thickness(0,8,0,5);
        AutomationProperties.SetName(status,"AudioSettingsStatus");
        panel.Children.Add(status);
        var cancel=Button("Cancel");cancel.Click+=(_,_)=>Close();cancel.HorizontalAlignment=HorizontalAlignment.Left;
        save.Click+=(_,_)=>Save();
        panel.Children.Add(Row(cancel,save));
        RefreshEndpoints(settings.Mic,settings.Speakers);
        initializing=false;
        if(settingsLoadFailed)
        {
            Notice("Audio settings could not be read. The original file is preserved. Select both endpoints (or Windows default) to recover.",true);
            status.ToolTip=settingsLoadError;
        }
        clock.Tick+=(_,_)=>StopMic(true);
        // WinMM indexes can move during a hot-plug. Re-enumerate after the
        // device-change burst without polling or changing either selection.
        var devices=endpointRefresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
        devices.Tick+=(_,_)=>{
            devices.Stop();
            if(closed || processing || speaking!=null)return;
            if(capture!=null){
                if(mic.Id.Length==0 || Resolve(true,mic.Id)==mic.Index)return;
                StopMic(false);
            }
            if(choices!=null)choices.IsOpen=false;
            if(endpointChanges.TakeWhenIdle(processing || speaking!=null || capture!=null))
                RefreshEndpoints(mic.Id,speakers.Id);
        };
        System.Windows.Interop.HwndSource? window=null;
        nint OnDeviceChange(nint hwnd,int message,nint wParam,nint lParam,ref bool handled){
            const int DeviceChange=0x0219;
            if(message==DeviceChange){endpointChanges.Changed();StopHardwareCheck("Device change detected. Check both selections and retry.");devices.Stop();devices.Start();}
            return 0;
        }
        SourceInitialized+=(_,_)=>{
            window=System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            window?.AddHook(OnDeviceChange);
        };
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;if(choices?.IsOpen==true) choices.IsOpen=false; else Close();}};
        Deactivated+=(_,_)=>{StopHardwareCheck("Audio check stopped when the window lost focus.");StopMic(false);};
        Closed+=(_,_)=>{
            closed=true;StopHardwareCheck("Audio check closed.");devices.Stop();window?.RemoveHook(OnDeviceChange);scoring?.Cancel();downloadClock.Stop();
            if(choices!=null) choices.IsOpen=false;
            StopMic(false);speaking?.Cancel();restoreSpeaker?.Invoke();
        };
    }

    internal static void CheckRecognizerConfig(Voice voice,string id,string lang){
        var config=JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(new Config(Language:lang,WhisperModel:id)))!;
        Apply(voice,config);
        if(voice.WhisperModel!=id||voice.Language!=lang)throw new InvalidOperationException("Model selection did not reach Voice");
    }
    internal static bool CheckRecognizerUi(Voice voice){
        var view=new AudioSetup(voice);
        try{
            if(!DarkDropdownConfigured(view.language)||!DarkDropdownConfigured(view.recognizer))return false;
            foreach(string lang in new[]{"en","es","auto","yue"}){
                view.language.SelectedIndex=Array.IndexOf(Voice.Languages,lang);
                if(view.recognizer.Items.Count!=RecognitionIds.Length)return false;
                foreach(ComboBoxItem item in view.recognizer.Items){
                    string id=(string)item.Tag;
                    string why=ModelStatus(id,lang);
                    if(item.IsEnabled!=(why==""||why.StartsWith("Not installed",StringComparison.Ordinal)))return false;
                    if(item.IsEnabled){view.recognizer.SelectedItem=item;if(view.ChosenModel!=id)return false;}
                }
            }
            // The previous pass ends on Cantonese. Reject English-only selection
            // there, then require the same installed model to select in English.
            view.PopulateModels("tiny.en");
            if(view.ChosenModel!="default")return false;
            view.language.SelectedIndex=Array.IndexOf(Voice.Languages,"en");
            view.PopulateModels("tiny.en");
            return view.ChosenModel=="tiny.en";
        }finally{view.Close();}
    }

    static bool DarkDropdownConfigured(ComboBox combo)
    {
        if(combo.Background!=gunmetal||combo.Foreground!=white||combo.BorderBrush!=line||combo.Template==null)return false;
        var setters=combo.ItemContainerStyle?.Setters.OfType<Setter>().ToArray();
        if(setters==null||combo.ItemContainerStyle?.TargetType!=typeof(ComboBoxItem)||combo.Height<34||combo.MaxDropDownHeight<200)return false;
        var itemTemplate=setters.FirstOrDefault(x=>x.Property==Control.TemplateProperty)?.Value as ControlTemplate;
        return itemTemplate!=null&&setters.Any(x=>x.Property==Control.ForegroundProperty&&Equals(x.Value,white))&&
            itemTemplate.Triggers.OfType<Trigger>().Any(x=>x.Property==ComboBoxItem.IsSelectedProperty)&&
            itemTemplate.Triggers.OfType<Trigger>().Any(x=>x.Property==ComboBoxItem.IsHighlightedProperty)&&
            itemTemplate.Triggers.OfType<Trigger>().Any(x=>x.Property==UIElement.IsEnabledProperty)&&
            combo.Template.Triggers.OfType<Trigger>().Any(x=>x.Property==UIElement.IsKeyboardFocusWithinProperty);
    }

    void ShowPicker(Button source,bool isInput)
    {
        if(choices!=null) choices.IsOpen=false;
        var list=new StackPanel();
        var dropdown=new System.Windows.Controls.Primitives.Popup{PlacementTarget=source,Placement=PlacementMode.Bottom,VerticalOffset=5,
            Width=source.ActualWidth,StaysOpen=false,AllowsTransparency=true,PopupAnimation=PopupAnimation.Fade,
            Child=new Border{CornerRadius=new CornerRadius(12),BorderBrush=line,BorderThickness=new Thickness(1),
            Padding=new Thickness(5),Background=gunmetal,Child=new ScrollViewer{MaxHeight=235,Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}};
        choices=dropdown;
        Button? selected=null;
        foreach(var item in ListEndpoints(isInput))
        {
            bool active=item.Id==(isInput?mic:speakers).Id;
            var entry=Button("");
            entry.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            entry.Content=Row(Text(item.Name,13,active?cyan:white),Text(active?"✓":"",14,cyan));
            entry.ToolTip=item.Name;
            AutomationProperties.SetName(entry,item.Name);
            if(active) selected=entry;
            entry.Click+=(_,_)=>{
                dropdown.IsOpen=false;source.Focus();
                settingsChanged=true;
                RefreshEndpoints(isInput?item.Id:mic.Id,isInput?speakers.Id:item.Id);
            };
            entry.PreviewKeyDown+=(_,e)=>{
                if(e.Key==Key.Escape){dropdown.IsOpen=false;source.Focus();e.Handled=true;}
                if(e.Key is Key.Down or Key.Up)
                {
                    entry.MoveFocus(new TraversalRequest(e.Key==Key.Down?FocusNavigationDirection.Next:FocusNavigationDirection.Previous));
                    e.Handled=true;
                }
            };
            list.Children.Add(entry);
        }
        dropdown.Opened+=(_,_)=>selected?.Focus();
        dropdown.IsOpen=true;
    }

    bool micConnected;
    void RefreshEndpoints(string micId,string speakerId)
    {
        Refresh(micId,speakerId);
        micConnected=mic.Id.Length==0?waveInGetNumDevs()>0:mic.Index>=0;
        UpdateInstallHint();
    }
    void Refresh(string micId,string speakerId)
    {
        Endpoint Choose(Button b,bool isInput,string id)
        {
            var list=ListEndpoints(isInput);
            var item=list.FirstOrDefault(p=>p.Id==id) ??
                (!string.IsNullOrEmpty(id) ? new Endpoint(-1,id,isInput?"Microphone unavailable":"Speakers unavailable") : list[0]);
            var arrow=Text("\uE70D",12,dim);arrow.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
            b.Content=Row(Text(item.Name),arrow);b.ToolTip=item.Name;
            AutomationProperties.SetName(b,(isInput?"Microphone, ":"Speakers, ")+item.Name);
            return item;
        }
        mic=Choose(input,true,micId);speakers=Choose(output,false,speakerId);
        if(mic.Index<0 && mic.Id.Length!=0)
            Notice("Reconnect the selected microphone or choose another input.",true);
        else if(speakers.Index<0 && speakers.Id.Length!=0)
            Notice("Reconnect the selected speakers or choose another output.",true);
        else Notice("Changes apply only to Godview.");
    }

    void Notice(string text,bool warn=false)
    {
        status.Text=text;status.Foreground=warn?amber:dim;
        AutomationProperties.SetHelpText(status,text);
    }
    void State()
    {
        bool idle=capture==null && speaking==null && !processing;
        if(idle && endpointChanges.Pending)endpointRefresh?.Start();
        runHardware.IsEnabled=idle||hardwareRun!=null;
        gain.IsEnabled=idle;
        compare.IsEnabled=idle;
        recognizer.IsEnabled=language.IsEnabled=idle;
        forget.IsEnabled=idle && (changedVoice?pendingVoice!=null:SpeakerFilter.Enabled);
        enroll.IsEnabled=idle;
        enroll.Content=scoring!=null?"Testing speech…":processing?"Checking voice…":learning?"Speak naturally…":changedVoice && pendingVoice!=null?"Voice learned · not saved":!changedVoice && SpeakerFilter.Enabled?"Voice filter on · retrain":"Learn my voice";
        
        input.IsEnabled=output.IsEnabled=save.IsEnabled=refresh.IsEnabled=idle;
        check.IsEnabled=speaking==null && !processing; play.IsEnabled=capture==null && !processing;
        check.Content=capture==null?"Check mic":"Stop check";
        play.Content=speaking==null?"Test voice":"Stop voice";
    }

    static string Size(long bytes)=>$"{bytes/1048576d:0.0} MiB";

    internal void ShowDownloads()
    {
        if(!IsLoaded){Loaded+=(_,_)=>ShowDownloads();return;}
        RefreshDownloads();
        installSpeech.Focus();
        downloads.BringIntoView(new Rect(0,0,downloads.ActualWidth,Math.Min(250,downloads.ActualHeight)));
    }

    void QueueModel(string id)
    {
        ModelDownloads.Queue(id);
        RefreshDownloads();
    }
    void BuildDownloads()
    {
        void Note(string value)
        {
            var text=Text(value,12,dim);
            text.TextWrapping=TextWrapping.Wrap;
            text.Margin=new Thickness(0,4,0,5);
            downloads.Children.Add(text);
        }
        downloads.Children.Add(Text("Speech setup",17,white,true));
        installHint.TextWrapping=downloadSummary.TextWrapping=TextWrapping.Wrap;
        installHint.Margin=new Thickness(0,6,0,4);
        downloads.Children.Add(installHint);
        long total=ModelDownloads.Models.Where(m=>m.Required).Sum(m=>ModelInstaller.ComponentBytes(m.Id));
        Note($"1. Install four English components ({Size(total)} total). Downloads continue when you close Audio. After an app restart, select Resume to continue a partial transfer.");
        downloads.Children.Add(installSpeech);
        downloads.Children.Add(downloadSummary);
        foreach(var model in ModelDownloads.Models)
        {
            string id=model.Id;
            if(id==ModelInstaller.Hush)
                Note($"Helps to hear a short “stop” while a TV or another voice talks on. {Size(ModelInstaller.ComponentBytes(id))}, comes with the speech models. Without it, everything else works.");
            if(id==ModelInstaller.Cohere)
                Note($"Recommended for exact words in English. It downloads {Size(ModelInstaller.ComponentBytes(id))} and uses about 1.4 GB of memory while Godview runs. Godview starts using it by itself. Without it, Parakeet writes your words.");
            if(id=="kokoro-int8")
            {
                Note("2. Optional voices. Windows System works without this pack. After installation, select a Kokoro voice in Settings and play a preview.");
                downloads.Children.Add(installVoice);
            }
            if(id=="small.en")
                Note("3. Optional Whisper upgrades. Small is English only. Turbo is required for automatic language detection and non-English speech. Select an installed model above and save audio.");
            var title=Text(model.Name,13,white,true);
            title.TextWrapping=TextWrapping.Wrap;
            var detail=Text("",12,dim);
            detail.TextTrimming=TextTrimming.None;
            detail.TextWrapping=TextWrapping.Wrap;
            detail.Margin=new Thickness(0,3,0,0);
            var action=Button("Install");
            action.MinWidth=80;
            action.Click+=(_,_)=>{
                // A transfer may complete between the last paint and this click.
                // Honor the displayed action instead of starting a replacement.
                if(action.Content is "Cancel")ModelDownloads.Cancel(id);
                else ModelDownloads.Queue(id);
                RefreshDownloads();
            };
            var bar=new ProgressBar{Minimum=0,Maximum=1,Height=6,Foreground=cyan,Background=line,
                BorderThickness=new Thickness(0),Margin=new Thickness(0,5,0,5)};
            AutomationProperties.SetName(bar,model.Name+" progress");
            downloads.Children.Add(Row(title,action,8));
            downloads.Children.Add(detail);
            downloads.Children.Add(bar);
            downloadRows.Add(id,(detail,bar,action));
        }
        Note("4. Select your microphone and use Check mic to confirm its level. Use Save audio to keep your choices. Model files are checked against pinned SHA-256 digests.");
        downloads.Children.Add(openModels);
    }

    void RefreshDownloads()
    {
        if(closed)return;
        string availability="";
        int active=0,ready=0,failed=0;
        foreach(var model in ModelDownloads.Models)
        {
            string id=model.Id;
            var state=ModelDownloads.Read(id);
            long total=ModelInstaller.ComponentBytes(id);
            var row=downloadRows[id];
            bool installed=state.Stage=="Installed";
            if(state.Active)active++;
            if(model.Required&&installed)ready++;
            if(state.Stage=="Failed")failed++;
            if(installed)availability+=id+";";
            string label=state.Active?"Cancel":installed?"Verify":state.Stage=="Failed"?"Retry":
                state.Stage is "Interrupted" or "Cancelled"?"Resume":"Install";
            row.Action.Content=label;
            row.Action.IsEnabled=state.Stage!="Cancelling";
            AutomationProperties.SetName(row.Action,label+" "+model.Name);
            row.Bar.IsIndeterminate=state.Active&&state.Fraction<0;
            row.Bar.Value=Math.Clamp(state.Fraction,0,1);
            row.Detail.Foreground=state.Error!=null||state.Stage=="Failed"?amber:installed?cyan:dim;
            string stage=state.Stage+(state.Active&&state.Fraction>=0?$" {state.Fraction:P0}":"");
            string data=installed||state.Stage is "Not installed" or "Verifying" or "Extracting" or "Installing"?Size(total):
                $"{Size(state.Bytes)} of {Size(total)} · {Size(Math.Max(0,total-state.Bytes))} left";
            string rate=state.Speed>0?$" · {state.Speed/1048576d:0.00} MiB/s":"";
            row.Detail.Text=stage+" · "+data+rate+(state.Error==null?"":"\n"+state.Error);
        }
        if(lastAvailability!=availability)
        {
            lastAvailability=availability;
            bool prior=initializing;
            initializing=true;
            try{PopulateModels(ChosenModel);}finally{initializing=prior;}
        }
        downloadSummary.Text=$"{ready}/4 English components installed · {active} queued or active · {failed} failed";
        downloadSummary.Foreground=failed>0?amber:dim;
        installSpeech.IsEnabled=!ModelDownloads.Models.Any(m=>m.Required&&ModelDownloads.Read(m.Id).Active);
        installSpeech.Content=ready==4?"Verify speech models":"Install speech models";
        var kokoro=ModelDownloads.Read("kokoro-int8");
        installVoice.IsEnabled=!kokoro.Active;
        installVoice.Content=kokoro.Stage=="Installed"?"Verify Kokoro voice pack":"Install Kokoro voice pack";
        UpdateInstallHint();
        if(active>0||ModelDownloads.Busy)downloadClock.Start();else downloadClock.Stop();
    }
    void UpdateInstallHint()
    {
        bool core=ModelInstaller.SpeechCorePresent();
        string lang=Voice.Languages[Math.Max(0,language.SelectedIndex)];
        string selected=ChosenModel=="default"&&lang!="en"?"large-v3-turbo":ChosenModel;
        bool extra=selected!="default"&&!ModelInstaller.WhisperPresent(selected);
        readiness.Text=!core?"Install speech models":extra?"Whisper download needed":!micConnected?"Connect or select a mic":"Models ready · Check mic";
        readiness.Foreground=core&&!extra&&micConnected?cyan:amber;
        installHint.Text=(!core?"Install the English speech pack to enable live recognition.":"English speech files are available.")+
            (extra?" Download "+selected+" below for this language or selection.":"")+
            (ModelInstaller.KokoroPresent()?" Kokoro voices are available in Settings.":"");
    }

    static string PreserveCorruptSettings()
    {
        string backup=SettingsFile+".corrupt-"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffffZ")+"-"+Guid.NewGuid().ToString("N")+".bak";
        try
        {
            using(var source=new FileStream(SettingsFile,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var destination=new FileStream(backup,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough))
            {
                source.CopyTo(destination);
                destination.Flush(true);
            }
            return backup;
        }
        catch
        {
            try{File.Delete(backup);}catch{}
            throw;
        }
    }
    static void AtomicWriteSettings(Config settings)
    {
        lock(SettingsWriteGate)
        {
            string full=Path.GetFullPath(SettingsFile);
            string directory=Path.GetDirectoryName(full)!;
            Directory.CreateDirectory(directory);
            string temporary=Path.Combine(directory,"."+Path.GetFileName(full)+"."+Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough))
                {
                    JsonSerializer.Serialize(stream,settings);
                    stream.Flush(true);
                }
                // Same-directory replacement: readers see the old complete file or the new complete file.
                // Flush(true) covers temp-file contents; .NET does not expose a portable directory fsync here.
                File.Move(temporary,full,true);
            }
            finally{try{File.Delete(temporary);}catch{}}
        }
    }
    void Save()
    {
        var settings=new Config(mic.Id,speakers.Id,(float)gain.Value,Voice.Languages[language.SelectedIndex],ChosenModel,cue.IsChecked==true,chosePcSound?pcSound.IsChecked==true:ReadConfig().RemovePcSound);
        if(ModelStatus(settings.WhisperModel,settings.Language)!=""){PopulateModels(settings.WhisperModel);Notice("Model unavailable. Review the selection.",true);return;}
        if(changedVoice)
        {
            try{SpeakerFilter.Save(pendingVoice);changedVoice=false;}
            catch(Exception error){Notice("Could not save the voice profile. The audio settings were not changed.",true);status.ToolTip=error.Message;return;}
        }
        if(settingsLoadFailed && !settingsChanged)
        {
            Notice("Audio settings remain unreadable. The original file is preserved. Select both endpoints or Windows default before saving.",true);
            status.ToolTip=settingsLoadError;return;
        }
        if(settingsLoadFailed && (settings.Mic=="Unavailable saved microphone" || settings.Speakers=="Unavailable saved output"))
        {
            Notice("Choose a microphone and speakers (or Windows default) before recovering the unreadable audio settings.",true);
            status.ToolTip=settingsLoadError;return;
        }
        try
        {
            if(settingsLoadFailed)PreserveCorruptSettings();
            var timer=System.Diagnostics.Stopwatch.StartNew();
            AtomicWriteSettings(settings);
            timer.Stop();
            LastSettingsWriteMs=timer.Elapsed.TotalMilliseconds;
            settingsLoadFailed=false;settingsLoadError=null;settingsChanged=false;
            Apply(voice,settings);Close();
            System.Diagnostics.Debug.WriteLine("Godview audio settings durable-temp flush + atomic replace: "+timer.Elapsed.TotalMilliseconds.ToString("F2")+" ms");
        }
        catch(Exception error)
        {
            Notice("Could not save audio settings. The original remains intact; retry after resolving the problem.",true);
            status.ToolTip=error.Message;
        }
    }

    async void TestSpeaker()
    {
        if(speaking!=null){speaking.Cancel();return;}
        if(!Voice.IsVoiceAvailable(voice.Selected))
        {
            Notice("The selected voice pack is missing. Install Kokoro here or choose Windows · System.",true);
            return;
        }
        RefreshEndpoints(mic.Id,speakers.Id);
        if(speakers.Index<0 && speakers.Id.Length!=0)return;
        var prior=voice.ResolveDevice; int old=voice.OutputDevice;
        restoreSpeaker=()=>{voice.OutputDevice=old;voice.ResolveDevice=prior;restoreSpeaker=null;};
        string speakerId=speakers.Id;
        using var cts=speaking=new CancellationTokenSource();
        State(); Notice("Playing a voice sample…");
        try
        {
            voice.OutputDevice=speakers.Index;
            voice.ResolveDevice=(input,n)=>input?(prior?.Invoke(true,n)??n):RequireDevice(false,speakerId);
            await voice.SpeakAsync("Hello Drew. This is Godview. Your audio is ready.",_=>{},cts.Token);
            Notice("Sample finished. Save audio to use these settings.");
        }
        catch(OperationCanceledException){Notice("Voice check stopped.");}
        catch{Notice("Couldn’t play audio. Try another speaker.",true);}
        finally
        {
            restoreSpeaker?.Invoke();
            speaking=null;if(!closed) State();
        }
    }

    void StartMic(bool enrollVoice=false,bool compareSpeech=false)
    {
        RefreshEndpoints(mic.Id,speakers.Id);
        if(compareSpeech && (mic.Id.Length==0 || Voice.Languages[language.SelectedIndex]!="en"))
        {
            comparison.Text="Choose a specific microphone and English for a comparison.";
            return;
        }
        samples.Clear();displayed=0;
        lock(training){CollectionsMarshal.AsSpan(training).Clear();training.Clear();}
        firstPacket=-1;
        clock.Interval=TimeSpan.FromSeconds(compareSpeech?5:10);
        try
        {
            if(mic.Index<0 && mic.Id.Length!=0) { Notice("Saved microphone unavailable. Reconnect it or explicitly select another input.",true); return; }
            int index=RequireDevice(true,mic.Id);
            learning=enrollVoice;
            testing=compareSpeech;
            // Accept every microphone the recognizers accept.
            MicFormat.Open(stereo=>{
            var refused=capture;capture=null;refused?.Dispose();
            var converter=stereo?new Input48():null;
            var source=capture=new WaveInEvent{DeviceNumber=index,WaveFormat=MicFormat.Wave(stereo),
                NumberOfBuffers=4,BufferMilliseconds=32};
            source.DataAvailable+=(_,e)=>{
                if(e.BytesRecorded==0)return;
                long elapsed=captureTime.ElapsedMilliseconds;
                int peak=0;
                short[] pcm=MicFormat.Samples(e.Buffer.AsSpan(0,e.BytesRecorded),converter);
                foreach(short sample in pcm)peak=Math.Max(peak,Math.Abs((int)sample));
                if(enrollVoice || compareSpeech)lock(training){
                    if(capture!=source)return;
                    foreach(short v in pcm){
                        if(training.Count>=16000*(compareSpeech?5:10))break;
                        training.Add(v/32768f);
                    }
                }
                float amplitude=peak/32768f;
                Dispatcher.BeginInvoke(()=>{if(capture==source){if(firstPacket<0)firstPacket=elapsed;Level(amplitude);}});
            };
            source.RecordingStopped+=(_,e)=>Dispatcher.BeginInvoke(()=>{
                if(capture==source) {StopMic(false);Notice(e.Exception==null?"Microphone disconnected. Reconnect the selected input.":MicFailure(e.Exception),true);}
            });
            captureTime.Restart();
            source.StartRecording();
            return source;
            });
            if(RequireDevice(true,mic.Id)!=index)throw new IOException("Microphone changed.");
            clock.Start();State();
            if(testing){comparison.Text="Listening · "+Reference;return;}
            Notice(learning?"Describe your day in your normal voice. Keep speaking until the meter stops.":"Speak normally for 10 seconds. Input gain stays unchanged. No audio is saved.");
        }
        catch(Exception ex){StopMic(false);Notice(MicFailure(ex),true);}
    }
    internal static string MicFailure(Exception error) => error switch
    {
        UnauthorizedAccessException => "Microphone access denied. Check Windows microphone privacy settings.",
        NAudio.MmException native when (int)native.Result == 32 => "Microphone format unsupported (WinMM 32). Check the selected input.",
        NAudio.MmException native => $"Microphone driver error (WinMM {(int)native.Result}). Check the selected input and format.",
        IOException => "Microphone unavailable or changed. Reconnect the selected input.",
        _ => $"Microphone initialization failed ({error.GetType().Name}). Check the selected input."
    };
    void Level(float raw)
    {
        samples.Add(raw);
        displayed=Math.Max(raw,displayed*.81);
        double db=20*Math.Log10(Math.Max(.001,displayed));
        levelText.Text=db>=-.05?"Clipping":$"{db:0} dBFS · {firstPacket} ms start";
        levelText.Foreground=db>=-3?amber:cyan;
        for(int i=0;i<meter.Length;i++) meter[i].Background=i>=meter.Length*(db+60)/60?line:i>=33?amber:cyan;
    }
    async void StopMic(bool adjust)
    {
        if(capture==null)return;
        clock.Stop();var micInput=capture;capture=null;
        try{micInput.StopRecording();}catch{}
        try{micInput.Dispose();}catch{}
        foreach(var bar in meter) bar.Background=line;
        levelText.Text="Mic idle";levelText.Foreground=dim;State();
        if(testing){
            testing=false;
            float[] data;
            lock(training){data=training.ToArray();CollectionsMarshal.AsSpan(training).Clear();training.Clear();}
            try{
                if(!adjust){comparison.Text="Speech test canceled.";return;}
                if(firstPacket<0 || !data.Any(x=>x!=0)){
                    comparison.Text="No signal. Check the selected input. Input unchanged.";
                    return;
                }
                using var cancel=scoring=new CancellationTokenSource();
                processing=true;State();
                comparison.Text="Checking words locally…";
                float scale=(float)gain.Value;
                for(int i=0;i<data.Length;i++)data[i]=Math.Clamp(data[i]*scale,-1,1);
                using var testVoice=new Voice{Language="en",WhisperModel=ChosenModel};
                var timer=System.Diagnostics.Stopwatch.StartNew();
                string decoded=await testVoice.Decode(data,cancel.Token);
                timer.Stop();
                if(closed)return;
                int edits=WordEdits(Reference,decoded);
                results.Add($"{mic.Name} · {ChosenModel}\n{edits}/4 word errors · {firstPacket} ms start · {timer.ElapsedMilliseconds} ms decode");
                if(results.Count>2)results.RemoveAt(0);
                comparison.Text=string.Join("\n",results);
            }catch(OperationCanceledException){comparison.Text="Speech test canceled.";}
            catch(Exception){comparison.Text="Recognition failed. Check the installed local English model.";}
            finally{Array.Clear(data);scoring=null;processing=false;if(!closed)State();}
            return;
        }
        if(learning){
            learning=false;
            float[] audio;lock(training){audio=training.ToArray();CollectionsMarshal.AsSpan(training).Clear();training.Clear();}
            if(!adjust){Array.Clear(audio);State();Notice("Enrollment canceled.");return;}
            processing=true;State();
            try{
                pendingVoice=await System.Threading.Tasks.Task.Run(()=>SpeakerFilter.Train(audio));
                changedVoice=true;Notice("Voice learned. Select Save audio to enable filtering.");
            }catch(Exception ex){Notice(ex is InvalidDataException?ex.Message:"Couldn’t learn this voice. Try again.",true);}
            finally{Array.Clear(audio);processing=false;State();}
            return;
        }
        if(!adjust){Notice("Level check stopped. Gain unchanged.");return;}
        var (message,warning)=LevelCheckResult(samples,firstPacket);
        Notice(message,warning);
    }

    internal static int WordEdits(string expected,string decoded)
    {
        string[] words=System.Text.RegularExpressions.Regex.Matches(decoded.ToLowerInvariant(),@"[a-z0-9]+")
            .Select(m=>m.Value).ToArray();
        int[] row=Enumerable.Range(0,words.Length+1).ToArray();
        foreach(string word in expected.Split(' ')){
            int diagonal=row[0]++;
            for(int i=1;i<=words.Length;i++){
                int before=row[i];
                row[i]=Math.Min(Math.Min(before,row[i-1])+1,diagonal+(word==words[i-1]?0:1));
                diagonal=before;
            }
        }
        return row[^1];
    }

    internal static (string Message,bool Warning) LevelCheckResult(List<float> peaks,long firstPacket)
    {
        if(firstPacket<0 || peaks.Count==0)
            return ("No microphone packets received. Gain unchanged.",true);
        if(peaks.Any(p=>p>=.999f))
            return ("Input clipped. Gain unchanged.",true);
        if(!peaks.Any(p=>p>=.008f))
            return ("Input was quiet. Check the selected microphone. Gain unchanged.",true);
        return ("Level check complete. Gain unchanged.",false);
    }

    // Each sample is a 32 ms peak. Aim for intelligible peaks with room for
    // louder syllables. Refuse to amplify a silent room.
    internal static double? SuggestGain(List<float> peaks)
    {
        if(peaks.Count<=20) return null;
        peaks.Sort();
        float robust=peaks[(int)(peaks.Count*.95)];
        if(!float.IsFinite(robust) || robust<.008f || !float.IsFinite(peaks[^1])) return null;
        return Math.Clamp(Math.Round(Math.Min(.42/robust,.91/peaks[^1])*20)/20,.25,4);
    }
}
