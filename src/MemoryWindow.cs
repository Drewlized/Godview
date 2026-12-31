using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
namespace DrewOrbit;
public partial class Popup
{
    void OpenMemory(object sender, RoutedEventArgs e)
    {
        Modal(() => new MemoryWindow(System.IO.Path.Combine(Folder, "memory-v2.bin")));
    }
}
sealed class MemoryWindow : Window
{
    readonly MemoryStore store;
    System.Collections.Generic.IReadOnlyList<MemoryItem> displayed = Array.Empty<MemoryItem>();
    readonly MemoryList list = new();
    bool busy, closed;
    readonly Grid grid = new() { Margin = new Thickness(16) };
    readonly TextBox input = new();
    readonly ComboBox purpose = new() { ItemsSource = ReplyMemory.Choices, SelectedIndex = 0, Height = 30, Margin = new Thickness(0,8,0,0) };
    bool ForChat => purpose.SelectedIndex > 0;
    string Entry => ForChat ? ReplyMemory.Choices[purpose.SelectedIndex] : input.Text;
    void ResetEditor()
    {
        list.SelectedItem = null;
        purpose.SelectedIndex = 0;
        input.Clear();
    }
    readonly TextBlock status = new();
    readonly WrapPanel buttons = new();
    string? pendingReceipt;
    readonly Button reload = new() { Content = "Reload entries", Padding = new Thickness(10,5,10,5) };
    public MemoryWindow(string path)
    {
        store = new MemoryStore(path, true);
        Title = "Local memory"; Width = 660; Height = 560; MinWidth = 540; MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var info = new TextBlock { Text = "Private notes stay on this PC. Choose a preference below to use it in local chat. Conflicting preferences are skipped. Delete an entry to stop using it.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,8) };
        grid.Children.Add(info);
        Grid.SetRow(list, 1); grid.Children.Add(list);
        input.AcceptsReturn = true; input.TextWrapping = TextWrapping.Wrap; input.MaxLength = 500; input.Height = 80; input.Margin = new Thickness(0,8,0,8);
        var editor = new StackPanel();
        Grid.SetRow(editor, 2);
        grid.Children.Add(editor);
        System.Windows.Automation.AutomationProperties.SetName(purpose,"Private note or local chat preference");
        editor.Children.Add(purpose);
        editor.Children.Add(input);
        purpose.SelectionChanged += (_, _) => input.Visibility = ForChat ? Visibility.Collapsed : Visibility.Visible;
        list.SelectionChanged += (_, _) => {
            if (list.SelectedItem is MemoryItem value)
            {
                purpose.SelectedIndex = value.LocalReply ? Math.Max(0, Array.IndexOf(ReplyMemory.Choices,value.Text)) : 0;
                input.Text = ForChat ? "" : value.Text;
            }
        };
        var actions = new StackPanel();
        Grid.SetRow(actions, 3);
        grid.Children.Add(actions);
        actions.Children.Add(buttons);
        actions.Children.Add(reload);
        reload.HorizontalAlignment = HorizontalAlignment.Left;
        reload.Visibility = Visibility.Collapsed;
        reload.Click += async (_, _) => await Run(() => Reload());
        AddButton(buttons, "New", () => { ResetEditor(); status.Text = ""; return Task.CompletedTask; });
        AddButton(buttons, "Save new", async () => {
            var text = Entry;
            var chat = ForChat;
            await Task.Run(() => store.Add(text, chat));
            await Reload("Entry saved.", true);
        });
        AddButton(buttons, "Update selected", async () => {
            var item = Selected();
            var text = Entry;
            var chat = ForChat;
            if (!await Task.Run(() => store.Replace(item.Id, text, chat, item))) throw new InvalidOperationException("This entry changed or was deleted. Reload entries before updating it.");
            await Reload("Entry updated.");
        });
        AddButton(buttons, "Delete selected", DeleteSelected);
        AddButton(buttons, "Clear all", ClearAll);
        status.TextWrapping = TextWrapping.Wrap; status.Margin = new Thickness(0,8,0,0); Grid.SetRow(status, 4); grid.Children.Add(status);
        Content = grid;
        Closed += (_, _) => closed = true;
        Loaded += async (_, _) => await Run(() => Reload());
    }
    void AddButton(Panel panel, string label, Func<Task> action)
    {
        var button = new Button { Content = label, Padding = new Thickness(10,5,10,5), Margin = new Thickness(0,0,6,4) };
        button.Click += async (_, _) => {
            // A routed event queued before a failed refresh can arrive after the
            // edit gate reopens. Only the separate reload button may run then.
            if (button.IsEnabled) await Run(action);
        };
        panel.Children.Add(button);
    }

    // Serialize an edit with its refresh. Only captured data crosses to a worker.
    async Task Run(Func<Task> action)
    {
        if (busy || closed) return;
        busy = true;
        grid.IsEnabled = false;
        try { await action(); }
        catch (Exception ex)
        {
            if (closed) return;
            status.Text = Explain(ex);
            reload.Visibility = Visibility.Visible;
        }
        finally
        {
            busy = false;
            if (!closed) grid.IsEnabled = true;
        }
    }
    static string Explain(Exception ex) => ex switch
    {
        System.Security.Cryptography.CryptographicException =>
            "Windows couldn't protect or unlock this file. Check the Windows account and any backup.",
        System.Text.Json.JsonException =>
            "The memory file contains unreadable JSON. Check your backup before retrying.",
        System.IO.InvalidDataException =>
            "The memory file has an unsupported version or invalid entries. Check your backup before retrying.",
        UnauthorizedAccessException => "Windows denied access to the memory file.",
        System.IO.IOException => "The memory file is busy or unavailable. Try again when it is accessible.",
        ArgumentException or InvalidOperationException => ex.Message,
        _ => "I couldn’t finish that change to my memory."
    };
    async Task Reload(string? committed = null, bool clearInput = false)
    {
        if (closed) return;
        pendingReceipt = committed ?? pendingReceipt;
        try
        {
            if (clearInput) ResetEditor();
            status.Text = "Loading entries…";
            var values = await Task.Run(store.List);
            if (closed) return;
            displayed = values;
            list.ItemsSource = values;
            status.Text = values.Count == 1 ? "1 saved entry" : values.Count + " saved entries";
            buttons.IsEnabled = list.IsEnabled = purpose.IsEnabled = input.IsEnabled = true;
            reload.Visibility = Visibility.Collapsed;
            if (pendingReceipt != null) status.Text = pendingReceipt + " " + status.Text;
            pendingReceipt = null;
        }
        catch (Exception ex)
        {
            if (closed) return;
            // A committed change must never be replayed by the retry button.
            buttons.IsEnabled = list.IsEnabled = purpose.IsEnabled = input.IsEnabled = false;
            reload.Visibility = Visibility.Visible;
            status.Text = (pendingReceipt == null ? "Couldn’t load entries. " :
                pendingReceipt + " The list could not refresh. Reload entries instead of repeating the change. ") + Explain(ex);
        }
    }
    MemoryItem Selected()
    {
        return list.SelectedItem as MemoryItem ?? throw new InvalidOperationException("Select an entry first.");
    }
    async Task DeleteSelected()
    {
        var item = Selected();
        if (MessageBox.Show(this, "Delete the selected entry?", "Local memory", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        if (!await Task.Run(() => store.Delete(item.Id, item))) throw new InvalidOperationException("This entry changed or was deleted. Reload entries before deleting it.");
        await Reload("Entry deleted.", true);
    }
    async Task ClearAll()
    {
        if (MessageBox.Show(this, "Clear all saved entries? Filesystem copies may remain.", "Local memory", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var expected = displayed;
        await Task.Run(() => store.Clear(expected));
        await Reload("All entries cleared.", true);
    }
}

