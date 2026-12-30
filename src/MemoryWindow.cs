using System;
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
    readonly ListBox list = new();
    readonly TextBox input = new();
    readonly ComboBox purpose = new() { ItemsSource = Purposes, SelectedIndex = 0, Height = 30, Margin = new Thickness(0,8,0,0) };
    static readonly string[] Purposes = [.. ReplyMemory.Choices, "Fact Godview can use", "Rule Godview follows"];
    bool ForChat => purpose.SelectedIndex > 0 && purpose.SelectedIndex < ReplyMemory.Choices.Length;
    string Kind => (purpose.SelectedIndex - ReplyMemory.Choices.Length) switch { 0 => PersonalMemory.Fact, 1 => PersonalMemory.Rule, _ => "" };
    // The same limits as for spoken requests.
    string Checked() => PersonalMemory.Problem(Entry, Kind) is string why ? throw new ArgumentException(why) : Entry;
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
        Title = "Memory and rules"; Width = 660; Height = 560; MinWidth = 540; MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var grid = new Grid { Margin = new Thickness(16) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var info = new TextBlock { Text = "Everything here stays on this PC, encrypted for your Windows account. Facts and rules help Godview understand you. They never approve an action. Preferences are used in local chat, and conflicting ones are skipped. Private notes are only kept here.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,8) };
        grid.Children.Add(info);
        Grid.SetRow(list, 1); grid.Children.Add(list);
        input.AcceptsReturn = true; input.TextWrapping = TextWrapping.Wrap; input.MaxLength = 500; input.Height = 80; input.Margin = new Thickness(0,8,0,8);
        var editor = new StackPanel();
        Grid.SetRow(editor, 2);
        grid.Children.Add(editor);
        System.Windows.Automation.AutomationProperties.SetName(purpose,"Fact, rule, preference or private note");
        editor.Children.Add(purpose);
        editor.Children.Add(input);
        purpose.SelectionChanged += (_, _) => input.Visibility = ForChat ? Visibility.Collapsed : Visibility.Visible;
        list.SelectionChanged += (_, _) => {
            if (list.SelectedItem is ListBoxItem item && item.Tag is MemoryItem value)
            {
                purpose.SelectedIndex = value.LocalReply ? Math.Max(0, Array.IndexOf(ReplyMemory.Choices,value.Text)) :
                    value.Kind == PersonalMemory.Fact ? ReplyMemory.Choices.Length : value.Kind == PersonalMemory.Rule ? ReplyMemory.Choices.Length + 1 : 0;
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
        reload.Click += (_, _) => Reload();
        AddButton(buttons, "New", () => { ResetEditor(); status.Text = ""; });
        AddButton(buttons, "Save new", () => Run(() => {
            store.Add(Checked(),ForChat,Kind);
            Reload("Entry saved.", true);
        }));
        AddButton(buttons, "Update selected", () => Run(() => {
            var item = Selected();
            if (!store.Replace(item.Id, Checked(), ForChat, item, Kind)) throw new InvalidOperationException("This entry changed or was deleted. Reload entries before updating it.");
            Reload("Entry updated.");
        }));
        AddButton(buttons, "Delete selected", () => Run(DeleteSelected));
        AddButton(buttons, "Clear all", () => Run(ClearAll));
        status.TextWrapping = TextWrapping.Wrap; status.Margin = new Thickness(0,8,0,0); Grid.SetRow(status, 4); grid.Children.Add(status);
        Content = grid;
        Reload();
    }
    static void AddButton(Panel panel, string label, Action action)
    {
        var button = new Button { Content = label, Padding = new Thickness(10,5,10,5), Margin = new Thickness(0,0,6,4) };
        button.Click += (_, _) => action(); panel.Children.Add(button);
    }
    void Run(Action action)
    {
        try { action(); }
        catch (Exception ex) { status.Text = Explain(ex); reload.Visibility = Visibility.Visible; }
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
        _ => "Orbit couldn't complete the memory operation."
    };
    void Reload(string? committed = null, bool clearInput = false)
    {
        pendingReceipt = committed ?? pendingReceipt;
        try
        {
            if (clearInput) ResetEditor();
            Refresh();
            buttons.IsEnabled = list.IsEnabled = true;
            reload.Visibility = Visibility.Collapsed;
            if (pendingReceipt != null) status.Text = pendingReceipt + " " + status.Text;
            pendingReceipt = null;
        }
        catch (Exception ex)
        {
            // A committed change must never be replayed by the retry button.
            buttons.IsEnabled = list.IsEnabled = false;
            reload.Visibility = Visibility.Visible;
            status.Text = (pendingReceipt == null ? "Couldn’t load entries. " :
                pendingReceipt + " The list could not refresh. Reload entries instead of repeating the change. ") + Explain(ex);
        }
    }
    MemoryItem Selected()
    {
        return (list.SelectedItem as ListBoxItem)?.Tag as MemoryItem ?? throw new InvalidOperationException("Select an entry first.");
    }
    void Refresh()
    {
        var values = store.List(); list.Items.Clear();
        displayed = values;
        foreach (var value in values)
        {
            var label = new TextBlock { Text = (value.LocalReply && Array.IndexOf(ReplyMemory.Choices,value.Text)>0 ? "Local chat   ·   " : value.Kind == PersonalMemory.Fact ? "Fact   ·   " : value.Kind == PersonalMemory.Rule ? "Rule   ·   " : "Private   ·   ") + value.Text, TextWrapping = TextWrapping.Wrap };
            list.Items.Add(new ListBoxItem { Content = label, Tag = value, ToolTip = "User-saved " + value.UpdatedAt.LocalDateTime.ToString("g") });
        }
        status.Text = values.Count == 1 ? "1 saved entry" : values.Count + " saved entries";
    }
    void DeleteSelected()
    {
        var item = Selected();
        if (MessageBox.Show(this, "Delete the selected entry?", "Memory and rules", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        if (!store.Delete(item.Id, item)) throw new InvalidOperationException("This entry changed or was deleted. Reload entries before deleting it.");
        Reload("Entry deleted.", true);
    }
    void ClearAll()
    {
        if (MessageBox.Show(this, "Clear all saved entries? Filesystem copies may remain.", "Memory and rules", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        store.Clear(displayed);
        Reload("All entries cleared.", true);
    }
}

