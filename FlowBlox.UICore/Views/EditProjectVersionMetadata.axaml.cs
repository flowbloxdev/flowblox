using Avalonia.Controls;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class EditProjectVersionMetadataWindow : Window
{
    public EditProjectVersionMetadataWindow(FlowBloxWebApiService service, string token, FbProjectResult project, FbProjectVersionResult version)
    {
        InitializeComponent();
        ViewModel = new EditProjectVersionMetadataViewModel(result => Close(result), service, token, project, version);
        DataContext = ViewModel;
    }

    public EditProjectVersionMetadataViewModel ViewModel { get; }
}
