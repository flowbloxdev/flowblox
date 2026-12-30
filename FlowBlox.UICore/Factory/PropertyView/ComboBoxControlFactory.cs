using System.Collections;
using System.ComponentModel;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.PropertyView.Resolver;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Uses the native ComboBox for typed enum and annotation-defined selections.
/// </summary>
public static class ComboBoxControlFactory
{
    public static Control CreateEnum(PropertyEditorDescriptor editor, Type enumType)
    {
        var choices = CreateEnumItems(editor, enumType);
        return choices.Any(item => !string.IsNullOrWhiteSpace(item.Group))
            ? new EnumerationControlFactory(editor, choices)
            : CreateSelector(editor, choices);
    }

    private static IReadOnlyList<PropertySelectionItem> CreateEnumItems(PropertyEditorDescriptor editor, Type enumType)
    {
        return Shared.Utilities.EnumerationChoiceResolver.Resolve(enumType, Nullable.GetUnderlyingType(editor.Property.PropertyType) != null)
            .Select(choice => new PropertySelectionItem(choice.Display, choice.Value, choice.Group, choice.GroupIcon))
            .ToList();
    }

    public static Control Create(PropertyEditorDescriptor editor)
        => new PropertySelectionControl(editor);

    internal static IReadOnlyList<PropertySelectionItem> ResolveItems(PropertyEditorDescriptor editor)
    {
        var sourceAttribute = editor.Property.GetFlowBloxItemsSourceAttribute();
        var type = Nullable.GetUnderlyingType(editor.Property.PropertyType) ?? editor.Property.PropertyType;
        if (type.IsEnum && string.IsNullOrWhiteSpace(sourceAttribute.Method))
            return CreateEnumItems(editor, type);
        var combo = editor.Property.GetCustomAttribute<FlowBloxComboBoxAttribute>() ?? new FlowBloxComboBoxAttribute();
        var resolution = SelectionMethodResolver.ResolveSelectionFilterMethodFromTargetOrParent(
            editor.Target, editor.Parent, sourceAttribute.Method);
        var source = resolution?.Method.Invoke(resolution.InvocationTarget, null) as IEnumerable;
        var items = new List<PropertySelectionItem>();
        if ((!editor.Property.PropertyType.IsValueType || Nullable.GetUnderlyingType(editor.Property.PropertyType) != null)
            && !SelectionItemsSourceResolver.IsRequired(editor.Property, editor.Target))
            items.Add(new PropertySelectionItem(string.Empty, null));
        foreach (var item in source ?? Array.Empty<object>())
        {
            if (item != null)
                items.Add(new PropertySelectionItem(ReadMember(item, sourceAttribute.DisplayMember)?.ToString() ?? item.ToString() ?? string.Empty,
                    ReadMember(item, combo.SelectionValueMember)));
        }
        return items;
    }

    private static Control CreateSelector(PropertyEditorDescriptor editor, IReadOnlyList<PropertySelectionItem> items)
    {
        var selector = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = items,
            ItemTemplate = new FuncDataTemplate<PropertySelectionItem>((item, _) =>
            {
                var text = new TextBlock();
                text.Bind(TextBlock.TextProperty, new Binding(nameof(PropertySelectionItem.Display)));
                return text;
            }, supportsRecycling: true)
        };
        selector.SelectedValueBinding = new Binding(nameof(PropertySelectionItem.Value));
        selector.Bind(ComboBox.SelectedValueProperty, ScalarControlFactory.Binding(editor.Value, nameof(editor.Value.Value)));
        selector.IsEnabled = !editor.IsReadOnly;
        return selector;
    }

    internal static object? ReadMember(object item, string? path)
    {
        object? value = item;
        foreach (var name in string.IsNullOrWhiteSpace(path) ? Array.Empty<string>() : path.Split('.'))
        {
            if (value == null)
                return null;
            var member = value.GetType().GetProperty(name)
                ?? throw new InvalidOperationException($"Selection member '{path}' was not found.");
            value = member.GetValue(value);
        }
        return value;
    }
}
