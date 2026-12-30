using System.Collections.Specialized;
using System.ComponentModel;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.PropertyView.Resolver;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Refreshes native choices without writing transient null selections back to the model.
/// The existing annotation contract controls suggestions, masking and parent sources.
/// </summary>
public sealed class PropertySelectionControl : ContentControl
{
    private readonly PropertyEditorDescriptor _editor;
    private ComboBox? _selector;
    private Control? _input;
    private INotifyCollectionChanged? _observedItems;
    private bool _refreshing;
    private bool _attached;
    private bool _suggestion;
    private bool _password;

    public PropertySelectionControl(PropertyEditorDescriptor editor)
    {
        _editor = editor;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Refresh();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        _attached = true;
        _editor.Value.ModelRefreshed += ModelChanged;
        _editor.Value.PropertyChanged += ValueChanged;
        if (_editor.Parent is INotifyPropertyChanged parent && !ReferenceEquals(_editor.Parent, _editor.Target))
            parent.PropertyChanged += ParentChanged;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        _attached = false;
        _editor.Value.ModelRefreshed -= ModelChanged;
        _editor.Value.PropertyChanged -= ValueChanged;
        if (_editor.Parent is INotifyPropertyChanged parent)
            parent.PropertyChanged -= ParentChanged;
        Observe(null);
        base.OnDetachedFromVisualTree(args);
    }

    private void ParentChanged(object? sender, PropertyChangedEventArgs args) => ModelChanged(sender, EventArgs.Empty);
    private void ItemsChanged(object? sender, NotifyCollectionChangedEventArgs args) => ModelChanged(sender, EventArgs.Empty);

    private void ModelChanged(object? sender, EventArgs args)
    {
        if (Dispatcher.UIThread.CheckAccess())
            Refresh();
        else
            Dispatcher.UIThread.Post(() => { if (_attached) Refresh(); });
    }

    private void ValueChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(_editor.Value.Value))
        {
            var combo = _editor.Property.GetCustomAttribute<FlowBloxComboBoxAttribute>() ?? new FlowBloxComboBoxAttribute();
            if (ResolveSuggestion(combo) != _suggestion)
                Refresh();
            else
                SelectCurrentValue();
        }
    }

    private void Observe(INotifyCollectionChanged? items)
    {
        if (ReferenceEquals(items, _observedItems))
            return;
        if (_observedItems != null)
            _observedItems.CollectionChanged -= ItemsChanged;
        _observedItems = items;
        if (_observedItems != null)
            _observedItems.CollectionChanged += ItemsChanged;
    }

    private T Resolve<T>(string? methodName, T fallback)
    {
        if (string.IsNullOrWhiteSpace(methodName))
            return fallback;
        var method = SelectionMethodResolver.ResolveSelectionFilterMethodFromTargetOrParent(_editor.Target, _editor.Parent, methodName);
        if (method?.Method.GetParameters().Length != 0 || method.Method.Invoke(method.InvocationTarget, null) is not T value)
            throw new InvalidOperationException($"Selection configuration method '{methodName}' must return {typeof(T).Name} without parameters.");
        return value;
    }

    private void Refresh()
    {
        if (_editor.IsDisposed)
            return;
        var combo = _editor.Property.GetCustomAttribute<FlowBloxComboBoxAttribute>() ?? new FlowBloxComboBoxAttribute();
        var text = _editor.Property.GetCustomAttribute<FlowBloxTextBoxAttribute>();
        var suggestion = ResolveSuggestion(combo);
        var password = Resolve(text?.IsPasswordMethod, text?.IsPassword == true);
        if (_selector == null || suggestion != _suggestion || password != _password)
        {
            _suggestion = suggestion;
            _password = password;
            BuildEditor();
        }
        var source = _editor.Property.GetFlowBloxItemsSourceAttribute();
        var resolution = SelectionMethodResolver.ResolveSelectionFilterMethodFromTargetOrParent(_editor.Target, _editor.Parent, source.Method);
        Observe(_attached ? resolution?.Method.Invoke(resolution.InvocationTarget, null) as INotifyCollectionChanged : null);
        var choices = ComboBoxControlFactory.ResolveItems(_editor);
        if (!_suggestion && !_password && choices.Any(choice => !string.IsNullOrWhiteSpace(choice.Group)))
        {
            if (Content is not EnumerationControlFactory)
                Content = new EnumerationControlFactory(_editor, choices);
            return;
        }
        _refreshing = true;
        try
        {
            _selector!.ItemsSource = choices;
            _selector.IsEnabled = !_editor.IsReadOnly;
            _selector.IsVisible = !_password && (!_suggestion || choices.Any(choice => choice.Value != null));
            _selector.SelectedItem = _selector.ItemsSource.Cast<PropertySelectionItem>().FirstOrDefault(item => Equals(item.Value, _editor.Value.Value));
            if (_input is TextBox textBox)
                ScalarControlFactory.ApplyTextSettings(textBox, _editor, text, _password);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void BuildEditor()
    {
        _selector = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        _selector.SelectionChanged += SelectionChanged;
        _input = null;
        if (_suggestion || _password)
        {
            _input = ScalarControlFactory.CreateText(_editor, _password);
            var panel = new StackPanel { Spacing = 4 };
            panel.Children.Add(_selector);
            panel.Children.Add(_input);
            Content = panel;
        }
        else
            Content = _selector;
    }

    private bool ResolveSuggestion(FlowBloxComboBoxAttribute combo)
    {
        if (!FlowBlox.Core.Util.PropertyTypeHelper.IsSimpleType(_editor.Property.PropertyType))
            return false;
        return Resolve(combo.DropDownModeMethod, combo.DropDownMode) == DropDownMode.Suggestion
            || _editor.Property.PropertyType == typeof(string) && FieldElement.IsFullyQualifiedName(_editor.Value.Text);
    }

    private void SelectCurrentValue()
    {
        if (_selector == null)
            return;
        _refreshing = true;
        try
        {
            _selector.SelectedItem = _selector.ItemsSource?.Cast<PropertySelectionItem>()
                .FirstOrDefault(item => Equals(item.Value, _editor.Value.Value));
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void SelectionChanged(object? sender, SelectionChangedEventArgs args)
    {
        if (!_refreshing && !_editor.IsReadOnly && _selector?.SelectedItem is PropertySelectionItem selected)
            _editor.Value.Value = selected.Value;
    }
}
