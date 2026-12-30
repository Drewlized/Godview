using System.Windows;
using System.Windows.Controls;

// The real MemoryTurn.cs with stand-ins for the window, the registry and voice checks.
// It shows who may save or forget something. It does not show how the card looks.
namespace DrewOrbit
{
    static class TurnChecks
    {
        internal static async Task Run(Action<bool, string> check)
        {
            var p = new Popup();
            int Saved() => new MemoryStore(p.Store, true).List().Count;
            void Click(string button) => ((StackPanel)((StackPanel)Window.Open.Single().Content!).Children[2]).Children.Cast<Button>().Single(b => (string)b.Content! == button).Press();

            SpeakerFilter.Enabled = false;
            p.Say("Always use Chrome", voice: true);
            check(Saved() == 0 && Window.Open.Count == 1, "an unknown voice saves nothing by itself");
            check(p.Say("yes", voice: true)!.Contains("click") && Saved() == 0 && Window.Open.Count == 1, "a spoken yes is not a click");
            check(p.Say("okay", voice: true)!.Contains("click") && p.Say("yes", voice: false)!.Contains("click") && Saved() == 0 && Window.Open.Count == 1, "nor is okay, or a typed yes");
            p.Say("no", voice: true);
            check(Saved() == 0 && Window.Open.Count == 0, "a spoken no closes the question");
            p.Say("remember my editor is Notepad", voice: true); p.Say("what time is it", voice: true);
            check(Window.Open.Count == 0 && Saved() == 0, "another request closes the question");
            p.Say("remember my editor is Notepad", voice: true); p.Stop();
            check(Window.Open.Count == 0 && Saved() == 0, "stop closes the question");
            check(p.Say("yes", voice: true) == null && Saved() == 0, "a yes after that means nothing here");
            p.Say("remember my editor is Notepad", voice: true); var stale = Window.Open.Single(); p.Say("remember my editor is Word", voice: true);
            ((Button)((StackPanel)((StackPanel)stale.Content!).Children[2]).Children[0]).Press();
            check(Saved() == 0 && Window.Open.Count == 1 && Window.Open[0] != stale, "a card that was replaced can't save");
            p.Say("remember my editor is Notepad", voice: true); p.Late();
            check(Window.Open.Count == 0 && p.NothingWaits, "words from before the question close it");
            p.Say("remember my editor is Notepad", voice: true); p.AskOther();
            check(Window.Open.Count == 0 && Saved() == 0, "another question closes the card");
            p.Say("remember my editor is Notepad", voice: true); Window.Open.Single().Close();
            check(p.NothingWaits, "a closed card leaves no question");
            p.Say("remember my editor is Notepad", voice: true);
            check(p.CardWaits, "the question is kept with every other question"); p.Say("no", voice: true);
            p.Say("remember my editor is Notepad", voice: true); Click("Don’t");
            check(Saved() == 0 && Window.Open.Count == 0, "declining saves nothing");
            p.Say("remember my editor is Notepad", voice: true); Click("Remember");
            check(Saved() == 1 && Window.Open.Count == 0, "a click saves it");
            p.Say("forget my editor", voice: true);
            check(Saved() == 1 && Window.Open.Count == 1, "an unknown voice can't delete");
            Click("Forget");
            check(Saved() == 0, "a click deletes");

            SpeakerFilter.Enabled = true;
            check(p.Say("Always use Chrome", voice: true)!.StartsWith("Saved") && Saved() == 1, "the trained voice saves at once");
            check(p.Say("always use edge", voice: true)!.StartsWith("Updated") && Saved() == 1, "a new browser rule replaces the old one");
            check(p.Say("always use edge", voice: false) == "I already remember that.", "the same rule twice");
            check(p.Say("forget that", voice: true)!.StartsWith("I forgot") && Saved() == 0, "forget that removes the last one");
            check(p.Say("forget that", voice: true) == null, "forget that means never mind otherwise");
            p.Say("remember my editor is Notepad", voice: true); p.Say("paste it", voice: true);
            check(p.Say("undo that", voice: true) == null && Saved() == 1, "undo that after another request is not about memory");
            p.Say("forget my editor", voice: true);

            SpeakerFilter.Enabled = false;
            p.Say("remember my editor is Notepad", voice: false); p.Say("remember that I work in Leeds", voice: false);
            check(Saved() == 2, "typed requests save at once");
            string q = "remember my password is hunter2";
            p.Say(ref q, voice: false);
            check(!q.Contains("hunter2") && Saved() == 2, "a refused password is not shown again");
            p.HoldNegative();
            check(p.Say("always use Chrome", voice: true) == null && Saved() == 2, "\"don't\" and then a rule saves nothing");
            p.ReleaseNegative();
            check(p.Say("what do you remember?", voice: false)!.Contains("Leeds"), "the list");
            check(p.Name("open my editor") == "open Notepad" && p.WindowsPrivate, "a saved name is used and kept out of the next model request");
            var other = new MemoryStore(p.Store, true); other.Delete(other.List()[0].Id);
            check(p.Name("open my editor") == "open my editor", "an entry deleted in Settings stops counting at once");
            p.Say("forget everything", voice: false);
            check(Saved() == 1 && Window.Open.Count == 1, "forgetting everything takes a click, even when typed");
            SpeakerFilter.Enabled = true;
            check(p.Say("yes", voice: true)!.Contains("click") && Saved() == 1 && Window.Open.Count == 1, "not even the trained voice can confirm it");
            Click("Forget all");
            check(Saved() == 0, "a click forgets everything");

            p.Say("remember my project files are in Work", voice: false);
            p.Say("forget the files", voice: true);
            check(Saved() == 1 && Window.Open.Count == 1, "one shared word asks before it deletes, also for the trained voice");
            p.Say("no", voice: true); p.Say("forget my project files", voice: true);
            check(Saved() == 0, "its name deletes it at once");
            p.Say("always use Chrome", voice: false); p.Say("forget the rule about Chrome", voice: false);
            check(Saved() == 0, "so does \"the rule about\"");
            // Anyone in the room or in a video can ask. Only a click at the PC shows the answer.
            SpeakerFilter.Enabled = false; p.Say("remember that I work in Leeds", voice: false); p.Say("remember my editor is Notepad", voice: false); p.Say("remember my tool is Secret Project Nine", voice: false);
            string facts() => Brain.Memories!("where do I work", false);
            typeof(Popup).GetMethod("ReadyMemory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(p, null);
            check(!p.Say("what do you remember about me", voice: true)!.Contains("Leeds") && Window.Open.Count == 1, "an unknown voice does not get the list");
            Click("Show"); check(p.Shown.Contains("Leeds"), "a click shows it");
            check(!p.Say("what's my editor", voice: true)!.Contains("Notepad") && Window.Open.Count == 1, "nor one saved fact");
            p.Say("where do I work", voice: true); check(!facts().Contains("Leeds"), "nor an answer from the model that uses facts");
            p.Say("where do I work", voice: false); check(facts().Contains("Leeds"), "typing gets it");
            SpeakerFilter.Enabled = true; check(p.Say("what's my editor", voice: true)!.Contains("Notepad"), "so does the trained voice");
            p.Say("where do I work", voice: true); check(facts().Contains("Leeds"), "and its questions");
            p.Online = true;
            check(p.Name("open my tool") == "open my tool", "a saved value is not put into a request for an online provider");
            check(p.Name("open my editor") == "open Notepad", "an installed app opens on this PC either way");
            p.Online = false; check(p.Name("open my tool") == "open Secret Project Nine", "the local model may see it");
            p.Say("forget everything", voice: false); Click("Forget all");

            // The switch in the settings panel.
            p.Say("remember my editor is Notepad", voice: false); p.Say("always use Chrome", voice: false); p.Off = true;
            check(p.Say("remember my desk is brown", voice: false)!.StartsWith("Memory is off") && Saved() == 2, "turned off, nothing is saved");
            check(p.Name("open my editor") == "open my editor" && p.Say("what's my editor", voice: false) == null && !Brain.Memories!("what is my editor", false).Contains("Notepad"), "and nothing is used");
            check(p.Say("what do you remember", voice: false)!.Contains("Notepad") && p.Say("forget my editor", voice: false)!.StartsWith("I forgot"), "the list and forgetting still work");
            p.Off = false; check(p.Say("what do you remember", voice: false)!.Contains("Chrome"), "the lines are still there");
            p.Say("forget everything", voice: false); Click("Forget all");

            string folder = Path.Combine(p.Root, "Work"); Directory.CreateDirectory(folder);
            p.Say("remember my work folder is " + folder, voice: false);
            p.Navigate.IsChecked = false; p.Decline = true;
            bool refused = false;
            try { await p.Folder2("open my work folder"); } catch (OperationCanceledException) { refused = true; }
            check(refused && p.Reviews == 1, "with automatic actions off, opening a folder asks first");
            check(await p.Folder2("open my other folder") == null, "an unknown folder is left to the normal route");
            File.WriteAllText(p.Store, "damaged");
            check(p.Say("what do you remember?", voice: false)!.StartsWith("I couldn’t read") && File.ReadAllText(p.Store) == "damaged", "a damaged file is reported and kept");
            check(p.Name("open my editor") == "open my editor", "a damaged file stops nothing else");
            Directory.Delete(p.Root, true);
        }
    }
    public partial class Popup
    {
        sealed record DirectAsk(string Question); // Questions about files and cells have their own test.
        internal static readonly string Folder = Directory.CreateTempSubdirectory("godview-turn-").FullName;
        internal string Root => Folder; internal string Store => MemoryFile;
        static long Now => Environment.TickCount64;
        long negativeUntil; CancellationTokenSource? negativeSession, live = new(), session;
        readonly Brain brain = new(); internal bool Online { set => brain.Online = value ? "provider" : null; }
        string shown = ""; internal string Shown => shown;
        internal bool Off { set => memoryOff = value; }
        internal bool WindowsPrivate => windowsPrivate;
        internal CheckBox Navigate = new() { IsChecked = true };
        internal bool Decline; internal int Reviews;
        event EventHandler? Closed;
        static bool StorageProblem(Exception ex) => ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException or System.Text.Json.JsonException or InvalidDataException;
        void Thread(string q, string a) => shown = a;
        void Caption(string a) { }
        Task Review(string q, string text, string button, CancellationToken t) { Reviews++; return Decline ? Task.FromException(new OperationCanceledException()) : Task.CompletedTask; }
        Task TaskCheckpoint(CancellationToken t) => Task.CompletedTask;
        internal string? Say(string q, bool voice) => Say(ref q, voice);
        internal string? Say(ref string q, bool voice) { var open = TakeWindowsTurn(); var said = MemoryTurn(ref q, voice, ref open); LeftOver = open != nothingOpen; return said; }
        internal string Name(string q) => KnownName(q);
        internal Task<string?> Folder2(string q) => OpenKnownFolder(q, default);
        internal void Stop() => DropWindowsQuestion();
        internal bool LeftOver; internal bool NothingWaits => windowsOpen == nothingOpen; internal bool CardWaits => windowsOpen.Card != null;
        internal void Late() => DropLateWindowsAnswer(windowsAskedAt);
        internal void AskOther() { Ask(nothingOpen with { Fix = true }, 45); DropWindowsQuestion(); }
        internal void HoldNegative() { negativeUntil = Now + 6000; negativeSession = live; }
        internal void ReleaseNegative() { negativeUntil = 0; negativeSession = null; }
    }
    // Only what the real question code names.
    public partial class Popup
    {
        (long Asked, int _)? heardOpen;
        partial void DropWindowsQuestion(); partial void DropLateWindowsAnswer(long spokenAt); partial void AnswerWindowsTurn(string words, ref string prior);
    }
    class WindowsFix { } static class WindowsSettings { internal class Page { } }
    // Kinds of question that patches in waiting add.
    class WindowsPlan { } class NamedAsk { } class EverydayAsk { }
    class FileList { internal enum Reply { None } internal (Reply Kind, int File) Choose(string s) => default; }
    static class SpeakerFilter { internal static bool Enabled; }
    class Brain { internal static Func<string, bool, string>? Memories; internal object? Online; }
    static class Apps { internal static bool Has(string name) => name == "Notepad"; }
    static class Intent { internal static bool DirectApp(string name) => name == "Google Chrome"; internal static readonly Dictionary<string, string> Sites = new() { ["YouTube"] = "" }; internal static Func<string, string, bool>? OpenSite; }
    static class Actions { internal static string CommandText(string s) => s.Trim().TrimEnd('.', '?', '!'); }
    class WindowsControl { internal static bool? YesNo(string s) => s.ToLowerInvariant() switch { "yes" => true, "no" => false, _ => null }; internal static bool Heard(string s) => s is "okay"; }
}
namespace Microsoft.Win32 { static class Registry { public static object? GetValue(string key, string? name, object? other) => other; } }
namespace System.Windows
{
    enum SizeToContent { Height } enum ResizeMode { NoResize } enum WindowStyle { ToolWindow } enum TextWrapping { Wrap }
    static class FontWeights { public static int SemiBold; }
    record struct Thickness(double L, double T = 0, double R = 0, double B = 0);
    static class SystemParameters { public static (double Right, double Bottom) WorkArea; }
    class Window
    {
        internal static readonly List<Window> Open = [];
        public string? Title; public object? Content; public double Width, Left, Top, ActualWidth, ActualHeight;
        public SizeToContent SizeToContent; public ResizeMode ResizeMode; public WindowStyle WindowStyle; public bool Topmost, ShowActivated, ShowInTaskbar;
        public event EventHandler? Closed, Loaded;
        public void Show() { Open.Add(this); Loaded?.Invoke(this, EventArgs.Empty); }
        public void Close() { if (Open.Remove(this)) Closed?.Invoke(this, EventArgs.Empty); }
    }
}
namespace System.Windows.Controls
{
    enum Orientation { Horizontal }
    class Button { public object? Content; public Thickness Padding, Margin; public event EventHandler? Click; public void Press() => Click?.Invoke(this, EventArgs.Empty); }
    class CheckBox { public bool? IsChecked; }
    class TextBlock { public string? Text; public int FontWeight; public Thickness Margin; public TextWrapping TextWrapping; }
    class StackPanel { public Orientation Orientation; public Thickness Margin; public List<object> Children = []; }
}
namespace System.Windows.Threading { class DispatcherTimer { public TimeSpan Interval; public event EventHandler? Tick; public void Start() { } public void Stop() { } } }
