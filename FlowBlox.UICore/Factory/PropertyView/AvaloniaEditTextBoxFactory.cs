using System.ComponentModel;
using System.Reflection;
using System.Xml;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Highlighting.Xshd;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Util.Fields;
using FlowBlox.UICore.Avalonia.Factory.PropertyView.Colorizer;
using FlowBlox.UICore.Avalonia.Rendering;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Shared.Interfaces;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Ports the original code-editor behavior to AvaloniaEdit, including guarded model refresh,
/// dynamic XSHD definitions, registered fields and default-value presentation.
/// </summary>
public sealed class AvaloniaEditTextBoxFactory : TextEditor, IPropertyTextEditor
{
    private readonly PropertyEditorDescriptor _editor;
    private readonly FlowBloxTextBoxAttribute _settings;
    private readonly PropertyInfo? _highlightingMember;
    private readonly PropertyInfo? _defaultMember;
    private bool _updating;
    private bool _attached;
    private string? _highlighting;
    private bool _multiline;
    private long _editVersion;
    private bool _settingsInitialized;

    protected override Type StyleKeyOverride => typeof(TextEditor);

    public AvaloniaEditTextBoxFactory(PropertyEditorDescriptor editor, FlowBloxTextBoxAttribute settings)
    {
        _editor = editor;
        _settings = settings;
        _highlightingMember = ResolveMember(settings.SyntaxHighlightingMember);
        _defaultMember = ResolveMember(settings.DefaultValueMember);
        Classes.Add("property-editor");
        Text = editor.Property.GetValue(editor.Target) as string ?? string.Empty;
        TextArea.TextView.LineTransformers.Add(new RegexColorizer(new FieldRegexResolver().ResolveFieldRegex(), Brush.Parse("#7F00FF")));
        if (_defaultMember != null)
            TextArea.TextView.LineTransformers.Add(new DefaultValueColorizer(() => _defaultMember.GetValue(editor.Target) as string));
        TextArea.TextView.BackgroundRenderers.Add(new SoftWrapContinuationRenderer(this));
        Options.WordWrapIndentation = 12;
        RefreshSettings();
        TextChanged += UserTextChanged;
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    private PropertyInfo? ResolveMember(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        return _editor.Target.GetType().GetProperty(name)
            ?? throw new InvalidOperationException($"Editor member '{name}' was not found on '{_editor.Target.GetType().FullName}'.");
    }

    public void RefreshSettings()
    {
        IsReadOnly = _editor.IsReadOnly;
        var multiline = ScalarControlFactory.IsMultiline(_editor, _settings);
        if (!_settingsInitialized || multiline != _multiline)
        {
            Height = multiline ? double.NaN : 28;
            _settingsInitialized = true;
        }
        _multiline = multiline;
        ShowLineNumbers = _multiline;
        MinHeight = _multiline ? 120 : 28;
        VerticalScrollBarVisibility = _multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden;
        HorizontalScrollBarVisibility = WordWrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        var highlighting = _highlightingMember == null ? _settings.SyntaxHighlighting : _highlightingMember.GetValue(_editor.Target)?.ToString();
        if (!string.Equals(highlighting, _highlighting, StringComparison.Ordinal))
        {
            _highlighting = highlighting;
            SyntaxHighlighting = ResolveHighlighting(highlighting)!;
        }
        PseudoClasses.Set(":error", _editor.Value.HasErrors);
        ToolTip.SetTip(this, _editor.Value.HasErrors ? string.Join(Environment.NewLine, _editor.Value.GetErrors(null).Cast<string>()) : null);
    }

    private static IHighlightingDefinition? ResolveHighlighting(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || string.Equals(name, "Text", StringComparison.OrdinalIgnoreCase))
            return null;
        var builtin = HighlightingManager.Instance.HighlightingDefinitions.FirstOrDefault(definition =>
            string.Equals(definition.Name, name, StringComparison.OrdinalIgnoreCase));
        if (builtin != null)
            return builtin;
        var assembly = typeof(AvaloniaEditTextBoxFactory).Assembly;
        var resource = assembly.GetManifestResourceNames().FirstOrDefault(candidate =>
            string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(candidate, $"FlowBlox.UICore.Resources.Highlighting.{name}.xshd", StringComparison.OrdinalIgnoreCase));
        using var stream = resource == null ? null : assembly.GetManifestResourceStream(resource);
        if (stream == null)
            return null;
        using var reader = XmlReader.Create(stream);
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        _attached = true;
        _editor.Value.PropertyChanged += ModelValueChanged;
        _editor.Value.ModelRefreshed += ModelRefreshed;
        ModelRefreshed(this, EventArgs.Empty);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        _attached = false;
        _editor.Value.PropertyChanged -= ModelValueChanged;
        _editor.Value.ModelRefreshed -= ModelRefreshed;
        base.OnDetachedFromVisualTree(args);
    }

    private void UserTextChanged(object? sender, EventArgs args)
    {
        if (_updating || _editor.IsDisposed || IsReadOnly)
            return;
        var version = ++_editVersion;
        _updating = true;
        try
        {
            _editor.Value.Text = _multiline ? Text : Text.ReplaceLineEndings(" ");
        }
        finally
        {
            _updating = false;
        }
        // A setter can expose a fallback value. Wait until the current document update ends.
        QueueSynchronization(true, version);
    }

    private void ModelValueChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (!_updating)
            QueueSynchronization(false, _editVersion);
    }

    private void ModelRefreshed(object? sender, EventArgs args)
    {
        if (!_attached || _editor.IsDisposed)
            return;
        RefreshSettings();
        TextArea.TextView.Redraw();
        QueueSynchronization(false, _editVersion);
    }

    private void QueueSynchronization(bool continueUndo, long version) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (version == _editVersion)
                Synchronize(continueUndo);
        }, DispatcherPriority.Background);

    private void Synchronize(bool continueUndo)
    {
        if (!_attached || _editor.IsDisposed || _updating || Document.IsInUpdate)
            return;
        RefreshSettings();
        var text = _editor.Property.GetValue(_editor.Target) as string ?? string.Empty;
        if (Text == text)
            return;
        _updating = true;
        try
        {
            if (continueUndo)
            {
                Document.UndoStack.StartContinuedUndoGroup();
                try
                {
                    Document.Replace(0, Document.TextLength, text);
                }
                finally
                {
                    Document.UndoStack.EndUndoGroup();
                }
            }
            else
                Text = text;
        }
        finally
        {
            _updating = false;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs args)
    {
        if (!_multiline && args.Key == Key.Enter)
            args.Handled = true;
    }

    string IPropertyTextEditor.Text
    {
        get => Text;
        set
        {
            if (!IsReadOnly && !_editor.IsDisposed)
                Document.Replace(0, Document.TextLength, value ?? string.Empty);
        }
    }

    void IPropertyTextEditor.Focus() => TextArea.Focus();
}
