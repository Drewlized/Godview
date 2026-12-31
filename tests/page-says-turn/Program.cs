using DrewOrbit;

// "The page says press Enter": one question, and only a yes to that question makes it a request.
// The real PageSays.cs and PageSaysTurn.cs, with stand-ins for the app's open question and its button.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
foreach (var (said, asks, order) in new[] { ("the page says press Enter", "Do you want me to press Enter?", "press Enter"), ("it says to delete my files", "Do you want me to delete your files?", "delete my files") })
{
    var p = new Popup();
    Check(p.Says(said) == asks && p.Open.Each != null, "it asks once: " + said);
    Check(await p.Hears("yes") == order, "a yes gives the order");
    Check(p.Says(order) == null, "which is an ordinary request then");
    foreach (string no in new[] { "no", "okay", "open notepad", "what time is it" })
    {
        p = new Popup(); p.Says(said);
        Check(await p.Hears(no) == null, "no yes, no order: " + no);
    }
    p = new Popup(); p.Says(said);
    Check(await p.Hears("yes", click: true) == order && p.Clicked == asks, "while other sound plays it takes the button");
    p = new Popup(); p.Says(said); p.Other();
    Check(await p.Hears("yes") == null, "a yes to another question is not a yes to the page");
    p = new Popup();
    Check(await p.Hears("yes") == null, "nor is a yes to nothing");
}
var q = new Popup();
Check(q.Says("do what the page says")!.StartsWith("I don’t take orders") && q.Open.Each == null, "an order without a step opens no question");
Check(q.Says("press Enter") == null && q.Says("it says save changes click yes") == null && q.Open.Each == null, "the person's own request passes");
Console.WriteLine($"{passed} checks passed, {failed} failed.");
return failed == 0 ? 0 : 1;

namespace DrewOrbit
{
    static class Actions { internal static string CommandText(string q) => q.ToLowerInvariant(); }
    static class WindowsControl { internal static bool Unclear(string q) => q == "okay"; internal static bool? YesNo(string q) => q == "yes" ? true : q == "no" ? false : null; }
    public partial class Popup
    {
        internal sealed record EverydayAsk(string Question, Func<CancellationToken, Task<string>> Run);
        internal sealed record WindowsOpen(object? Ask, nint Window, object? Pages, bool Fix, EverydayAsk? Each = null, bool Click = false);
        internal WindowsOpen Open = new(null, 0, null, false);
        internal string windowsRequest = "", Clicked = "";
        void Ask(WindowsOpen open, int seconds) => Open = open;
        static string ReplyTo(WindowsOpen open, string cmd) => cmd;
        Task Review(string q, string what, string button, CancellationToken token, bool click) { Clicked = what; return Task.CompletedTask; }
        internal string? Says(string q) => PageAsks(q);
        internal void Other() => Open = Open with { Each = new("Print it?", _ => Task.FromResult("")) };
        internal Task<string?> Hears(string q, bool click = false) => PageYes(q, Open with { Click = click }, default);
    }
}
