using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.ViewModels.FieldView;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class FieldViewControl : UserControl, IDisposable
{
    private readonly HashSet<FieldEntryViewModel> _subscribedRows = new();
    public FieldViewModel ViewModel { get; private set; } = null!;

    public FieldViewControl()
    {
        InitializeComponent();
    }

    public FieldViewControl(Func<string, Task> copy, Action<FieldElement> open, Action<Action> dispatch) : this()
    {
        ViewModel = new FieldViewModel(copy, open, dispatch);
        DataContext = ViewModel;
        FieldListView.ContextMenu!.DataContext = ViewModel;
        ViewModel.Fields.CollectionChanged += Fields_CollectionChanged;
        SynchronizeRows();
    }

    private void Fields_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) =>
        SynchronizeRows();

    private void SynchronizeRows()
    {
        foreach (var removed in _subscribedRows.Except(ViewModel.Fields).ToArray())
        {
            removed.PropertyChanged -= Row_PropertyChanged;
            _subscribedRows.Remove(removed);
        }

        foreach (var row in ViewModel.Fields)
        {
            if (_subscribedRows.Add(row))
                row.PropertyChanged += Row_PropertyChanged;

            if (row.IsAutoSelected && !FieldListView.SelectedItems.Contains(row))
                FieldListView.SelectedItems.Add(row);
        }
    }

    private void Row_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FieldEntryViewModel.IsAutoSelected) || sender is not FieldEntryViewModel row)
            return;

        if (row.IsAutoSelected && !FieldListView.SelectedItems.Contains(row))
            FieldListView.SelectedItems.Add(row);
        else if (!row.IsAutoSelected)
            FieldListView.SelectedItems.Remove(row);
    }

    private void List_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        foreach (var row in e.RemovedItems.OfType<FieldEntryViewModel>())
            row.IsAutoSelected = false;

        foreach (var row in e.AddedItems.OfType<FieldEntryViewModel>())
            row.IsAutoSelected = true;

        ViewModel?.UpdateSelection(FieldListView.SelectedItems.Cast<FieldEntryViewModel>());
    }

    private void List_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel.OpenFieldValueCommand.CanExecute(null))
            ViewModel.OpenFieldValueCommand.Execute(null);
    }

    private void Filter_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        ViewModel.FilterText = string.Empty;
        e.Handled = true;
    }

    public void Dispose()
    {
        ViewModel.Fields.CollectionChanged -= Fields_CollectionChanged;
        foreach (var row in _subscribedRows)
            row.PropertyChanged -= Row_PropertyChanged;

        _subscribedRows.Clear();
        ViewModel.Dispose();
    }
}
