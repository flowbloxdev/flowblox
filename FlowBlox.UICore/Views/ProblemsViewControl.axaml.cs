using Avalonia.Controls;
using Avalonia.Input;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ProblemsViewControl : UserControl
{
    public ProblemsViewModel ViewModel { get; }

    public ProblemsViewControl()
    {
        InitializeComponent();
        ViewModel = new ProblemsViewModel(OpenDetails);
        DataContext = ViewModel;
        ProblemTraceList.ContextMenu!.DataContext = ViewModel;
    }

    public void Append(ProblemTrace problemTrace) => ViewModel.Append(problemTrace);

    private async void OpenDetails(ProblemTrace trace)
    {
        var dialogs = FlowBloxServiceLocator.Instance.GetService<IProblemTraceDialogService>();
        if (dialogs != null)
            await dialogs.ShowProblemTraceAsync(trace);
    }

    private void List_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel.OpenProblemTraceCommand.CanExecute(null))
            ViewModel.OpenProblemTraceCommand.Execute(null);
    }
}
