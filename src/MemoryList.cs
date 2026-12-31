using System;
using System.Windows;
using System.Windows.Controls;

namespace DrewOrbit;

// Let the ListBox realize labels only as entries enter the viewport.
sealed class MemoryList : ListBox
{
    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        base.PrepareContainerForItemOverride(element, item);
        if (element is not ListBoxItem row || item is not MemoryItem value) return;
        bool chat = value.LocalReply && Array.IndexOf(ReplyMemory.Choices, value.Text) > 0;
        row.Content = new TextBlock {
            Text = (chat ? "Local chat   ·   " : "Private   ·   ") + value.Text,
            TextWrapping = TextWrapping.Wrap
        };
        row.ToolTip = "User-saved " + value.UpdatedAt.LocalDateTime.ToString("g");
    }
}
