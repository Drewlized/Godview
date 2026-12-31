using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DrewOrbit;
public partial class Popup
{
    internal sealed record Pref(bool Read=true, bool FollowUp=true, bool Top=true,bool Auto=true,string Speaker="", double Rate=1,int Colors=0,bool Dust=true,bool Slow=false,bool Glow=true,double Corners=26,int Version=0,string Model="8B",double MouseSpeed=1,string Reply="",bool Web=true,int Design=0,int MiniStyle=0,bool ListenGlow=false,int Skin=0,string Profile="",bool? AnimateGlow=null,bool? FollowWindowsMotion=null,string? PointerPace=null,ReplyChoice? Floating=null,string? OpenKeys=null,int VoiceLoudness=100,OpeningChoice? Opening=null,bool? LargeAi=null,bool AiChosen=false,string StartNo="",double BarScale=1,bool QuietCalls=true,bool QuietScreens=false,bool SaveBattery=true,bool MemoryOff=false);
    private static readonly object PreferenceWriteGate=new();
    bool savedReferencePreference;
    bool updatingVoicePicker;
    int voicePickerUpdateVersion;
    bool savedVoiceUnavailable;
    string savedVoiceIdentity="";
    CancellationTokenSource? aiModelInstall;
    bool persistenceCloseGuardAttached;
    bool preferencesLoadFailed;
    bool preferencesRecoveryAuthorized;
    bool preferencesRecoveryTrackingAttached;
    bool StillMotion=>MotionPolicy.Still(FollowWindowsMotion.IsChecked==true,SystemParameters.ClientAreaAnimation);
    bool ReducedMotion=>MotionPolicy.Reduced(Motion.IsChecked==true,FollowWindowsMotion.IsChecked==true,SystemParameters.ClientAreaAnimation);
    void Restore()
    {
        Pref p=new();
        preferencesLoadFailed=false;
        preferencesRecoveryAuthorized=false;
        if(!check)
        {
            try
            {
                using var stream=new FileStream(PrefFile,FileMode.Open,FileAccess.Read,FileShare.Read);
                p=JsonSerializer.Deserialize<Pref>(stream)
                    ??throw new JsonException("The preferences document contains JSON null.");
            }
            catch(FileNotFoundException){/* First launch: no saved preferences yet. */}
            catch(DirectoryNotFoundException){/* First launch: the preferences directory has not been created. */}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or System.Security.SecurityException)
            {
                // Never silently replace an unreadable settings document with defaults.
                preferencesLoadFailed=true;
                SettingsStatus.Text="Settings could not be read. The original file is preserved. Change a setting to recover.";
                SettingsStatus.ToolTip=ex.Message;
            }
        }
        Speak.IsChecked=p.Read; Follow.IsChecked=p.Version<2 || p.FollowUp; Pin.IsChecked=Topmost=p.Top;
        Navigate.IsChecked=p.Version<2 || p.Auto;savedReferencePreference=p.Web;OnlineReference.IsChecked=false;
        brain.Model=SavedModel(p);
        ApplyProfile(string.IsNullOrEmpty(p.Profile) && (brain.Model is "27B" or "8B" || p.Version==0)?"Balanced":p.Profile,brain.Model);
        ReplyStyle.Text=p.Reply??"";
        memoryOff=p.MemoryOff || preferencesLoadFailed;if(memoryOff)brain.Preferences=null;
        brain.Use(null);
        ModelInfo();
        skin=Math.Clamp(p.Skin,0,3);ListenEdges.IsChecked=p.ListenGlow;AnimateEdges.IsChecked=p.AnimateGlow??(brain.Profile!="Gaming");GlowButtons();design=Math.Clamp(p.Design,0,OrbLooks.Last);barScale=SettingWays.BarScale.Contains(p.BarScale)?p.BarScale:1;miniStyle=Math.Clamp(p.MiniStyle,0,2);
        theme=Math.Clamp(p.Colors,0,14); Spark.IsChecked=p.Dust;Motion.IsChecked=p.Slow;FollowWindowsMotion.IsChecked=MotionPolicy.Follow(p.FollowWindowsMotion);Edge.IsChecked=p.Glow;Radius.Value=p.Corners;
        var voiceResolution=ResolveSavedVoice(p.Speaker,Voice.Voices,Voice.Voices[^1]);
        if(!Voice.IsVoiceAvailable(voiceResolution.Selected))
            voiceResolution=(Voice.Voices[^1],voiceResolution.SavedIdentity,true);
        savedVoiceIdentity=voiceResolution.SavedIdentity;
        savedVoiceUnavailable=voiceResolution.Unavailable;
        voice.Selected=voiceResolution.Selected;
        Speed.Value=voice.Speed=Math.Clamp(p.Rate,.85,1.25);
        FilterVoices(this,new());
        VoiceStatus.Text=savedVoiceUnavailable
            ? "Saved voice is unavailable. Using Windows System voice until you choose a replacement."
            : "";
        Examples.Text="Live voice sees all displays. Esc stops capture.";
        AudioSetup.Restore(voice);
        if(!persistenceCloseGuardAttached)
        {
            Closing+=(_,args)=>{
                if(loaded && !check && !fieldMode && !Save())
                {
                    args.Cancel=true;
                    if(!Options.IsVisible)Settings(this,new RoutedEventArgs());
                }
            };
            persistenceCloseGuardAttached=true;
        }
        RestorePace(p);RestoreReply(p);RestoreOpening(p);RestoreShortcut(p);RestoreCalls(p);RestorePower(p);voice.Loudness=p.VoiceLoudness;RestoreStart(p);SetLook();GlowButtons(); SoundIcon();
        // Everything above sets controls too. Only what the person changes from here on may replace a damaged file.
        preferencesRecoveryAuthorized=false;
        if(preferencesLoadFailed && !preferencesRecoveryTrackingAttached)
        {
            // Track actual user changes after Restore has populated controls. Navigation and Done
            // clicks do not authorize replacement of a damaged preferences file.
            Options.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,
                (RoutedEventHandler)AuthorizePreferenceRecovery, true);
            Options.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
                (System.Windows.Controls.TextChangedEventHandler)AuthorizePreferenceRecovery, true);
            Options.AddHandler(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent,
                (RoutedEventHandler)AuthorizePreferenceRecovery, true);
            Options.AddHandler(System.Windows.Controls.Primitives.ToggleButton.UncheckedEvent,
                (RoutedEventHandler)AuthorizePreferenceRecovery, true);
            Options.AddHandler(System.Windows.Controls.Primitives.RangeBase.ValueChangedEvent,
                (RoutedPropertyChangedEventHandler<double>)AuthorizePreferenceRecovery, true);
            preferencesRecoveryTrackingAttached=true;
        }
    }
    static string SavedModel(Pref p)=>p.Version<4 && p.Model=="2B"?"8B":
        p.Model is "2B" or "4B" or "27B" or ModelSafety.Qwen4 or ModelSafety.Qwen4Cpu?p.Model:"8B";
    internal static (string Selected,string SavedIdentity,bool Unavailable) ResolveSavedVoice(
        string? savedIdentity,IReadOnlyCollection<string> catalog,string fallback)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if(string.IsNullOrWhiteSpace(fallback))throw new ArgumentException("A visible fallback voice is required.",nameof(fallback));
        string identity=savedIdentity??"";
        if(string.IsNullOrWhiteSpace(identity))return (fallback,"",false);
        bool exists=catalog.Contains(identity,StringComparer.Ordinal);
        bool unavailable=!string.IsNullOrWhiteSpace(identity)&&!exists;
        string selected=unavailable?fallback:exists?identity:catalog.FirstOrDefault()??fallback;
        return (selected,identity,unavailable);
    }

    internal static void AtomicWritePreferences(string path,string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(json);
        string fullPath=Path.GetFullPath(path);
        string directory=Path.GetDirectoryName(fullPath)??throw new IOException("Preference directory is unavailable.");
        Directory.CreateDirectory(directory);
        lock(PreferenceWriteGate)
        {
            string temporary=Path.Combine(directory,$".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
            try
            {
                byte[] bytes=new System.Text.UTF8Encoding(false).GetBytes(json);
                using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough))
                {
                    stream.Write(bytes,0,bytes.Length);
                    stream.Flush(true);
                }
                // Same-directory replacement is atomic on supported local Windows filesystems.
                File.Move(temporary,fullPath,true);
            }
            finally
            {
                try{if(File.Exists(temporary))File.Delete(temporary);}catch{}
            }
        }
    }

    void MarkPreferenceRecoveryAuthorized()=>preferencesRecoveryAuthorized=true;
    void AuthorizePreferenceRecovery(object? sender,RoutedEventArgs e)
    {
        // Options handles these routed events at the parent Grid. 'sender' is therefore
        // Options, not the control that changed; classify the actual routed-event source.
        object source=e.Source??e.OriginalSource??sender!;
        if(source is CheckBox){preferencesRecoveryAuthorized=true;return;}
        if(source is System.Windows.Controls.Primitives.ButtonBase button)
        {
            if(button.Tag is null)return; // navigation, Done, preview and cancel are not settings edits
            preferencesRecoveryAuthorized=true;return;
        }
        if(source is System.Windows.Controls.Primitives.TextBoxBase textBox)
        {
            if(textBox.Name!="ReplyStyle")return;
            preferencesRecoveryAuthorized=true;return;
        }
        if(source is System.Windows.Controls.Primitives.RangeBase range)
        {
            if(range.Name is not ("Radius" or "Speed" or "FloatSpeed"))return;
            preferencesRecoveryAuthorized=true;return;
        }
    }
    internal static bool ShouldWritePreferences(bool loadFailed,bool explicitlyChanged)
        =>!loadFailed||explicitlyChanged;
    internal static string PreserveCorruptPreferences(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if(!File.Exists(path))throw new FileNotFoundException("Unreadable preferences file is no longer present.",path);
        string backup=path+".corrupt-"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffffZ")+"-"+Guid.NewGuid().ToString("N")+".bak";
        File.Copy(path,backup,false);
        return backup;
    }
    bool Save()
    {
        if(!loaded || check || fieldMode)return false;
        if(!ShouldWritePreferences(preferencesLoadFailed,preferencesRecoveryAuthorized))return true;
        try
        {
            string? recoveryBackup=null;
            if(preferencesLoadFailed && File.Exists(PrefFile))
                recoveryBackup=PreserveCorruptPreferences(PrefFile);
            var speaker=savedVoiceUnavailable?savedVoiceIdentity:voice.Selected;
            // This file is plain text. The style still counts until Godview closes.
            bool secret=SecretRule.Found(ReplyStyle.Text) && SecretRule.Valued(ReplyStyle.Text);
            var prefs=new Pref(Speak.IsChecked==true,Follow.IsChecked==true,Pin.IsChecked==true,Navigate.IsChecked==true,speaker,voice.Speed,theme,Spark.IsChecked==true,Motion.IsChecked==true,Edge.IsChecked==true,Radius.Value,4,brain.Model,savedMouseSpeed,secret?"":ReplyStyle.Text,savedReferencePreference,design,miniStyle,ListenEdges.IsChecked==true,skin,brain.Profile,AnimateEdges.IsChecked==true,FollowWindowsMotion.IsChecked==true,chosenPace?.ToString(),replyChoice,savedShortcut,voice.Loudness,openingChoice,largeAi,aiChosen,string.Join(",",startNo),barScale,QuietCalls:quietCalls,QuietScreens:quietScreens,SaveBattery:saveBattery,MemoryOff:memoryOff);
            AtomicWritePreferences(PrefFile,JsonSerializer.Serialize(prefs));
            if(recoveryBackup!=null)
            {
                preferencesLoadFailed=false;
                preferencesRecoveryAuthorized=false;
                SettingsStatus.Text="Settings recovered. The unreadable original was preserved as "+Path.GetFileName(recoveryBackup)+".";
                SettingsStatus.ToolTip=recoveryBackup;
            }
            else if(SettingsStatus!=null && SettingsStatus.Text.StartsWith("Could not save",StringComparison.Ordinal))SettingsStatus.Text="";
            if(SettingsStatus!=null){
                const string kept="“How to answer” isn’t saved while there is a password or a code in it.";
                if(secret)SettingsStatus.Text=kept;else if(SettingsStatus.Text==kept)SettingsStatus.Text="";
            }
            if(VoiceStatus!=null && VoiceStatus.Text.StartsWith("Could not save",StringComparison.Ordinal))VoiceStatus.Text="";
            return true;
        }
        catch
        {
            const string message="Could not save settings. Check local storage permissions and try again.";
            if(SettingsStatus!=null)SettingsStatus.Text=message;
            if(VoiceStatus!=null)VoiceStatus.Text=message;
            if(Options.Visibility==Visibility.Visible && General.Visibility!=Visibility.Visible && VoicesPane.Visibility!=Visibility.Visible)
                ShowPrefs(this,new RoutedEventArgs());
            return false;
        }
    }
    void Quit(object? s,RoutedEventArgs e)=>Close();
    void NewChat(object? s,RoutedEventArgs e)
    {
        CloseOptions();StopSession();EndReply();Input.Clear();Answer.Clear(); Question.Text="";Question.ToolTip=null;
        recent="";brain.Dispose();_ = Prepare();SetMini(false); Home();
    }
    void Settings(object? s,RoutedEventArgs e)
    {
        if(Options.IsVisible){CloseOptions();return;}
        StopSession();EndReply();SetMini(false);Home();
        Options.Visibility=Visibility.Visible;MainPane.Visibility=Controls.Visibility=Visibility.Hidden;
        ShowPrefs(s,e);Fade(Options);
    }
    void CloseOptions()
    {
        if(Options.Visibility!=Visibility.Visible)return;
        LeaveProvider();StopSample();
        // Keep the settings page open when durable save fails so the error remains visible.
        if(loaded && !check && !fieldMode && !Save())return;
        Topmost=Pin.IsChecked==true;SoundIcon();
        Options.Visibility=Visibility.Collapsed;MainPane.Visibility=Controls.Visibility=Visibility.Visible;
    }
    void Switch(int page)
    {
        StopSample();
        LeaveProvider();CloudPane.Visibility=VisibleIf(page==4);
        General.Visibility=VisibleIf(page==0); VoicesPane.Visibility=VisibleIf(page==1);Looks.Visibility=VisibleIf(page==2);
        Mark(Prefs,page==0);Mark(Library,page==1);Mark(StyleTab,page==2);
        ModelsPane.Visibility=VisibleIf(page==3);Mark(ModelTab,page>=3);
        if(page==1)Picker.ScrollIntoView(voice.Selected);
        if(page==3)ModelInfo();
    }
    void ShowModels(object? s,RoutedEventArgs e)=>Switch(3);
    int modelScan;
    void UpdateModelStatus()
    {
        ModelHint.Text=brain.Online!=null?"Chat • "+brain.Online:brain.Failed?brain.StartupIssue:
            (brain.Ready?"Ready":brain.LoadingStage)+"  ·  "+(brain.ActiveModel==""?brain.Model:brain.ActiveModel)+" · "+brain.Backend+" · Local";
    }
    async void ModelInfo()
    {
        if(ModelHint.ToolTip==null){ModelHint.ToolTip=brain.UsageHint();ModelHint.ToolTipOpening+=(_,_)=>ModelHint.ToolTip=brain.UsageHint();}
        foreach(var b in new[]{M2B,M4B,M8B,M27B,M4Q,M4Cpu})
        {
            bool selected=brain.Profile=="Manual" && brain.Model==b.Tag.ToString();
            Mark(b,selected);
            b.BorderBrush=Brush(selected?"#4BA7BE":"#25292B");
        }
        foreach(Button b in ProfileGrid.Children)Mark(b,(string)b.Tag==brain.Profile);
        ProfileHint.Text=brain.Profile switch{
            "Gaming"=>"2B on CPU  ·  Leaves GPU space for games",
            "Balanced"=>brain.LargeAllowed?"4B everyday  ·  27B for hard questions, if it is on this PC":"4B for everything  ·  The very large 27B is optional",
            "Maximum"=>"Fixed 27B  ·  Qwen3.8 for every AI request",
            _ when brain.Model==ModelSafety.Qwen4=>"Qwen4 shares work between RAM and GPU. Images may take 10–25 seconds.",
            _ when brain.Model==ModelSafety.Qwen4Cpu=>"Uses system memory for inference. Expect slower image responses.",
            _=>"Fixed model  ·  Choose a profile above to switch back"
        };
        ArtModel.Text=DrewOrbit.Art.Available?"Images    ·    Z-Image-Turbo    ·    Local":"Image model unavailable";
        UpdateModelStatus();
        if(aiModelInstall!=null)return;
        var plan=new LocalModelSetup(brain.Profile,brain.Model,LocalModelSetup.Scope.Profile);
        string planName=brain.Profile=="Manual"?brain.Model:brain.Profile;
        SetUpLocal.IsEnabled=brain.Online==null;
        SetUpLocal.Content="Set up and start "+planName;
        LocalPlan.Text=brain.Online!=null?"Choose a local model to leave the online provider before setup.":
            $"{plan.Contents} with vision files. Full download {plan.Bytes/1e9:F2} GB. Verified files are reused. No API key needed.";
        InstallLocalModel.Content="Install or verify "+brain.Model+" only";
        int scan=++modelScan;
        string suffix=ModelSafety.Suffix(brain.Model);
        string[] required=ModelSafety.Required(suffix);
        var (installed,managed,legacy,q4)=await Task.Run(()=>
            (required.Length>0&&required.All(ModelSafety.Present),ModelInstaller.ManagedRuntimePresent(),
             ModelStore.LegacyRuntimePresent,ModelSafety.Required(ModelSafety.Q4Suffix).All(ModelSafety.Present)));
        // Startup can run before WPF installs its synchronization context.
        _=Dispatcher.BeginInvoke(()=>{
            if(scan!=modelScan||aiModelInstall!=null)return;
            QwenBadge.Text=q4?"Installed":"Download";
            string size=$"{required.Sum(ModelSafety.PinnedBytes)/1e9:F2} GB";
            EngineRuntimeStatus.Text=managed
                ?"Pinned Windows runtime is installed and verified."
                :legacy
                    ?"Existing llama.cpp files were found beside the app. Install the pinned runtime for managed local setup."
                    :"Install the pinned llama.cpp Windows Vulkan runtime (about 30 MiB) before starting local AI.";
            ModelInstallStatus.Text=installed
                ?"Model files are present. GODVIEW checks their pinned SHA-256 and GGUF headers before starting local inference."
                :$"Model files are missing. The verified download is {size} and will be stored in your local GODVIEW model folder.";
        });
    }

    void SetInstallationControls(Button? active)
    {
        foreach(var b in new[]{SetUpLocal,InstallEngineRuntime,InstallLocalModel})
            b.IsEnabled=active==null || b==active;
        ProfileGrid.IsEnabled=active==null;
        foreach(var b in new[]{M2B,M4B,M8B,M27B,M4Q,M4Cpu})b.IsEnabled=active==null;
    }

    async void InstallLocalAssetsClick(object sender,RoutedEventArgs e)
    {
        if(aiModelInstall!=null){aiModelInstall.Cancel();return;}
        var button=(Button)sender;
        var scope=button==SetUpLocal?LocalModelSetup.Scope.Profile:
            button==InstallEngineRuntime?LocalModelSetup.Scope.Runtime:LocalModelSetup.Scope.Model;
        bool complete=scope==LocalModelSetup.Scope.Profile;
        if(complete && brain.Online!=null)return;
        // Another AI than the one in use, asked for in words. The one in use stays until this one is here.
        var other=complete?fetchAi:null;fetchAi=null;
        int choice=aiChoice;
        string profile=other?.Profile??brain.Profile,model=other?.Model??brain.Model;
        var plan=new LocalModelSetup(profile,model,scope);
        var status=complete?LocalProgress:button==InstallEngineRuntime?EngineRuntimeStatus:ModelInstallStatus;
        ++modelScan;
        var cancellation=aiModelInstall=new CancellationTokenSource();
        void StopOnClose(object? _,EventArgs args)=>cancellation.Cancel();
        Closed+=StopOnClose;
        SetInstallationControls(button);
        object original=button.Content;
        button.Content="Cancel setup";
        LocalProgress.Text="";
        status.ToolTip=null;
        status.Text="Checking "+plan.Contents+"…";
        bool installed=false,canceled=false;
        if(complete)SetupBegins(plan);
        try
        {
            var token=cancellation.Token;
            await Task.Run(()=>plan.Install(message=>Dispatcher.BeginInvoke(()=>{
                if(aiModelInstall==cancellation && !token.IsCancellationRequested){status.Text=message;if(complete)SetupSays(message);}
            }),token),token);
            token.ThrowIfCancellationRequested();
            installed=true;
            status.Text=plan.Contents+" verified.";
        }
        catch(OperationCanceledException) when(cancellation.IsCancellationRequested)
        {
            canceled=true;status.Text="Setup cancelled. Retry to resume. Verified files remain installed.";
        }
        catch(Exception error)
        {
            status.Text=error is InvalidDataException?"File verification failed. Retry setup.":
                error is UnauthorizedAccessException?"Windows denied access to the model folder.":
                "Setup failed. Check the connection and available space, then retry.";
            status.ToolTip=error.Message;
        }
        finally
        {
            Closed-=StopOnClose;
            aiModelInstall=null;
            cancellation.Dispose();
            button.Content=original;
            SetInstallationControls(null);
            UpdateModelStatus();
            if(complete)SetupEnds(installed,canceled,status.Text,(profile,model),other!=null);
        }
        if(!installed)return;
        ModelInfo();
        // Unless another one was chosen in the meantime.
        if(other!=null && !check && brain.Online==null && choice==aiChoice){
            string was=brain.Profile,size=brain.Model;
            SwitchAi(profile,size);ChangedAi(was,size,profile);return;
        }
        // Never replace an active task, a new selection or an online provider.
        if(!complete || check || brain.Online!=null || brain.Model!=model || brain.Profile!=profile ||
           Live || session!=null || brain.Ready)return;
        await Prepare();
        UpdateModelStatus();
    }

    void OpenModelsFolderClick(object? sender,RoutedEventArgs e)
    {
        try{Directory.CreateDirectory(ModelStore.Root);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe",ModelStore.Root){UseShellExecute=true});}
        catch(Exception error){ModelInstallStatus.Text="Could not open the local model folder.";ModelInstallStatus.ToolTip=error.Message;}
    }
    void ApplyProfile(string name,string manual){
        brain.SetProfile(name,manual);
        Desktop.FrameRate=brain.Profile switch{"Gaming"=>5,"Maximum"=>8,_=>6};
    }
    async void ChooseProfile(object s,RoutedEventArgs e){
        string next=(string)((Button)s).Tag;
        if(brain.Online!=null || (brain.Profile==next && !brain.Failed))return;
        LocalProgress.Text="";
        MarkPreferenceRecoveryAuthorized();AiChosen();
        StopSession();brain.Release();ApplyProfile(next,brain.Model);
        Save();ModelInfo();
        if(!check)await Prepare();
        ModelInfo();
    }
    async void ChooseModel(object s,RoutedEventArgs e)
    {
        var next=(string)((Button)s).Tag;
        if(brain.Online!=null){LeaveProvider();brain.Use(null);recent="";}
        if(brain.Profile=="Manual" && next==brain.Model && !brain.Failed){ModelInfo();return;}
        LocalProgress.Text="";
        AuthorizePreferenceRecovery(s,e);
        AiChosen();StopSession();brain.Release();ApplyProfile("Manual",next);
        Save();ModelInfo();
        await Prepare();ModelInfo();
    }
    void ShowPrefs(object? s,RoutedEventArgs e)=>Switch(0);
    void ShowLibrary(object? s,RoutedEventArgs e)=>Switch(1);
    void ShowStyle(object? s,RoutedEventArgs e)=>Switch(2);
    bool speechSetupNeeded;
    bool MissingSpeech()
    {
        string selected=voice.WhisperModel;
        if(!ModelInstaller.ComponentPresent("vad"))return true;
        if(Follow.IsChecked==true&&!ModelInstaller.ComponentPresent("zipformer-en"))return true;
        if(selected!="default")return !ModelInstaller.WhisperPresent(selected);
        return voice.Language=="en"
            ? !ModelInstaller.ComponentPresent("parakeet")||!ModelInstaller.WhisperPresent("tiny.en")
            : !ModelInstaller.WhisperPresent("large-v3-turbo");
    }
    void RefreshSpeechStatus()
    {
        speechSetupNeeded=MissingSpeech();
        SpeechSetupLink.Content=speechSetupNeeded?"Microphone · Set up missing speech models":"Speech models ready · Manage downloads";
        PillMic.ToolTip=speechSetupNeeded?"Set up microphone speech models":"Start voice";
        PillMic.Content=speechSetupNeeded?"!":"\uE720";
        System.Windows.Automation.AutomationProperties.SetName(PillMic,(string)PillMic.ToolTip);
        Typing(null,null);
    }
    void OnInstalled(string id)
    {
        if(Dispatcher.HasShutdownStarted)return;
        Dispatcher.BeginInvoke(new Action(()=>{
            RefreshSpeechStatus();
            if(id!="kokoro-int8")return;
            if(savedVoiceUnavailable&&Voice.IsVoiceAvailable(savedVoiceIdentity))
            {
                voice.Selected=savedVoiceIdentity;
                savedVoiceUnavailable=false;
            }
            FilterVoices(this,new());
            VoiceStatus.Text="Kokoro ready. Choose a voice and select Preview.";
        }));
    }
    void OpenSpeechSetup(object s,RoutedEventArgs e)=>ShowAudio(true);
    void Devices(object s,RoutedEventArgs e)=>ShowAudio(false);
    void ShowAudio(bool downloads)
    {
        if(modal)return;
        Modal(()=>{
            var dialog=new AudioSetup(voice);
            if(downloads)dialog.ShowDownloads();
            return dialog;
        });
        RefreshSpeechStatus();
        FilterVoices(this,new());
    }
    void Camera(object s,RoutedEventArgs e)=>Modal(()=>new Gestures());
    void Modal(Func<Window> create)
    {
        StopSample();StopSession();modal=true;
        try {var w=create();w.Owner=this;OwnPlaces.Keep(w);w.ShowDialog();}
        catch(Exception ex){Examples.Text=ex.Message;}
        finally{modal=false;}
    }
    void SoundIcon()
    {
        Sound.Content=Speak.IsChecked==true?"\uE767":"\uE74F";
        Sound.ToolTip=Speak.IsChecked==true?"Mute spoken replies":"Enable spoken replies";
    }
    void Audio(object? s,RoutedEventArgs e)
    {
        Speak.IsChecked=Speak.IsChecked!=true;SoundIcon();MarkPreferenceRecoveryAuthorized();Save();
        if(mode==3)EndTurn();
    }
    void FilterVoices(object? s,RoutedEventArgs e)
    {
        if(Picker==null || Search==null)return;
        string selected=voice.Selected;
        var q=Search.Text.Trim();
        var available=Voice.Voices.Where(Voice.IsVoiceAvailable).ToArray();
        int availableVoices=available.Length;
        VoiceHint.Text=$"Search {availableVoices} installed voice{(availableVoices==1?"":"s")} by name or region";
        var matches=available.Where(n=>q.Split(' ',StringSplitOptions.RemoveEmptyEntries).All(term=>
           term.Equals("male",StringComparison.OrdinalIgnoreCase)?n.EndsWith(" Male",StringComparison.OrdinalIgnoreCase):n.Contains(term,StringComparison.OrdinalIgnoreCase))).ToArray();
        VoiceHint.Visibility=VisibleIf(q=="");
        // ItemsSource replacement can deliver SelectionChanged after this method returns.
        // Keep the recovery guard active through WPF data binding, but release it before the
        // next user-input dispatch so a real voice choice is still authorized.
        int updateVersion=++voicePickerUpdateVersion;
        updatingVoicePicker=true;
        Picker.ItemsSource=matches;
        Picker.SelectedItem=matches.Contains(selected,StringComparer.Ordinal)?selected:null;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>
        {
            if(updateVersion==voicePickerUpdateVersion)updatingVoicePicker=false;
        }));
        Sample.Content=Voice.IsVoiceAvailable(selected)
            ?"Preview "+selected.Split(" · ")[0]:"Voice unavailable";
        Sample.IsEnabled=Voice.IsVoiceAvailable(selected);
        if(VoiceStatus!=null && !savedVoiceUnavailable && VoiceStatus.Text.StartsWith("Could not save",StringComparison.Ordinal))
            VoiceStatus.Text="";
    }
    void Pick(object s,RoutedEventArgs e)
    {
        if(updatingVoicePicker || Picker.SelectedItem is not string name ||
           !Voice.IsVoiceAvailable(name))return;
        StopSample();
        string previous=voice.Selected;
        voice.Selected=name;
        savedVoiceIdentity=name;
        savedVoiceUnavailable=false;
        if(!string.Equals(previous,name,StringComparison.Ordinal))MarkPreferenceRecoveryAuthorized();
        if(Save())VoiceStatus.Text="Selected voice saved. Preview it to verify playback.";
        Sample.Content="Preview "+name.Split(" · ")[0];
        Sample.IsEnabled=true;
    }
    void ReplyChanged(object? s,RoutedEventArgs e)
    {
        if(ReplyStyle==null || StyleHint==null)return;
        StyleHint.Visibility=VisibleIf(ReplyStyle.Text.Length==0);
        brain.ResponseStyle=ReplyStyle.Text.Trim();
    }
    void SpeedChange(object s,RoutedEventArgs e)
    {
        if(SpeedText==null || Speed==null)return;
        voice.Speed=Speed.Value; SpeedText.Text="Speed   "+voice.Speed.ToString("0.00")+"×";
    }
    void StopSample()
    {
        var prior=preview;
        preview=null;
        prior?.Cancel();
        Sample.Content=Voice.IsVoiceAvailable(voice.Selected)
            ?"Preview "+voice.Selected.Split(" · ")[0]:"Voice unavailable";
        Sample.IsEnabled=Voice.IsVoiceAvailable(voice.Selected);
        Sample.ToolTip=null;
    }
    async void PreviewVoice(object s,RoutedEventArgs e)=>await PreviewVoiceAsync();
    async Task PreviewVoiceAsync()
    {
        if(preview!=null){StopSample();return;}
        using var c=new CancellationTokenSource();
        string selected=voice.Selected;
        preview=c;
        Sample.Content="Stop preview";
        Sample.ToolTip=null;
        VoiceStatus.Text="Previewing "+selected.Split(" · ")[0]+"…";
        bool Current()=>ReferenceEquals(preview,c) && !c.IsCancellationRequested &&
            string.Equals(selected,voice.Selected,StringComparison.Ordinal);
        string? failure=null;
        try
        {
            await voice.SpeakAsync("Hi Drew. I'm Godview, your local desktop assistant. How can I help?",_=>{},c.Token);
            if(Current())VoiceStatus.Text="Preview completed.";
        }
        catch(Exception ex)
        {
            if(Current())
            {
                failure=ex.Message;
                VoiceStatus.Text="Preview failed: "+failure;
            }
        }
        finally
        {
            // An obsolete completion must not reset the current preview's controls.
            if(ReferenceEquals(preview,c))
            {
                StopSample();
                if(failure!=null)
                {
                    Sample.Content="Playback failed · try again";
                    Sample.ToolTip=failure;
                }
            }
        }
    }
    void ThemeClick(object s,RoutedEventArgs e){theme=int.Parse((string)((Button)s).Tag);SetLook();}
    void GlowButtons(){
        bool on=ListenEdges.IsChecked==true;
        bool moving=AnimateEdges.IsChecked==true && !ReducedMotion;
        foreach(var button in new[]{GlowMini,GlowQuick}){
            button.Content=on?"Glow on":"Glow off";
            button.Foreground=Brush(on?"#79F0FF":"#A4ADB1");
            button.Background=Brush("#16191B");
            button.ToolTip=on?"Turn off screen edges · "+(moving?"Animated":"Steady"):"Turn on listening lights on all displays";
        }
    }
    internal static bool? GlowRequest(string text){
        var cmd=Actions.CommandText(text).TrimEnd(' ','.','!','?').ToLowerInvariant();
        const string target=@"(?:the |my |your )?(?:(?:neon|listening|monitor|screen|edge|animated) )*(?:glow|edge lights|neon lights|screen lights|glowing edges)";
        var m=System.Text.RegularExpressions.Regex.Match(cmd,
            @"^(?:(?:turn|switch) (?:(on|off) "+target+"|"+target+@" (on|off))|(enable|disable|show|hide) "+target+@")(?: please| for me)?$");
        if(!m.Success)return null;
        return m.Groups[1].Value+m.Groups[2].Value+m.Groups[3].Value is "on" or "show" or "enable";
    }
    void ToggleGlow(object sender,RoutedEventArgs e){
        ListenEdges.IsChecked=ListenEdges.IsChecked!=true;
        GlowButtons();SyncEdges();MarkPreferenceRecoveryAuthorized();Save();
    }
    void StyleChanged(object s,RoutedEventArgs e){MarkPreferenceRecoveryAuthorized();SetLook();GlowButtons();SyncEdges();Save();}
    void MotionPreferenceChanged(object s,RoutedEventArgs e){if(loaded)StyleChanged(s,e);}
    void RadiusChange(object s,RoutedEventArgs e){if(loaded)SetLook();}
    int design,miniStyle,skin;
    System.Windows.Media.Brush? talkLook;
    string PillColor=>OrbLooks.Own(design)?OrbLooks.Of(design).Accent:"#77E6F6";
    void ChooseSkin(object sender,RoutedEventArgs e){
        skin=int.Parse((string)((Button)sender).Tag);SetLook();
    }
    void ApplySkin(){
        foreach(Button button in SkinGrid.Children)Mark(button,(string)button.Tag==skin.ToString());
        var (top,bottom)=skin switch{
            1=>("#281940","#0D0D20"),
            2=>("#093338","#06131D"),
            3=>("#3A2022","#160F17"),
            _=>("#000000","#000000")
        };
        Orb.TransparentPanel=skin!=0;
        Options.Background=skin!=0?System.Windows.Media.Brushes.Transparent:Brush("#000000");
        if(!mini)PanelRoot.Background=serious?Brush("#090204"):skin==0?Brush(top):
            new System.Windows.Media.LinearGradientBrush(Brush(top).Color,Brush(bottom).Color,62);
        if(skin!=0 && !serious)MiniBar.Background=Brush("#F5"+top.Substring(1));
    }
    void ChooseDesign(object s,RoutedEventArgs e){design=int.Parse((string)((Button)s).Tag);SetLook();}
    void ChooseMini(object s,RoutedEventArgs e){miniStyle=int.Parse((string)((Button)s).Tag);SetLook();}
    void VisualOptions(){
        var shapes=new[]{OriginalStyle,HaloStyle,KnotStyle,GyroStyle,Shape4,Shape5,Shape6,Shape7,Shape8,Shape9,Shape10,Shape11,Shape12,Shape13,Shape14,Shape15,Shape16};
        var sizes=new[]{ClassicMini,GlassMini,DockMini};
        for(int i=0;i<shapes.Length;i++)Mark(shapes[i],i==design);
        for(int i=0;i<sizes.Length;i++)Mark(sizes[i],i==miniStyle);
        DesignTitle.Text=shapes[design].Content+"   ·   "+sizes[miniStyle].Content;
        Orb.Design=SmallOrb.Design=PreviewCore.Design=design;
        // The talk buttons take the color of the orb.
        talkLook??=Talk.Background;
        Talk.Background=OrbLooks.Own(design)?Brush(OrbLooks.Of(design).Accent):talkLook;
        if(!Live)PillMic.Background=Brush(PillColor);
        PreviewCore.Floating=true;PreviewCore.Theme=theme;PreviewCore.Halo=Orb.Halo;PreviewCore.Reduced=Orb.Reduced;
        bool dock=miniStyle==2,classic=miniStyle==0;
        MiniArt.Width=SmallOrb.Width=dock?108:classic?238:248;
        MiniArt.Height=SmallOrb.Height=dock?70:classic?153:159;
        MiniArt.HorizontalAlignment=dock?HorizontalAlignment.Left:HorizontalAlignment.Center;
        MiniArt.Margin=dock?new Thickness(43,0,0,0):new Thickness(0);
        Pill.RowDefinitions[0].Height=new GridLength(MiniArt.Height);
        Grid.SetRow(MiniBar,dock?0:1);
        CaptureLabel.MaxWidth=dock?76:130;CaptureLabel.TextTrimming=TextTrimming.CharacterEllipsis;
        MiniBar.Margin=dock?new Thickness(86,0,0,0):new Thickness(0,classic?-8:-12,0,0);
        MiniBar.CornerRadius=new CornerRadius(dock?12:classic?18:22);
        MiniBar.Height=classic?36:40;
        MiniBar.Background=Brush("#000000");
        MiniBar.BorderBrush=classic?Brush("#1C2022"):new System.Windows.Media.LinearGradientBrush(Brush(OrbLooks.Of(design).Accent).Color,Brush(OrbLooks.Of(design).Accent2).Color,25);
        if(serious){
            MiniBar.Background=Brush("#FA0B0205");
            MiniBar.BorderBrush=new System.Windows.Media.LinearGradientBrush(Brush("#FF5245").Color,Brush("#87041F").Color,32);
        }
        MiniBar.Effect=null;
        if(mini)Height=SmallHeight;
    }
    // Bright only in two corners, so that the black stays calm.
    static System.Windows.Media.Brush Edges(string one,string two){
        System.Windows.Media.Color Dim(string c,double k){var a=((System.Windows.Media.SolidColorBrush)Brush(c)).Color;return System.Windows.Media.Color.FromRgb((byte)(a.R*k),(byte)(a.G*k),(byte)(a.B*k));}
        var quiet=Dim("#1C2022",1);
        return new System.Windows.Media.LinearGradientBrush([new(Dim(one,.62),0),new(quiet,.34),new(quiet,.66),new(Dim(two,.55),1)],new Point(0,0),new Point(1,1));
    }
    void SetLook()
    {
        bool still=StillMotion;
        Orb.Serious=SmallOrb.Serious=PreviewCore.Serious=serious;
        LabelSurface.Reduced=ReducedMotion;ApplyPace();
        Orb.Theme=theme;Orb.Halo=Spark.IsChecked==true;Orb.Reduced=ReducedMotion;
        Orb.Still=SmallOrb.Still=PreviewCore.Still=still;
        SmallOrb.Theme=theme;SmallOrb.Halo=Orb.Halo;SmallOrb.Reduced=Orb.Reduced;SmallOrb.Floating=true;
        VisualOptions();
        ThemeName.Text="Palette   ·   "+new[]{"Aurora","Glacier","Sunset","Tidal","Prism","Eclipse","Solstice","Iris","Polar","Citrus","Rose","Ember","Jade","Pearl","Cobalt"}[theme];
        foreach(Button choice in PaletteGrid.Children){
            bool selected=(string)choice.Tag==theme.ToString();
            choice.BorderBrush=selected?choice.Foreground:Brush("#00000000");
            System.Windows.Automation.AutomationProperties.SetItemStatus(choice,selected?"Selected":"");
        }
        PanelRoot.CornerRadius=new(Radius.Value);
        PanelRoot.BorderBrush=Edge.IsChecked!=true?Brush("#1C2022"):new System.Windows.Media.LinearGradientBrush(
            Brush(new[]{"#3B9DAF","#52C6DF","#DF9250","#10DFAA","#60DBFF","#6582F4","#FF728F","#AD83FF","#97F4FC","#E6FA68","#FFBED1","#FFB14E","#82F9BF","#FFF6EF","#84C5FF"}[theme]).Color,
            Brush(new[]{"#634DA4","#275C79","#C53962","#136FC3","#EC42CE","#8D4BD3","#9A41ED","#5D36DD","#4682C2","#48BE6B","#E14D8A","#F13733","#11A87C","#9BA6CA","#4F50F2"}[theme]).Color,65);
        if(OrbLooks.Own(design)){
            // These orbs bring their own colors, so the palette has nothing to change.
            var own=OrbLooks.Of(design);ThemeName.Text="Its own colors";
            if(Edge.IsChecked==true)PanelRoot.BorderBrush=Edges(own.Accent,own.Accent2);
        }
        PaletteGrid.IsEnabled=!OrbLooks.Own(design);PaletteGrid.Opacity=PaletteGrid.IsEnabled?1:.4;
        ApplySkin();
        if(serious){
            ThemeName.Text="Serious   ·   "+ThemeName.Text.Split('·')[^1].Trim();
            PanelRoot.BorderBrush=Brush(Edge.IsChecked==true?"#DE2436":"#42101A");
        }
    }
}
