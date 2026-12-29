using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Threading;

internal static class Program
{
    static Type popupType = null!;
    static Dispatcher ui = null!;
    static string pendingChoice = "";

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Pass the exact published Windows app directory.");
        string appDir = Path.GetFullPath(args[0]);
        string local = Path.Combine(Path.GetTempPath(), "godview-p018-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(local);
        Environment.SetEnvironmentVariable("LOCALAPPDATA", local);
        Environment.SetEnvironmentVariable("PATH", appDir + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string candidate = Path.Combine(appDir, name.Name + ".dll");
            return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
        };
        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(appDir, "DrewOrbit.dll"));
        popupType = assembly.GetType("DrewOrbit.Popup", throwOnError: true)!;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        ui = Dispatcher.CurrentDispatcher;
        string initialPreferenceFile = PreferenceFile();
        Directory.CreateDirectory(Path.GetDirectoryName(initialPreferenceFile)!);
        const string malformedPreferences = "{ deliberately malformed preferences";
        File.WriteAllText(initialPreferenceFile, malformedPreferences);
        Window first = CreatePopup();
        var frame = new DispatcherFrame();
        Exception? failure = null;
        var work = Task.Run(() =>
        {
            try { RunAcceptance(first, local); }
            catch (Exception ex) { failure = ex; }
            finally { ui.BeginInvoke(new Action(() => frame.Continue = false)); }
        });
        Dispatcher.PushFrame(frame);
        try { work.GetAwaiter().GetResult(); }
        catch (Exception ex) { failure ??= ex; }
        app.Shutdown();
        try { if (Directory.Exists(local)) Directory.Delete(local, recursive: true); } catch { }
        if (failure != null)
        {
            Console.Error.WriteLine("P018_UI FAIL " + failure);
            return 1;
        }
        Console.WriteLine("P018_UI PASS settings window, malformed-settings preservation and explicit recovery, general checkbox recovery, voice filter, voice selection persistence, locked-read preservation, locked-save recovery, close guard and audio endpoint selectors; capture and synthesis deliberately not started.");
        return 0;
    }

    static Window OpenAudioForAcceptance(Window popup)
    {
        var voiceField=popupType.GetField("voice",BindingFlags.Instance|BindingFlags.NonPublic)
            ??throw new MissingFieldException("Popup.voice");
        var voice=voiceField.GetValue(popup)??throw new InvalidOperationException("Popup voice instance missing.");
        var audioType=popupType.Assembly.GetType("DrewOrbit.AudioSetup",throwOnError:true)!;
        var window=(Window)(Activator.CreateInstance(audioType,new object?[]{voice})
            ??throw new InvalidOperationException("AudioSetup construction failed."));
        window.Owner=popup;
        window.Show();
        return window;
    }

    static Window CreatePopup()
    {
        var fieldMode = popupType.GetField("fieldMode", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Popup.fieldMode");
        var check = popupType.GetField("check", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Popup.check");
        fieldMode.SetValue(null, true);
        check.SetValue(null, false);
        var window = (Window)(Activator.CreateInstance(popupType) ?? throw new InvalidOperationException("Popup construction failed."));
        var start = popupType.GetMethod("Start", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingMethodException("Popup.Start");
        window.Loaded -= (RoutedEventHandler)Delegate.CreateDelegate(typeof(RoutedEventHandler), window, start);
        var restore = popupType.GetMethod("Restore", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingMethodException("Popup.Restore");
        restore.Invoke(window, null);
        var loaded = popupType.GetField("loaded", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Popup.loaded");
        loaded.SetValue(window, true);
        window.ShowActivated = true;
        window.Show();
        fieldMode.SetValue(null, false);
        return window;
    }

    static void RunAcceptance(Window first, string local)
    {
        var root = Root(first);
        Invoke(root, "Open settings, models and voices");
        Wait(() => OptionsVisible(first));
        if (!ReadText(first, "SettingsStatus").StartsWith("Settings could not be read", StringComparison.Ordinal))
            throw new InvalidOperationException("Malformed preferences were not surfaced to the user.");
        Invoke(root, "Done");
        Wait(() => !OptionsVisible(first));
        if (File.ReadAllText(PreferenceFile()) != "{ deliberately malformed preferences")
            throw new InvalidOperationException("Closing unchanged settings overwrote the malformed original.");
        Invoke(root, "Open settings, models and voices");
        Wait(() => OptionsVisible(first));
        Invoke(root, "Voices");
        var search = Find(root, "Filter available voices", ControlType.Edit);
        var picker = Find(root, "Available voices", ControlType.List);
        string original = SelectedVoice(first);
        string prefFile = PreferenceFile();
        ((ValuePattern)search.GetCurrentPattern(ValuePattern.Pattern)).SetValue("p018-no-match");
        Wait(() => ListItems(picker).Length == 0);
        if (SelectedVoice(first) != original) throw new InvalidOperationException("Voice filter changed the selected voice.");
        ((ValuePattern)search.GetCurrentPattern(ValuePattern.Pattern)).SetValue("");
        Wait(() => ListItems(picker).Length > 1);
        Invoke(root, "Done");
        Wait(() => !OptionsVisible(first));
        if (File.ReadAllText(prefFile) != "{ deliberately malformed preferences")
            throw new InvalidOperationException("Voice filtering or navigation authorized an unintended settings overwrite.");
        Invoke(root, "Open settings, models and voices");
        Wait(() => OptionsVisible(first));
        Invoke(root, "Voices");
        search = Find(root, "Filter available voices", ControlType.Edit);
        picker = Find(root, "Available voices", ControlType.List);

        string firstChoice = SelectDifferentVoice(picker, original);
        Wait(() => SelectedVoice(first) == firstChoice);
        if (!VoiceStatus(first).Contains("Selected voice saved", StringComparison.Ordinal))
            throw new InvalidOperationException("Selecting a voice did not report a successful save.");
        if (ReadSpeaker(prefFile) != firstChoice) throw new InvalidOperationException("Persisted voice identity differs from the selected catalog entry.");
        var recoveryBackups = Directory.GetFiles(Path.GetDirectoryName(prefFile)!, Path.GetFileName(prefFile) + ".corrupt-*.bak");
        if (recoveryBackups.Length != 1 || File.ReadAllText(recoveryBackups[0]) != "{ deliberately malformed preferences")
            throw new InvalidOperationException("Explicit recovery did not preserve the exact malformed preferences bytes.");

        using (var locked = new FileStream(prefFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            pendingChoice = SelectDifferentVoice(picker, firstChoice);
            Wait(() => SelectedVoice(first) == pendingChoice);
            Wait(() => VoiceStatus(first).StartsWith("Could not save settings", StringComparison.Ordinal));
            Invoke(root, "Done");
            Wait(() => OptionsVisible(first));
            Invoke(root, "Quit Godview");
            Wait(() => ui.Invoke(() => first.IsVisible));
            if (!OptionsVisible(first)) throw new InvalidOperationException("Failed persistence closed the settings page.");
        }
        Invoke(root, "Done");
        Wait(() => !OptionsVisible(first));
        if (ReadSpeaker(prefFile) != pendingChoice) throw new InvalidOperationException("Retry did not persist the latest voice choice.");
        ui.Invoke(() => first.Close());

        Window second = ui.Invoke(CreatePopup);
        var secondRoot = Root(second);
        if (SelectedVoice(second) != pendingChoice) throw new InvalidOperationException("Voice identity did not survive application-window restart.");
        Invoke(secondRoot, "Open settings, models and voices");
        Wait(() => OptionsVisible(second));
        var openAudioButton=Find(secondRoot,"Open microphone and speaker device settings",ControlType.Button);
        if(!openAudioButton.Current.IsEnabled)throw new InvalidOperationException("Audio settings entry point is disabled.");
        // Exercise the actual AudioSetup window without synchronously invoking a ShowDialog
        // event handler through UIA (Invoke waits for modal return on some Windows providers).
        var audioWindow=ui.Invoke(()=>OpenAudioForAcceptance(second));
        var audioWindowState=ui.Invoke(()=>(audioWindow.IsVisible,audioWindow.Title));
        Console.WriteLine("P018_UI audio window visible="+audioWindowState.Item1+" title="+audioWindowState.Item2);
        var audioHandle=ui.Invoke(()=>new WindowInteropHelper(audioWindow).Handle);
        if(audioHandle==IntPtr.Zero)throw new InvalidOperationException("AudioSetup HWND was not created.");
        var audio=AutomationElement.FromHandle(audioHandle);
        if(audio.Current.Name!="Audio · Godview")throw new InvalidOperationException("AudioSetup UIA identity mismatch: "+audio.Current.Name);
        var buttons = audio.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
        string mic = buttons.Cast<AutomationElement>().Select(x => x.Current.Name).FirstOrDefault(x => x.StartsWith("Microphone, ", StringComparison.Ordinal)) ?? "";
        string speakers = buttons.Cast<AutomationElement>().Select(x => x.Current.Name).FirstOrDefault(x => x.StartsWith("Speakers, ", StringComparison.Ordinal)) ?? "";
        if (mic.Length == 0 || speakers.Length == 0) throw new InvalidOperationException("Audio endpoint selectors are not visible or named.");
        if (!buttons.Cast<AutomationElement>().Any(x => x.Current.Name == "Check mic"))
            throw new InvalidOperationException("Microphone level-check control is missing.");
        Invoke(audio, "Cancel");
        ui.Invoke(()=>{if(audioWindow.IsVisible)audioWindow.Close();second.Close();});

        File.WriteAllText(prefFile, "{ deliberately malformed preferences");
        Window third = ui.Invoke(CreatePopup);
        var thirdRoot = Root(third);
        Invoke(thirdRoot, "Open settings, models and voices");
        Wait(() => OptionsVisible(third));
        var follow = Find(thirdRoot, "Live voice and all displays", ControlType.CheckBox);
        ((TogglePattern)follow.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
        Invoke(thirdRoot, "Done");
        Wait(() => !OptionsVisible(third));
        using (var recovered = JsonDocument.Parse(File.ReadAllText(prefFile)))
        {
            if (recovered.RootElement.GetProperty("FollowUp").GetBoolean())
                throw new InvalidOperationException("A general settings checkbox edit was not persisted during malformed-settings recovery.");
        }
        var allRecoveryBackups = Directory.GetFiles(Path.GetDirectoryName(prefFile)!, Path.GetFileName(prefFile) + ".corrupt-*.bak");
        if (allRecoveryBackups.Length != 2 || allRecoveryBackups.Any(path => File.ReadAllText(path) != "{ deliberately malformed preferences"))
            throw new InvalidOperationException("General settings recovery did not preserve the exact corrupt original.");
        ui.Invoke(() => third.Close());

        byte[] committedBeforeLockedRead = File.ReadAllBytes(prefFile);
        using (var heldReadLock = new FileStream(prefFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Window fourth = ui.Invoke(CreatePopup);
            var fourthRoot = Root(fourth);
            Invoke(fourthRoot, "Open settings, models and voices");
            Wait(() => OptionsVisible(fourth));
            if (!ReadText(fourth, "SettingsStatus").StartsWith("Settings could not be read", StringComparison.Ordinal))
                throw new InvalidOperationException("A sharing-locked preferences file was treated as absent.");
            Invoke(fourthRoot, "Done");
            Wait(() => !OptionsVisible(fourth));
            ui.Invoke(() => fourth.Close());
        }
        if (!File.ReadAllBytes(prefFile).SequenceEqual(committedBeforeLockedRead))
            throw new InvalidOperationException("Closing after a sharing violation overwrote the original preferences.");

        Console.WriteLine($"P018_UI detail voice='{pendingChoice}' microphone_selector='{mic}' speaker_selector='{speakers}' corrupt_recovery_backups={allRecoveryBackups.Length} locked_read_preserved=true capture_started=false synthesis_started=false");
    }

    static AutomationElement Root(Window window)
    {
        var handle = ui.Invoke(() => new WindowInteropHelper(window).Handle);
        return AutomationElement.FromHandle(handle);
    }

    static AutomationElement Find(AutomationElement root, string name, ControlType type)
    {
        var condition = new AndCondition(
            new PropertyCondition(AutomationElement.NameProperty, name),
            new PropertyCondition(AutomationElement.ControlTypeProperty, type));
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var found = root.FindFirst(TreeScope.Descendants, condition);
            if (found != null) return found;
            Thread.Sleep(80);
        }
        throw new InvalidOperationException($"UIA element not found: {name} ({type.ProgrammaticName}).");
    }

    static AutomationElement FindDesktopWindow(string name)
    {
        var condition = new AndCondition(
            new PropertyCondition(AutomationElement.NameProperty, name),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Window));
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var found = AutomationElement.RootElement.FindFirst(TreeScope.Children, condition);
            if (found != null) return found;
            Thread.Sleep(80);
        }
        throw new InvalidOperationException("Audio settings modal did not appear.");
    }

    static void Invoke(AutomationElement root, string name)
    {
        var button = Find(root, name, ControlType.Button);
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    static AutomationElement[] ListItems(AutomationElement picker) =>
        picker.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem))
            .Cast<AutomationElement>().ToArray();

    static string SelectDifferentVoice(AutomationElement picker, string current)
    {
        foreach (var item in ListItems(picker))
        {
            string name = item.Current.Name;
            if (string.IsNullOrWhiteSpace(name) || name == current) continue;
            ((SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
            return name;
        }
        throw new InvalidOperationException("No alternate voice catalog item was exposed to UI Automation.");
    }

    static string SelectedVoice(Window window) => ui.Invoke(() =>
    {
        var voiceField = popupType.GetField("voice", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Popup.voice");
        var voice = voiceField.GetValue(window) ?? throw new InvalidOperationException("Voice backend is missing.");
        return (string)(voice.GetType().GetProperty("Selected")?.GetValue(voice)
            ?? throw new MissingMemberException("Voice.Selected"));
    });

    static string VoiceStatus(Window window) => ReadText(window, "VoiceStatus");
    static string ReadText(Window window, string fieldName) => ui.Invoke(() =>
    {
        var field = popupType.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Popup." + fieldName);
        var element = field.GetValue(window) ?? throw new InvalidOperationException(fieldName + " missing.");
        return (string)(element.GetType().GetProperty("Text")?.GetValue(element) ?? "");
    });

    static bool OptionsVisible(Window window) => ui.Invoke(() =>
    {
        var field = popupType.GetField("Options", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Popup.Options");
        var value = field.GetValue(window) ?? throw new InvalidOperationException("Options panel missing.");
        return (Visibility)(value.GetType().GetProperty("Visibility")?.GetValue(value) ?? Visibility.Collapsed) == Visibility.Visible;
    });

    static string PreferenceFile()
    {
        var field = popupType.GetField("PrefFile", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Popup.PrefFile");
        return (string)(field.GetValue(null) ?? throw new InvalidOperationException("Preference path missing."));
    }

    static string ReadSpeaker(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("Speaker").GetString() ?? "";
    }

    static void Wait(Func<bool> predicate)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (predicate()) return;
            Thread.Sleep(80);
        }
        throw new TimeoutException("Timed out waiting for the WPF settings UI state.");
    }
}
