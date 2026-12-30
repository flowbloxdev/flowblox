using Avalonia.Controls;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class EditUserPropertiesWindow : Window
{
    public EditUserPropertiesWindow(FlowBloxWebApiService service, string token, FbUserData user)
    {
        InitializeComponent();
        ViewModel = new EditUserPropertiesViewModel(result => Close(result), service, token, user);
        DataContext = ViewModel;
    }

    public EditUserPropertiesViewModel ViewModel { get; }
}
