using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FlowBlox.Core;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Resolver;
using NativeResolver = FlowBlox.UICore.Avalonia.Resolver.PropertyControlResolver;

namespace FlowBlox.UICore.Avalonia.Views.ProjectExecution;

/// <summary>
/// Retains serialized-list editing and paste distribution using the shared field presentation rules.
/// </summary>
internal sealed class FieldListEditor : StackPanel, IDisposable
{
    private readonly FieldElement _field;
    private readonly Window _window;
    private readonly Func<FieldElement, Control, Control> _decorate;
    private readonly StackPanel _rows = new();
    private readonly List<FieldElement> _entries = [];
    private readonly Dictionary<FieldElement, List<IDisposable>> _lifetimes = new();
    private bool _publishing;
    private bool _refreshPending;
    private bool _disposed;

    public FieldListEditor(FieldElement field, Window window, Func<FieldElement, Control, Control> decorate)
    {
        _field = field;
        _window = window;
        _decorate = decorate;
        Children.Add(_rows);
        var add = new Button { Classes = { "icon-action" }, Content = ActionImage.Create("FlowBlox.Image.AddObject", 14) };
        var label = FlowBloxResourceUtil.GetLocalizedString("FieldElement_AddListItem", typeof(FlowBloxTexts));
        ToolTip.SetTip(add, label);
        AutomationProperties.SetName(add, label);
        add.Click += (_, _) =>
        {
            AddEntry(string.Empty);
            Publish();
            Dispatcher.UIThread.Post(() => _rows.Children.Last().GetVisualDescendants().OfType<TextBox>().FirstOrDefault()?.Focus());
        };
        Children.Add(add);
        field.PropertyChanged += OnFieldChanged;
        ReadValue();
    }

    private void OnFieldChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (_disposed || _publishing || _refreshPending || (!string.IsNullOrEmpty(args.PropertyName)
            && args.PropertyName != nameof(FieldElement.StringValue)
            && args.PropertyName != nameof(FieldElement.DefaultValue)
            && args.PropertyName != nameof(FieldElement.ListSeparator)))
            return;

        _refreshPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _refreshPending = false;
            if (!_disposed)
                ReadValue();
        }, DispatcherPriority.DataBind);
    }

    private void ReadValue()
    {
        foreach (var entry in _entries.ToArray())
            ReleaseEntry(entry);
        _entries.Clear();
        _rows.Children.Clear();
        foreach (var value in FieldListPresentation.Split(_field.StringValue, _field.ListSeparator))
            AddEntry(value);
    }

    private void AddEntry(string value)
    {
        var entry = new FieldElement(FieldTypes.Text)
        {
            UserField = true,
            UserFieldType = UserFieldTypes.Input,
            DisplayMode = FieldDisplayMode.Multiline,
            SyntaxHighlighting = _field.SyntaxHighlighting,
            LoVType = _field.LoVType,
            ListOfValues = _field.ListOfValues,
            StringValue = value
        };
        _entries.Add(entry);
        var resolver = new NativeResolver(_window);
        var context = new PropertyControlBindingContext(entry);
        _lifetimes.Add(entry, [resolver, context]);
        var model = resolver.Resolve(typeof(FieldElement).GetProperty(nameof(FieldElement.StringValue)), entry, false, null, context);
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var remove = new Button { Classes = { "icon-action" }, Content = ActionImage.Create("FlowBlox.Image.Remove", 14) };
        var label = FlowBloxResourceUtil.GetLocalizedString("FieldElement_RemoveListItem", typeof(FlowBloxTexts));
        ToolTip.SetTip(remove, label);
        AutomationProperties.SetName(remove, label);
        DockPanel.SetDock(remove, Dock.Right);
        remove.Click += (_, _) =>
        {
            ReleaseEntry(entry);
            _entries.Remove(entry);
            _rows.Children.Remove(row);
            if (_entries.Count == 0)
                AddEntry(string.Empty);
            Publish();
        };
        row.Children.Add(remove);
        row.Children.Add(_decorate(entry, new PropertyEditorHost((PropertyEditorDescriptor)model.Control)));
        _rows.Children.Add(row);
        entry.PropertyChanged += OnEntryChanged;
    }

    private void OnEntryChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (_disposed || _publishing || args.PropertyName != nameof(FieldElement.StringValue))
            return;

        var entry = (FieldElement)sender!;
        if (FieldListPresentation.Split(entry.StringValue, _field.ListSeparator).Length == 1)
            Publish();
        else
            Dispatcher.UIThread.Post(() => Distribute(entry), DispatcherPriority.DataBind);
    }

    private void Distribute(FieldElement entry)
    {
        var index = _entries.IndexOf(entry);
        if (_disposed || index < 0)
            return;

        var values = _entries.Select(item => item.StringValue ?? string.Empty).ToList();
        FieldListPresentation.Apply(values, index, entry.StringValue, _field.ListSeparator);
        _publishing = true;
        try
        {
            for (var row = index; row < values.Count; row++)
            {
                if (row < _entries.Count)
                {
                    _entries[row].StringValue = values[row];
                    FlowBloxComponentHelper.RaisePropertyChanged(_entries[row], nameof(FieldElement.StringValue));
                }
                else
                    AddEntry(values[row]);
            }
        }
        finally
        {
            _publishing = false;
        }
        Publish();
    }

    private void Publish()
    {
        var value = string.Join(FieldListPresentation.ResolveSeparator(_field.ListSeparator), _entries.Select(entry => entry.StringValue ?? string.Empty));
        _publishing = true;
        try
        {
            _field.StringValue = value;
            FlowBloxComponentHelper.RaisePropertyChanged(_field, nameof(FieldElement.StringValue));
        }
        finally
        {
            _publishing = false;
        }
        if (_field.StringValue != value)
            OnFieldChanged(_field, new PropertyChangedEventArgs(nameof(FieldElement.StringValue)));
    }

    private void ReleaseEntry(FieldElement entry)
    {
        entry.PropertyChanged -= OnEntryChanged;
        foreach (var lifetime in _lifetimes[entry])
            lifetime.Dispose();
        _lifetimes.Remove(entry);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _field.PropertyChanged -= OnFieldChanged;
        foreach (var entry in _entries)
            ReleaseEntry(entry);
        _entries.Clear();
    }
}
