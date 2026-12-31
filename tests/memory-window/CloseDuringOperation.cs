using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DrewOrbit;

static class CloseDuringOperation
{
    // The main test keeps the dispatcher alive after closing this secondary dialog.
    public static async Task Check(bool write, bool fail, CancellationToken token)
    {
        MemoryStore.Started.Reset();
        MemoryStore.Release.Reset();
        MemoryStore.Saving.Reset();
        MemoryStore.Finish.Reset();
        MemoryStore.FailRead = MemoryStore.FailAfterRelease = false;
        MemoryStore.Saved = null;
        int reads = MemoryStore.Reads, adds = MemoryStore.Adds;
        var window = new MemoryWindow("unused");
        var grid = (Grid)window.Content;
        var list = grid.Children.OfType<MemoryList>().Single();
        var status = grid.Children.OfType<TextBlock>().Single(t => Grid.GetRow(t) == 4);
        var editor = grid.Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<TextBox>()).Single();
        var save = grid.Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<WrapPanel>())
            .SelectMany(p => p.Children.OfType<Button>()).Single(b => Equals(b.Content, "Save new"));
        // Await the actual UI continuation, including its finally block, rather than sleeping after release.
        var busy = typeof(MemoryWindow).GetField("busy", BindingFlags.Instance | BindingFlags.NonPublic)!;
        try
        {
            window.Show();
            while (!MemoryStore.Started.IsSet) await Task.Delay(10, token);
            if (write)
            {
                MemoryStore.Release.Set();
                while (!grid.IsEnabled) await Task.Delay(10, token);
                editor.Text = "Closing note";
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                while (!MemoryStore.Saving.IsSet) await Task.Delay(10, token);
            }
            if (!(bool)busy.GetValue(window)! || grid.IsEnabled) throw new Exception("Operation was not gated.");
            MemoryStore.FailAfterRelease = fail;
            window.Close();
            if (window.IsVisible) throw new Exception("The pending operation blocked closing.");
            var before = (status.Text, editor.Text, list.ItemsSource, grid.IsEnabled);
            MemoryStore.Release.Set();
            MemoryStore.Finish.Set();
            while ((bool)busy.GetValue(window)!) await Task.Delay(10, token);
            if (before != (status.Text, editor.Text, list.ItemsSource, grid.IsEnabled))
                throw new Exception("Late completion modified the closed dialog.");
            if (MemoryStore.Reads != reads + 1 || MemoryStore.Adds != adds + (write ? 1 : 0) ||
                MemoryStore.Saved != (write && !fail ? "Closing note" : null))
                throw new Exception("Unexpected retry, refresh or write after close.");
            Console.WriteLine($"PASS: close during {(write ? "write" : "read")}, delayed {(fail ? "failure" : "success")}.");
        }
        finally
        {
            MemoryStore.Release.Set();
            MemoryStore.Finish.Set();
            if (window.IsVisible) window.Close();
        }
    }
}
