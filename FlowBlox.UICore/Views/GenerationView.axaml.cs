using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.UICore.Avalonia.ViewModels;
using FlowBlox.UICore.Models;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class GenerationView : Window
{
    public GenerationView()
    {
        InitializeComponent();
    }

    public GenerationView(BaseFlowBlock flowBlock, Action<RuntimeLog> openLog) : this()
    {
        ViewModel = new GenerationViewModel(openLog) { CurrentFlowBlock = flowBlock };
        DataContext = ViewModel;
        Opened += Generate_Opened;
    }

    public GenerationViewModel ViewModel { get; private set; } = null!;

    private async void Generate_Opened(object? sender, EventArgs e)
    {
        Opened -= Generate_Opened;
        await ViewModel.Generate();
    }

    private void OpenInEditor_Click(object? sender, RoutedEventArgs e) =>
        ViewModel.OpenInEditorCommand.Execute(Logs.SelectedItem);

    private void Back_Click(object? sender, RoutedEventArgs e) => Close(false);
}
