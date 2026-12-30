using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using NativeProperties = FlowBlox.UICore.Avalonia.Views.PropertyView;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Preserves nested working-copy Apply, host commit and discard confirmation beside a native list.
/// </summary>
public sealed class ListViewSplitModeFactory : Grid, IPropertyViewNestedTransaction
{
    private readonly PropertyEditorDescriptor _editor;
    private readonly CollectionControlFactory _list;
    private readonly PropertyViewModel _details = new();
    private readonly NativeProperties _detailView;
    private readonly Controls.EmptyState _empty;
    private readonly Button _apply;
    private readonly Button _applyUnverified;
    private object? _selected;
    private bool _restoring;
    private bool _changing;

    public ListViewSplitModeFactory(PropertyEditorDescriptor editor)
    {
        _editor = editor;
        editor.State.NestedTransaction = this;
        ColumnDefinitions = new("3*,Auto,7*");
        _list = new CollectionControlFactory(editor) { PrepareMutation = ConfirmAndCloseAsync };
        Children.Add(_list);
        var splitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Width = 5 };
        SetColumn(splitter, 1);
        Children.Add(splitter);
        var details = new Grid { RowDefinitions = new("*,Auto") };
        SetColumn(details, 2);
        Children.Add(details);
        _detailView = new NativeProperties { DataContext = _details, IsVisible = false };
        details.Children.Add(_detailView);
        _empty = new Controls.EmptyState { Text = PropertySplitTexts.Get("NoElementSelectedText"), Margin = new Thickness(12) };
        details.Children.Add(_empty);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 6 };
        SetRow(actions, 1);
        details.Children.Add(actions);
        _applyUnverified = CreateApplyButton(true);
        _apply = CreateApplyButton(false);
        actions.Children.Add(_applyUnverified);
        actions.Children.Add(_apply);
        _details.PropertyChanged += DetailChanged;
        _list.SelectionCommitted += SelectionChanged;
        _editor.OperationStateChanged += OperationChanged;
        UpdateButtons();
    }

    public bool HasPendingChanges => _details.HasActiveTransaction && _details.IsDirty;
    public PropertyViewModel DetailViewModel => _details;

    private Button CreateApplyButton(bool unverified)
    {
        var label = PropertyWindowTexts.Get(unverified ? "ApplyWithoutVerification" : "Apply");
        var button = new PropertyOperationButton(_editor, unverified ? "ApplyUnverified" : "Apply", label,
            () => ApplyDetailsAsync(unverified), () => HasPendingChanges && !_editor.IsReadOnly && !_changing)
        {
            Name = unverified ? "ApplyDetailUnverifiedButton" : "ApplyDetailButton",
            Content = label,
            MinWidth = 112
        };
        button.Classes.Add("dialog-action");
        button.Classes.Add(unverified ? "apply-unverified" : "apply");
        return button;
    }

    private async Task ApplyDetailsAsync(bool unverified)
    {
        if (await _details.SaveAsync(unverified) && !_editor.IsDisposed && _selected != null)
        {
            _editor.ReportChange();
            _details.Open(_selected, parent: _editor.Target, deepCopy: true, nestedTransaction: true);
            _details.IsDirty = false;
            _editor.Collection.Refresh();
        }
        UpdateButtons();
    }

    private async void SelectionChanged(object? sender, EventArgs args)
    {
        if (_restoring || _changing)
            return;
        _changing = true;
        var requested = _list.ItemsGrid.SelectedItem;
        try
        {
            if (!await ConfirmAndCloseAsync())
            {
                RestoreSelection();
                return;
            }
            _selected = requested;
            if (requested != null && _editor.Collection.Items.Contains(requested) && !_editor.IsDisposed)
            {
                _details.Open(requested, readOnly: _editor.IsReadOnly, parent: _editor.Target, deepCopy: true, nestedTransaction: true);
                _details.IsDirty = false;
                _detailView.IsVisible = true;
                _empty.IsVisible = false;
            }
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Native split property selection failed.", exception);
            Cancel();
            if (!_editor.IsDisposed)
                await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()
                    .ShowMessageBoxAsync(exception.Message, PropertyViewTexts.Get("ResolveTabsFailed_Title"), FlowBloxMessageBoxTypes.Error);
        }
        finally
        {
            _changing = false;
            UpdateButtons();
        }
    }

    private async Task<bool> ConfirmAndCloseAsync()
    {
        if (HasPendingChanges)
        {
            var result = await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
                PropertySplitTexts.Get("DiscardChangesMessage"), PropertySplitTexts.Get("DiscardChangesTitle"),
                PropertySplitTexts.Get("DiscardChangesButton"), PropertySplitTexts.Get("ContinueEditingButton"), FlowBloxMessageBoxDialogResult.No);
            if (result != FlowBloxMessageBoxDialogResult.Yes)
                return false;
        }
        _details.Cancel(keepComponent: true);
        _details.IsDirty = false;
        _detailView.IsVisible = false;
        _empty.IsVisible = true;
        return !_editor.IsDisposed;
    }

    private void RestoreSelection()
    {
        _restoring = true;
        try
        {
            _list.ItemsGrid.SelectedItem = _selected;
            _editor.Collection.SelectedItem = _selected;
            _editor.Collection.SelectedItems = _selected == null ? [] : new[] { _selected };
        }
        finally
        {
            _restoring = false;
        }
    }

    private void DetailChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(PropertyViewModel.IsDirty))
        {
            if (HasPendingChanges)
                _editor.ReportChange();
            UpdateButtons();
        }
    }

    private void OperationChanged(object? sender, EventArgs args) => UpdateButtons();

    private void UpdateButtons()
    {
        var enabled = HasPendingChanges && !_editor.IsReadOnly && !_editor.IsBusy && !_changing;
        _apply.IsEnabled = enabled;
        _applyUnverified.IsEnabled = enabled;
    }

    public async Task<bool> PrepareHostCommitAsync(bool withoutVerification)
    {
        if (!_details.HasActiveTransaction)
            return true;
        if (!HasPendingChanges)
        {
            _details.Cancel();
            return true;
        }
        var success = await _details.SaveAsync(withoutVerification);
        if (success)
            _details.IsDirty = false;
        return success;
    }

    public void Cancel()
    {
        _details.Cancel(keepComponent: true);
        _details.IsDirty = false;
        _selected = null;
        RestoreSelection();
        _detailView.IsVisible = false;
        _empty.IsVisible = true;
        UpdateButtons();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        Cancel();
        _details.PropertyChanged -= DetailChanged;
        _details.Dispose();
        _editor.OperationStateChanged -= OperationChanged;
        if (ReferenceEquals(_editor.State.NestedTransaction, this))
            _editor.State.NestedTransaction = null!;
        base.OnDetachedFromVisualTree(args);
    }
}
