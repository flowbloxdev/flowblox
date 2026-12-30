using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ManageUserExtensionsWindow : Window
{
    public ManageUserExtensionsWindow(string token, FbUserData user)
    {
        InitializeComponent();
        ViewModel = new ManageUserExtensionsViewModel(
            async () => await StorageFiles.SelectLocalFileAsync(this, Title!, ["*.zip"]) ?? string.Empty,
            (name, content) => StorageFiles.SaveBytesAsync(this, name, content),
            token,
            user);
        DataContext = ViewModel;
        UploadNotes.ItemsSource = Enumerable.Range(1, 7).Select(index =>
            FlowBloxResourceUtil.GetLocalizedString($"VersionView_Expander_Notes_Note{index}", typeof(ManageUserExtensionsTexts)));
        Closing += (_, args) => args.Cancel = ViewModel.IsBusy;
    }

    public ManageUserExtensionsViewModel ViewModel { get; }

    private void BackClick(object? sender, RoutedEventArgs args) => Close();
}
