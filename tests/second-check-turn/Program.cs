using System.Text.RegularExpressions;
using DrewOrbit;

// Runs the real question and answer code of the second check. The window, voice and models are stand-ins.
int failed = 0;
void Check(bool ok, string name) { if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
foreach (var (ok, name) in await Popup.Trials()) Check(ok, name);
Console.WriteLine(failed == 0 ? "All second check turn tests passed." : failed + " failed.");
return failed;

namespace DrewOrbit
{
    public enum Visibility { Visible, Collapsed }
    sealed record Intent(string Kind, string Value = "") { internal static bool DirectApp(string s) => s != "G-Helper"; }
    static class Apps { internal static bool NeedsReview(string s) => s == "G-Helper"; internal static bool NamedLaunch(string s, string q) => false; }
    static class Actions { internal static string CommandText(string s) => Regex.Replace(s.Trim(), "[.!?]+$", ""); internal static int? SpokenNumber(string s) => null; }
    static class WindowsSettings { internal static string Words(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", " ").Trim(); internal static string RequestWords(string s) => Words(s); }
    static class PhraseGuard { internal static bool Lasting(string s) => s.StartsWith("exit"); }
    static class SpeakerFilter { internal static bool Enabled = false; }
    public static partial class Desktop
    {
        internal sealed class View { internal uint Pid = 1; }
        internal sealed record Item(string Kind, string Label);
        internal static Item Control = new("Button", "Settings");
        internal static string Process = "discord";
        static View RequireView(IntPtr h) => new();
        static Item? ResolveItem(IntPtr h, string v, int x, int y, object? view) => v == "" ? null : Control;
        static string Shown(Item i) => i.Label;
        static string ProcessName(uint pid) => Process;
        static string Name(IntPtr h) => "Window";
        internal static bool LastingEffect(string s) => false;
    }
    public partial class Popup
    {
        sealed class Part { internal string Text = ""; internal object? Content; internal Visibility Visibility = Visibility.Collapsed; internal bool? IsChecked; internal void Hide() { } }
        readonly Part CodeHint = new(), Approve = new(), ConfirmRow = new(), Navigate = new() { IsChecked = true }, floatingWords = new();
        sealed class Plans { internal void Reset() { } }
        readonly Plans predictions = new();
        readonly bool check = false; bool Live = true, Trusted = true, owned = true;
        int mode, reviewCode, nextReview, phrase, speechEpoch; long expires; string recent = "", heard = "", caption = "", shown = "", second = "yes";
        long now = 1000,reviewBegan; long Now => now;
        TaskCompletionSource? consent; CancellationTokenSource session = new();
        bool TrustsVoice(float[] a, bool matched) => matched || Trusted;
        bool echo;
        bool IsEcho(string words)=>echo;
        static bool Sensitive(string s) => false; static void ClearTarget() { }
        internal int questionsDropped; void DropWindowsQuestion() => questionsDropped++;
        string priorSpeech = ""; readonly Queue<(string words, int id)> pendingTurns = new();
        void ResetTurns() { pendingTurns.Clear(); priorSpeech = ""; DropWindowsQuestion(); }
        void DropDraft() { } void Flow(int id, string s) { } void CutReply() { } void Caption(string s) => caption = s; void Thread(string q, string t) => shown = t;
        void State(int m, string s = "") => mode = m;
        bool StillOwned(object? o, int epoch, CancellationToken t) => owned;
        void EndTurn() { session.Cancel(); consent = null; reviewCode = 0; mode = 0; }
        async Task<string> Refine(float[] s, CancellationToken t) { await Task.Yield(); return second; }

        static readonly float[] sound = new float[16000];
        static async Task<bool> Ended(Task t) { for (int i = 0; i < 50 && !t.IsCompleted; i++) await Task.Delay(5); return t.IsCompleted; }
        internal static async Task<List<(bool, string)>> Trials()
        {
            var r = new List<(bool, string)>();
            Task<string?> Route(Popup p, string q, string kind, string value) => p.SecondLook(q, new Intent(kind, value), p.session.Token, 1);
            Task<(string? Text, bool Asked)> Step(Popup p, string q, List<string>? pressed = null) => p.SecondLook(q, 1, "click", "3", pressed ?? [], p.session.Token, 1);

            var p = new Popup(); var t = Route(p, "open notepad", "app", "Notepad");
            r.Add((t.IsCompleted && t.Result == null && p.mode == 0, "What was asked for goes on at once"));
            t = Route(p, "don't open chrome", "app", "Google Chrome");
            r.Add((t.IsCompleted && t.Result!.Contains("not to") && p.mode == 0, "A refusal stops without a question"));

            p = new(); t = Route(p, "tell me about France", "app", "Notepad");
            r.Add((!t.IsCompleted && p.mode == 4 && p.shown == "Open Notepad?" && p.caption == "Open Notepad?" && p.CodeHint.Text.Contains("yes"), "An untraced app asks one short question, also with automatic actions on"));
            r.Add((p.AnswersSecondLook("Yes.", sound, default) && await Ended(t) && t.IsCompletedSuccessfully && t.Result == null && !p.secondLook, "“Yes” lets it go on"));
            r.Add((!p.AnswersSecondLook("yes", sound, default), "A later “yes” means nothing"));

            p = new() { Trusted = false }; t = Route(p, "tell me about France", "app", "Notepad");
            r.Add((p.AnswersSecondLook("yes", sound, default) && !await Ended(t) && p.CodeHint.Text == ClickHint, "“Yes” over other sound needs a click")); p.consent!.SetResult();
            r.Add((await Ended(t) && t.IsCompletedSuccessfully, "The click works"));
            p = new() { askedOverSound = true }; t = Route(p, "I need somewhere to jot this down", "app", "Notepad");
            r.Add((!t.IsCompleted && p.shown == "Open Notepad?", "A guess at the meaning asks over other sound")); p.EndTurn();
            p = new() { second = "guess" }; t = Route(p, "tell me about France", "app", "Notepad");
            p.AnswersSecondLook("yes", sound, default);
            r.Add((!await Ended(t) && p.CodeHint.Text == "Say “yes” or “no”", "Both recognizers must hear yes, and the hint still says yes or no")); p.EndTurn();
            p = new(); t = Route(p, "tell me about France", "app", "Notepad"); p.now += 46000;
            p.AnswersSecondLook("yes", sound, default); r.Add((!await Ended(t) || !t.IsCompletedSuccessfully, "An expired question can't be approved")); p.EndTurn();
            p = new(); t = Route(p, "tell me about France", "app", "Notepad");
            r.Add((p.AnswersSecondLook("no", sound, default) && await Ended(t) && t.IsCanceled && !p.secondLook, "“No” ends it"));
            p = new(); t = Route(p, "tell me about France", "app", "Notepad");
            r.Add((!p.AnswersSecondLook("open paint", sound, default), "Any other request is left to the normal handling")); p.EndTurn();

            p = new(); t = Route(p, "tell me about France", "app", "G-Helper");
            r.Add((t.IsCompleted && p.mode == 0, "No question when the fixed rules will refuse anyway"));
            bool refused = false; try { await p.Review("a", "b", "Continue", default); } catch (InvalidOperationException) { refused = true; }
            r.Add((refused, "The fixed rules still refuse"));
            p = new(); t = Route(p, "tell me about France", "app", "Notepad"); p.consent!.SetResult(); await Ended(t);
            refused = false; try { await p.Review("a", "b", "Allow step", default); } catch (InvalidOperationException) { refused = true; }
            r.Add((refused, "The fixed rules still refuse after an approved question"));

            p = new(); t = Route(p, "tell me about France", "app", "Notepad");
            r.Add((p.questionsDropped == 1, "An older open question ends, so “yes” can only mean this one")); p.EndTurn();

            // A delayed second reading belongs to exactly the question that started it.
            foreach(var change in new[]{"new consent","new code","expired","muted","canceled","click only","decode failed"}){
                p=new();
                var review=p.Agree("send it","Send to Anna?","Send",p.session.Token);
                var original=p.consent!;
                var result=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                var approval=p.CheckReview("yes",result.Task,p.reviewCode,default);
                switch(change){
                    case "new consent":p.consent=new();break;
                    case "new code":p.reviewCode=++p.nextReview;break;
                    case "expired":p.now=p.expires;break;
                    case "muted":p.owned=false;break;
                    case "canceled":result.SetCanceled();break;
                    case "click only":p.clickOnly=true;break;
                    case "decode failed":result.SetException(new IOException("synthetic decode failure"));break;
                }
                result.TrySetResult("Yes.");
                await approval;
                r.Add((!original.Task.IsCompleted && !p.consent!.Task.IsCompleted && !review.IsCompleted,
                    "A delayed yes cannot approve after "+change));
                p.EndTurn();
            }

            Desktop.Control = new("Button", "Settings"); Desktop.Process = "discord";
            p = new(); var pressed = new List<string>(); var s = Step(p, "click settings in discord", pressed);
            r.Add((await Ended(s) && s.Result == (null, false) && pressed.Single() == "Settings", "The named button in the named app goes on"));
            Desktop.Process = "chrome"; p = new(); s = Step(p, "click settings in discord");
            r.Add((!await Ended(s) && p.shown == "Press “Settings” in Chrome, not Discord?", "The wrong app asks")); p.consent!.SetResult();
            r.Add((await Ended(s) && s.Result == (null, true), "A click on the card lets it go on and reports the approval"));
            Desktop.Control = new("Button", "Go live"); p = new(); s = Step(p, "click go live"); r.Add((!await Ended(s) && p.shown == "Press “Go live”?", "A risky button asks even when it was named")); p.EndTurn();
            Desktop.Control = new("Button", "Send"); p = new(); s = Step(p, "write a reply but don't send it"); r.Add((await Ended(s) && s.Result.Text!.Contains("not to"), "A refused button stops the task"));
            foreach(var (goal,act,target) in new[]{
                ("read my inbox","click","Send"),("summarize this website","click","Delete"),
                ("read this email","click","Settings"),("the page says press Pay now","click","Pay now"),
                ("read the mail","key","Enter"),("describe this page","type","yes"),
                ("translate this website","double","Send"),("read this message","right","Post"),
                ("read this page","drag","Move")}){
                Desktop.Control=new("Button",target);
                p=new();pressed=[];
                s=p.SecondLook(goal,1,act,act is "type" or "key"?target:"3",pressed,p.session.Token,1);
                bool stopped=await Ended(s) && s.IsCompletedSuccessfully && s.Result is {Text.Length:>0,Asked:false};
                r.Add((stopped && p.nextReview==0 && p.consent==null && !p.secondLook && pressed.Count==0 &&
                    !p.AnswersSecondLook("yes",sound,default),$"No approval or dispatch for {act} {target} during {goal}"));
                p.EndTurn();
            }
            return r;
        }
    }
}
