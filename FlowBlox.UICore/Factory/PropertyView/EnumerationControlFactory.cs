using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using FlowBlox.Core.Extensions;
using FlowBlox.UICore.Avalonia.Converters;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Uses native dropdown and menu controls for enum annotations that require submenus.
/// </summary>
public sealed class EnumerationControlFactory : DropDownButton
{
    private readonly PropertyEditorDescriptor _editor;
    private readonly Dictionary<MenuItem, PropertySelectionItem> _leaves = [];

    protected override Type StyleKeyOverride => typeof(DropDownButton);

    public EnumerationControlFactory(PropertyEditorDescriptor editor, IReadOnlyList<PropertySelectionItem> choices)
    {
        _editor = editor;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Left;
        var groups = new Dictionary<string, MenuItem>();
        var menu = new MenuFlyout();
        Flyout = menu;
        foreach (var choice in choices)
        {
            var item = new MenuItem { Header = choice.Display, ToggleType = MenuItemToggleType.Radio };
            _leaves.Add(item, choice);
            item.Click += (_, _) =>
            {
                if (!_editor.IsReadOnly && !_editor.IsDisposed)
                    _editor.Value.Value = choice.Value;
                Refresh();
                menu.Hide();
            };
            if (string.IsNullOrWhiteSpace(choice.Group))
                menu.Items.Add(item);
            else
            {
                if (!groups.TryGetValue(choice.Group, out var group))
                {
                    group = new MenuItem { Header = choice.Group };
                    if (choice.GroupIcon.TryCreateSKImage(out var image))
                    {
                        using (image)
                            group.Icon = new Image { Width = 16, Height = 16, Source = (global::Avalonia.Media.IImage?)new CoreImageConverter()
                                .Convert(image, typeof(global::Avalonia.Media.IImage), null, CultureInfo.CurrentCulture) };
                    }
                    groups.Add(choice.Group, group);
                    menu.Items.Add(group);
                }
                group.Items.Add(item);
            }
        }
        Refresh();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        _editor.Value.PropertyChanged += ModelChanged;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        _editor.Value.PropertyChanged -= ModelChanged;
        base.OnDetachedFromVisualTree(args);
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs args) => Refresh();

    private void Refresh()
    {
        Content = _editor.Value.Value is Enum value ? value.GetDisplayName() : string.Empty;
        IsEnabled = !_editor.IsReadOnly;
        foreach (var leaf in _leaves)
            leaf.Key.IsChecked = Equals(leaf.Value.Value, _editor.Value.Value);
    }
}
