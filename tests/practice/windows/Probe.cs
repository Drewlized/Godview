using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Text.Json;

namespace DrewOrbit;

// Compiled only into the disposable Windows test build. Use the production
// tray entry and dispatch the supplied transcript after normal initialization.
internal static class PracticeProbe
{
    [STAThread]
    public static void Main() => Popup.PracticeStart();
}

public partial class Popup
{
    internal static void PracticeStart()
    {
        EventManager.RegisterClassHandler(typeof(Popup), LoadedEvent,
            new RoutedEventHandler((sender, args) => {
                if (sender is Popup p && args.OriginalSource == p)
                    p.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(p.PracticeTurn));
            }));
        Main(new[] { "--tray" });
    }

    async void PracticeTurn()
    {
        try
        {
            Speak.IsChecked = false;
            Follow.IsChecked = false;
            OnlineReference.IsChecked = false;
            var hwnd = GetForegroundWindow();
            if (!loaded || !Desktop.Browser(hwnd) || !Desktop.Name(hwnd).Contains(Environment.GetEnvironmentVariable("PAGE_TITLE")!))
                throw new InvalidOperationException("Fixture is not the foreground browser");
            Run(Environment.GetEnvironmentVariable("UTTERANCE")!);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (session != null && mode != 4 && timer.ElapsedMilliseconds < 15000)
                await Task.Delay(40);
            File.WriteAllText("turn.json", JsonSerializer.Serialize(new {
                answer = Answer.Text, mode, pending = session != null, question = Question.Text
            }));
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            File.WriteAllText("turn.json", JsonSerializer.Serialize(new {error = ex.ToString()}));
            Environment.Exit(1);
        }
    }
}
