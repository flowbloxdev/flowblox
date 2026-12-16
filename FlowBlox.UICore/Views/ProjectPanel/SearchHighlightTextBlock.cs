using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace FlowBlox.UICore.Views.ProjectPanel;

public sealed class SearchHighlightTextBlock : TextBlock
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(string), typeof(SearchHighlightTextBlock), new PropertyMetadata(string.Empty, UpdateHighlight));
    public static readonly DependencyProperty SearchTermProperty = DependencyProperty.Register(
        nameof(SearchTerm), typeof(string), typeof(SearchHighlightTextBlock), new PropertyMetadata(string.Empty, UpdateHighlight));

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public string SearchTerm
    {
        get => (string)GetValue(SearchTermProperty);
        set => SetValue(SearchTermProperty, value);
    }

    private static void UpdateHighlight(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        var block = (SearchHighlightTextBlock)target;
        var value = block.Value ?? string.Empty;
        var term = block.SearchTerm ?? string.Empty;
        block.Inlines.Clear();
        if (string.IsNullOrEmpty(term))
        {
            block.Text = value;
            return;
        }
        var position = 0;
        int match;
        while ((match = value.IndexOf(term, position, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            block.Inlines.Add(new Run(value[position..match]));
            block.Inlines.Add(new Run(value.Substring(match, term.Length))
            {
                Background = Brushes.Goldenrod,
                Foreground = Brushes.Black
            });
            position = match + term.Length;
        }
        block.Inlines.Add(new Run(value[position..]));
    }
}
