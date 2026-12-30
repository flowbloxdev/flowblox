using Avalonia.Controls;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class CreateProjectVersionWindow : Window
{
    public CreateProjectVersionWindow(FlowBloxWebApiService service, string token, FbProjectResult project)
    {
        InitializeComponent();
        ViewModel = new CreateProjectVersionViewModel((result, version) =>
        {
            Tag = version;
            Close(result);
        }, service, token, project);
        DataContext = ViewModel;
    }

    public CreateProjectVersionViewModel ViewModel { get; }
}
