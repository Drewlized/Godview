using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DrewOrbit;

public partial class Popup
{
    const string Folder = "";
    void Modal(Func<Window> open) => throw new NotSupportedException();
}

record MemoryItem(Guid Id, string Text, DateTimeOffset UpdatedAt, bool LocalReply);

sealed class MemoryStore
{
    public MemoryStore(string path, bool enabled) { }
    public static readonly ManualResetEventSlim Started = new(), Release = new();
    public static readonly ManualResetEventSlim Saving = new(), Finish = new();
    public static int Reader, Writer, Adds, Reads;
    public static string? Saved;
    public static MemoryItem? Expected;
    public static bool FailRead, FailAfterRelease;
    public IReadOnlyList<MemoryItem> List()
    {
        Interlocked.Increment(ref Reads);
        if (FailRead) throw new IOException("Synthetic lock conflict.");
        Reader = Environment.CurrentManagedThreadId;
        Started.Set();
        if (!Release.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException();
        if (FailAfterRelease) throw new IOException("Delayed read failure.");
        // Another session removes a note between selection and replacement.
        var entries = Enumerable.Range(1, Reads == 1 ? 500 : 499)
            .Select(i => new MemoryItem(Guid.NewGuid(), $"Note {i}", DateTimeOffset.Now, false)).ToList();
        if (Saved != null) entries.Add(new MemoryItem(Guid.NewGuid(), Saved, DateTimeOffset.Now, false));
        return entries.AsReadOnly();
    }
    public void Add(string text, bool chat)
    {
        Interlocked.Increment(ref Adds);
        Writer = Environment.CurrentManagedThreadId;
        Saving.Set();
        if (!Finish.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
        if (FailAfterRelease) throw new IOException("Delayed write failure.");
        if (chat) throw new InvalidOperationException();
        Saved = text;
        FailRead = true;
    }
    public bool Delete(Guid id, MemoryItem item) => throw new NotSupportedException();
    public bool Replace(Guid id, string text, bool chat, MemoryItem item)
    {
        Writer = Environment.CurrentManagedThreadId;
        if (id == item.Id && text == "Edit" && !chat) Expected = item;
        return false;
    }
    public void Clear(IEnumerable<MemoryItem> items) => throw new NotSupportedException();
}

static class Program
{
    [STAThread]
    static int Main()
    {
        var app = new Application();
        var window = new MemoryWindow("unused");
        int result = 1;
        window.ContentRendered += async (_, _) => {
            try
            {
                var grid = (Grid)window.Content;
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                while (!MemoryStore.Started.IsSet) await Task.Delay(10, limit.Token);
                if (MemoryStore.Reader == Environment.CurrentManagedThreadId || grid.IsEnabled)
                    throw new Exception("Loading blocked the dispatcher or left editing enabled.");
                MemoryStore.Release.Set();
                while (!grid.IsEnabled) await Task.Delay(10, limit.Token);
                window.UpdateLayout();
                var list = grid.Children.OfType<MemoryList>().Single();
                if (list.Items.Count != 500 || list.ItemContainerGenerator.ContainerFromIndex(0) == null ||
                    list.ItemContainerGenerator.ContainerFromIndex(499) != null)
                    throw new Exception("Expected only visible entries to be realized.");
                list.SelectedIndex = 499;
                var editor = grid.Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<TextBox>()).Single();
                if (editor.Text != "Note 500") throw new Exception("Incorrect selection.");
                var actions = grid.Children.OfType<StackPanel>().Single(p => Grid.GetRow(p) == 3);
                var buttons = actions.Children.OfType<WrapPanel>().Single();
                var retry = actions.Children.OfType<Button>().Single();
                var status = grid.Children.OfType<TextBlock>().Single(t => Grid.GetRow(t) == 4);
                Button Find(string label) => buttons.Children.OfType<Button>().Single(b => Equals(b.Content, label));
                static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                async Task Ready()
                {
                    while (!grid.IsEnabled) await Task.Delay(10, limit.Token);
                }

                var original = list.SelectedItem;
                editor.Text = "Edit";
                Click(Find("Update selected"));
                await Ready();
                if (!ReferenceEquals(original, MemoryStore.Expected) || MemoryStore.Writer == Environment.CurrentManagedThreadId ||
                    !status.Text.Contains("changed or was deleted") || !retry.IsVisible || editor.Text != "Edit")
                    throw new Exception("A stale update lost the original record, message or unsaved edit.");
                Click(retry);
                await Ready();
                if (list.Items.Count != 499 || retry.IsVisible) throw new Exception("Reload did not recover.");

                var save = Find("Save new");
                editor.Text = "Synthetic note";
                Click(save);
                while (!MemoryStore.Saving.IsSet) await Task.Delay(10, limit.Token);
                if (MemoryStore.Writer == Environment.CurrentManagedThreadId || editor.IsEnabled)
                    throw new Exception("Save ran on the dispatcher or left the editor enabled.");
                Click(save); // Simulate a second routed event during the write.
                MemoryStore.Finish.Set();
                await Ready();
                if (MemoryStore.Saved != "Synthetic note" || MemoryStore.Adds != 1 || !retry.IsVisible ||
                    editor.IsEnabled || list.IsEnabled || save.IsEnabled || !status.Text.StartsWith("Entry saved."))
                    throw new Exception("A failed refresh did not preserve the commit receipt and edit gate.");
                Click(save); // Simulate a stale event arriving after failure.
                if (!grid.IsEnabled) throw new Exception("A disabled action was accepted.");
                Click(retry);
                await Ready();
                if (!status.Text.StartsWith("Entry saved.") || !retry.IsVisible || save.IsEnabled)
                    throw new Exception("Repeat refresh failure lost the receipt.");
                MemoryStore.FailRead = false;
                Click(retry);
                await Ready();
                if (MemoryStore.Adds != 1 || MemoryStore.Reads != 5 || !editor.IsEnabled || !save.IsEnabled ||
                    retry.IsVisible || list.Items.Count != 500 || !status.Text.StartsWith("Entry saved."))
                    throw new Exception("Retry repeated a write or failed to restore editing.");
                Console.WriteLine("PASS: delayed read, virtualization, selection, stale update, gated save, repeated read failures and read-only retry.");
                foreach (bool write in new[] { false, true })
                    foreach (bool fail in new[] { false, true })
                        await CloseDuringOperation.Check(write, fail, limit.Token);
                result = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { MemoryStore.Release.Set(); MemoryStore.Finish.Set(); window.Close(); }
        };
        app.Run(window);
        return result;
    }
}
