using Avalonia.Controls;
using Avalonia.Input;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class DemoPromptsWindow : Window
{
    public DemoPromptsWindow() : this(null)
    {
    }

    public DemoPromptsWindow(IEnumerable<DemoPromptItem>? prompts)
    {
        InitializeComponent();
        DataContext = new DemoPromptsViewModel(Complete, prompts);
    }

    public string? SelectedPrompt { get; private set; }

    private void Complete(string? prompt)
    {
        SelectedPrompt = prompt;
        Close(prompt != null);
    }

    private void Prompts_DoubleTapped(object? sender, TappedEventArgs args)
    {
        var viewModel = (DemoPromptsViewModel)DataContext!;
        if (viewModel.UseCommand.CanExecute(null))
            viewModel.UseCommand.Execute(null);
    }
}
