using Avalonia.Controls;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class CreateExtensionVersionWindow : Window
{
    public CreateExtensionVersionWindow(string token, FbExtensionResult extension, Func<Task<string>>? selectLibrary = null)
    {
        InitializeComponent();
        ViewModel = new CreateExtensionVersionViewModel(result => Close(result),
            selectLibrary ?? (async () => await StorageFiles.SelectLocalFileAsync(this, Title!, ["*.dll"]) ?? string.Empty), token, extension);
        DataContext = ViewModel;
    }

    public CreateExtensionVersionViewModel ViewModel { get; }
}
