using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// SystemJobsWindows <folder with Godview.dll>
// Changes real Windows settings and looks by itself whether the answer was true: the registry, the screen, the frames of
// windows. Everything is put back. It still belongs only on a computer made for tests, never on somebody's own PC.
static class SystemJobsWindows
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h, int what, out Box box, int size);
    [DllImport("shell32.dll")] static extern nint SHAppBarMessage(int message, ref Bar bar);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, int data, nuint extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Bar { public int Size; public nint Window; public int Message, Edge; public Box Box; public nint State; }
    static int failed;
    static void Check(bool ok, string name) { if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static void Note(string text) => Console.WriteLine("NOTE " + text);
    static object? Registered(string path, string name) => Registry.GetValue(@"HKEY_CURRENT_USER\" + path, name, null);
    static Rectangle Frame(nint h) { DwmGetWindowAttribute(h, 9, out var b, Marshal.SizeOf<Box>()); return Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom); }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, System.Text.StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint h, System.Text.StringBuilder name, int size);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(nint h, out int process);
    static string Texts(nint h, int most = 25)
    {
        try { return string.Join(" | ", System.Windows.Automation.AutomationElement.FromHandle(h).FindAll(System.Windows.Automation.TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition).Cast<System.Windows.Automation.AutomationElement>().Select(e => e.Current.Name).Where(n => n.Length > 0).Distinct().Take(most)); } catch (Exception e) { return e.Message; }
    }
    static string NightPage()
    {
        using var p = Process.Start(new ProcessStartInfo("ms-settings:nightlight") { UseShellExecute = true });
        for (int i = 0; i < 40; i++)
        {
            Thread.Sleep(300);
            foreach (nint h in Process.GetProcessesByName("ApplicationFrameHost").Select(x => x.MainWindowHandle).Where(h => h != 0)) { string all = Texts(h, 300); if (all.Contains("Turn off now")) return "on"; if (all.Contains("Turn on now")) return "off"; }
        }
        return "not found, in front " + Front() + ": " + Texts(GetForegroundWindow());
    }
    static string Front() { nint h = GetForegroundWindow(); var c = new System.Text.StringBuilder(200); var t = new System.Text.StringBuilder(200); GetClassName(h, c, 200); GetWindowText(h, t, 200); return $"{c} “{t}”"; }
    static void Photo(string name)
    {
        try { var all = Screen.PrimaryScreen!.Bounds; using var p = new Bitmap(all.Width, all.Height); using (var g = Graphics.FromImage(p)) g.CopyFromScreen(0, 0, 0, 0, all.Size); Directory.CreateDirectory("photos"); p.Save($"photos/{name}.png"); } catch (Exception e) { Note("no picture: " + e.Message); }
    }
    static void Escape() { keybd_event(27, 0, 0, 0); keybd_event(27, 0, 2, 0); Thread.Sleep(700); }

    [STAThread]
    static int Main(string[] args)
    {
        // A window of another process, because GODVIEW leaves its own alone.
        // A program with a button that sounds like the one of the notifications.
        if (args is ["clearing", var clicked]) { var f = new Form { Text = "Mail rules", Width = 500, Height = 300, TopMost = true }; var b = new Button { Text = "Clear all", Dock = DockStyle.Fill }; b.Click += (_, _) => File.WriteAllText(clicked, "pressed"); f.Controls.Add(b); Application.Run(f); return 0; }
        if (args is ["window", var title]) { Application.Run(new Form { Text = title, Width = 700, Height = 500, StartPosition = FormStartPosition.Manual, Location = new(90, 90) }); return 0; }
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") { Console.WriteLine("Only on a computer made for tests: it changes Windows settings."); return 2; }
        bool trial = args is ["trial", _]; if (trial) args = args[1..];
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var app = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0], "Godview.dll")));
        var read = app.GetType("DrewOrbit.SystemJob", true)!.GetMethod("Read", any)!;
        Action free = () => { }; var none = CancellationToken.None;
        object Job(string words) => read.Invoke(null, [words]) ?? throw new Exception("not understood: " + words);
        string Text(object job, string name) => job.GetType().GetProperty(name, any)!.GetValue(job)!.ToString()!;
        string Call(string type, string method, params object?[] a)
        {
            var clock = Stopwatch.StartNew(); string said;
            try
            {
                object? got = app.GetType("DrewOrbit." + type, true)!.GetMethod(method, any)!.Invoke(null, a);
                if (got is Task task) { while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(5); } task.GetAwaiter().GetResult(); got = task.GetType().GetProperty("Result")!.GetValue(task); }
                said = got?.ToString() ?? "";
            }
            catch (TargetInvocationException e) { said = "threw " + e.InnerException!.GetType().Name + ": " + e.InnerException.Message; }
            catch (Exception e) { said = "threw " + e.GetType().Name + ": " + e.Message; }
            Console.WriteLine($"  {method} took {clock.ElapsedMilliseconds} ms: {said}");
            return said;
        }
        string State(string method, string words) => Call("SystemJobs", method, Text(Job(words), "Action"), none);

        // Another copy of this test changes the size and then simply ends.
        if (trial) { Call("SystemJobs", "Mode", Job("change the resolution to 1280 by 720"), Screen.PrimaryScreen!.DeviceName, none); Thread.Sleep(1500); return 0; }

        // ---- Words that only fit when such a thing is here ----
        bool Fits(string words) => (bool)app.GetType("DrewOrbit.SystemJobs")!.GetMethod("Fits", any)!.Invoke(null, [Job(words), words])!;
        foreach (string words in new[] { "put the title on the left and the chart on the right", "put chart and table side by side", "snap the grid to the left", "change the audio to Spanish", "switch the music to jazz", "play everything from Adele", "send the audio to Mike", "switch to food network" }) Check(!Fits(words), "left to somebody else: " + words);
        foreach (string words in new[] { "switch the sound to my headphones", "change the audio output to Realtek", "connect to the wifi called HomeNet", "snap the Excel window to the left" }) Check(Fits(words), "answered here: " + words);

        // ---- Colors, files, taskbar ----
        const string theme = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        State("Look", "switch to light mode");
        string said = State("Look", "turn on dark mode");
        Check(said == "Dark mode is on." && Registered(theme, "AppsUseLightTheme") is 0 && Registered(theme, "SystemUsesLightTheme") is 0, "dark mode: " + said);
        Check(State("Look", "is dark mode on") == "Dark mode is on.", "dark mode is read");
        said = State("Look", "switch to light mode");
        Check(said == "Light mode is on." && Registered(theme, "AppsUseLightTheme") is 1, "light mode: " + said);
        said = State("Files", "show hidden files");
        Check(said.StartsWith("Hidden files are shown") && Registered(explorer, "Hidden") is 1, "hidden files: " + said);
        said = State("Files", "hide hidden files");
        Check(said == "Hidden files are hidden now." && Registered(explorer, "Hidden") is 2, "hidden files away: " + said);
        State("Files", "hide file extensions"); said = State("Files", "show file extensions");
        Check(said == "File extensions are shown now." && Registered(explorer, "HideFileExt") is 0, "file extensions: " + said);
        bool Hides() { var b = new Bar { Size = Marshal.SizeOf<Bar>() }; return (SHAppBarMessage(4, ref b) & 1) != 0; }
        State("Taskbar", "always show the taskbar"); said = State("Taskbar", "hide the taskbar");
        Check(Hides() && said.StartsWith("The taskbar hides by itself now"), "taskbar: " + said);
        said = State("Taskbar", "always show the taskbar");
        Check(!Hides() && said == "The taskbar always shows now.", "taskbar back: " + said);

        // ---- Night light: made-up bytes first, because this computer never used it ----
        const string night = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";
        object? before = Registered(night, "Data");
        if (before is not byte[] { Length: > 20 })
        {
            Check(State("Night", "is night light on") == "Night light is off. It was never used on this PC.", "night light that was never used");
            said = State("Night", "turn on night light"); Check(said.Contains("never used") && said.Contains("Turn on now"), "never used, so it opens the page: " + said);
        }
        if (before is not byte[] { Length: > 20 }) Registry.SetValue(@"HKEY_CURRENT_USER\" + night, "Data", Convert.FromHexString("434201000A0201002A06F29BE4A8062A2B0E1043420100C6149AB8D5E9D3FEC0ED0100000000"), RegistryValueKind.Binary);
        Note("night light was " + (before is byte[] kind0 ? "there already: " + Convert.ToHexString(kind0) : "never used here"));
        State("Night", "turn night light off"); said = State("Night", "turn on night light");
        Check(said == "Night light is on." && Registered(night, "Data") is byte[] lit && lit[18] == 0x12 && lit[23] == 0x10, "night light: " + said);
        Thread.Sleep(1500); Note("Windows' own page says: " + NightPage());
        said = State("Night", "turn night light off");
        Check(said == "Night light is off." && Registered(night, "Data") is byte[] dim && dim[18] == 0x10, "night light off: " + said);
        Thread.Sleep(1500); Note("Windows' own page says: " + NightPage());
        foreach (var p in Process.GetProcessesByName("SystemSettings")) p.Kill();

        // ---- Do Not Disturb ----
        said = State("Quiet", "is do not disturb on");
        if (said.StartsWith("I can’t")) Note("this Windows has no Do Not Disturb: " + said);
        else
        {
            State("Quiet", "turn off do not disturb"); said = State("Quiet", "turn off notifications");
            Check(said.StartsWith("Do Not Disturb is on.") && State("Quiet", "is do not disturb on") == "Do Not Disturb is on.", "do not disturb: " + said);
            said = State("Quiet", "turn on notifications");
            Check(said.StartsWith("Do Not Disturb is off.") && State("Quiet", "is do not disturb on") == "Do Not Disturb is off.", "do not disturb off: " + said);
        }

        // ---- Sound, screens, network, default apps: every answer has to be an answer ----
        foreach (var (type, words) in new[] { ("Sound", "which sound devices do I have"), ("Sound", "what speakers am I using"), ("Sound", "which microphone am I using"), ("Sound", "switch the sound to my headphones"), ("Default", "what is my default browser"), ("Default", "what is my default pdf reader") })
        {
            object job = Job(words);
            said = type == "Sound" ? Call("SystemJobs", type, job, none) : Call("SystemJobs", type, job);
            Check(said.Length > 10 && !said.StartsWith("threw"), words + ": " + said);
        }
        said = Call("SystemJobs", "Internet"); Check(said.StartsWith("You’re online"), "online: " + said);
        said = Call("SystemJobs", "Bluetooth", none); Check(!said.StartsWith("threw"), "bluetooth: " + said);
        said = Call("SystemJobs", "Wifi", Job("connect to the wifi called HomeNet"), none); Check(!said.StartsWith("threw"), "wifi: " + said);
        Escape();
        said = Call("SystemJobs", "Displays", "duplicate", none); Check(!said.StartsWith("threw") && (Screen.AllScreens.Length > 1 || !said.StartsWith("All screens")), "one screen is not called a copy: " + said);
        string screen = Screen.PrimaryScreen!.DeviceName;
        // Asked of Windows each time, because .NET remembers the old size.
        Size Pixels() { using var g = Graphics.FromHwnd(0); return new((int)g.VisibleClipBounds.Width, (int)g.VisibleClipBounds.Height); }
        var size = Pixels();
        said = Call("SystemJobs", "Mode", Job("what resolution is my screen"), screen, none); Check(said.Contains($"{size.Width} by {size.Height}"), "the size of the screen: " + said);
        said = Call("SystemJobs", "Mode", Job("change the resolution to 1280 by 720"), screen, none);
        if (said.StartsWith("(True")) Check(Pixels() == new Size(1280, 720), "another size: " + said); else Note("no other size here: " + said);
        app.GetType("DrewOrbit.SystemJobs")!.GetMethod("Back", any)!.Invoke(null, [screen]); Thread.Sleep(2500);
        Check(Pixels() == size, "and the old size by itself");
        using (var stop = new CancellationTokenSource()) { stop.CancelAfter(1); said = Call("SystemJobs", "Mode", Job("change the resolution to 1280 by 720"), screen, stop.Token);
            // Quicker than the stop: then the trial's own clock takes it back, as above.
            if (said.StartsWith("(True")) { Note("the change was quicker than the stop"); app.GetType("DrewOrbit.SystemJobs")!.GetMethod("Back", any)!.Invoke(null, [screen]); }
            Thread.Sleep(2500); Check(Pixels() == size, "a stop during the change leaves the old size: " + said); }
        using (var other = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "trial", args[0] } })!) { other.WaitForExit(30000); Thread.Sleep(2500); Check(Pixels() == size, $"the old size comes back when the app ends during the trial, now {Pixels()}"); }
        said = Call("SystemJobs", "Mode", Job("change the resolution to 777 by 555"), screen, none); Check(said.Contains("doesn’t offer that") && Pixels() == size, "a size it doesn't have: " + said);

        // ---- Size of everything, screen off ----
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(nint monitor, int kind, out int x, out int y);
        [DllImport("user32.dll")] static extern nint MonitorFromPoint(Point p, int flags);
        [DllImport("user32.dll")] static extern nint SetThreadDpiAwarenessContext(nint context);
        int Percent() { nint old = SetThreadDpiAwarenessContext(-4); GetDpiForMonitor(MonitorFromPoint(new(5, 5), 1), 0, out int dpi, out _); SetThreadDpiAwarenessContext(old); return dpi * 100 / 96; }
        int percent = Percent();
        said = Call("SystemJobs", "Scale", Job("what is my display scaling"), screen, none);
        if (said.StartsWith("I can’t read")) Note("the size of everything can't be read here");
        else
        {
            Check(said.Contains($" {percent}%"), $"the size of everything, Windows says {percent}: {said}");
            said = Call("SystemJobs", "Scale", Job("make everything on the screen bigger"), screen, none); Thread.Sleep(1500);
            if (said.Contains("can’t get bigger")) { Check(Percent() == percent, "nothing bigger here: " + said); Note("this screen has only one size"); }
            else
            {
                Check(Percent() > percent && said.Contains($" {Percent()}% now"), $"bigger, Windows says {Percent()}: {said}");
                said = Call("SystemJobs", "Scale", Job("make everything on the screen smaller"), screen, none); Thread.Sleep(1500);
                Check(Percent() == percent, $"and back, Windows says {Percent()}: {said}");
            }
            said = Call("SystemJobs", "Scale", Job("set the scaling to 137%"), screen, none); Check(said.Contains("can’t do 137%") && Percent() == percent, "a size it doesn't have: " + said);
        }
        using (var ask = Process.Start(new ProcessStartInfo("powercfg.exe", "/a") { RedirectStandardOutput = true })!)
        {
            string all = ask.StandardOutput.ReadToEnd(), can = all.Split("not available")[0];
            bool rests = (bool)app.GetType("DrewOrbit.SystemJobs", true)!.GetMethod("RestsWhenDark", any)!.Invoke(null, [])!;
            Check(rests == can.Contains("S0"), $"a dark screen can mean rest: {rests}, Windows says {can.Replace("\r\n", " ").Trim()}");
        }
        said = Call("SystemJobs", "ScreenOff", none); Check(!said.StartsWith("threw"), "screen off: " + said);
        if (!said.StartsWith("The screen is off")) Note("the screen here can't be turned off");
        Cursor.Position = new(200, 200); keybd_event(0x10, 0, 0, 0); keybd_event(0x10, 0, 2, 0); Thread.Sleep(1200);

        // ---- Halves and side by side ----
        string self = Environment.ProcessPath!;
        using var one = Process.Start(self, ["window", "First window"])!; using var two = Process.Start(self, ["window", "Second window"])!;
        try
        {
            nint Window(Process p) { for (int i = 0; i < 100 && p.MainWindowHandle == 0; i++) { Thread.Sleep(100); p.Refresh(); } return p.MainWindowHandle; }
            nint a = Window(one), b = Window(two); Thread.Sleep(800);
            var work = Screen.PrimaryScreen.WorkingArea;
            bool Near(Rectangle x, Rectangle y) => Math.Abs(x.X - y.X) < 15 && Math.Abs(x.Y - y.Y) < 15 && Math.Abs(x.Width - y.Width) < 15 && Math.Abs(x.Height - y.Height) < 15;
            foreach (var (words, want) in new[] { ("snap this window to the left", new Rectangle(work.X, work.Y, work.Width / 2, work.Height)), ("put this window on the right half", new(work.X + work.Width / 2, work.Y, work.Width - work.Width / 2, work.Height)), ("snap this to the bottom right corner", new(work.X + work.Width / 2, work.Y + work.Height / 2, work.Width - work.Width / 2, work.Height - work.Height / 2)) })
            {
                SetForegroundWindow(a); Thread.Sleep(300);
                said = Call("Desktop", "SnapJob", Job(words), a, none, free);
                Check(Near(Frame(a), want) && said.Contains(" is on the "), $"{words}: {said}, seen {Frame(a)}");
            }
            // A console of the test computer can come up at any time, and GODVIEW leaves those alone.
            foreach (var p in Process.GetProcessesByName("wsl")) try { p.Kill(); } catch (Exception) { }
            SetForegroundWindow(b); Thread.Sleep(300); SetForegroundWindow(a); Thread.Sleep(300);
            said = Call("Desktop", "SnapJob", Job("put these windows side by side"), a, none, free);
            Check(Math.Abs(Frame(a).Right - Frame(b).Left) < 15 && Near(Frame(a), new(work.X, work.Y, work.Width / 2, work.Height)), $"side by side: {said}, seen {Frame(a)} and {Frame(b)}");

            // ---- Desktops ----
            const string desks = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
            int Count() => Registered(desks, "VirtualDesktopIDs") is byte[] ids && ids.Length >= 16 ? ids.Length / 16 : 1;
            byte[] Now() => Registered(desks, "CurrentVirtualDesktop") as byte[] ?? [];
            string Desk(string words) { string s = Call("Desktop", "DesktopJob", Job(words), none, free); Thread.Sleep(700); return s; }
            int had = Count(); var home = Now();
            foreach (string name in new[] { "UserOOBEBroker", "WWAHost", "Microsoft.AAD.BrokerPlugin", "SystemSettings" }) foreach (var p in Process.GetProcessesByName(name)) { Note("ended " + name); try { p.Kill(); } catch (Exception) { } }
            for (int i = 0; i < 4 && GetForegroundWindow() != a; i++)
            {
                GetWindowThreadProcessId(GetForegroundWindow(), out int owner); string who = ""; try { who = Process.GetProcessById(owner).ProcessName; } catch (Exception) { }
                Note($"in the way: {Front()} of {who}: {Texts(GetForegroundWindow())}"); Escape(); SetForegroundWindow(a); Thread.Sleep(500);
            }
            Note($"in front {Front()}, desktops listed {(Registered(desks, "VirtualDesktopIDs") as byte[])?.Length ?? -1}, explorer {Process.GetProcessesByName("explorer").Length}");
            Photo("before-desktops");
            said = Desk("make a new desktop"); Check(Count() == had + 1 && said.StartsWith("You’re on a new desktop"), "a new desktop: " + said);
            var fresh = Now();
            said = Desk("go to the previous desktop"); Check(!Now().SequenceEqual(fresh) && said.StartsWith("This is desktop"), "back: " + said);
            said = Desk("switch to desktop " + (had + 1)); Check(Now().SequenceEqual(fresh) && said.StartsWith("This is desktop"), "by its number: " + said);
            Check(Desk("go to the next desktop") == "There isn’t a desktop after this one.", "no desktop after the last");
            said = Desk("close this desktop"); Check(Count() == had && said.StartsWith("Closed that desktop"), "closed: " + said);
            Check(home.Length == 0 || Now().SequenceEqual(home), "back on the first desktop");

            // ---- Clear the notifications, with a real one there ----
            const string toast = "[Windows.UI.Notifications.ToastNotificationManager,Windows.UI.Notifications,ContentType=WindowsRuntime]|Out-Null;[Windows.Data.Xml.Dom.XmlDocument,Windows.Data.Xml.Dom,ContentType=WindowsRuntime]|Out-Null;$x=New-Object Windows.Data.Xml.Dom.XmlDocument;$x.LoadXml('<toast><visual><binding template=\"ToastGeneric\"><text>Test note</text></binding></visual></toast>');$m=[Windows.UI.Notifications.ToastNotificationManager];$id='{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\WindowsPowerShell\\v1.0\\powershell.exe';if($args){($m::History.GetHistory($id)|Measure-Object).Count}else{$m::CreateToastNotifier($id).Show((New-Object Windows.UI.Notifications.ToastNotification $x));Start-Sleep 2;($m::History.GetHistory($id)|Measure-Object).Count}";
            int Notes(bool send)
            {
                string code = send ? toast.Replace("if($args)", "if($false)") : toast.Replace("if($args)", "if($true)");
                using var p = Process.Start(new ProcessStartInfo("powershell.exe") { ArgumentList = { "-NoProfile", "-EncodedCommand", Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(code)) }, RedirectStandardOutput = true })!;
                string got = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return int.TryParse(got.Trim(), out int n) ? n : -1;
            }
            string pressed = Path.GetFullPath("pressed.txt");
            using (var mail = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "clearing", pressed } })!)
            {
                for (int i = 0; i < 100 && mail.MainWindowHandle == 0; i++) { Thread.Sleep(100); mail.Refresh(); }
                SetForegroundWindow(mail.MainWindowHandle); Thread.Sleep(600);
                said = Call("Desktop", "ClearNotes", mail.MainWindowHandle, none, free); Thread.Sleep(500);
                Check(GetForegroundWindow() == mail.MainWindowHandle && !File.Exists(pressed) && said.Contains("cleared nothing"), "“Clear all” in another program is never pressed: " + said);
                mail.Kill(); Thread.Sleep(500);
            }
            int there = Notes(true); Thread.Sleep(7000);
            SetForegroundWindow(a); Thread.Sleep(400);
            said = Call("Desktop", "Panel", "clear notifications", none, free); Thread.Sleep(1000);
            int left = Notes(false);
            if (there < 1) Note($"no notification could be made here ({there}): {said}");
            else Check(said == "Your notifications are cleared." ? left == 0 : left > 0 && said.StartsWith("I "), $"notifications, {there} before and {left} after: {said}");
            Escape();

            // ---- A part of the screen, dragged with the real mouse ----
            SetForegroundWindow(a); Thread.Sleep(600);
            var desk = app.GetType("DrewOrbit.Desktop", true)!; var pickType = app.GetType("DrewOrbit.AreaPick", true)!;
            var shot = desk.GetMethod("AllScreens", any)!.Invoke(null, [none])!;
            var screens = (Bitmap)shot.GetType().GetField("Item1")!.GetValue(shot)!; var place = (Rectangle)shot.GetType().GetField("Item2")!.GetValue(shot)!;
            (Rectangle? Part, string Said, nint InFront) Picked(Action hands, CancellationToken token, int wait = 8000)
            {
                var task = (Task<Rectangle?>)pickType.GetMethod("Pick", any)!.Invoke(null, [screens, place, token, wait])!; nint front = 0;
                var worker = Task.Run(() => { Thread.Sleep(900); front = GetForegroundWindow(); Photo("part"); hands(); });
                for (long end = Environment.TickCount64 + 15000; !task.IsCompleted && Environment.TickCount64 < end;) { Application.DoEvents(); Thread.Sleep(5); }
                worker.Wait(3000);
                return task.IsCompletedSuccessfully ? (task.Result, "", front) : (null, task.IsCanceled ? "stopped" : task.IsCompleted ? "threw " + task.Exception!.InnerException!.Message : "still open", front);
            }
            void Go(int x, int y) { Cursor.Position = new(place.X + x, place.Y + y); Thread.Sleep(60); }
            var picked = Picked(() => { Go(200, 150); mouse_event(2, 0, 0, 0, 0); Go(260, 220); Go(400, 300); Go(500, 400); mouse_event(4, 0, 0, 0, 0); }, none);
            Check(picked.Part is { } got1 && Math.Abs(got1.X - 200) < 3 && Math.Abs(got1.Y - 150) < 3 && Math.Abs(got1.Width - 300) < 4 && Math.Abs(got1.Height - 250) < 4, $"part of the screen: {picked}");
            Check(picked.InFront == a && GetForegroundWindow() == a, "the app stays in front while the part is picked: " + Front());
            if (picked.Part is { } part1)
            {
                string file = (string)desk.GetMethod("SavePart", any)!.Invoke(null, [screens, part1])!;
                using var saved = new Bitmap(file); int same = 0, all = 0;
                for (int y = 0; y < saved.Height; y += 7) for (int x = 0; x < saved.Width; x += 7) { all++; if ((saved.GetPixel(x, y).ToArgb() & 0xFFFFFF) == (screens.GetPixel(part1.X + x, part1.Y + y).ToArgb() & 0xFFFFFF)) same++; }
                Check(saved.Size == part1.Size && same == all, $"the saved picture is that part, {same} of {all} points, {file}");
            }
            var no = Picked(() => { Go(300, 300); mouse_event(8, 0, 0, 0, 0); mouse_event(16, 0, 0, 0, 0); }, none); Check(no.Part == null && no.Said == "", $"a right click calls it off: {no}");
            using (var stop = new CancellationTokenSource()) { var ended = Picked(() => stop.Cancel(), stop.Token); Check(ended.Said == "stopped", $"“stop” closes it: {ended}"); }
            var late = Picked(() => { Go(300, 300); mouse_event(2, 0, 0, 0, 0); mouse_event(4, 0, 0, 0, 0); }, none, 2500); Check(late.Part == null && late.Said == "", $"a click without a drag picks nothing, and it closes by itself: {late}");
            Check(!Application.OpenForms.Cast<Form>().Any(f => f.Text == "Godview picture"), "nothing of it is left on the screen"); screens.Dispose();

            // ---- Panels ----
            foreach (string words in new[] { "show my notifications", "open quick settings" })
            {
                SetForegroundWindow(a); Thread.Sleep(400);
                object job = Job(words); string which = Text(job, "Action");
                said = Call("Desktop", "Panel", which, none, free);
                Check(!said.StartsWith("threw") && (said.StartsWith("I asked") || GetForegroundWindow() != a), words + ": " + said);
                if (said.StartsWith("I asked")) { Note($"not seen here: {words}, in front {Front()}, running: {string.Join(" ", Process.GetProcesses().Select(p => p.ProcessName).Where(n => n.Contains("nip") || n.Contains("lipping")))}"); Photo(which); }
                Escape();
            }
        }
        finally { foreach (var p in new[] { one, two }) try { p.Kill(); } catch (Exception) { } }

        // ---- Clipboard ----
        const string clip = @"Software\Microsoft\Clipboard"; object? kept = Registered(clip, "EnableClipboardHistory");
        said = Call("ClipboardWork", "Run", Job("turn on clipboard history"), none);
        Check(said.StartsWith("Clipboard history is on") && Registered(clip, "EnableClipboardHistory") is 1 || said.Contains("workplace"), "clipboard history: " + said);
        if (said.StartsWith("Clipboard history is on"))
        {
            foreach (string s in new[] { "first thing", "second thing", "third thing" }) { Clipboard.SetText(s); for (int i = 0; i < 200; i++) { Application.DoEvents(); Thread.Sleep(5); } }
            said = Call("ClipboardWork", "Run", Job("paste the second last thing I copied"), none);
            for (int i = 0; i < 60; i++) { Application.DoEvents(); Thread.Sleep(5); }
            Check(said == "" && Clipboard.GetText() == "second thing", $"the one before: “{Clipboard.GetText()}” {said}");
            Call("ClipboardWork", "Run", Job("turn off clipboard history"), none); Thread.Sleep(800);
            Call("ClipboardWork", "Run", Job("turn on clipboard history"), none); Thread.Sleep(800);
            Note("after off and on, the third last thing: " + (Call("ClipboardWork", "Run", Job("paste the third last thing I copied"), none) is { Length: > 0 } gone ? gone : "still there"));
        }
        Clipboard.SetText("a line to read");
        said = Call("ClipboardWork", "Run", Job("what is in my clipboard"), none); Check(said == "The clipboard holds: “a line to read”", "the clipboard is read: " + said);
        said = Call("ClipboardWork", "Run", Job("clear the clipboard"), none); Check(said == "The clipboard is cleared." && !Clipboard.ContainsText(), "the clipboard is cleared: " + said);
        if (kept == null) Registry.CurrentUser.OpenSubKey(clip, true)?.DeleteValue("EnableClipboardHistory", false); else Registry.SetValue(@"HKEY_CURRENT_USER\" + clip, "EnableClipboardHistory", kept);
        if (before == null) Registry.CurrentUser.OpenSubKey(night, true)?.DeleteValue("Data", false); else Registry.SetValue(@"HKEY_CURRENT_USER\" + night, "Data", before, RegistryValueKind.Binary);

        Console.WriteLine(failed == 0 ? "PASS system jobs" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
