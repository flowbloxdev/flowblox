using Avalonia.Controls;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class EditProjectMetadataWindow : Window
{
    public EditProjectMetadataWindow(FlowBloxWebApiService service, string token, FbProjectResult project)
    {
        InitializeComponent();
        ViewModel = new EditProjectMetadataViewModel(result => Close(result), service, token, project);
        DataContext = ViewModel;
    }

    public EditProjectMetadataViewModel ViewModel { get; }
}
