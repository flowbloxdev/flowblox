using Avalonia.Controls;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class CreateExtensionWindow : Window
{
    public CreateExtensionWindow(string token, Func<Task<string>>? selectLibrary = null)
    {
        InitializeComponent();
        ViewModel = new CreateExtensionViewModel(result => Close(result),
            selectLibrary ?? (async () => await StorageFiles.SelectLocalFileAsync(this, Title!, ["*.dll"]) ?? string.Empty), token);
        DataContext = ViewModel;
    }

    public CreateExtensionViewModel ViewModel { get; }
}
