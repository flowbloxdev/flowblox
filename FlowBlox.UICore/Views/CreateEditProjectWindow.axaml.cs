using Avalonia.Controls;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class CreateEditProjectWindow : Window
{
    public CreateEditProjectWindow(FlowBloxProject project, bool isEditing = false)
    {
        InitializeComponent();
        ViewModel = new CreateEditProjectViewModel(project, isEditing, result => Close(result));
        DataContext = ViewModel;
        Activated += (_, _) => ViewModel.RefreshDirectories();
        Opened += (_, _) => ProjectNameInput.Focus();
    }

    public CreateEditProjectViewModel ViewModel { get; }
}
