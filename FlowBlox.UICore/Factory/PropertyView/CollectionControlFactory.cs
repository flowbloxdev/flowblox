using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.Converters;
using FlowBlox.UICore.Avalonia.Controls;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Presents generated list and grid columns using the same native collection model.
/// Each cell template binds an existing descriptor; virtualization never owns the draft.
/// </summary>
public sealed class CollectionControlFactory : Grid
{
    private readonly PropertyEditorDescriptor _editor;
    private readonly PropertyCollectionEditorModel _model;
    private readonly List<PropertyOperationButton> _buttons = [];
    private readonly EmptyState _empty;
    private readonly bool _editable;
    private DataGridCollectionView _view;
    private IList _source;
    private bool _refreshing;

    public CollectionControlFactory(PropertyEditorDescriptor editor)
    {
        _editor = editor;
        _model = editor.Collection;
        _editable = editor.Factory == UIFactory.GridView;
        _source = _model.Items;
        _view = new DataGridCollectionView(_source);
        RowDefinitions = new("Auto,*");
        var settings = (FlowBloxCollectionViewAttribute?)editor.Property.GetCustomAttribute<FlowBloxDataGridAttribute>()
            ?? editor.Property.GetCustomAttribute<FlowBloxListViewAttribute>()!;
        ItemsGrid = new DataGrid
        {
            Name = "Items_" + editor.Property.Name,
            ItemsSource = _view,
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            CanUserSortColumns = !settings.IsMovable,
            SelectionMode = DataGridSelectionMode.Extended,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        AddColumns(settings);
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0, 0, 0, 4) };
        var operations = editor.Property.GetFlowBloxAssociationAttribute().Operations;
        if (operations.HasFlag(UIOperations.Create))
            AddButton(toolbar, "Create", "Buttons_Add", () => MutateAsync(() => _model.CreateAsync(!_editable && !IsSplit)), () => CanStartMutation);
        if (!_editable && operations.HasFlag(UIOperations.Link))
            AddButton(toolbar, "Link", "Buttons_Link", () => MutateAsync(_model.LinkAsync), () => CanStartMutation && !FlowBloxRegistryProvider.IsCurrentlyDetached);
        if (!IsSplit && operations.HasFlag(UIOperations.Edit))
            AddButton(toolbar, "Edit", "Buttons_Edit", _model.EditAsync, () => _model.SelectedItem != null);
        if (operations.HasFlag(UIOperations.Delete))
            AddButton(toolbar, "Delete", "Buttons_Remove", () => MutateAsync(_model.DeleteAsync), () => CanStartMutation && _model.SelectedItems.Count > 0);
        if (!_editable && operations.HasFlag(UIOperations.Unlink))
            AddButton(toolbar, "Unlink", "Buttons_Unlink", () => MutateAsync(_model.UnlinkAsync), () => CanStartMutation && _model.SelectedItem != null && !FlowBloxRegistryProvider.IsCurrentlyDetached);
        if (settings.IsMovable)
        {
            AddButton(toolbar, "MoveUp", "Buttons_MoveUp", () => MutateAsync(() => _model.MoveAsync(-1)), () => CanStartMutation && SelectedIndex > 0);
            AddButton(toolbar, "MoveDown", "Buttons_MoveDown", () => MutateAsync(() => _model.MoveAsync(1)), () => CanStartMutation && SelectedIndex >= 0 && SelectedIndex < _model.Items.Count - 1);
        }
        Children.Add(toolbar);
        var body = new Grid();
        body.Children.Add(ItemsGrid);
        _empty = new EmptyState { Text = PropertyListTexts.Get("NoDataAvailable_Text"), Margin = new Thickness(20), HorizontalAlignment = HorizontalAlignment.Center };
        body.Children.Add(_empty);
        SetRow(body, 1);
        Children.Add(body);
        ItemsGrid.SelectionChanged += (_, _) =>
        {
            if (_refreshing)
                return;
            _model.SelectedItem = ItemsGrid.SelectedItem;
            _model.SelectedItems = ItemsGrid.SelectedItems.Cast<object>().ToArray();
            RefreshButtons();
            SelectionCommitted?.Invoke(this, EventArgs.Empty);
        };
        ItemsGrid.DoubleTapped += async (_, args) =>
        {
            if (IsSplit || _editable || _model.SelectedItem == null || !operations.HasFlag(UIOperations.Edit))
                return;
            args.Handled = true;
            await _model.EditAsync();
        };
        RefreshRows();
    }

    public DataGrid ItemsGrid { get; }
    public event EventHandler? SelectionCommitted;
    public Func<Task<bool>>? PrepareMutation { get; set; }
    private bool IsSplit => _editor.Factory == UIFactory.ListViewSplitMode;
    private bool CanStartMutation => PrepareMutation != null ? !_editor.IsReadOnly : _model.CanMutate;
    private int SelectedIndex => _model.SelectedItem == null ? -1 : _model.Items.IndexOf(_model.SelectedItem);

    private async Task MutateAsync(Func<Task> action)
    {
        if (PrepareMutation == null || await PrepareMutation())
            await action();
    }

    private void AddButton(StackPanel toolbar, string icon, string label, Func<Task> action, Func<bool> enabled)
    {
        var tooltip = icon is "Link" or "Unlink" ? PropertyListOperationTexts.Get(label) : PropertyCollectionTexts.Get(label);
        var button = new PropertyOperationButton(_editor, icon, tooltip, action, enabled);
        toolbar.Children.Add(button);
        _buttons.Add(button);
    }

    private void AddColumns(FlowBloxCollectionViewAttribute settings)
    {
        if (!_editable)
        {
            ItemsGrid.Columns.Add(new DataGridTemplateColumn
            {
                Width = new DataGridLength(32),
                IsReadOnly = true,
                CellTemplate = new FuncDataTemplate<object>((item, _) =>
                {
                    var image = new Image { Width = 16, Height = 16 };
                    image.Bind(Image.SourceProperty, new Binding(nameof(FlowBloxReactiveObject.Icon16)) { Converter = new CoreImageConverter() });
                    return image;
                })
            });
        }
        var all = _model.ItemType.GetProperties().Where(property => property.GetIndexParameters().Length == 0 && property.CanRead).ToArray();
        var properties = settings.ColumnMemberNames.Length > 0
            ? settings.ColumnMemberNames.Select(name => all.FirstOrDefault(property => property.Name == name)).OfType<PropertyInfo>()
            : _editable ? all.Where(property => property.GetFlowBloxUIAttribute().Visible).OrderBy(property => property.GetCustomAttribute<DisplayAttribute>()?.GetOrder() ?? 0)
            : Enumerable.Empty<PropertyInfo>();
        foreach (var property in properties)
        {
            var display = property.GetCustomAttribute<DisplayAttribute>();
            if (display == null)
                continue;
            var column = new DataGridTemplateColumn
            {
                Header = FlowBloxResourceUtil.GetDisplayName(display, false) ?? property.Name,
                SortMemberPath = property.Name,
                IsReadOnly = !_editable || _editor.IsReadOnly || property.GetFlowBloxUIAttribute().ReadOnly || !property.CanWrite,
                MinWidth = 100,
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                CellTemplate = new FuncDataTemplate<object>((item, _) => CreateCell(property), supportsRecycling: true)
            };
            ItemsGrid.Columns.Add(column);
        }
    }

    private Control CreateCell(PropertyInfo property)
    {
        if (_editable && (ScalarControlFactory.Supports(property.PropertyType) || property.GetFlowBloxUIFactory() is UIFactory.ComboBox or UIFactory.Association))
        {
            return new PropertyGridCell(_model, property);
        }
        if (property.GetCustomAttribute<FlowBloxImageColumnAttribute>() is FlowBloxImageColumnAttribute imageSettings)
        {
            var image = new Image { Width = imageSettings.IconSize, Height = imageSettings.IconSize, Opacity = imageSettings.Opacity };
            image.Bind(Image.SourceProperty, new Binding(property.Name) { Converter = new CoreImageConverter() });
            if (imageSettings.ShowToolTip && !string.IsNullOrWhiteSpace(imageSettings.ToolTipMemberName))
                image.Bind(ToolTip.TipProperty, new Binding(imageSettings.ToolTipMemberName));
            return image;
        }
        var text = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        text.Bind(TextBlock.TextProperty, new Binding(property.Name) { Converter = new EnumDisplayNameConverter() });
        return text;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        _model.ItemsChanged += ModelChanged;
        RefreshRows();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        _model.ItemsChanged -= ModelChanged;
        base.OnDetachedFromVisualTree(args);
    }

    private void ModelChanged(object? sender, EventArgs args) => RefreshRows();

    private void RefreshRows()
    {
        var previous = ItemsGrid.SelectedItem;
        _refreshing = true;
        try
        {
            if (!ReferenceEquals(_source, _model.Items))
            {
                _source = _model.Items;
                _view = new DataGridCollectionView(_source);
                ItemsGrid.ItemsSource = _view;
            }
            else
                _view.Refresh();
            ItemsGrid.SelectedItem = _model.SelectedItem;
            _empty.IsVisible = _model.Items.Count == 0;
        }
        finally
        {
            _refreshing = false;
        }
        RefreshButtons();
        if (!ReferenceEquals(previous, ItemsGrid.SelectedItem))
            SelectionCommitted?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshButtons()
    {
        foreach (var button in _buttons)
            button.Refresh();
    }
}
