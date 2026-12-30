using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.ViewModels;
using MahApps.Metro.Controls;

namespace FlowBlox.UICore.Views
{
    /// <summary>
    /// Interaktionslogik für CreateOrUpdatePSProjectWindow.xaml
    /// </summary>
    public partial class CreateOrUpdatePSProjectWindow : MetroWindow
    {
        public CreateOrUpdatePSProjectWindow(
            FlowBloxProject project,
            Action<FlowBloxProject> prepareProjectForSave = null,
            Action<FlowBloxProject> restoreProjectAfterSaveAttempt = null)
        {
            InitializeComponent();
            DataContext = new CreateOrUpdatePSProjectViewModel(
                result => DialogResult = result,
                project,
                prepareProjectForSave,
                restoreProjectAfterSaveAttempt);
        }
    }
}
