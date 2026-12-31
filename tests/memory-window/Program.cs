using System;
using System.Collections.Generic;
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
    public static int Reader;
    public IReadOnlyList<MemoryItem> List()
    {
        Reader = Environment.CurrentManagedThreadId;
        Started.Set();
        if (!Release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
        return Enumerable.Range(1,500).Select(i => new MemoryItem(Guid.NewGuid(), $"Note {i}", DateTimeOffset.Now, false)).ToList();
    }
    public void Add(string text, bool chat) => throw new NotSupportedException();
    public bool Delete(Guid id, MemoryItem item) => throw new NotSupportedException();
    public bool Replace(Guid id, string text, bool chat, MemoryItem item) => throw new NotSupportedException();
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
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(4));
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
                result = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { MemoryStore.Release.Set(); window.Close(); }
        };
        app.Run(window);
        return result;
    }
}
