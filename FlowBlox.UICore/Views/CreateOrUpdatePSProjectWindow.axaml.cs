using Avalonia.Controls;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class CreateOrUpdatePSProjectWindow : Window
{
    private bool _saveCompleted;

    public CreateOrUpdatePSProjectWindow(
        FlowBloxProject project,
        Action<FlowBloxProject>? prepareProjectForSave = null,
        Action<FlowBloxProject>? restoreProjectAfterSaveAttempt = null)
    {
        InitializeComponent();
        ViewModel = new CreateOrUpdatePSProjectViewModel(result =>
        {
            _saveCompleted = result;
            Close(result);
        }, project, prepareProjectForSave, restoreProjectAfterSaveAttempt, deferInitialization: true);
        DataContext = ViewModel;
        Opened += Initialize_Opened;
        Closing += (_, args) => args.Cancel = ViewModel.IsBusy && !_saveCompleted;
    }

    public CreateOrUpdatePSProjectViewModel ViewModel { get; }

    private void Initialize_Opened(object? sender, EventArgs e)
    {
        Opened -= Initialize_Opened;
        ViewModel.Initialize();
    }
}
