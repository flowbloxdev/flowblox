using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.Avalonia.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ProblemTraceWindow : Window
{
    private readonly Action<FieldValue>? _openField;

    public ProblemTraceWindow()
    {
        InitializeComponent();
    }

    public ProblemTraceWindow(ProblemTrace trace, Action<FieldValue> openField) : this()
    {
        _openField = openField;
        DataContext = new ProblemTraceDetailsViewModel(trace);
    }

    private void Details_Click(object? sender, RoutedEventArgs e)
    {
        var field = (sender as Control)?.DataContext as FieldValue;
        if (field != null && !string.IsNullOrWhiteSpace(field.Value))
            _openField?.Invoke(field);
    }

    private void Back_Click(object? sender, RoutedEventArgs e) => Close(false);
}
