using Avalonia.Controls;
using FlowBlox.Core.TaskManagement;
using FlowBlox.UICore.Avalonia.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class FlowBloxTaskManagementWindow : Window
{
    public FlowBloxTaskManagementWindow(ITaskManagementService? service = null, Func<Task<string>>? selectProject = null)
    {
        InitializeComponent();
        ViewModel = new FlowBloxTaskManagementViewModel(this, service, selectProject);
        DataContext = ViewModel;
        Opened += (_, _) => ViewModel.Initialize();
        Closing += (_, args) => args.Cancel = ViewModel.IsBusy;
        Closed += (_, _) => ViewModel.Dispose();
    }

    public FlowBloxTaskManagementViewModel ViewModel { get; }
}
