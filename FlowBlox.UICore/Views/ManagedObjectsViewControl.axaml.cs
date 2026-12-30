using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Data;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ManagedObjectsViewControl : UserControl, IDisposable
{
    public ManagedObjectsViewModel ViewModel { get; private set; } = null!;

    public ManagedObjectsViewControl()
    {
        InitializeComponent();
    }

    public ManagedObjectsViewControl(IManagedObjectDialogs dialogs, Action<Action> dispatch) : this()
    {
        ViewModel = new ManagedObjectsViewModel(dialogs, dispatch);
        DataContext = ViewModel;
        ManagedObjectsListView.ContextMenu!.DataContext = ViewModel;
        ActionsDropDownButton.Flyout!.Bind(MenuFlyout.ItemsSourceProperty,
            new Binding(nameof(ManagedObjectsViewModel.SelectedEntryActions)) { Source = ViewModel });
    }

    private void List_DoubleTapped(object? sender, TappedEventArgs e)
    {
        var row = (e.Source as Control)?.GetSelfAndVisualAncestors().OfType<DataGridRow>().FirstOrDefault();
        if (row != null && ViewModel.EditCommand.CanExecute(null))
            ViewModel.EditCommand.Execute(null);
    }

    public void Dispose() => ViewModel?.Dispose();
}
