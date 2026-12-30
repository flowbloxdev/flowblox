using System.Reflection;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using FlowBlox.Core.Attributes;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Retains per-editor height resizing through a native Thumb with an independent 16-DIP hit area.
/// </summary>
public sealed class ResizableControlContainer : Grid
{
    private readonly PropertyEditorDescriptor _editor;
    private readonly Thumb _grip;

    public ResizableControlContainer(Control input, PropertyEditorDescriptor editor)
    {
        _editor = editor;
        Children.Add(input);
        _grip = new Thumb
        {
            Name = "PropertyResizeGrip",
            Width = 16,
            Height = 16,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Cursor = new Cursor(StandardCursorType.SizeNorthSouth),
            Template = new FuncControlTemplate<Thumb>((_, _) => new Border
            {
                Background = Brushes.Transparent,
                Child = ActionImage.Create("FlowBlox.Image.Resize", 12)
            })
        };
        AutomationProperties.SetName(_grip, editor.State.Label);
        _grip.DragDelta += (_, args) =>
        {
            var height = double.IsNaN(input.Height) ? input.Bounds.Height : input.Height;
            input.Height = Math.Max(input.MinHeight, height + args.Vector.Y);
        };
        Children.Add(_grip);
        Refresh();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        _editor.Value.ModelRefreshed += ModelChanged;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        _editor.Value.ModelRefreshed -= ModelChanged;
        base.OnDetachedFromVisualTree(args);
    }

    private void ModelChanged(object? sender, EventArgs args) => Refresh();

    private void Refresh() => _grip.IsVisible = _editor.Factory is UIFactory.GridView or UIFactory.ListView or UIFactory.ListViewSplitMode
        || ScalarControlFactory.IsMultiline(_editor, _editor.Property.GetCustomAttribute<FlowBloxTextBoxAttribute>());
}
