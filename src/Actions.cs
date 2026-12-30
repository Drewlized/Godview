using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace DrewOrbit;

public sealed record Reply(string Text, Action? Confirm = null, string? Button = null);

/// <summary>Only call Match for a final user utterance. Never pass model output or screen data here.</summary>
public static class Actions
{
    public static string Help =>"You can say "+string.Join(", ",Abilities.Examples(Place.Anywhere,true).Select(s=>"“"+s+"”"))+". Ask “what can I say here?” for examples that fit the app in front.";

    public static Reply? Match(string text, IntPtr previousWindow)
    {
        try
        {
            var reply = Plan(text, previousWindow, out var run);
            run?.Invoke();
            return reply;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException
            or UnauthorizedAccessException or COMException or InvalidOperationException or ArgumentException)
        {
            return new("Windows couldn’t complete that command. " + ex.Message);
        }
    }

    internal static string CommandText(string text)
    {
        const RegexOptions flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        string cmd=Regex.Replace(AssistantAddress.Body(text).Trim(),@"\s+"," ");
        // Strip only complete conversational lead-ins, never search within arbitrary prose.
        for(int i=0;i<8;i++)
        {
            var rest=Regex.Replace(cmd,@"^(?:so|well|all right|alright|now|then|okay|ok|hi|hey|pay orbit|hey there|(?:drew )?orbit|please|just|actually|go ahead and|(?:can|could|would|will) you|are you able to|i (?:need|want) you to|i['’]d like you to|let['’]s|do me a favor and)[,:.!?]* +","",flags);
            if(rest==cmd)break;
            cmd=rest;
        }
        // Preserve the exact payload for dictation, queries and clipboard text.
        if(Regex.IsMatch(cmd,@"^(?:(?:copy|dictate|type|insert|search|google)\b|put (?:this|the following) (?:on|in) (?:my |the )?clipboard\b)",flags))return cmd;
        cmd=Regex.Replace(cmd,@"[.?!,]+$","");
        for(int i=0;i<5;i++){
            // A desktop suffix scopes a local text lookup. Removing it can
            // turn the remaining words into a query for the focused website.
            if(cmd.EndsWith(" on my desktop",StringComparison.OrdinalIgnoreCase) && ScreenLookup.Parse(cmd)!=null)break;
            var shorter=Regex.Replace(cmd,@",? (?:please|then|now|right now|for me|real quick|on my (?:pc|computer|desktop)|if you can|thanks|thank you|orbit)$","",flags);
            if(shorter==cmd)break;
            cmd=shorter;
        }
        cmd=Regex.Replace(cmd,@"^(?:open up|pull up|bring up|load up|fire up|boot up|take me to|start up|go ahead and open) ","open ",flags);
        if(Regex.IsMatch(cmd,@"^(?:open|launch|start) (?:(?:the|my|a) )?(?:web )?browser$",flags))return "open chrome";
        cmd=Regex.Replace(cmd,@"^(open|launch|start) (?:the |my )?(?:app |application )?(.+?) (?:app|application|browser)$","$1 $2",flags);
        return RequestForm.Normalize(cmd.Trim());
    }

    // Building the plan is side-effect free, so tests can exercise the grammar without launching apps.
    internal static Reply? Plan(string text, IntPtr previousWindow, out Action? run)
    {
        run = null;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 4096 || text.IndexOfAny(['\r','\n','\0']) >= 0) return null;
        string raw = CommandText(text);
        string cmd = Regex.Replace(raw.TrimEnd(' ','.','?','!').ToLowerInvariant().Replace('’','\''), @"\s+", " ");
        cmd = Regex.Replace(cmd, @",? please$", "");
        if (cmd is "help" or "show commands" or "show me your commands" or "what can you do" or "list commands")
            return new(Help);
        if (cmd is "time" or "what time is it" or "tell me the time" or "what's the time" or "what is the time" or "current time")
            return new($"It’s {DateTime.Now:t}.");
        if (cmd is "date" or "what's the date" or "what is the date" or "what day is it" or "what day is it today" or
            "what's today's date" or "what is today's date" or "today's date" or "what is the date today")
            return new($"Today is {DateTime.Now:dddd, MMMM d, yyyy}.");

        var website = Regex.Match(cmd, @"^(?:open|launch|visit|go to) (you ?tube|google|wikipedia|github|gmail|reddit)(?:\.com)?$");
        if (website.Success)
        {
            string site=website.Groups[1].Value.Replace(" ","");
            string url=site switch { "wikipedia"=>"https://www.wikipedia.org/", "gmail"=>"https://mail.google.com/", _=>"https://www."+site+".com/" };
            return new($"Open {url} in your browser?",()=>Open(url),"Open site");
        }
        var launch = Regex.Match(cmd, @"^(?:open|launch|start|show)(?: me)? (?:my |the )?([a-z ]+?)(?: folder)?$");
        if (launch.Success)
        {
            var app = launch.Groups[1].Value;
            string system = Environment.SystemDirectory;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            (string name, string? path) = app switch
            {
                "note pad" or "notepad" or "note bad" or "notepadd" => ("Notepad", Path.Combine(system, "notepad.exe")),
                "calculator" or "calc" => ("Calculator", Path.Combine(system, "calc.exe")),
                "explorer" or "file explorer" or "windows explorer" or "files" => ("File Explorer", Path.Combine(windows, "explorer.exe")),
                "paint" or "microsoft paint" => ("Paint", Path.Combine(local, @"Microsoft\WindowsApps\mspaint.exe")),
                "snipping tool" => ("Snipping Tool", Path.Combine(local, @"Microsoft\WindowsApps\SnippingTool.exe")),
                "chrome" or "google chrome" or "google chrome window" or "google chrome tab" or "browser" or "web browser" => ("Chrome", Path.Combine(programs, @"Google\Chrome\Application\chrome.exe")),
                "edge" or "microsoft edge" => ("Edge", "microsoft-edge:"),
                "clock" or "alarms" => ("Clock", "ms-clock:"),
                "photos" => ("Photos", "ms-photos:"),
                "settings" or "windows settings" => ("Settings", "ms-settings:"),
                "display settings" => ("display settings", "ms-settings:display"),
                "camera settings" => ("camera settings", "ms-settings:camera"),
                "network settings" => ("network settings", "ms-settings:network-status"),
                "wifi settings" or "wi fi settings" => ("Wi-Fi settings", "ms-settings:network-wifi"),
                "power settings" => ("power settings", "ms-settings:powersleep"),
                "mouse settings" => ("mouse settings", "ms-settings:mousetouchpad"),
                "volume mixer" => ("volume mixer", "ms-settings:apps-volume"),
                "personalization" or "personalization settings" => ("personalization", "ms-settings:personalization"),
                "audio settings" or "sound settings" => ("sound settings", "ms-settings:sound"),
                "bluetooth" or "bluetooth settings" => ("Bluetooth settings", "ms-settings:bluetooth"),
                "downloads" => ("Downloads", Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",
                    "{374DE290-123F-4565-9164-39C4925E467B}", null) as string ??
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")),
                "documents" => ("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
                "desktop" => ("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)),
                "pictures" => ("Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
                "music" => ("Music", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)),
                "videos" => ("Videos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)),
                _ => ("", null)
            };
            if (path == null) return null;
            bool found = app switch
            {
                "downloads" or "documents" or "desktop" or "pictures" or "music" or "videos" => Path.IsPathFullyQualified(path) && Directory.Exists(path),
                _ => path.StartsWith("ms-", StringComparison.Ordinal) || path == "microsoft-edge:" ||
                     (Path.IsPathFullyQualified(path) && File.Exists(path))
            };
            if (!found)
                return new($"I couldn’t find {name} on this PC.");
            run = () => Open(path);
            return new($"Opening {name}.");
        }

        var focus = Regex.Match(cmd, @"^(minimi[sz]e|maximi[sz]e|restore) (?:(?:the |my |this |current |active |previous |last ){0,2}window|it)$");
        if (focus.Success)
        {
            var target = Target.Read(previousWindow);
            if (target == null) return new("Focus the window you want to change, then bring Orbit back with the shortcut.");
            (string label, int mode) = focus.Groups[1].Value[..3] switch
            {
                "min" => ("Minimize", 6), "max" => ("Maximize", 3), _ => ("Restore", 9)
            };
            return new($"{label} {target.Label}?", () =>
            {
                target.Check();
                if (!ShowWindowAsync(previousWindow, mode)) throw new InvalidOperationException("Windows couldn’t change that window.");
            }, label);
        }

        if (cmd is "volume" or "what is the volume" or "what's the volume" or "check volume" or "volume level")
            return Volume.Read();
        string? adjustment = cmd switch
        {
            "raise the volume" or "raise volume" or "volume up" or "turn up the volume" or "turn the volume up" or "increase volume" or "increase the volume" => "+",
            "lower the volume" or "lower volume" or "volume down" or "turn down the volume" or "turn the volume down" or "decrease volume" or "decrease the volume" => "-",
            "mute" => "mute",
            "unmute" => "unmute",
            "mute audio" or "mute the volume" or "mute volume" or "mute computer" or "mute speakers" or "mute the speakers" => "mute",
            "unmute audio" or "unmute the volume" or "unmute volume" or "unmute computer" or "unmute speakers" or "unmute the speakers" => "unmute",
            _ => null
        };
        if (Volume.DirectLevel(cmd) is int percent)
        {
            if (percent > 100) return new("Choose a volume between 0 and 100 percent.");
            if (percent >= 80) return new($"Set system volume to {percent}%?", () => Volume.Apply(null, percent), "Set volume");
            run = () => Volume.Apply(null, percent);
            return new($"Setting system volume to {percent}%.");
        }
        if (adjustment != null)
        {
            if (adjustment is "mute" or "unmute" && Intent.MuteRequest(text) != adjustment) return null;
            run = () => Volume.Apply(adjustment, 0);
            return new(adjustment switch { "+" => "Volume up.", "-" => "Volume down.", "mute" => "Audio muted.", _ => "Audio unmuted." });
        }

        var payload = Regex.Match(raw, @"^(search the web for|search for|search google for|google|copy to clipboard|copy to the clipboard|copy|type|insert|dictate)[: ,]+(.+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!payload.Success) return null;
        string value = payload.Groups[2].Value.Trim();
        if (Regex.IsMatch(payload.Groups[1].Value, "(?i)^(?:search|google)")) value = WithoutPlease(value);
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.Length > 800) return new("Please use 800 characters or fewer so you can review the full text.");
        foreach (char c in value)
            if (char.IsControl(c) || c is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069')
                return new("I can only use plain, single-line text for that command.");
        string verb = payload.Groups[1].Value.ToLowerInvariant();
        if (verb.StartsWith("copy", StringComparison.Ordinal) && CopyText.NamesContent(value))
            return new("Select it first, then say “copy this”. To copy your own words, say “copy the following” and then the words.");
        if (verb.StartsWith("copy", StringComparison.Ordinal))
            return new($"Replace your clipboard with this text?\n\n{value}", () => CopyText.Put(value), "Copy");
        if (verb.StartsWith("search", StringComparison.Ordinal) || verb == "google")
            return new($"Send this search to Google in your browser?\n\n{value}",
                () => Open("https://www.google.com/search?q=" + Uri.EscapeDataString(value)), "Search");

        value=SpokenRepair.Unquote(value);
        var editor = Target.Read(previousWindow);
        if (editor is not { IsEditor: true })
            return new("For direct insertion, place the cursor in Notepad and reopen Orbit with the shortcut. Or say “copy” followed by your text.");
        return new($"Insert at the cursor in {editor.Label}? Any selected text will be replaced.\n\n{value}",
            () => editor.Insert(value), "Insert");
    }

    private static void Open(string path)
    {
        if (Intent.OpenSite?.Invoke(path, "") == true) return;
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private sealed record Target(IntPtr Handle, uint Pid, uint ThreadId, string ProcessName, string Title)
    {
        public bool IsEditor => ProcessName is "notepad" or "wordpad";
        public string Label => Title.Length == 0 ? ProcessName : Title.Length > 90 ? Title[..89] + "…" : Title;
        public static Target? Read(IntPtr handle)
        {
            if (handle == IntPtr.Zero || !IsWindowVisible(handle) || !IsWindowEnabled(handle) ||
                GetAncestor(handle, 2) != handle || handle == GetShellWindow() ||
                Class(handle) is "WorkerW" or "Progman" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return null;
            uint thread = GetWindowThreadProcessId(handle, out uint pid);
            if (thread == 0 || pid == Environment.ProcessId) return null;
            using var process = Process.GetProcessById((int)pid);
            var title = new StringBuilder(512);
            GetWindowText(handle, title, title.Capacity);
            return new(handle, pid, thread, process.ProcessName.ToLowerInvariant(), title.ToString());
        }
        public void Check()
        {
            if (Read(Handle) != this) throw new InvalidOperationException("The target window changed. Please try again.");
        }
        public void Insert(string value)
        {
            Check();
            if (!IsEditor || !SetForegroundWindow(Handle)) throw new InvalidOperationException("I couldn’t focus the editor.");
            for (int i = 0; i < 10 && GetForegroundWindow() != Handle; i++) Thread.Sleep(10);
            Check();
            var gui = new GuiInfo { Size = Marshal.SizeOf<GuiInfo>() };
            if (!GetGUIThreadInfo(ThreadId, ref gui) || gui.Active != Handle || !IsChild(Handle, gui.Focus) ||
                GetWindowThreadProcessId(gui.Focus, out uint pid) != ThreadId || pid != Pid || GetForegroundWindow() != Handle)
                throw new InvalidOperationException("The editor lost focus. Nothing was inserted.");
            ReplaceSelection(gui.Focus, value);
        }
    }

    private static string Class(IntPtr h)
    {
        var s = new StringBuilder(128);
        GetClassName(h, s, s.Capacity);
        return s.ToString();
    }

    // EM_REPLACESEL is directed at one verified editor. No simulated keystrokes, Enter, or clipboard changes.
    internal static void ReplaceSelection(IntPtr edit, string text)
    {
        if (Class(edit) is not ("Edit" or "RichEditD2DPT" or "RICHEDIT50W" or "RichEdit20W") ||
            !IsWindowEnabled(edit) || (GetWindowLong(edit, -16) & 0x824) != 4)
            throw new InvalidOperationException("Place the cursor in a writable Notepad document and try again.");
        if (SendMessageTimeout(edit, 0xC2, 1, text, 2, 500, out _) == IntPtr.Zero)
            throw new InvalidOperationException("The editor didn’t confirm the insertion. Please check the document.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiInfo
    {
        public int Size, Flags;
        public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int Left, Top, Right, Bottom;
    }
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo gui);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsChild(IntPtr parent, IntPtr child);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, int flags);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr h, int mode);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(
        IntPtr h, uint msg, nuint wp, string lp, uint flags, uint timeout, out nuint result);

    // Windows Core Audio: use the default playback endpoint without synthesizing media keys.
    // "Search for cats please" searches for cats. A title such as "Please Please" is left alone.
    internal static string WithoutPlease(string term) =>
        Regex.Replace(term, @"(?i)(?<=\w['’”""]?)(?<! please)[, ]+(?:please|thanks|thank you)[.!]*$", m => Regex.IsMatch(term[..m.Index], "(?i)^please$") ? m.Value : "");
    internal static int? SpokenNumber(string text)=>Volume.Percent(text);
    internal static class Volume
    {
        internal static int? DirectLevel(string cmd)
        {
            var level = Regex.Match(cmd, @"^(?:set |change |turn )?(?:the )?(?:system )?volume (?:to |at )?([a-z\d-]+(?: [a-z]+)?)(?: ?%| percent)?$");
            return level.Success ? Percent(level.Groups[1].Value) : null;
        }

        public static int? Percent(string words)
        {
            words = words.Replace(" percent", "");
            if (int.TryParse(words, out int number) && number >= 0) return number;
            if (words == "one hundred") return 100;
            string[] units = ["zero","one","two","three","four","five","six","seven","eight","nine",
                "ten","eleven","twelve","thirteen","fourteen","fifteen","sixteen","seventeen","eighteen","nineteen"];
            int small = Array.IndexOf(units, words);
            if (small >= 0) return small;
            string[] tens = ["twenty","thirty","forty","fifty","sixty","seventy","eighty","ninety"];
            string[] parts = words.Split(' ', '-');
            int decade = Array.IndexOf(tens, parts[0]);
            int ones = parts.Length == 1 ? 0 : Array.IndexOf(units, parts[1]);
            return decade >= 0 && parts.Length <= 2 && ones is >= 0 and <= 9 ? (decade + 2) * 10 + ones : null;
        }

        internal static int Current()
        {
            int now = 0;
            WithEndpoint(endpoint => { endpoint.GetMasterVolumeLevelScalar(out float level); now = (int)Math.Round(level * 100); });
            return now;
        }

        public static Reply Read()
        {
            string result = "";
            WithEndpoint(endpoint =>
            {
                endpoint.GetMasterVolumeLevelScalar(out float level);
                endpoint.GetMute(out int muted);
                result = $"System volume is {level:P0}" + (muted != 0 ? " and muted." : ".");
            });
            return new(result);
        }

        // Write once, then read the same endpoint. A different value can be the
        // person's own change, so report it and never write again.
        internal static void ApplyMute(bool requested, Action<bool> write, Func<bool> read)
        {
            write(requested);
            if (read() != requested)
                throw new InvalidOperationException("I couldn’t confirm the speaker mute state. Check the output before trying again.");
        }

        internal static void ApplyLevel(float requested, Action<float> write, Func<float> read)
        {
            if (!float.IsFinite(requested)) throw new InvalidOperationException("Invalid speaker level.");
            float target = Math.Clamp(requested, 0f, 1f);
            write(target);
            float observed = read();
            // Allow endpoint rounding within one percentage point.
            if (!float.IsFinite(observed) || observed is < 0 or > 1 || Math.Abs(observed - target) > .010001f)
                throw new InvalidOperationException("I couldn’t confirm the new volume. Check the speaker level.");
        }

        public static void Apply(string? mode, int percent) => WithEndpoint((endpoint, id) =>
        {
            endpoint.GetMute(out int silent);
            endpoint.GetMasterVolumeLevelScalar(out float loud);
            if (mode is "mute" or "unmute")
                ApplyMute(mode == "mute", value => endpoint.SetMute(value ? 1 : 0, IntPtr.Zero),
                    () => { endpoint.GetMute(out int muted); return muted != 0; });
            else
            {
                endpoint.GetMasterVolumeLevelScalar(out float level);
                var next = mode switch { "+" => level + .05f, "-" => level - .05f, _ => percent / 100f };
                ApplyLevel(next, value => endpoint.SetMasterVolumeLevelScalar(value, IntPtr.Zero),
                    () => { endpoint.GetMasterVolumeLevelScalar(out float actual); return actual; });
            }
            Remember(endpoint, id, silent, loud);
        });
        static void Remember(IEndpoint endpoint, string id, int silent, float loud)
        {
            endpoint.GetMute(out int muted);
            endpoint.GetMasterVolumeLevelScalar(out float level);
            if ((muted != 0) != (silent != 0))
                UndoLog.Add(new("setting", muted != 0 ? "muted the sound" : "unmuted the sound", id, To: "mute", Before: silent != 0 ? "1" : "0", After: muted != 0 ? "1" : "0"));
            if (Math.Abs(level - loud) > .001f)
                UndoLog.Add(new("setting", $"changed the volume from {loud:P0} to {level:P0}", id, To: "volume", Before: loud.ToString("R", CultureInfo.InvariantCulture), After: level.ToString("R", CultureInfo.InvariantCulture),
                    Why: loud >= .8f ? $"sets the volume to {loud:P0}" : null) { Asks = loud >= .8f && loud > level });
        }
        // Null when it was put back. Anything the person changed since is left alone.
        internal static string? PutBack(UndoStep step)
        {
            string? why = null;
            WithEndpoint((endpoint, id) =>
            {
                if (id != step.From) { why = "another speaker or headset is in use now"; return; }
                if (step.To == "mute")
                {
                    endpoint.GetMute(out int muted);
                    if ((muted != 0) != (step.After == "1")) { why = "it changed since"; return; }
                    ApplyMute(step.Before == "1", value => endpoint.SetMute(value ? 1 : 0, IntPtr.Zero), () => { endpoint.GetMute(out int now); return now != 0; });
                    return;
                }
                endpoint.GetMasterVolumeLevelScalar(out float level);
                if (Math.Abs(level - float.Parse(step.After!, CultureInfo.InvariantCulture)) > .0101f) { why = "it changed since"; return; }
                ApplyLevel(float.Parse(step.Before!, CultureInfo.InvariantCulture), value => endpoint.SetMasterVolumeLevelScalar(value, IntPtr.Zero), () => { endpoint.GetMasterVolumeLevelScalar(out float actual); return actual; });
            });
            return why;
        }

        private static void WithEndpoint(Action<IEndpoint> use) => WithEndpoint((endpoint, _) => use(endpoint));
        private static void WithEndpoint(Action<IEndpoint, string> use)
        {
            IDevices? devices = null;
            IDevice? device = null;
            IEndpoint? endpoint = null;
            try
            {
                devices = (IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
                devices.GetDefaultAudioEndpoint(0, 1, out device);
                var iid = typeof(IEndpoint).GUID;
                device.Activate(ref iid, 23, IntPtr.Zero, out endpoint);
                device.GetId(out string id);
                use(endpoint, id);
            }
            finally
            {
                if (endpoint != null) Marshal.ReleaseComObject(endpoint);
                if (device != null) Marshal.ReleaseComObject(device);
                if (devices != null) Marshal.ReleaseComObject(devices);
            }
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDevices
        {
            void EnumAudioEndpoints();
            void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDevice
        {
            void Activate(ref Guid iid, int context, IntPtr args, out IEndpoint endpoint);
            void OpenPropertyStore();
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEndpoint
        {
            void RegisterControlChangeNotify();
            void UnregisterControlChangeNotify();
            void GetChannelCount();
            void SetMasterVolumeLevel();
            void SetMasterVolumeLevelScalar(float level, IntPtr context);
            void GetMasterVolumeLevel();
            void GetMasterVolumeLevelScalar(out float level);
            void SetChannelVolumeLevel();
            void SetChannelVolumeLevelScalar();
            void GetChannelVolumeLevel();
            void GetChannelVolumeLevelScalar();
            void SetMute(int mute, IntPtr context);
            void GetMute(out int muted);
        }
    }
}

