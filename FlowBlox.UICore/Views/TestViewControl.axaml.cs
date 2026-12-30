using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.ViewModels.TestView;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class TestViewControl : UserControl, IDisposable
{
    public TestViewModel ViewModel { get; private set; } = null!;

    public TestViewControl()
    {
        InitializeComponent();
    }

    public TestViewControl(Action<string> openFile, ITestDefinitionDialogs dialogs, Action<Action> dispatch) : this()
    {
        ViewModel = new TestViewModel(openFile, dispatch, dialogs);
        DataContext = ViewModel;
        TestCasesListView.ContextMenu!.DataContext = ViewModel;
    }

    private void List_SelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        ViewModel?.UpdateSelection(TestCasesListView.SelectedItems.Cast<TestCaseEntryViewModel>());

    private void List_DoubleTapped(object? sender, TappedEventArgs e)
    {
        var row = (e.Source as Control)?.GetSelfAndVisualAncestors().OfType<DataGridRow>().FirstOrDefault();
        if (row != null && ViewModel.EditCommand.CanExecute(null))
            ViewModel.EditCommand.Execute(null);
    }

    private void List_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.A || !e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;

        TestCasesListView.SelectAll();
        e.Handled = true;
    }

    public void Dispose() => ViewModel?.Dispose();
}
