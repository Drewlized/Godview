using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using Microsoft.Win32;
using DrewOrbit;

// Usage: PersonalApps                      the rules, on any system
//        PersonalApps <built app folder>   also a stand-in app in AppData, on Windows only. It is removed afterwards.
// The stand-in is a copy of this program. Started without arguments from AppData it only leaves a mark.
if (args.Length == 0 && AppContext.BaseDirectory.Contains(@"\GodviewTry", StringComparison.OrdinalIgnoreCase)) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "started.txt"), Environment.ProcessPath); return 0; }

int passed = 0, failed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }

const string Local = @"C:\Users\Admin\AppData\Local", Roaming = @"C:\Users\Admin\AppData\Roaming";
string[] homes = [Local, Roaming];
string? Newest(string plain) => plain == Local + @"\Discord\Discord.exe" ? Local + @"\Discord\app-1.0.9219\Discord.exe" : plain == Local + @"\slack\slack.exe" ? Local + @"\slack\app-4.41.105\slack.exe" : null;
string? Find(string title, string? target, string? arguments, params string[] registered) => PersonalApps.Program(title, target, arguments, homes, registered, Newest);

// ---- Real apps, as their installers set them up ----
foreach (var (title, target, arguments, entry, want) in new (string, string, string, string, string)[] {
    ("Spotify", Roaming + @"\Spotify\Spotify.exe", "", "\"" + Roaming + "\\Spotify\\Spotify.exe\" /uninstall", Roaming + @"\Spotify\Spotify.exe"),
    ("Spotify", Roaming + @"\Spotify\Spotify.exe", "", Roaming + @"\Spotify", Roaming + @"\Spotify\Spotify.exe"),
    ("Discord", Local + @"\Discord\Update.exe", "--processStart Discord.exe", Local + @"\Discord", Local + @"\Discord\app-1.0.9219\Discord.exe"),
    ("Slack", Local + @"\slack\Update.exe", "--processStart \"slack.exe\"", "\"" + Local + "\\slack\\Update.exe\" --uninstall", Local + @"\slack\app-4.41.105\slack.exe"),
    ("Zoom Workplace", Roaming + @"\Zoom\bin\Zoom.exe", "", Roaming + @"\Zoom\bin\Zoom.exe,0", Roaming + @"\Zoom\bin\Zoom.exe"),
    ("Telegram Desktop", Roaming + @"\Telegram Desktop\Telegram.exe", "", Roaming + @"\Telegram Desktop\", Roaming + @"\Telegram Desktop\Telegram.exe"),
    ("Obsidian", Local + @"\Programs\Obsidian\Obsidian.exe", "", "\"" + Local + "\\Programs\\Obsidian\\Uninstall Obsidian.exe\" /currentuser", Local + @"\Programs\Obsidian\Obsidian.exe"),
    ("Notion", Local + @"\Programs\Notion\Notion.exe", " ", Local + @"\Programs\Notion\Notion.exe,0", Local + @"\Programs\Notion\Notion.exe") })
    Check(Find(title, target, arguments, "", @"C:\Program Files\Other", entry) == want, $"{title} from {entry}");

// ---- What must stay out ----
string spotify = Roaming + @"\Spotify\Spotify.exe", own = Roaming + @"\Spotify";
Check(Find("Spotify", spotify, "") == null, "a fitting name without an installer entry");
Check(Find("Spotify", spotify, "", Roaming + @"\Zoom", Local + @"\Spotify", Roaming, Roaming + @"\", Roaming + @"\Spot") == null, "an entry for another folder, or for all of AppData");
Check(Find("Paintly", Local + @"\Programs\Paintly\Paintly.exe", "", Local + @"\Programs", Local + @"\Programs\Other") == null, "the shared Programs folder is nobody's own");
Check(Find("Spotify", spotify, "--open evil", own) == null, "arguments in the shortcut");
Check(Find("My Bank", spotify, "", own) == null, "a title that has nothing to do with the program");
Check(Find("Spotify", @"C:\Users\Admin\Downloads\Spotify.exe", "", @"C:\Users\Admin\Downloads") == null, "the Downloads folder");
Check(Find("Spotify", @"C:\Users\Admin\Desktop\Spotify\Spotify.exe", "", @"C:\Users\Admin\Desktop\Spotify") == null, "the desktop");
Check(Find("Spotify", Roaming + @"\Spotify.exe", "", Roaming) == null, "a loose file in AppData");
Check(Find("Spotify", Local + @"\Temp\Spotify\Spotify.exe", "", Local + @"\Temp\Spotify") == null, "the Temp folder");
Check(Find("Tool", Local + @"\Tool\cache\Tool.exe", "", Local + @"\Tool") == null, "a cache folder");
foreach (string file in new[] { "Spotify.bat", "Spotify.ps1", "Spotify.vbs", "Spotify.exe.lnk", "Spotify", "Spotify.exe:hidden.exe", @"..\Evil\Spotify.exe", "Spotify.com", "Spotify.msi" })
    Check(Find("Spotify", own + "\\" + file, "", own) == null, "only a plain program: " + file);
foreach (string file in new[] { "Spotify Installer.exe", "SpotifySetup.exe", "uninstall Spotify.exe", "SpotifyHelper.exe", "python.exe", "node.exe", "electron.exe" })
    Check(Find("Spotify Installer python node electron", own + "\\" + file, "", own) == null, "helpers and script hosts: " + file);
foreach (string target in new[] { "", @"\\server\share\Spotify\Spotify.exe", "Spotify.exe", @"\\?\C:\Users\Admin\AppData\Roaming\Spotify\Spotify.exe", "https://spotify.com/Spotify.exe", Roaming + @"Evil\Spotify\Spotify.exe" })
    Check(Find("Spotify", target, "", own, Roaming + @"Evil\Spotify") == null, "not a file in AppData: " + target);
Check(Find("Spotify", null, null, own) == null, "no target");
foreach (string arguments in new[] { "", "--processStart evil.exe", "--processStart Discord.exe --process-start-args \"--x\"", @"--processStart ..\evil.exe", "--uninstall", "--update https://x" })
    Check(Find("Discord", Local + @"\Discord\Update.exe", arguments, Local + @"\Discord") == null, "the starter with: " + arguments);
Check(Find("Discord", Local + @"\Discord\deeper\Update.exe", "--processStart Discord.exe", Local + @"\Discord") == null, "the starter in another place");

foreach (string folder in new[] { @"\Temp.\Spotify", @"\Temp \Spotify", @"\Packages.\a", @"\DOWNLO~1\Spotify", @"\Google\Chrome\User Data\Default" })
    Check(Find("Spotify", Local + folder + @"\Spotify.exe", "", Local + folder, Local + @"\Google\Chrome") == null, "another spelling or a data folder: " + folder);
foreach (var (title, file) in new[] { ("pwsh 7", "pwsh"), ("Deno", "deno"), ("Bun", "bun"), ("Hyper", "Hyper"), ("wt", "wt"), ("Alacritty", "alacritty"), ("WezTerm", "wezterm-gui"), ("kitty", "kitty"), ("Warp", "warp"), ("Git", "git"), ("Termius", "Termius"), ("WindTerm", "WindTerm"), ("MobaXterm", "MobaXterm"), ("Wave", "Wave"), ("Ghostty", "ghostty") })
    Check(Find(title, Local + @"\Programs\Own\" + file + ".exe", "", Local + @"\Programs\Own") == null, "a program that takes commands: " + file);
Check(Find("Tool", Local + @"\Tool\a\b\c\Tool.exe", "", Local + @"\Tool") == null, "too deep in the app's folder");
Check(Find("1Password", Local + @"\1Password\app\8\1Password.exe", "", Local + @"\1Password") != null, "1Password, two folders deep");
Check(Find("Descript", Local + @"\Programs\Descript\Descript.exe", "", Local + @"\Programs\Descript") != null, "Descript only sounds like a script");
Check(Find("My Script", Local + @"\Programs\Own\My Script.exe", "", Local + @"\Programs\Own") == null, "a script stays out");
Check(Find("GitHub Desktop", Local + @"\GitHubDesktop\GitHubDesktop.exe", "", Local + @"\GitHubDesktop") != null, "GitHub Desktop is no command program");

// ---- After an update ----
string old = Local + @"\Discord\app-1.0.9219\Discord.exe";
Check(PersonalApps.SameApp(old, Local + @"\Discord\app-1.0.9300\Discord.exe"), "the next version is the same app");
Check(!PersonalApps.SameApp(old, Local + @"\Slack\app-1.0.9300\Discord.exe") && !PersonalApps.SameApp(old, Local + @"\Discord\app-1.0.9300\Other.exe") && !PersonalApps.SameApp(old, Local + @"\Discord\evil\Discord.exe") &&
    !PersonalApps.SameApp(old, null) && !PersonalApps.SameApp(spotify, spotify.Replace("Spotify.exe", "x.exe")), "another folder or program is not");
Check(PersonalApps.Current(spotify) == spotify, "an ordinary program stays as it is");

// ---- A user called Admin ----
Check(PersonalApps.Plain(Local + @"\Discord\Update.exe", homes) == @"\Discord" && PersonalApps.Plain(@"C:\Users\Admin\Documents\x.exe", homes) == @"C:\Users\Admin\Documents\x.exe", "the person's own folder name is no reason to refuse");

// ---- A stand-in, on Windows ----
if (args.Length > 0 && OperatingSystem.IsWindows()) StandIn(Path.GetFullPath(args[0]));
else if (args.Length > 0) Console.WriteLine("The stand-in needs Windows. Only the rules were checked.");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

void StandIn(string folder)
{
    AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
    var apps = Assembly.LoadFrom(Path.Combine(folder, "DrewOrbit.dll")).GetType("DrewOrbit.Apps", true)!;
    const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    // A name that can't belong to a real app on this PC.
    string tag = "GodviewTry" + Random.Shared.Next(1000, 9999), roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    string plain = tag + "A", versioned = tag + "B", loose = tag + "C";
    string start = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs)), uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";
    string[] folders = [Path.Combine(roaming, plain), Path.Combine(local, versioned), Path.Combine(roaming, loose)];
    void Copy(string to, string name)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.EnumerateFiles(AppContext.BaseDirectory)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        File.Move(Path.Combine(to, "PersonalApps.exe"), Path.Combine(to, name + ".exe"), true);
    }
    void Link(string name, string target, string arguments)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
        dynamic link = shell.CreateShortcut(Path.Combine(start, name + ".lnk"));
        link.TargetPath = target; link.Arguments = arguments; link.Save();
    }
    void Register(string name, string where) { using var key = Registry.CurrentUser.CreateSubKey(uninstall + name); key.SetValue("DisplayName", name); key.SetValue("InstallLocation", where); }
    string[] Names() => ((Array)apps.GetMethod("Discover", Any)!.Invoke(null, null)!).Cast<object>().Select(a => (string)a.GetType().GetProperty("Name")!.GetValue(a)!).ToArray();
    bool Started(string place) { for (int i = 0; i < 100; i++) { if (File.Exists(Path.Combine(place, "started.txt"))) return true; Thread.Sleep(100); } return false; }
    try
    {
        Copy(folders[0], plain); Copy(Path.Combine(folders[1], "app-1.0.9"), versioned); Copy(Path.Combine(folders[1], "app-1.0.10"), versioned); Copy(folders[2], loose);
        File.Copy(Path.Combine(folders[0], plain + ".exe"), Path.Combine(folders[1], "Update.exe"), true);
        Link(plain, Path.Combine(folders[0], plain + ".exe"), ""); Link(versioned, Path.Combine(folders[1], "Update.exe"), "--processStart " + versioned + ".exe"); Link(loose, Path.Combine(folders[2], loose + ".exe"), "");
        Register(plain, folders[0]); Register(versioned, folders[1]);
        // The Start menu needs a moment to show a new entry.
        string[] names = [];
        for (int i = 0; i < 40 && !(names.Contains(plain) && names.Contains(versioned)); i++) { if (i > 0) Thread.Sleep(1000); names = Names(); }
        Check(names.Contains(plain), "an installed app in AppData\\Roaming is listed");
        Check(names.Contains(versioned), "an app with the common starter in AppData\\Local is listed");
        Thread.Sleep(3000);
        Check(!Names().Contains(loose), "the same without an installer entry is not listed");
        // The app reads its list once, so this is the first use of it.
        var open = apps.GetMethod("Open", Any, [typeof(string)])!;
        open.Invoke(null, [plain]); Check(Started(folders[0]), "it starts");
        open.Invoke(null, [versioned]); Check(Started(Path.Combine(folders[1], "app-1.0.10")), "the newest version starts");
        try { open.Invoke(null, [loose]); Check(false, "the loose one is refused"); } catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException) { Check(!File.Exists(Path.Combine(folders[2], "started.txt")), "the loose one is refused"); }
    }
    finally
    {
        // Only what this run made. Every name holds its own random tag.
        Thread.Sleep(500);
        foreach (string name in new[] { plain, versioned, loose })
        {
            File.Delete(Path.Combine(start, name + ".lnk"));
            Registry.CurrentUser.DeleteSubKeyTree(uninstall + name, false);
        }
        foreach (string made in folders) try { if (Directory.Exists(made)) Directory.Delete(made, true); } catch (IOException e) { Console.WriteLine("Left behind: " + made + " " + e.Message); }
    }
}
