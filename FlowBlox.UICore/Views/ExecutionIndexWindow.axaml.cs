using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ExecutionIndexWindow : Window
{
    public ExecutionIndexWindow() : this(-1)
    {
    }

    public ExecutionIndexWindow(int executionIndex)
    {
        InitializeComponent();
        Result = executionIndex;
        ExecutionIndexTextBox.Text = executionIndex >= 0 ? executionIndex.ToString() : string.Empty;
        SaveButton.IsEnabled = executionIndex >= 0;
        Opened += WindowOpened;
        ExecutionIndexTextBox.TextInput += IndexTextInput;
    }

    public int Result { get; private set; }

    private void WindowOpened(object? sender, EventArgs args)
    {
        ExecutionIndexTextBox.Focus();
        ExecutionIndexTextBox.CaretIndex = ExecutionIndexTextBox.Text?.Length ?? 0;
    }

    private void IndexTextInput(object? sender, TextInputEventArgs args)
    {
        args.Handled = string.IsNullOrEmpty(args.Text) || args.Text.Any(character => character < '0' || character > '9');
    }

    private void IndexTextChanged(object? sender, TextChangedEventArgs args)
    {
        if (SaveButton != null)
            SaveButton.IsEnabled = TryParseIndex(out _);
    }

    private bool TryParseIndex(out int value) => int.TryParse(ExecutionIndexTextBox.Text, out value) && value >= 0;

    private void Back_Click(object? sender, RoutedEventArgs args) => Close(false);

    private void Remove_Click(object? sender, RoutedEventArgs args)
    {
        Result = -1;
        Close(true);
    }

    private void Save_Click(object? sender, RoutedEventArgs args)
    {
        if (!TryParseIndex(out var value))
            return;

        Result = value;
        Close(true);
    }
}
