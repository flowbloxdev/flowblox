using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Attributes.FlowBlox.Core.Attributes;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Shares native file, folder, field and snippet actions across scalar editors.
/// </summary>
public sealed class PropertyEditorActions : Grid
{
    private readonly PropertyEditorDescriptor _editor;
    private readonly Control _input;
    private readonly StackPanel _selectedField;
    private readonly TextBlock _fieldName;
    private readonly List<PropertyOperationButton> _buttons = [];
    private Button? _unlink;

    public PropertyEditorActions(Control input, PropertyEditorDescriptor editor)
    {
        _input = input;
        _editor = editor;
        ColumnDefinitions = new ColumnDefinitions("*,Auto");
        var valueHost = new Grid();
        valueHost.Children.Add(input);
        _fieldName = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        _selectedField = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        _selectedField.Children.Add(ActionImage.Create("FlowBlox.Image.SelectedField"));
        _selectedField.Children.Add(_fieldName);
        valueHost.Children.Add(_selectedField);
        Children.Add(valueHost);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(4, 0, 0, 0) };
        SetColumn(buttons, 1);
        Children.Add(buttons);

        var flags = editor.UI.SelectionButtons;
        if (editor.Property.PropertyType == typeof(string) && flags.HasFlag(UISelectionButtons.FL))
            AddButton(buttons, "SelectFile", "EnableFileSelection_Tooltip", () => PickPathAsync(false));
        if (editor.Property.PropertyType == typeof(string) && flags.HasFlag(UISelectionButtons.DI))
            AddButton(buttons, "Folder", "EnableFolderSelection_Tooltip", () => PickPathAsync(true));
        if (FlowBloxFieldSelection.Supports(editor.Property))
        {
            AddButton(buttons, "FieldSelection", "EnableFieldSelection_Tooltip", SelectFieldAsync);
            if (FlowBloxFieldSelection.SupportsScalar(editor.Property.PropertyType) && editor.Target is FlowBloxReactiveObject)
                _unlink = AddButton(buttons, "Unlink", "Unlink", UnlinkAsync);
        }
        if (!string.IsNullOrWhiteSpace(editor.UI.ToolboxCategory) && editor.Property.PropertyType == typeof(string))
            AddButton(buttons, "Toolbox", "EnableToolbox_Tooltip", SelectToolboxAsync);
        buttons.IsVisible = _buttons.Count > 0;
        Refresh();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        _editor.Value.ModelRefreshed += OnModelRefreshed;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        _editor.Value.ModelRefreshed -= OnModelRefreshed;
        base.OnDetachedFromVisualTree(args);
    }

    private void OnModelRefreshed(object? sender, EventArgs args) => Refresh();

    private void Refresh()
    {
        var name = FlowBloxFieldSelection.SupportsScalar(_editor.Property.PropertyType)
            && _editor.Target is FlowBloxReactiveObject reactiveTarget
            ? reactiveTarget.GetPropertySelectedFieldName(_editor.Property.Name)
            : null;
        _selectedField.IsVisible = !string.IsNullOrWhiteSpace(name);
        _fieldName.Text = name;
        _input.IsVisible = !_selectedField.IsVisible;
        foreach (var button in _buttons)
            button.Refresh();
        if (_unlink != null)
            _unlink.IsEnabled = !_editor.IsBusy && !_editor.IsReadOnly && _selectedField.IsVisible;
    }

    private Button AddButton(StackPanel panel, string image, string tooltip, Func<Task> action)
    {
        var button = new PropertyOperationButton(_editor, image,
            tooltip == "Unlink" ? PropertyScalarTexts.Get(tooltip) : PropertyEditorTexts.Get(tooltip), action,
            () => !_editor.IsReadOnly && (image != "Unlink" || _selectedField.IsVisible));
        panel.Children.Add(button);
        _buttons.Add(button);
        return button;
    }

    private IPropertyTextEditor GetTextEditor()
    {
        if (_input is IPropertyTextEditor editor)
            return editor;
        var code = _input.GetVisualDescendants().OfType<IPropertyTextEditor>().FirstOrDefault();
        if (code != null)
            return code;
        var textBox = _input as TextBox ?? _input.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
        if (textBox?.PasswordChar != null && textBox.PasswordChar != '\0')
            return new PropertyValueTextEditor(_editor.Value, _input);
        return textBox != null ? new PropertyTextEditor(textBox) : new PropertyValueTextEditor(_editor.Value, _input);
    }

    private async Task SelectFieldAsync()
    {
        var dialogs = FlowBloxServiceLocator.Instance.GetService<IPropertyEditorDialogs>();
        var text = _editor.Property.PropertyType == typeof(string) ? GetTextEditor() : null;
        if (await dialogs.SelectFieldAsync(_editor.Target, _editor.Property, _editor.Parent, text) && !_editor.IsDisposed)
            _editor.ReportChange();
    }

    private async Task SelectToolboxAsync()
    {
        var dialogs = FlowBloxServiceLocator.Instance.GetService<IPropertyEditorDialogs>();
        await dialogs.SelectToolboxAsync(_editor.UI.ToolboxCategory, GetTextEditor());
    }

    private Task UnlinkAsync()
    {
        ((FlowBloxReactiveObject)_editor.Target).SetPropertySelectedField(_editor.Property.Name, null);
        _editor.ReportChange();
        return Task.CompletedTask;
    }

    private async Task PickPathAsync(bool directory)
    {
        var storage = TopLevel.GetTopLevel(this)!.StorageProvider;
        var initial = Shared.Utilities.PropertyPathSelection.ResolveInitialDirectory(_editor.Target,
            _editor.Property.GetCustomAttribute<FlowBloxOpenFromFileSystemAttribute>()!);
        var initialPath = Shared.Utilities.PropertyPathSelection.GetInitialDirectory(_editor.Value.Text, initial);
        var start = string.IsNullOrWhiteSpace(initialPath) ? null : await storage.TryGetFolderFromPathAsync(initialPath);
        string? path;
        if (directory)
        {
            var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false, SuggestedStartLocation = start });
            path = folders.FirstOrDefault()?.TryGetLocalPath();
        }
        else
        {
            var filter = _editor.Property.GetCustomAttribute<FlowBloxUIFileSelectionAttribute>()?.Filter;
            var parts = filter?.Split('|') ?? [];
            var types = new List<FilePickerFileType>();
            for (var index = 0; index + 1 < parts.Length; index += 2)
                types.Add(new FilePickerFileType(parts[index]) { Patterns = parts[index + 1].Split(';') });
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false, FileTypeFilter = types, SuggestedStartLocation = start });
            path = files.FirstOrDefault()?.TryGetLocalPath();
        }
        if (!_editor.IsDisposed && !_editor.IsReadOnly && path != null)
            _editor.Value.Text = Shared.Utilities.PropertyPathSelection.ReplaceKnownPathPrefixes(path);
    }
}
