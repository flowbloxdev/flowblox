using Avalonia.Controls;
using Avalonia.Input;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.ViewModels;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ExtensionsWindow : Window
{
    public ExtensionsWindow(
        Action<string> restart,
        FlowBloxProject? project = null,
        Action<FlowBloxProject>? prepare = null,
        Action<FlowBloxProject>? restore = null,
        bool loadRemoteData = true,
        Func<Task<string>>? selectLibrary = null)
    {
        InitializeComponent();
        ViewModel = new ExtensionsViewModel(this, restart, project, prepare, restore, loadRemoteData, selectLibrary);
        DataContext = ViewModel;
        Hints.ItemsSource = new[] { "Hint_Storage", "Hint_Online", "Hint_OfflineFirst", "Hint_PublishWorkflow" }
            .Select(key => FlowBloxResourceUtil.GetLocalizedString(key, typeof(ExtensionTexts)));
        Closed += (_, _) => ViewModel.Dispose();
    }

    public ExtensionsViewModel ViewModel { get; }

    private void SearchKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key != Key.Enter || !ViewModel.SearchCommand.CanExecute(null))
            return;
        ViewModel.SearchCommand.Execute(null);
        args.Handled = true;
    }
}
