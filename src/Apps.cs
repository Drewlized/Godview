using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Local Start menu discovery. No caller-supplied file names, arguments or URIs.</summary>
public static class Apps
{
    private sealed record App(string Name, string Target, string Aliases = "", string Launcher = "")
    {
        public IEnumerable<string> Names => Aliases.Split('|', StringSplitOptions.RemoveEmptyEntries).Prepend(Name);
        public bool Packaged => Target.Contains('!') && !Path.IsPathFullyQualified(Target);
    }

    // An entry must be installed in the Start menu AND match a known app identifier
    // or executable path. Never run shortcut arguments (including reset/uninstall flags).
    private static readonly App[] Known =
    [
        new("Opensky", @"Programs\opensky\Opensky.exe","Open Sky"),
        new("Internet Download Manager", @"Internet Download Manager\IDMan.exe","Internet downloader|I D M|IDM"),
        new("OBS Studio", @"obs-studio\bin\64bit\obs64.exe", "OBS|O B S|broadcast studio"),
        new("Spotify", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "music player"),
        new("Microsoft Edge", @"Microsoft\Edge\Application\msedge.exe","Edge|Edge browser"),
        new("Google Chrome", @"Google\Chrome\Application\chrome.exe", "chrome|browser|web browser"),
        new("ChatGPT", "OpenAI.Codex_2p2nqsd0c76g0!App", "chat GPT|chat G P T|Codex"),
        new("Claude", "Claude_pzs8sxrjxfjjc!Claude"),
        new("Steam", @"Steam\steam.exe"),
        new("Notepad", "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App", "text editor"),
        new("Calculator", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "calc"),
        new("CapCut", @"CapCut\Apps\CapCut.exe", "cap cut|video editor"),
        new("Blender", "BlenderFoundation.Blender_ppwjx1n5r4v9t!BLENDER", "3D editor"),
        new("VLC media player", @"VideoLAN\VLC\vlc.exe", "VLC|V L C|video player"),
        new("TikTok LIVE Studio", @"TikTok LIVE Studio\TikTok LIVE Studio Launcher.exe", "TikTok studio|TikTok live"),
        new("OBSBOT Center", @"OBSBOT Center\bin\OBSBOT_Main.exe", "obsbot|obs bot"),
        new("NVIDIA App", @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe", "nvidia|N V I D I A"),
        new("NVIDIA Control Panel", "NVIDIACorp.NVIDIAControlPanel_56jybvy8sckqj!NVIDIACorp.NVIDIAControlPanel"),
        new("Epic Games Launcher", @"Epic Games\Launcher\EpicGamesLauncher.exe", "Epic Games|Epic"),
        new("Social Stream Ninja", @"socialstream\socialstream.exe", "social stream"),
        new("SignalRGB", @"VortxEngine\SignalRgbLauncher.exe", "signal RGB"),
        new("Adobe Creative Cloud", @"Adobe\Adobe Creative Cloud\ACC\Creative Cloud.exe", "creative cloud"),
        new("4K Video Downloader+", @"4KDownload\4kvideodownloaderplus\4kvideodownloaderplus.exe", "4K video downloader|four K video downloader"),
        new("FileZilla", @"FileZilla FTP Client\filezilla.exe"),
        new("Visual Studio Code", @"Microsoft VS Code\Code.exe", "VS Code|V S Code|VSCode"),
        new("Rockstar Games Launcher", @"Rockstar Games\Launcher\LauncherPatcher.exe", "Rockstar|Rockstar Games"),
        new("Paint", "Microsoft.Paint_8wekyb3d8bbwe!App", "Microsoft Paint|MS Paint|M S Paint"),
        new("Clock", "Microsoft.WindowsAlarms_8wekyb3d8bbwe!App"),
        new("Media Player", "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic"),
        new("Microsoft Store", "Microsoft.WindowsStore_8wekyb3d8bbwe!App", "app store"),
        new("Phone Link", "Microsoft.YourPhone_8wekyb3d8bbwe!App"),
        new("Snipping Tool", "Microsoft.ScreenSketch_8wekyb3d8bbwe!App"),
        new("Sound Recorder", "Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe!App", "voice recorder")
    ];

    private const string HelperHash = "4014190C083650F6EF29FAABE92ED3F5740DA64C3E9E6FA7F41E0E59D35C8DD8";
    private static readonly App Paint = Known.Single(app => app.Name == "Paint");
    private static readonly App Helper = new("G-Helper",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Downloads\GHelper.exe"),
        "G helper|Gee helper|Ye helper|Yee helper|Ji helper|G help her|G helper app|ASUS G helper");
    private static readonly Lazy<Task<App[]>> Cache = new(() => Task.Run(Discover));
    // Discovery only reads the installed app catalog. It never launches an app.
    internal static void WarmCatalog() => _ = Cache.Value;
    public static void WarmUp() => _ = Cache.Value;
    public static bool HelperRunning()
    {
        var all=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Helper.Target));
        try{return all.Any(p=>string.Equals(p.MainModule?.FileName,Helper.Target,StringComparison.OrdinalIgnoreCase));}
        catch{return false;}
        finally{foreach(var p in all)p.Dispose();}
    }
    public static void ShowRunningHelper()
    {
        using var held=VerifyHelper();
        if(held==null || !ActivateExisting(Helper))throw new InvalidOperationException("G-Helper isn't running anymore. Try opening it again.");
    }
    public static bool NamedLaunch(string name,string request)
    {
        if(name=="G-Helper" || name.Length<2 || !Installed.Any(a=>a.Name==name))return false;
        string words=Regex.Replace(request.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
        // "Open Teams" names Microsoft Teams as clearly as its full name does.
        return Installed.First(a=>a.Name==name).Names.Select(n=>Regex.Replace(n.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim())
                .Any(app=>app.Length>=2 && (" "+words+" ").Contains(" "+app+" ")) &&
            !Regex.IsMatch(name,@"(?i)setup|driver|security|installer|uninstall|update|script|terminal|backup|recovery|reset|cleaner|hardware|firmware|password|shutdown|restart|utility|partition|antivirus|repair");
    }
    public static bool NeedsReview(string name)=>name=="G-Helper" || !Known.Any(a=>a.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
    private static App[] Installed => Cache.Value.GetAwaiter().GetResult();
    private static string Key(string input) => AppNames.Key(input);
    private static App? Find(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || name.Any(char.IsControl)) return null;
        string key = Key(name);
        return Installed.FirstOrDefault(app => app.Names.Any(alias => Key(alias) == key))
            // "Paramount" for "Paramount+", but never "Notepad" for "Notepad++".
            ?? (key.Contains('+') ? null : Installed.Where(app => app.Names.Any(alias => Key(alias) == key + "+")).Take(2).ToArray() is [var one] ? one : null);
    }

    internal static bool SameExecutable(string expected,string? observed)=>
        !string.IsNullOrEmpty(observed) && Path.IsPathFullyQualified(expected) &&
        expected.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) &&
        expected.Equals(observed,StringComparison.OrdinalIgnoreCase);
    [DllImport("kernel32.dll")]
    private static extern Microsoft.Win32.SafeHandles.SafeProcessHandle OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
    private static extern int GetApplicationUserModelId(Microsoft.Win32.SafeHandles.SafeProcessHandle process,ref uint length,System.Text.StringBuilder id);
    private static bool MatchesPackage(string expected,int pid){
        // Packaged apps have an AUMID rather than a stable version-independent path.
        using var handle=OpenProcess(0x1000,false,pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if(handle.IsInvalid)return false;
        uint capacity=256;
        var actual=new System.Text.StringBuilder((int)capacity);
        return GetApplicationUserModelId(handle,ref capacity,actual)==0 &&
               string.Equals(actual.ToString(),expected,StringComparison.Ordinal);
    }
    internal static bool MatchesProcess(string name,int pid){
        var app=Find(name);
        if(app==null)return false;
        if(app.Packaged)return MatchesPackage(app.Target,pid);
        var seen=Desktop.ImagePath((uint)pid);
        return Belongs(app,seen) || AppNames.SteamWindow(app.Name,app.Target,seen);
    }
    private static bool Belongs(App app,string? seen)=>
        SameExecutable(app.Target,seen) || AppNames.Versioned(app.Launcher,Path.GetFileName(app.Target),seen);
    public static string Catalog(string query)
    {
        string q = Key(query);
        bool Related(App app) => app.Names.Any(n => q.Contains(Key(n), StringComparison.Ordinal));
        return string.Join(", ", Installed.OrderByDescending(Related).Take(48).Select(a => a.Name));
    }

    internal static string? AppRequest(string input){
        // Keep the entire request anchored. Normalize speech repairs only in the verb
        // position, then resolve the complete object. A recognized request is not launch authority.
        if(string.IsNullOrWhiteSpace(input) || input.Length>240 || input.Any(char.IsControl))return null;
        var text=Regex.Replace(AssistantAddress.Body(input).Trim(),@"[,\s]+"," ").TrimEnd(' ','.','!','?');
        text=Regex.Replace(text,@"(?i)^(?:(?:hey|so|ok|okay|please|actually|just|now|well|uh|um|go ahead and|can you|could you|would you|will you|can i get you to|could i get you to|i need you to|i want you to|i want to|let me|i['’]d like(?: you)? to|i would like(?: you)? to) )+","");
        text=Regex.Replace(text,@"(?i)(?: (?:please|for me|then|right now|real quick|thanks))+$","");
        text=Regex.Replace(text,@"(?i)^(open|launch|start|bring|pull|switch)(?: (?:uh|um|\1))+(?= )","$1");
        var m=Regex.Match(text,@"(?i)^(?:(?:open(?: up)?|launch|start|pull up|bring up|switch (?:over )?to|fire up|get me into|take me to|let me use) (?:my |the )?(.+?)(?: app| application)?|(?:pull|bring) (?:my |the )?(.+?) up|get (?:my |the )?(.+?) (?:open|up|running))$");
        if(!m.Success)return null;
        string name=m.Groups.Cast<Group>().Skip(1).First(g=>g.Success).Value;
        if(name.Length>90 || Regex.IsMatch(name,@"(?i)\b(?:not|never|instead|cancel|and then|except|don't)\b"))return null;
        if(Regex.IsMatch(name,@"(?i)^(?:adobe )?photo ?shop$"))return "Adobe Photoshop";
        // Popup checks Has before dispatch and Open resolves only installed entries.
        // Recognize exact Paint aliases even on hosts without the packaged app.
        if (Paint.Names.Contains(name, StringComparer.OrdinalIgnoreCase)) return Paint.Name;
        return Find(name)?.Name;
    }
    internal static string? InstalledIcon(string label){
        var text=Regex.Replace(label.Trim(),@"(?i)(?:\.lnk| - shortcut|, (?:\d+ running windows?|running|pinned|not running)\.?)+$","").Trim();
        if(text.Length<2 || text.Length>90 || Regex.IsMatch(text,@"[\\/:]|\.(?:exe|bat|ps1|cmd|url)$",RegexOptions.IgnoreCase))return null;
        var matches=Installed.Where(x=>x.Names.Any(alias=>alias.Equals(text,StringComparison.OrdinalIgnoreCase))).Take(2).ToArray();
        if(matches.Length!=1 || matches[0]==Helper || NeedsReview(matches[0].Name)&&!NamedLaunch(matches[0].Name,text))return null;
        return matches[0].Name;
    }
    /// <summary>The everyday name of the installed app with this program file, or null. Never waits for the list.</summary>
    internal static string? NameOf(string path)
    {
        if (path.Length == 0 || !CatalogReady) return null;
        var own = Installed.Where(a => !a.Packaged && SameExecutable(a.Target, path)).Take(2).ToArray();
        return own.Length == 1 ? AppNames.WithoutVersion(own[0].Name) : null;
    }
    internal static bool Has(string name)=>Find(name)!=null;
    internal static string? CanonicalName(string name)=>Find(name)?.Name;
    public static Reply? Match(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 200 || text.Any(char.IsControl)) return null;
        string cmd = Regex.Replace(Actions.CommandText(text).TrimEnd(' ','.','?','!'), @",? please$", "", RegexOptions.IgnoreCase);
        var match = Regex.Match(cmd, @"^(?:open(?: up)?|launch|start|show(?: me)?|bring up|switch to|pull up) (?:my |the )?(.+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success) return null;
        var name = match.Groups[1].Value;
        var app = Find(name) ?? (name.EndsWith(" app", StringComparison.OrdinalIgnoreCase) ? Find(name[..^4]) : null);
        if (app == null) return null;
        if(app==Helper && HelperRunning())return new("Show G-Helper?",ShowRunningHelper,"Show running app");
        string prompt = app == Helper ? "Open G-Helper? It can apply your saved laptop settings on startup." : $"Open {app.Name}?";
        return new(prompt, () => Open(app.Name), NeedsReview(app.Name) && !NamedLaunch(app.Name,text)?"Launch app":"Open");
    }

    internal static bool CatalogReady=>Cache.IsValueCreated && Cache.Value.IsCompletedSuccessfully;
    // Only an exact installed name that needs no question may open before the sentence ends.
    internal static string? EarlyName(string name){
        string said=EarlyLaunch.Letters(name);
        if(said.Length<2)return null;
        var same=Installed.Where(a=>a.Names.Any(n=>EarlyLaunch.Letters(n)==said)).Take(2).ToArray();
        var found=same.Length==1?InstalledIcon(same[0].Name):null;
        return found!=null && (Known.Any(a=>a.Name.Equals(found,StringComparison.OrdinalIgnoreCase)) || NamedLaunch(found,found))?found:null;
    }
    internal static bool LongerName(string name)=>EarlyLaunch.Letters(name) is var said &&
        Installed.Any(a=>a.Names.Any(n=>EarlyLaunch.Letters(n) is var full && full.Length>said.Length && full.StartsWith(said,StringComparison.Ordinal)) &&
            !a.Names.Any(n=>EarlyLaunch.Letters(n)==said));
    static readonly object launching=new();
    static (string Name,long At)? started;
    internal static void OpenEarly(string name){
        lock(launching){
            started=(name,Environment.TickCount64);
            // The finished sentence tries again and reports the problem.
            try{Launch(name);}catch(Exception){started=null;}
        }
    }
    internal static void ForgetEarly()=>_=Task.Run(()=>{lock(launching)started=null;});
    // An app opened from the start of this sentence is not opened twice.
    internal static bool TakeEarly(string exactName){
        lock(launching){
            var early=started;started=null;
            return early is {} e && e.Name.Equals(exactName,StringComparison.OrdinalIgnoreCase) && Environment.TickCount64-e.At<20000;
        }
    }
    public static void Open(string exactName){if(!TakeEarly(exactName))Launch(exactName);}
    static void Launch(string exactName)
    {
        var app = Installed.FirstOrDefault(x => string.Equals(x.Name, exactName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("That app isn’t in Orbit’s local app list.");
        if (app.Packaged)
        {
            // Windows activates an existing package instance if that app supports it.
            var manager = (IActivate)Activator.CreateInstance(Type.GetTypeFromCLSID(new("45BA127D-10A8-46EA-8AB7-56EA9078943C"))!)!;
            try { manager.ActivateApplication(app.Target, null, 0, out var pid);if(pid==0)throw new InvalidOperationException("Windows didn't return an app process."); }
            catch(COMException) when(app.Name=="Paint"){
                var paint=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps","mspaint.exe");
                if(!File.Exists(paint))throw;
                using var fallback=Process.Start(new ProcessStartInfo(paint){UseShellExecute=true});
            }
            finally { Marshal.ReleaseComObject(manager); }
            return;
        }
        using var verified = app == Helper ? VerifyHelper() : null;
        if (app == Helper && verified == null)
            throw new InvalidOperationException("G-Helper changed or moved since setup. Please open it yourself.");
        if (ActivateExisting(app)) return;
        if (app.Launcher.Length > 0)
        {
            // Discord's own starter picks the newest version. The argument is fixed, never read from the shortcut.
            var start = new ProcessStartInfo(app.Launcher) { WorkingDirectory = Path.GetDirectoryName(app.Launcher)!, UseShellExecute = false };
            start.ArgumentList.Add("--processStart");
            start.ArgumentList.Add(Path.GetFileName(app.Target));
            using var starter = Process.Start(start);
            return;
        }
        using var launched = Process.Start(new ProcessStartInfo(app.Target)
        {
            WorkingDirectory = Path.GetDirectoryName(app.Target)!, UseShellExecute = false
        });
    }

    // The portable G-Helper file was checked at setup. Keep an open read handle through launch.
    private static FileStream? VerifyHelper()
    {
        FileStream? f = null;
        try
        {
            f = File.OpenRead(Helper.Target);
            if (f.Length < 100_000_000 && Convert.ToHexString(SHA256.HashData(f)) == HelperHash) return f;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        f?.Dispose();
        return null;
    }

    private static App[] Discover()
    {
        var result = new List<App>();
        try{
            var adobe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Adobe");
            if(Directory.Exists(adobe)){
                var photo=Directory.EnumerateDirectories(adobe,"Adobe Photoshop*").OrderByDescending(x=>x).Select(p=>Path.Combine(p,"Photoshop.exe")).FirstOrDefault(File.Exists);
                if(photo!=null)result.Add(new App("Adobe Photoshop",photo,"Photoshop|Photo shop"));
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        using (var verified = VerifyHelper()) if (verified != null) result.Add(Helper);
        var roots = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }
            .Select(x => Environment.GetFolderPath(x)).Where(Path.IsPathFullyQualified).ToArray();
        dynamic? shell = null, folder = null, entries = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)!);
            folder = shell!.NameSpace("shell:AppsFolder");
            entries = folder!.Items();
            int count = entries!.Count;
            for (int i = 0; i < count; i++)
            {
                dynamic? item = null;
                try
                {
                    item = entries.Item(i);
                    if (item == null) continue;
                    string id = item.Path;
                    var package = Known.FirstOrDefault(x => x.Packaged && x.Target == id);
                    if (package != null) { result.Add(package); continue; }
                    string title = item.Name;
                    if (Personal(title, () => item.ExtendedProperty("System.Link.TargetParsingPath") as string,
                        () => item.ExtendedProperty("System.Link.Arguments") as string) is { } personal) { result.Add(personal); continue; }
                    var desktop = Known.FirstOrDefault(x => !x.Packaged && string.Equals(x.Name, title, StringComparison.OrdinalIgnoreCase));
                    if(desktop==null)
                    {
                        // Additional Start menu apps are user-reviewed. Never accept a raw model path or shortcut arguments.
                        if(title.Length is <2 or >65 || !Regex.IsMatch(title,@"^[\p{L}\p{N} .()_+&'-]+$") ||
                           Regex.IsMatch(title+" "+id,@"(?i)cmd\b|powershell|shellhost|terminal|console|script|prompt|regedit|wsl\b|python|admin|command|uninstall|remove|cleanup|setup|installer|reset|update|elevat|system32|management|repair|diagnostic|services|task manager|registry|control panel|runas|mshta|rundll|bash|developer|debug|scripting|server|activation|security|environment|automation|visual studio|code\b|system tools|driver|firmware|g-?helper|drew.?orbit"))continue;
                        if(Regex.IsMatch(id,@"^[a-zA-Z0-9._-]+_[a-z0-9]{13}![a-zA-Z0-9._-]+$"))result.Add(new(title,id));
                        else if(item.ExtendedProperty("System.Link.TargetParsingPath") is string real && real.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)
                            && roots.Take(2).Any(root=>real.StartsWith(root+@"\",StringComparison.OrdinalIgnoreCase))
                            && !Regex.IsMatch(real,@"(?i)install|unins|setup|update|reset|powershell|terminal|cmd\.exe|bash|admin|helper|remove|repair|regedit|script|compiler|console|debug|system32")
                            && File.Exists(real) && string.IsNullOrWhiteSpace(item.ExtendedProperty("System.Link.Arguments") as string))
                            result.Add(new(title,real));
                        continue;
                    }
                    if (item.ExtendedProperty("System.Link.TargetParsingPath") is not string path) continue;
                    if (roots.Append(Path.Combine(roots[^1], "Programs")).Any(root => string.Equals(Path.Combine(root, desktop.Target), path, StringComparison.OrdinalIgnoreCase)) && File.Exists(path))
                        result.Add(desktop with { Target = path });
                }
                catch (COMException) { }
                finally { if (item != null) Marshal.ReleaseComObject((object)item); }
            }
        }
        catch (Exception e) { Debug.WriteLine($"AppsFolder unavailable: {e.Message}"); }
        finally
        {
            if (entries != null) Marshal.ReleaseComObject((object)entries);
            if (folder != null) Marshal.ReleaseComObject((object)folder);
            if (shell != null) Marshal.ReleaseComObject((object)shell);
        }
        var unknown = result.Where(a => a != Helper && NeedsReview(a.Name)).DistinctBy(a => a.Name).ToArray();
        var shorts = AppNames.ShortNames(unknown.Select(a => a.Name).ToArray(), result.Except(unknown).SelectMany(a => a.Names).ToArray());
        for (int i = 0; i < unknown.Length; i++)
            if (shorts[i].Length > 0) result[result.IndexOf(unknown[i])] = unknown[i] with { Aliases = (unknown[i].Aliases + "|" + shorts[i]).Trim('|') };
        return result.DistinctBy(a => a.Name).OrderBy(a => a == Helper ? -1 : NeedsReview(a.Name)?100:Array.FindIndex(Known, x => x.Name == a.Name)).ToArray();
    }

    // Discord and Spotify install for one person, outside Program Files.
    private static App? Personal(string title, Func<string?> target, Func<string?> arguments)
    {
        if (!title.StartsWith("Discord", StringComparison.OrdinalIgnoreCase) && !title.Equals("Spotify", StringComparison.OrdinalIgnoreCase)) return null;
        string path = target() ?? "", args = arguments() ?? "";
        if (path.Length == 0 || !File.Exists(path)) return null;
        if (AppNames.PersonalSpotify(title, path, args, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)))
            return Known.Single(x => x.Name == "Spotify") with { Target = path };
        if (AppNames.DiscordProgram(title, path, args, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)) is not { } program) return null;
        try
        {
            var newest = Directory.EnumerateDirectories(Path.GetDirectoryName(path)!, "app-*")
                .Where(d => File.Exists(Path.Combine(d, program)))
                .OrderByDescending(d => Version.TryParse(Path.GetFileName(d)[4..], out var v) ? v : new Version()).FirstOrDefault();
            return newest == null ? null : new(title, Path.Combine(newest, program), "", path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private static bool ActivateExisting(App app)
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(app.Target));
        bool helperRunning = false, running = false;
        try
        {
            foreach (var process in processes)
            {
                string? exe;
                // Also readable when the app runs as administrator.
                exe = Desktop.ImagePath((uint)process.Id);
                if (!Belongs(app, exe)) continue;
                running = true;
                helperRunning = app == Helper;
                var h = process.MainWindowHandle;
                if (h == IntPtr.Zero || !IsWindowVisible(h)) continue;
                if (IsIconic(h)) ShowWindowAsync(h, 9);
                if (!SetForegroundWindow(h)) throw StopReasons.Mark(new InvalidOperationException($"{app.Name} is open, but Windows kept another app in front. Click it once."), StopReason.WindowsRefused);
                return true;
            }
            // Starting OBS a second time only brings up its "already running" question.
            if (running && app.Name == "OBS Studio")
                throw new InvalidOperationException("OBS is already running without a window. Click its icon near the clock to show it.");
            if (app != Helper || processes.Length == 0) return false;
            if (!helperRunning) throw new InvalidOperationException("G-Helper is running but Orbit couldn’t verify it. Please use its tray icon.");
            OpenHiddenHelper();
            return true;
        }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    // G-Helper documents Ctrl+Shift+F12 for showing its tray window. Avoid sending
    // the chord if remapped, when another app has focus, or with held modifiers.
    private static void OpenHiddenHelper()
    {
        string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"GHelper\config.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(config));
        var root = doc.RootElement;
        GetWindowThreadProcessId(GetForegroundWindow(), out uint owner);
        if (owner != Environment.ProcessId || root.TryGetProperty("modifier_keybind", out _) ||
            root.TryGetProperty("skip_hotkeys", out _) || root.TryGetProperty("keybind_app", out _) ||
            new[] {16,17,18,91,92,123}.Any(key => GetAsyncKeyState(key) < 0))
            throw new InvalidOperationException("G-Helper is running. Please open its tray icon.");
        KeyInput[] chord = [new(17),new(16),new(123),new(123,true),new(16,true),new(17,true)];
        if (SendInput(6, chord, Marshal.SizeOf<KeyInput>()) != 6)
            throw new InvalidOperationException("Windows blocked the shortcut. Please use G-Helper’s tray icon.");
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)] // x64 INPUT containing KEYBDINPUT
    private struct KeyInput(ushort key, bool up = false)
    {
        [FieldOffset(0)] public int Type = 1;
        [FieldOffset(8)] public ushort Key = key;
        [FieldOffset(12)] public int Flags = up ? 2 : 0;
    }
    [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivate
    {
        void ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string? args, uint options, out uint pid);
    }
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, KeyInput[] input, int size);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr h, int mode);
}




